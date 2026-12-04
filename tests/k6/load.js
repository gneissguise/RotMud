// Ramped load: two hundred concurrent sessions over the shipped world, each running a short pass of
// commands before it closes, so the pulse loop is measured while it is carrying a crowd.
import { check } from 'k6';
import http from 'k6/http';
import { close, command, connect, login, sessionName } from './lib/protocol.js';
import { checkAppMetrics } from './lib/app-metrics.js';
import {
  baseUrl,
  commandErrors,
  connectionErrors,
  loadThresholds,
  loginDuration,
  loginTimeouts,
  protocolErrors,
  recordCommand,
  CommandNames,
  scenarioName,
  summarize,
} from './lib/metrics.js';

export const options = {
  summaryTrendStats: ['avg', 'min', 'med', 'max', 'p(90)', 'p(95)', 'p(99)'],
  scenarios: {
    load: {
      executor: 'ramping-vus',
      startVUs: 0,
      stages: [
        { duration: '30s', target: 50 },
        { duration: '30s', target: 120 },
        { duration: '30s', target: 200 },
        { duration: '60s', target: 200 },
        { duration: '15s', target: 0 },
      ],
      gracefulRampDown: '30s',
      gracefulStop: '15s',
    },
  },
  thresholds: loadThresholds,
};

const lines = {
  look: 'look',
  say: 'say hello from the k6 harness',
  score: 'score',
  who: 'who',
};

const CommandsPerSession = 10;

// One line per failed virtual user keeps a bad run readable.
let logged = false;

export default async function () {
  let client = null;

  try {
    client = await connect(baseUrl(), { client: `k6/${scenarioName('load')}` });
    const session = await login(client, {
      name: sessionName(__VU, __ITER),
      password: 'k6-harness-password',
    });

    loginDuration.add(session.elapsed);
    protocolErrors.add(client.errors.length);

    for (let index = 0; index < CommandsPerSession; index++) {
      const kind = CommandNames[index % CommandNames.length];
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
      console.error(`${scenarioName('load')}: ${error.message || error}`);
    }
  } finally {
    if (client !== null) {
      await close(client);
    }
  }
}

// The scrape is deliberately after load: the command counter has values then, and the same run
// that produced them proves the exporter is wired to the meter. The throwaway server also has the
// gated test-control surface enabled by tools/k6.sh, so the run leaves the world at its boot shape.
export function teardown() {
  const controlUrl = __ENV.MUD_TEST_CONTROL_URL;
  const controlToken = __ENV.MUD_TEST_CONTROL_TOKEN;

  if (controlUrl) {
    const reset = http.post(`${controlUrl}/reset`, null, {
      headers: { Authorization: `Bearer ${controlToken || ''}` },
      timeout: '10s',
    });

    check(reset, { 'test control reset': (result) => result.status === 200 });
  }

  checkAppMetrics();
}

export function handleSummary(data) {
  return summarize('load', data);
}
