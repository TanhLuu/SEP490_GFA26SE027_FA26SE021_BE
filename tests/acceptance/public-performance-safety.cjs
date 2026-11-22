// Real HTTP acceptance probes for the optimized public path; no auth/storage mocks.
const C=require('./common.cjs'),crypto=require('node:crypto');
const tenant=C.config.performanceTenantId||C.config.tenantB;
(async()=>{
  await C.test('PUBLIC-STATUS-ACTIVE','public-performance-safety','Cached public content still passes the live tenant-status gate',async()=>{
    const r=await C.request('GET','/community-event/api/public/tenants/'+tenant+'/landing');
    C.requireThat(r.status===200&&r.json?.tenantId===tenant&&Array.isArray(r.json.articles)&&Array.isArray(r.json.events),'Active public fixture did not return its own content');
    return {...C.evidence(r),tenantId:tenant};
  });
  await C.test('PUBLIC-STATUS-MISSING','public-performance-safety','A missing association is denied despite warm public content cache',async()=>{
    const missing=crypto.randomUUID();const r=await C.request('GET','/community-event/api/public/tenants/'+missing+'/landing');
    C.requireThat(r.status===403&&r.json?.code==='TENANT_NOT_ACTIVE','Unknown association was not denied: HTTP '+r.status);
    return {...C.evidence(r),code:r.json.code};
  });
  await C.test('PUBLIC-STATUS-INTERNAL','public-performance-safety','New internal status route rejects anonymous direct access',async()=>{
    const r=await C.request('GET','/api/internal/community/tenants/'+tenant+'/status',undefined,undefined,{},'https://localhost:5200');
    C.requireThat(r.status===401,'Anonymous caller reached private status authority: HTTP '+r.status);
    return C.evidence(r);
  });
  await C.test('PUBLIC-STATUS-GATEWAY','public-performance-safety','Gateway does not expose the new internal status route',async()=>{
    const r=await C.request('GET','/platform-tenant/api/internal/community/tenants/'+tenant+'/status');
    C.requireThat(r.status===404,'Gateway published an internal route: HTTP '+r.status);
    return C.evidence(r);
  });
  await C.test('PUBLIC-STATUS-NO-POISON','public-performance-safety','Denied tenant lookup does not replace the valid tenant content',async()=>{
    const r=await C.request('GET','/community-event/api/public/tenants/'+tenant+'/landing');
    C.requireThat(r.status===200&&r.json?.tenantId===tenant,'Valid public tenant was affected by denied lookup');
    return {...C.evidence(r),tenantId:tenant};
  });
})().catch(e=>{console.error(e.message);process.exitCode=1});
