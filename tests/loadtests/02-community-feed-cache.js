import { sleep } from 'k6';
import { verify, setupReads, runRead, thresholds, summary } from './workload.js';
// Measures the public articles API. Cache effectiveness requires separate Redis metrics.
export const options = {
  summaryTrendStats: ['avg', 'min', 'med', 'max', 'p(90)', 'p(95)', 'p(99)'],
  tags: { testid: __ENV.TESTID || 'public-articles', scope: 'public-articles' },
  scenarios: { articles: verify ? { executor: 'constant-vus', vus: 2, duration: '5s' }
    : { executor: 'ramping-vus', startVUs: 0, stages: [
      { duration: '15s', target: 50 }, { duration: '45s', target: 100 },
      { duration: '30s', target: 100 }, { duration: '15s', target: 0 },
    ] } }, insecureSkipTLSVerify: true, thresholds: thresholds(300, 500),
};
export function setup() { return setupReads(false); }
export default function (data) { runRead(data, 'articles'); sleep(0.5); }
export { summary as handleSummary };
