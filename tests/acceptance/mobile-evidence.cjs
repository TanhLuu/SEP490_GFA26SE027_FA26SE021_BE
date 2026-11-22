const C=require('./common.cjs');
(async()=>{
  await C.test('MOB-03','mobile-evidence','Physical camera resolves the expected demo business card',async()=>{
    const card=JSON.parse(C.fs.readFileSync(C.path.join(__dirname,'.local/card-response.private.json'),'utf8'));
    const captured=C.path.join(C.output,'mobile-card-result.xml');if(!C.fs.existsSync(captured))C.blocked('Capture a fresh real-camera result into this run output directory');
    const xml=C.fs.readFileSync(captured,'utf8');
    C.requireThat(card.details?.companyDisplayName&&xml.includes(card.details.companyDisplayName),'Expected demo company was not shown after scanning');
    const evidenceFile='mobile-card-result.xml';
    return {method:'Human operated camera; result read over ADB UI hierarchy',expectedCompanyId:card.details.companyId,expectedCompanyName:card.details.companyDisplayName,evidenceFile,scope:'Business-card QR decoding only; not event check-in or a numeric scanning-speed benchmark'};
  });
  await C.test('MOB-05','mobile-evidence','Observe backend FCM readiness before attempting push delivery',async()=>{
    const a=await C.business(),r=await C.request('GET','/notification/api/notifications/me/push-configuration',undefined,a.token);
    C.requireThat(r.status===200&&typeof r.json?.enabled==='boolean','Push configuration API unavailable');
    return {...C.evidence(r),enabled:r.json.enabled,note:'Readiness probe only. enabled=false blocks real push-delivery cases.'};
  });
  for(const [id,description] of [['MOB-06','FCM displayed while app is foreground'],['MOB-07','FCM displayed while app is background'],['MOB-08','FCM delivered after app process termination'],['MOB-09','Notification tap opens the correct authorized screen']])await C.test(id,'mobile-evidence',description,async()=>{
    const a=await C.business(),r=await C.request('GET','/notification/api/notifications/me/push-configuration',undefined,a.token);
    C.requireThat(r.status===200&&typeof r.json?.enabled==='boolean','Cannot determine FCM runtime state');
    C.blocked(r.json.enabled?'FCM runtime is enabled, but this script has no fresh device delivery evidence for this RunId. Connect/authorize the Android device, register its token and observe the requested app state.':'FCM runtime is disabled; real delivery cannot be tested.');
  });
  await C.test('MOB-10','mobile-evidence','Event QR creates exactly one attendance and duplicate scan does not create a second row',async()=>C.blocked('No currently running eligible event fixture for b1 was found. Existing events are future/finished/cancelled; no event was published to all association members just to obtain a QR. Requires a controlled ongoing test event with CONFIRMED registration.'));
  await C.test('MOB-11','mobile-evidence','Camera decode latency distribution over repeated physical event QR scans',async()=>C.blocked('Requires controlled QR presentation timestamps, repeated real-camera measurements and an agreed numeric scanning-latency criterion; a single manual business-card scan proves neither event check-in nor speed.'));
  await C.closeSessions();
})().catch(e=>{console.error(e.message);process.exitCode=1});
