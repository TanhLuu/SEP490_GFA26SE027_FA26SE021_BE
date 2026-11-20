const C=require('./common.cjs'),{execFileSync}=require('node:child_process'),crypto=require('node:crypto');
const counters={};
for(const role of ['cache','control']){
  const raw=execFileSync('docker',['exec','bizconnect-performance-redis-'+role+'-1','sh','-c','REDISCLI_AUTH="$REDIS_PASSWORD" redis-cli INFO stats'],{encoding:'utf8',timeout:20000});
  counters[role]=Object.fromEntries(raw.split(/\r?\n/).filter(x=>/^(keyspace_hits|keyspace_misses|rejected_connections|evicted_keys|total_commands_processed):/.test(x)).map(x=>{const [k,v]=x.split(':');return[k,Number(v)]}));
}
const logDiagnostics=[];
for(const file of C.fs.readdirSync(C.output).filter(f=>f.endsWith('.runtime.private.log'))){
  const text=C.fs.readFileSync(C.path.join(C.output,file),'utf8');
  logDiagnostics.push({service:file.replace('.runtime.private.log',''),postgresTooManyClients:(text.match(/too many clients already/g)||[]).length,redisUnavailable:(text.match(/Redis operation unavailable/g)||[]).length});
}
const sources=[
  'services/community-event-service/src/BizConnect.CommunityEvent.Infrastructure/External/ConcurrentTenantStatusReads.cs',
  'services/community-event-service/src/BizConnect.CommunityEvent.Infrastructure/External/PlatformPackagePolicy.cs',
  'services/community-event-service/src/BizConnect.CommunityEvent.Infrastructure/External/CommunityPrivateClient.cs',
  'services/community-event-service/src/BizConnect.CommunityEvent.Infrastructure/DependencyInjection.cs',
  'services/platform-tenant-service/src/BizConnect.PlatformTenant.Application/Features/Community/Queries/GetCommunityTenantStatus/GetCommunityTenantStatusQuery.cs',
  'services/platform-tenant-service/src/BizConnect.PlatformTenant.API/Controllers/CommunityCapabilityController.cs',
  'services/platform-tenant-service/src/BizConnect.PlatformTenant.API/Authentication/CommunityLookupAuthentication.cs',
  'deploy/local-dev/Enable-PublicReadPerformance.ps1','tests/acceptance/performance.js','tests/loadtests/workload.js'
].map(file=>({file,sha256:crypto.createHash('sha256').update(C.fs.readFileSync(C.path.join(C.root,file))).digest('hex')}));
C.fs.writeFileSync(C.path.join(C.output,'performance-fix-snapshot.json'),JSON.stringify({runId:C.runId,observedAtUtc:new Date().toISOString(),redis:counters,logDiagnostics,sources,scope:'Redis counters are cumulative for these local containers, not a per-feature application cache-hit ratio.'},null,2)+'\n');
console.log(JSON.stringify({redis:counters,logDiagnostics}));
