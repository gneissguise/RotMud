// One step of the arrival-rate staircase. tools/k6.sh stress runs this at each rate in turn and
// stops at the first step that breaches a ceiling, so the highest rate that held is recorded rather
// than inferred from a single ramp.
import { close, command, connect, login, sessionName } from './lib/protocol.js';
import {
  baseUrl,
  commandErrors,
  connectionErrors,
  loginDuration,
  loginTimeouts,
  protocolErrors,
  recordCommand,
  scenarioName,
  stressThresholds,
  summarize,
} from './lib/metrics.js';

const rate = Number(__ENV.MUD_RATE || 10);
const duration = __ENV.MUD_DURATION || '20s';

export const options = {
  summaryTrendStats: ['avg', 'min', 'med', 'max', 'p(90)', 'p(95)', 'p(99)'],
  scenarios: {
    stress: {
      executor: 'constant-arrival-rate',
      rate,
      timeUnit: '1s',
      duration,
      preAllocatedVUs: Number(__ENV.MUD_PREALLOCATED_VUS || 50),
      maxVUs: Number(__ENV.MUD_MAX_VUS || 500),
      gracefulStop: '15s',
    },
  },
  thresholds: stressThresholds,
};

// One line per failed virtual user keeps a bad run readable.
let logged = false;

export default async function () {
  let client = null;

  try {
    client = await connect(baseUrl(), { client: `k6/${scenarioName('stress')}` });
    const session = await login(client, {
      name: sessionName(__VU, __ITER),
      password: 'k6-harness-password',
    });

    loginDuration.add(session.elapsed);
    protocolErrors.add(client.errors.length);

    recordCommand('look', (await command(client, 'look')).ms);
    recordCommand('score', (await command(client, 'score')).ms);

    connectionErrors.add(false);
  } catch (error) {
    connectionErrors.add(true);

    if (String(error.message).includes('timed out')) {
      loginTimeouts.add(1);
    }

    commandErrors.add(true);

    if (!logged) {
      logged = true;
      console.error(`stress: ${error.message || error}`);
    }
  } finally {
    if (client !== null) {
      await close(client);
    }
  }
}

export function handleSummary(data) {
  return summarize(`stress at ${rate}/s`, data);
}
