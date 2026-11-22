const {spawn}=require('node:child_process');
const C=require('./common.cjs');
async function run(vus){
  const id='acceptance-public-'+vus+'vus-'+Date.now();
  const file=C.path.join(C.output,id+'.summary.json');
  const log=C.fs.createWriteStream(C.path.join(C.output,id+'.console.log'));
  const env={...process.env,TENANT_ID:C.config.performanceTenantId||C.config.tenantB,PERF_VUS:String(vus),TESTID:id,TEST_PROFILE:'load',LOADTEST_SCOPE:'Public reads; avg<500ms per supplied NFR; p95<500ms per requested delivery criterion',SUMMARY_PATH:file,LOADTEST_FIXTURE:'',INCLUDE_B2B:'0',K6_PROMETHEUS_RW_TREND_STATS:'p(90),p(95),p(99),avg,min,med,max',K6_PROMETHEUS_RW_SERVER_URL:'http://localhost:9090/api/v1/write',K6_PROMETHEUS_RW_STALE_MARKERS:'true'};
  const child=spawn('k6',['run','--quiet','-o','experimental-prometheus-rw',C.path.join(__dirname,'performance.js')],{env});child.stdout.pipe(log,{end:false});child.stderr.pipe(log,{end:false});
  const startedAt=new Date().toISOString();const exitCode=await new Promise((resolve,reject)=>{child.on('error',reject);child.on('exit',resolve)});await new Promise(resolve=>log.end(resolve));
  if(!C.fs.existsSync(file))throw new Error('k6 did not produce a summary; exit '+exitCode);
  const raw=JSON.parse(C.fs.readFileSync(file,'utf8'));const metric=raw.metrics['http_req_duration{phase:workload}'];
  const ev={testId:id,vus,hold:env.PERF_HOLD||'20s',cacheExpiryWaitAfterPreflight:env.PERF_CACHE_EXPIRY_WAIT||'0',startedAt,endedAt:new Date().toISOString(),exitCode,rawSummary:C.path.basename(file),...metric.values,httpFailedRate:raw.metrics['http_req_failed{phase:workload}'].values.rate,workloadRequests:raw.metrics['http_reqs{phase:workload}'].values.count,actualVusMax:raw.metrics.vus?.values.max};
  if(exitCode!==0||raw.assessment.status!=='PASSED_CONFIGURED_CHECKS'){const e=new Error(raw.assessment.status==='NO_VALID_WORKLOAD'?'Preflight failed; no valid workload was executed':'Configured latency/error/content thresholds failed');e.evidence=ev;throw e;}
  return ev;
}
(async()=>{
  const stages=process.env.PERF_STAGES?process.env.PERF_STAGES.split(',').map(Number):[10,100,1000];
  if(!stages.length||stages.some(v=>!Number.isInteger(v)||v<1||v>1000))throw new Error('PERF_STAGES must contain integer VU levels in 1..1000');
  const category=process.env.PERF_CATEGORY||'performance';
  if(!/^[a-zA-Z0-9_-]+$/.test(category))throw new Error('Invalid PERF_CATEGORY');
  for(const vus of stages)await C.test('PERF-'+vus,category,'Public API avg and p95 below 500ms at '+vus+' VUs',()=>run(vus));
})().catch(e=>{console.error(e.message);process.exitCode=1;});
