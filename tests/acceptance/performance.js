import { sleep } from 'k6';
import { setupReads, runRead, thresholds, summary } from '../loadtests/workload.js';
const vus=Number(__ENV.PERF_VUS||10);
if(!Number.isInteger(vus)||vus<1||vus>1000)throw new Error('PERF_VUS must be 1..1000');
export const options={
  tags:{testid:__ENV.TESTID||'acceptance-public-read',scope:'public-read-nfr'},
  summaryTrendStats:['avg','min','med','max','p(90)','p(95)','p(99)'],
  scenarios:{public_read:{executor:'ramping-vus',startVUs:0,gracefulRampDown:'15s',stages:[{duration:'5s',target:vus},{duration:__ENV.PERF_HOLD||'20s',target:vus},{duration:'5s',target:0}]}},
  insecureSkipTLSVerify:true,
  setupTimeout:'90s',
  thresholds:{...thresholds(500,2500),'http_req_duration{phase:workload}':['avg<500','p(95)<500']},
};
export function setup(){
  const data=setupReads(false);
  const expiryWait=Number(__ENV.PERF_CACHE_EXPIRY_WAIT||0);
  if(!Number.isFinite(expiryWait)||expiryWait<0||expiryWait>60)throw new Error('PERF_CACHE_EXPIRY_WAIT must be 0..60 seconds');
  if(expiryWait>0)sleep(expiryWait);
  return data;
}
export default function(data){runRead(data);sleep(Math.random()*.25+.1);}
export {summary as handleSummary};
