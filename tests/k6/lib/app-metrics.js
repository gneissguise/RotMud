// The server's Prometheus scrape, checked by the same k6 run that drives load. The wrapper passes
// the URL because the server listens on an ephemeral port; the default keeps a direct run usable.
import http from 'k6/http';
import { check } from 'k6';

export function checkAppMetrics() {
  const url = __ENV.MUD_METRICS_URL || 'http://127.0.0.1:5000/metrics';
  const response = http.get(url, { tags: { endpoint: 'app_metrics' }, timeout: '5s' });
  const body = response.body || '';

  // These families are the proof that the exporter is reading the RotMud meter, not just that the
  // route exists. The session gauge and pulse counter are present as soon as the host is running;
  // the command counter is exercised by the integration probe because a scrape before any command
  // legitimately has no command series yet.
  check(response, {
    'app metrics respond': (result) => result.status === 200,
    'app metrics family present': () => body.includes('rotmud_'),
    'app metrics sessions present': () => body.includes('rotmud_sessions_active'),
    'app metrics pulses present': () => body.includes('rotmud_pulse_count_total'),
  });
}
