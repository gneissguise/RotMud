// The smoke pass: one session over the real endpoint, one command of each kind, and every protocol
// fact the other scenarios rely on. It answers "did this build boot and can a player play", so the
// thresholds are protocol and error gates rather than latency ceilings.
import { check } from 'k6';
import { close, command, connect, login, PromptPattern, sessionName } from './lib/protocol.js';
import {
  baseUrl,
  commandErrors,
  connectionErrors,
  loginDuration,
  loginTimeouts,
  protocolErrors,
  recordCommand,
  scenarioName,
  smokeThresholds,
  summarize,
} from './lib/metrics.js';

const Said = 'hello from the smoke check';

export const options = {
  vus: 1,
  iterations: 1,
  summaryTrendStats: ['avg', 'min', 'med', 'max', 'p(90)', 'p(95)', 'p(99)'],
  thresholds: smokeThresholds,
};

// One line per failed run keeps the log readable.
let logged = false;

export default async function () {
  let client = null;

  try {
    client = await connect(baseUrl(), { client: `k6/${scenarioName('smoke')}` });
    const session = await login(client, {
      name: sessionName(__VU, __ITER),
      password: 'k6-smoke-password',
    });

    loginDuration.add(session.elapsed);
    protocolErrors.add(client.errors.length);

    const look = await command(client, 'look');
    recordCommand('look', look.ms);

    check(look, {
      'look answers with a prompt and no trailing newline': (result) =>
        PromptPattern.test(result.output),
    });

    const say = await command(client, `say ${Said}`);
    recordCommand('say', say.ms);

    check(say, {
      'say echoes what was said': (result) => result.output.includes(Said),
      'say answers with a prompt and no trailing newline': (result) =>
        PromptPattern.test(result.output),
    });

    const score = await command(client, 'score');
    recordCommand('score', score.ms);

    check(score, {
      'score reports the level': (result) => result.output.includes('Level'),
      'score answers with a prompt and no trailing newline': (result) =>
        PromptPattern.test(result.output),
    });

    connectionErrors.add(false);
  } catch (error) {
    connectionErrors.add(true);

    if (String(error.message).includes('timed out')) {
      loginTimeouts.add(1);
    }

    commandErrors.add(true);

    if (!logged) {
      logged = true;
      console.error(`smoke: ${error.message || error}`);
    }
  } finally {
    if (client !== null) {
      await close(client);
    }
  }
}

export function handleSummary(data) {
  return summarize('smoke', data);
}
