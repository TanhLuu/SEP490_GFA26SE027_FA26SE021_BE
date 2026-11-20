const C=require('./common.cjs'),{spawn}=require('node:child_process');
(async()=>{
  await C.test('PERF-AUTH-10','performance-auth','Two real company identities read B2B at 10 VUs with average and p95 below 500ms',async()=>{
    const a=await C.business(),b=await C.login('receiver');const id='acceptance-authenticated-10vus-'+Date.now();
    const access=await C.request('GET','/iam/api/accounts/me/company-access',undefined,b.token);C.requireThat(access.status===200&&access.json?.scopeId,'Receiver company access invalid');
    const members=await C.request('GET','/company-membership/api/companies/'+access.json.scopeId+'/memberships?page=1&pageSize=100',undefined,b.token);C.requireThat(members.status===200,'Receiver membership control failed');
    C.requireThat(members.json.items.some(x=>x.status==='ACTIVE'&&x.tenantId===a.tenantA),'The two demo companies do not share an active tenant');
    const fixture=C.path.join(__dirname,'.local/auth-load.private.json');C.fs.writeFileSync(fixture,JSON.stringify([{accessToken:a.token,tenantId:a.tenantA},{accessToken:b.token,tenantId:a.tenantA}]));
    const summary=C.path.join(C.output,id+'.summary.json'),log=C.fs.createWriteStream(C.path.join(C.output,id+'.console.log'));
    try {
      const env={...process.env,AUTH_LOAD_FIXTURE:fixture,LOADTEST_FIXTURE:'',SUMMARY_PATH:summary,TESTID:id,TEST_PROFILE:'load',LOADTEST_SCOPE:'Authenticated B2B directory; two actual company identities, 10 VUs',K6_PROMETHEUS_RW_TREND_STATS:'p(90),p(95),p(99),avg,min,med,max',K6_PROMETHEUS_RW_SERVER_URL:'http://localhost:9090/api/v1/write',K6_PROMETHEUS_RW_STALE_MARKERS:'true'};
      const child=spawn('k6',['run','--quiet','-o','experimental-prometheus-rw',C.path.join(__dirname,'authenticated-load.js')],{env});child.stdout.pipe(log,{end:false});child.stderr.pipe(log,{end:false});
      const code=await new Promise((resolve,reject)=>{child.on('error',reject);child.on('exit',resolve)});await new Promise(resolve=>log.end(resolve));
      C.requireThat(C.fs.existsSync(summary),'No authenticated load summary');const raw=JSON.parse(C.fs.readFileSync(summary,'utf8'));
      const ev={testId:id,accounts:2,targetVus:10,actualVusMax:raw.metrics.vus?.values.max,rawSummary:C.path.basename(summary),exitCode:code,latencyMs:raw.metrics['http_req_duration{phase:workload}'].values,httpFailedRate:raw.metrics['http_req_failed{phase:workload}'].values.rate,workloadRequests:raw.metrics['http_reqs{phase:workload}'].values.count};
      if(code!==0){const e=new Error('Authenticated B2B exceeded configured thresholds');e.evidence=ev;throw e;}return ev;
    }finally{C.fs.rmSync(fixture,{force:true});}
  });
  await C.closeSessions();
})().catch(async e=>{console.error(e.message);await C.closeSessions();process.exitCode=1;});
