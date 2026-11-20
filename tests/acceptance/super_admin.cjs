const C=require('./common.cjs');
const challengeFile=C.path.join(__dirname,'.local/sa-challenge.private.json');
(async()=>{
  const actor=C.config.superAdmin;
  if(!actor?.email||!actor.password)throw new Error('Private Super Admin email/password are missing');
  if(process.argv.includes('--prepare')){
    const r=await C.request('POST','/iam/api/auth/login',{email:actor.email,password:actor.password});
    C.requireThat(r.status===200,'SA password login returned HTTP '+r.status);
    C.requireThat(!r.json?.accessToken && r.json?.authenticationStatus==='MFA_REQUIRED' && r.json?.mfaChallengeToken,'SA must require an enrolled MFA challenge; got '+r.json?.authenticationStatus);
    C.fs.writeFileSync(challengeFile,JSON.stringify({challengeToken:r.json.mfaChallengeToken,expiresAt:r.json.challengeExpiresAt}));
    console.log('Super Admin MFA challenge created; no access token issued. Expires:',r.json.challengeExpiresAt);
  }else if(process.argv.includes('--verify')){
    const code=process.env.ACCEPTANCE_MFA_CODE;if(!/^\d{6}$/.test(code||''))throw new Error('Supply a current MFA code through ACCEPTANCE_MFA_CODE');
    const challenge=JSON.parse(C.fs.readFileSync(challengeFile,'utf8'));
    const r=await C.request('POST','/iam/api/auth/mfa/verify',{challengeToken:challenge.challengeToken,code});
    C.requireThat(r.status===200&&r.json?.accessToken,'MFA verification failed: HTTP '+r.status+' '+r.json?.code);
    const check=await C.request('GET','/iam/api/accounts/me/effective-permissions?scopeType=PLATFORM',undefined,r.json.accessToken);
    // Read back through a real SA-only endpoint; do not synthesize roles.
    const models=await C.request('GET','/platform-tenant/api/admin/platform/ai/models',undefined,r.json.accessToken);
    C.requireThat(models.status===200,'Verified session could not access SA endpoint: HTTP '+models.status);
    const cfg=C.config;cfg.superAdmin.accessToken=r.json.accessToken;cfg.superAdmin.acceptanceOwnedToken=true;
    C.fs.writeFileSync(process.env.ACCEPTANCE_CONFIG||C.path.join(__dirname,'.local/config.json'),JSON.stringify(cfg,null,2));
    await C.test('SEC-14','superadmin','Super Admin completes real MFA and can read SA-only API',async()=>({mfaHttpStatus:r.status,protectedEndpointStatus:models.status,accessTokenExpiresAt:r.json.accessTokenExpiresAt}));
    // Persist only the proof; OTP/challenge/token never appear in the result JSON.
    C.fs.rmSync(challengeFile,{force:true});
  }
})().catch(e=>{console.error(e.message);process.exitCode=1;});
