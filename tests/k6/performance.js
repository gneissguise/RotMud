// Fixed low load: one connection at a time, one pass of every command, over the real endpoint. The
// point is the per-command round-trip distribution, not saturation.
import { close, command, connect, login, sessionName } from './lib/protocol.js';
import {
  baseUrl,
  commandErrors,
  connectionErrors,
  loginDuration,
  loginTimeouts,
  performanceThresholds,
  protocolErrors,
  recordCommand,
  CommandNames,
  scenarioName,
  summarize,
} from './lib/metrics.js';

export const options = {
  summaryTrendStats: ['avg', 'min', 'med', 'max', 'p(90)', 'p(95)', 'p(99)'],
  scenarios: {
    performance: {
      executor: 'constant-vus',
      vus: 2,
      duration: '30s',
      gracefulStop: '15s',
    },
  },
  thresholds: performanceThresholds,
};

const lines = {
  look: 'look',
  say: 'say hello from the k6 harness',
  score: 'score',
  who: 'who',
};

// One line per failed virtual user keeps a bad run readable.
let logged = false;

export default async function () {
  let client = null;

  try {
    client = await connect(baseUrl(), { client: `k6/${scenarioName('performance')}` });
    const session = await login(client, {
      name: sessionName(__VU, __ITER),
      password: 'k6-harness-password',
    });

    loginDuration.add(session.elapsed);
    protocolErrors.add(client.errors.length);

    for (const kind of CommandNames) {
      const result = await command(client, lines[kind]);
      recordCommand(kind, result.ms);
    }

    connectionErrors.add(false);
  } catch (error) {
    connectionErrors.add(true);

    if (String(error.message).includes('timed out')) {
      loginTimeouts.add(1);
    }

    commandErrors.add(true);

    if (!logged) {
      logged = true;
      console.error(`${scenarioName('performance')}: ${error.message || error}`);
    }
  } finally {
    if (client !== null) {
      await close(client);
    }
  }
}

export function handleSummary(data) {
  return summarize('performance', data);
}
