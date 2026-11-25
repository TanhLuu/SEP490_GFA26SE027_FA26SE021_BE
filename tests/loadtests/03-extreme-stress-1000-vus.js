import { sleep } from 'k6';
import { maxVus, verify, setupReads, runRead, thresholds, summary } from './workload.js';

// Read workload only. QR writes use test 02 with distinct registered participants.
// Public reads are anonymous; optional B2B uses one company identity.
const includeB2b = __ENV.INCLUDE_B2B === '1';
export const options = {
  summaryTrendStats: ['avg', 'min', 'med', 'max', 'p(90)', 'p(95)', 'p(99)'],
  tags: { testid: __ENV.TESTID || 'read-load', scope: includeB2b ? 'public-and-b2b-reads' : 'public-reads' },
  scenarios: { reads: verify
    ? { executor: 'constant-vus', vus: maxVus, duration: '5s', gracefulStop: '5s' }
    : { executor: 'ramping-vus', startVUs: 0, gracefulRampDown: '5s', stages: [
      { duration: '10s', target: Math.min(200, maxVus) },
      { duration: '15s', target: maxVus }, { duration: '20s', target: maxVus },
      { duration: '10s', target: 0 },
    ] } },
  insecureSkipTLSVerify: true, thresholds: thresholds(),
};
export function setup() { return setupReads(includeB2b); }
export default function (data) { runRead(data, 'mixed', includeB2b); sleep(Math.random() * 0.25 + 0.1); }
export { summary as handleSummary };
