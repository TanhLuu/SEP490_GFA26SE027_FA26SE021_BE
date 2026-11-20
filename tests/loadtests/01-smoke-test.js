import http from 'k6/http';
import { sleep } from 'k6';
import { BASE_URL } from './config.js';
import { params, record, verify, thresholds, summary } from './workload.js';
export const options = {
  summaryTrendStats: ['avg', 'min', 'med', 'max', 'p(90)', 'p(95)', 'p(99)'], tags: { testid: __ENV.TESTID || 'gateway-health', scope: 'gateway-health' },
  vus: verify ? 1 : 3, duration: verify ? '5s' : '15s', insecureSkipTLSVerify: true, thresholds: thresholds(400, 1000) };
function request(phase) {
  const response = http.get(BASE_URL + '/health', params('Gateway_Health', null, phase));
  // The health endpoint returns plain text, rather than a JSON document.
  return { response, valid: response.status === 200 && response.body.trim() === 'Healthy' };
}
export function setup() { const r = request('setup'); if (!r.valid) throw new Error('Gateway /health must return HTTP 200 Healthy before load.'); }
export default function () {
  const r = request('workload');
  record(r.response, () => r.valid, 'Gateway reports Healthy'); sleep(1);
}
export { summary as handleSummary };
