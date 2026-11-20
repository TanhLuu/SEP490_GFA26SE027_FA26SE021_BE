// Do not start k6 while replacement processes are still initializing.
const C=require('./common.cjs');
const wait=ms=>new Promise(r=>setTimeout(r,ms));
(async()=>{
  const tenant=C.config.performanceTenantId||C.config.tenantB;
  const routes=['/health','/community-event/health/ready','/platform-tenant/health/ready','/community-event/api/public/tenants/'+tenant+'/landing','/community-event/api/public/tenants/'+tenant+'/articles?page=1&pageSize=9'];
  const results=[];
  for(const route of routes){
    const until=Date.now()+120000;let response;
    do{
      response=await C.request('GET',route,undefined,undefined,{},C.config.gateway||'https://localhost:5000',5000).catch(()=>({status:0}));
      if(response.status===200)break;
      await wait(1000);
    }while(Date.now()<until);
    C.requireThat(response.status===200,'Readiness failed for '+route+' HTTP '+response.status);
    results.push({route,status:response.status,observedAtUtc:new Date().toISOString()});
  }
  C.fs.writeFileSync(C.path.join(C.output,'readiness.json'),JSON.stringify({runId:C.runId,checks:results},null,2)+'\n');
  console.log('Gateway, owning services and both workload preflights are ready');
})().catch(e=>{console.error(e.message);process.exitCode=1});
