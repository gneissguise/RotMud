// The black-box client for the /ws protocol (docs/protocol/websocket.md). It owns the binary
// client.hello frame, the text frame reader, the login exchange, the prompt matcher, the heartbeat
// reply, and the close handshake, so all three scenarios speak to the server the same way.
import { check } from 'k6';
import { WebSocket } from 'k6/websockets';

export const ProtocolVersion = 1;

export const MaxLine = 254;

// The loaded default prompt is `<{R%hhp {M%mm {G%vmv{x>` with no trailing newline. The anchor is
// the point of this matcher: a regression that appends a line break must fail here instead of
// timing out every command.
export const PromptPattern = /<\d+hp \d+m \d+mv>$/;

const Prompt = PromptPattern;
const NamePrompt = /What name do you wish to use\? $/;
const ConfirmNamePrompt = /Did I get that right, .+ \(Y\/N\)\? $/;
const NewPasswordPrompt = /Give me a password for .*: $/;
const ConfirmPasswordPrompt = /Please retype password: $/;
const RacePrompt = /What is your race \(help for more information\)\? $/;
const SexPrompt = /What is your sex \(M\/F\/N\)\? $/;
const ClassPrompt = /What is your class \? $/;
const AlignmentPrompt = /Which alignment \(G\/N\/E\)\? $/;
const CustomizePrompt = /Customize \(Y\/N\)\? $/;
const WeaponPrompt = /Your choice\? $/;
const MotdPrompt = /\[Hit Return to continue\]/;
const PasswordPrompt = /Password: $/;

const DefaultTimeouts = {
  connect: 10000,
  login: 20000,
  command: 20000,
  close: 10000,
};

// UTF-8 encode without TextEncoder: control frames are ASCII JSON, and this keeps the harness free
// of module assumptions k6 does not have to make.
function encode(text) {
  const bytes = new Uint8Array(text.length * 3);
  let length = 0;

  for (let index = 0; index < text.length; index++) {
    const code = text.charCodeAt(index);

    if (code < 0x80) {
      bytes[length++] = code;
    } else if (code < 0x800) {
      bytes[length++] = 0xc0 | (code >> 6);
      bytes[length++] = 0x80 | (code & 0x3f);
    } else {
      bytes[length++] = 0xe0 | (code >> 12);
      bytes[length++] = 0x80 | ((code >> 6) & 0x3f);
      bytes[length++] = 0x80 | (code & 0x3f);
    }
  }

  return bytes.buffer.slice(0, length);
}

function decode(buffer) {
  const bytes = new Uint8Array(buffer);
  let text = '';

  for (let index = 0; index < bytes.length; ) {
    const first = bytes[index++];

    if (first < 0x80) {
      text += String.fromCharCode(first);
    } else if (first < 0xe0) {
      text += String.fromCharCode(((first & 0x1f) << 6) | (bytes[index++] & 0x3f));
    } else if (first < 0xf0) {
      text += String.fromCharCode(
        ((first & 0x0f) << 12) | ((bytes[index++] & 0x3f) << 6) | (bytes[index++] & 0x3f),
      );
    } else {
      index += 3;
    }
  }

  return text;
}

// A name has to pass check_parse_name (2 to 12 ASCII letters, no adjacent capitals, not a prefix of
// a reserved word), so the harness spells its index in letters under a `q` prefix. The prefix is
// safe because no reserved word starts with it and the first encoded letter stays below `u`, which
// keeps `qu`, the one common keyword prefix, out of reach.
export function sessionName(vu, iteration) {
  const index = Math.abs((vu - 1) * 1000 + iteration) % 456976;
  let suffix = '';
  let rest = index;

  for (let position = 0; position < 4; position++) {
    suffix = String.fromCharCode(0x61 + (rest % 26)) + suffix;
    rest = Math.floor(rest / 26);
  }

  return `q${suffix}`;
}

export class MudSocket {
  constructor(socket, timeouts) {
    this.socket = socket;
    this.timeouts = timeouts;
    this.text = '';
    this.hello = null;
    this.states = [];
    this.masks = [];
    this.errors = [];
    this.closeInfo = null;
    this.waiting = null;
    this.onClose = null;
  }

  waitFor(pattern, label, timeoutMs) {
    const attempt = () => {
      if (!pattern.test(this.text)) {
        return null;
      }

      const consumed = this.text;
      this.text = '';
      return consumed;
    };

    const matched = attempt();
    if (matched !== null) {
      return Promise.resolve(matched);
    }

    return new Promise((resolve, reject) => {
      const timer = setTimeout(() => {
        if (this.waiting !== null && this.waiting.timer === timer) {
          this.waiting = null;
          reject(new Error(`timed out after ${timeoutMs} ms waiting for ${label}`));
        }
      }, timeoutMs);

      this.waiting = { pattern, timer, resolve, reject };
    });
  }

  settle() {
    if (this.waiting === null) {
      return;
    }

    const waiting = this.waiting;

    if (!waiting.pattern.test(this.text)) {
      return;
    }

    const consumed = this.text;
    this.text = '';
    this.waiting = null;
    clearTimeout(waiting.timer);
    waiting.resolve(consumed);
  }

  fail(error) {
    if (this.waiting === null) {
      return;
    }

    const waiting = this.waiting;
    this.waiting = null;
    clearTimeout(waiting.timer);
    waiting.reject(error);
  }

  send(line) {
    this.socket.send(line);
  }
}

