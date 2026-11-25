// The custom metrics, the scenario ceilings, and the summary every k6 scenario shares, so a ceiling
// is changed in one place and a report reads the same whichever scenario produced it.
//
// The pulse loop runs at four pulses a second (GameLoop), so an interpreter command waits up to
// 250 ms for the next pulse before it runs at all. That is the floor under every round trip here;
// a ceiling below it would fail a healthy server, and a round trip that sits at twice the floor is
// a queue, not jitter.
import { Counter, Rate, Trend } from 'k6/metrics';

export const CommandNames = ['look', 'say', 'score', 'who'];

// The world every scenario is required to be measuring. A run against a server that booted half the
// corpus would report beautiful latency for a world nobody plays, so tools/k6.sh reads /healthz
// before it starts and refuses to go on when these floors are not met.
export const world = {
  // area.lst lists 62 files and a boot registers every one of them, helper files included.
  minAreas: 62,

  // Bodies instanced by #RESETS, a playable world rather than an empty one. The health payload
  // reports them as `characters`, which also counts the players a run adds.
  minCharacters: 1000,

  // The load scenario's plateau, and the command rate the plateau must still reach: a run that
  // plateaus in latency rather than in throughput is a knee, and the floor is what catches it.
  loadSessions: 200,
  loadCommandRate: 250,
};

export const ceilings = {
  // One connection, four commands a pass: the server is idle apart from the pulse it waits for.
  performance: { p95: 400, p99: 600 },

  // Two hundred sessions: a command shares its pulse with a few hundred others, so the floor
  // still applies and the queue on top of it is what these ceilings allow.
  load: { p95: 500, p99: 900 },

  loginP95: 5000,
  loadCommandErrorRate: 0.01,
  loadConnectionErrorRate: 0.01,
  stressConnectionErrorRate: 0.05,
};

export const commandRoundTrip = new Trend('command_roundtrip', true);
export const loginDuration = new Trend('login_duration', true);
export const commandsSent = new Counter('commands_sent');
export const commandErrors = new Rate('command_errors');
export const loginTimeouts = new Counter('login_timeouts');
export const connectionErrors = new Rate('connection_errors');
export const protocolErrors = new Counter('protocol_errors');

export function recordCommand(kind, milliseconds) {
  commandsSent.add(1, { command: kind });
  commandRoundTrip.add(milliseconds, { command: kind });
  commandErrors.add(false);
}

function commandThresholds(limits) {
  const thresholds = {};

  for (const kind of CommandNames) {
    thresholds[`command_roundtrip{command:${kind}}`] = [
      `p(95)<${limits.p95}`,
      `p(99)<${limits.p99}`,
    ];
  }

  // The untagged trend covers every command, so it tolerates the same queue plus one command's
  // worth of headroom for the aggregate being noisier than a single tag.
  thresholds.command_roundtrip = [
    `p(95)<${limits.p95 + 100}`,
    `p(99)<${limits.p99 + 250}`,
  ];
  thresholds.login_duration = [`p(95)<${ceilings.loginP95}`];
  thresholds.checks = ['rate==1'];
  thresholds.login_timeouts = ['count==0'];
  thresholds.protocol_errors = ['count==0'];

  return thresholds;
}

export const performanceThresholds = {
  ...commandThresholds(ceilings.performance),
  connection_errors: ['rate==0'],
  command_errors: ['rate==0'],
};

export const loadThresholds = {
  ...commandThresholds(ceilings.load),
  connection_errors: [`rate<${ceilings.loadConnectionErrorRate}`],
  command_errors: [`rate<${ceilings.loadCommandErrorRate}`],
};

// A smoke run asks whether the server is alive, not whether it is fast, so only the checks, the
// error rates, and the stalled-handshake counter gate it. A cold start can make the first command
// slower than any performance ceiling without anything being wrong.
export const smokeThresholds = {
  checks: ['rate==1'],
  connection_errors: ['rate==0'],
  command_errors: ['rate==0'],
  login_timeouts: ['count==0'],
  protocol_errors: ['count==0'],
  login_duration: [`p(95)<${ceilings.loginP95}`],
};

// The stress staircase stops when a step breaches a ceiling, so latency and error-rate breaches
// describe capacity, not a defect. Only a broken protocol or a connection that could not be made
// at all fails the run.
export const stressThresholds = {
  ...commandThresholds(ceilings.load),
  connection_errors: [`rate<${ceilings.stressConnectionErrorRate}`],
  command_errors: [`rate<${ceilings.loadCommandErrorRate}`],
};

export function baseUrl() {
  return __ENV.MUD_BASE_URL || 'ws://127.0.0.1:5000/ws';
}

export function scenarioName(fallback) {
  return __ENV.MUD_SCENARIO || fallback;
}

function readLevel(data, name, stat) {
  const metric = data.metrics[name];

  if (metric === undefined || metric.values === undefined) {
    return null;
  }

  return metric.values[stat] === undefined ? null : metric.values[stat];
}

function milliseconds(value) {
  return value === null ? 'n/a' : `${value.toFixed(1)} ms`;
}

function percent(value) {
  return value === null ? 'n/a' : `${(value * 100).toFixed(2)}%`;
}

// Prints the four things the milestone asks every run to report, whatever the scenario: p95, p99,
// throughput, and the connection-error rate. The raw data goes to MUD_SUMMARY_PATH for the wrapper.
export function summarize(scenario, data) {
  const iterations = readLevel(data, 'iterations', 'count') || 0;
  const seconds = (data.state.testRunDurationMs || 0) / 1000;
  const commands = readLevel(data, 'commands_sent', 'count') || 0;
  const commandRate = readLevel(data, 'commands_sent', 'rate') || 0;
  const commandP95 = readLevel(data, 'command_roundtrip', 'p(95)');
  const commandP99 = readLevel(data, 'command_roundtrip', 'p(99)');
  const loginP95 = readLevel(data, 'login_duration', 'p(95)');
  const connectionErrorRate = readLevel(data, 'connection_errors', 'rate');
  const checkRate = readLevel(data, 'checks', 'rate');

  const lines = [
    `k6 ${scenario}: ${iterations} sessions in ${seconds.toFixed(1)}s, ` +
      `${commands} commands at ${commandRate.toFixed(1)}/s`,
    `  command round trip  p95 ${milliseconds(commandP95)}  p99 ${milliseconds(commandP99)}`,
    `  login               p95 ${milliseconds(loginP95)}`,
    `  connection errors   ${percent(connectionErrorRate)}`,
    `  checks              ${percent(checkRate)}`,
  ];

  // A scenario that does not gate a command by name has no tagged trend for it, so the row is
  // omitted rather than printed as "n/a". The smoke run is the one that does this.
  for (const kind of CommandNames) {
    const p95 = readLevel(data, `command_roundtrip{command:${kind}}`, 'p(95)');

    if (p95 === null) {
      continue;
    }

    lines.push(
      `  ${kind.padEnd(19)} p95 ${milliseconds(p95)}` +
        `  p99 ${milliseconds(readLevel(data, `command_roundtrip{command:${kind}}`, 'p(99)'))}`,
    );
  }

  const output = { stdout: `${lines.join('\n')}\n` };

  if (__ENV.MUD_SUMMARY_PATH) {
    output[__ENV.MUD_SUMMARY_PATH] = JSON.stringify(data, null, 2);
  }

  return output;
}
