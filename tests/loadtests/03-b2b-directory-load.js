import { sleep } from 'k6';
import { verify, setupReads, runRead, thresholds, summary } from './workload.js';
export const options = {
  summaryTrendStats: ['avg', 'min', 'med', 'max', 'p(90)', 'p(95)', 'p(99)'],
  tags: { testid: __ENV.TESTID || 'b2b-directory', scope: 'b2b-directory-single-company-identity' },
  scenarios: { directory: verify ? { executor: 'constant-vus', vus: 2, duration: '5s' }
    : { executor: 'ramping-vus', startVUs: 0, stages: [
      { duration: '15s', target: 30 }, { duration: '45s', target: 60 },
      { duration: '45s', target: 60 }, { duration: '15s', target: 0 },
    ] } }, insecureSkipTLSVerify: true, thresholds: thresholds(500, 1000),
};
export function setup() { return setupReads(true); }
export default function (data) { runRead(data, 'directory', true); sleep(1); }
export { summary as handleSummary };
