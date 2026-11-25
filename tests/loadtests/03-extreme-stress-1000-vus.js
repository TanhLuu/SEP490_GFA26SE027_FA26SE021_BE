import { sleep } from 'k6';
import { maxVus, verify, setupReads, runRead, thresholds, summary } from './workload.js';

// Read workload only. Public reads are anonymous; optional B2B uses one company identity.
const includeB2b = __ENV.INCLUDE_B2B === '1';
// Pause between a VU's requests, "min-max" seconds. The default 0.1-0.35 s is a stress
// pattern (each VU clicks several times per second); LOADTEST_THINK=1-3 models real users.
const think = (__ENV.LOADTEST_THINK || '0.1-0.35').split('-').map(Number);
if (think.length !== 2 || !think.every(n => Number.isFinite(n) && n >= 0 && n <= 60) || think[0] > think[1])
  throw new Error('LOADTEST_THINK must be "min-max" seconds, for example 1-3.');
export const options = {
  summaryTrendStats: ['avg', 'min', 'med', 'max', 'p(90)', 'p(95)', 'p(99)'],
  tags: { testid: __ENV.TESTID || 'read-load', scope: includeB2b ? 'public-and-b2b-reads' : 'public-reads',
    think: think.join('-') },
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
export default function (data) { runRead(data, 'mixed', includeB2b); sleep(think[0] + Math.random() * (think[1] - think[0])); }
export { summary as handleSummary };
