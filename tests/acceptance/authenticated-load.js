import http from 'k6/http';
import exec from 'k6/execution';
import {sleep} from 'k6';
import {BASE_URL} from '../loadtests/config.js';
import {params,isPage,assertResponse,record,thresholds,summary} from '../loadtests/workload.js';
const accounts=JSON.parse(open(__ENV.AUTH_LOAD_FIXTURE));
if(!Array.isArray(accounts)||accounts.length<2)throw new Error('Need at least two independently authenticated demo accounts');
export const options={tags:{testid:__ENV.TESTID,scope:'authenticated-b2b-two-demo-identities'},summaryTrendStats:['avg','min','med','max','p(90)','p(95)','p(99)'],
  scenarios:{directory:{executor:'ramping-vus',startVUs:0,gracefulRampDown:'15s',stages:[{duration:'5s',target:10},{duration:'20s',target:10},{duration:'5s',target:0}]}},insecureSkipTLSVerify:true,
  thresholds:{...thresholds(500,2500),'http_req_duration{phase:workload}':['avg<500','p(95)<500']}};
function url(a){return BASE_URL+'/b2b-networking/api/tenants/'+a.tenantId+'/b2b/companies?page=1&pageSize=20';}
export function setup(){for(const a of accounts)assertResponse(http.get(url(a),params('directory_preflight',a.accessToken,'setup')),isPage,'authenticated B2B positive control');}
export default function(){const a=accounts[(exec.vu.idInTest-1)%accounts.length];record(http.get(url(a),params('Authenticated_B2B_Directory',a.accessToken)),isPage,'Authenticated B2B returns a valid page');sleep(.5);}
export {summary as handleSummary};