function handleControl(client, message) {
  switch (message.type) {
    case 'server.hello':
      client.hello = message;
      break;

    case 'server.state':
      client.states.push(message.state);
      break;

    case 'server.echo':
      client.masks.push(message.mask);
      break;

    case 'server.ping':
      client.socket.send(encode(JSON.stringify({ type: 'client.pong', nonce: message.nonce })));
      break;

    case 'server.error':
      client.errors.push(message);
      break;

    default:
      break;
  }
}

export function connect(url, options = {}) {
  const timeouts = { ...DefaultTimeouts, ...options.timeouts };
  const socket = new WebSocket(url);
  socket.binaryType = 'arraybuffer';
  const client = new MudSocket(socket, timeouts);
  const clientName = options.client || 'k6';

  return new Promise((resolve, reject) => {
    let opened = false;

    const timer = setTimeout(() => {
      if (!opened) {
        reject(new Error(`timed out after ${timeouts.connect} ms opening ${url}`));
      }
    }, timeouts.connect);

    socket.addEventListener('open', () => {
      opened = true;
      clearTimeout(timer);
      socket.send(
        encode(JSON.stringify({ type: 'client.hello', protocol: ProtocolVersion, client: clientName })),
      );
      resolve(client);
    });

    socket.addEventListener('message', (event) => {
      if (typeof event.data === 'string') {
        client.text += event.data;
        client.settle();
      } else {
        handleControl(client, JSON.parse(decode(event.data)));
      }
    });

    socket.addEventListener('close', (event) => {
      client.closeInfo = { code: event.code, reason: event.reason || '' };
      client.fail(new Error(`the socket closed with ${event.code} before the exchange finished`));

      if (client.onClose !== null) {
        client.onClose(client.closeInfo);
      }
    });

    socket.addEventListener('error', (event) => {
      client.fail(new Error(`socket error: ${event.error || 'unknown'}`));
    });
  });
}

// The login exchange every scenario shares. The checks live here rather than in each scenario so a
// protocol regression fails all three runs the same way, before it can flatter a latency number.
export async function login(client, credentials) {
  const reuse = __ENV.MUD_LOGIN_REUSE === 'true';
  const started = Date.now();
  const greeting = await client.waitFor(NamePrompt, 'the name prompt', client.timeouts.login);
  client.send(credentials.name);

  if (reuse) {
    await client.waitFor(PasswordPrompt, 'the password prompt', client.timeouts.login);
    client.send(credentials.password);
    await client.waitFor(MotdPrompt, 'the MOTD prompt', client.timeouts.login);
    client.send(' ');
  } else {
    await client.waitFor(ConfirmNamePrompt, 'the new name confirmation', client.timeouts.login);
    client.send('Y');
    await client.waitFor(NewPasswordPrompt, 'the new password prompt', client.timeouts.login);
    client.send(credentials.password);
    await client.waitFor(ConfirmPasswordPrompt, 'the password confirmation', client.timeouts.login);
    client.send(credentials.password);
    await client.waitFor(RacePrompt, 'the race prompt', client.timeouts.login);
    client.send('human');
    await client.waitFor(SexPrompt, 'the sex prompt', client.timeouts.login);
    client.send('M');
    await client.waitFor(ClassPrompt, 'the class prompt', client.timeouts.login);
    client.send('warrior');
    await client.waitFor(AlignmentPrompt, 'the alignment prompt', client.timeouts.login);
    client.send('N');
    await client.waitFor(CustomizePrompt, 'the customization prompt', client.timeouts.login);
    client.send('N');
    await client.waitFor(WeaponPrompt, 'the weapon prompt', client.timeouts.login);
    client.send('sword');
    await client.waitFor(MotdPrompt, 'the MOTD prompt', client.timeouts.login);
    client.send(' ');
  }

  const entry = await client.waitFor(Prompt, 'the entry prompt', client.timeouts.login);
  const elapsed = Date.now() - started;

  check(client, {
    'server.hello announces protocol 1 and the line limit': (c) =>
      c.hello !== null && c.hello.protocol === ProtocolVersion && c.hello.maxLine === MaxLine,
    'the login banner names the server': () => greeting.includes('Welcome to RotMud'),
    'the login walks the expected states to playing': (c) =>
      c.states.join(',') === (reuse
        ? 'get-name,get-old-password,read-motd,playing'
        : 'get-name,confirm-new-name,get-new-password,confirm-new-password,get-new-race,get-new-sex,get-new-class,get-alignment,default-choice,pick-weapon,read-motd,playing'),
    'password masking is enabled and then disabled': (c) =>
      c.masks.length >= 2 && c.masks[0] === true && c.masks[c.masks.length - 1] === false,
    'the entry prompt carries no trailing newline': () => Prompt.test(entry),
    'the login raises no server.error frame': (c) => c.errors.length === 0,
  });

  return { elapsed, greeting, entry };
}

export async function command(client, line) {
  const started = Date.now();
  client.send(line);
  const output = await client.waitFor(Prompt, `the prompt after "${line}"`, client.timeouts.command);

  return { ms: Date.now() - started, output };
}

export function close(client) {
  if (client.closeInfo !== null) {
    return Promise.resolve(client.closeInfo);
  }

  return new Promise((resolve) => {
    const timer = setTimeout(() => resolve(client.closeInfo), client.timeouts.close);

    client.onClose = (info) => {
      clearTimeout(timer);
      resolve(info);
    };

    client.socket.close();
  }).then((info) => {
    check(info, {
      'the session closes with code 1000': (closed) => closed !== null && closed.code === 1000,
    });

    return info;
  });
}
