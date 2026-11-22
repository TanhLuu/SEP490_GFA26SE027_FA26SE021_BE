// Real browser login + MFA; no mocked permissions or injected auth state.
const C=require('./common.cjs'),os=require('node:os');
const {chromium}=require(process.env.PLAYWRIGHT_DIR||C.path.join(os.homedir(),'.cache/codex-runtimes/codex-primary-runtime/dependencies/node/node_modules/playwright'));
const otpFile=C.path.join(__dirname,'.local/sa-browser-code.private.txt');
const readyFile=C.path.join(__dirname,'.local/sa-browser-ready.json');
(async()=>{
  const browser=await chromium.launch({channel:'chrome',headless:true});let token;
  try {
    await C.test('WEB-03','web-superadmin','Super Admin authenticates through browser MFA and dashboard fits three viewports',async()=>{
      const actor=C.config.superAdmin;if(!actor?.email||!actor.password)C.blocked('Missing SA credentials');
      const context=await browser.newContext({viewport:{width:1440,height:1000},ignoreHTTPSErrors:true});const page=await context.newPage();
      page.on('response',async r=>{if(r.url().endsWith('/iam/api/auth/mfa/verify'))try{token=(await r.json()).accessToken;}catch{}});
      await page.goto((C.config.web||'http://localhost:5173')+'/login');
      await page.locator('input[name="email"]').fill(actor.email);await page.locator('input[name="password"]').fill(actor.password);await page.getByRole('button',{name:'Đăng nhập',exact:true}).click();
      await page.getByLabel('Mã xác thực 6 số',{exact:false}).waitFor({timeout:20000});
      C.fs.writeFileSync(readyFile,JSON.stringify({ready:true,createdAt:new Date().toISOString(),url:page.url()}));console.log('SA_BROWSER_MFA_READY');
      const deadline=Date.now()+240000;while(!C.fs.existsSync(otpFile)&&Date.now()<deadline)await page.waitForTimeout(300);
      if(!C.fs.existsSync(otpFile))C.blocked('Current browser MFA code was not supplied within four minutes');
      const code=C.fs.readFileSync(otpFile,'utf8').trim();C.fs.rmSync(otpFile,{force:true});C.requireThat(/^\d{6}$/.test(code),'Invalid code format');
      await page.getByLabel('Mã xác thực 6 số',{exact:false}).fill(code);await page.locator('form button[type="submit"]').click();
      await page.waitForURL(url=>!url.pathname.startsWith('/login'),{timeout:20000});C.requireThat(page.url().includes('/admin'),'SA did not reach administration route');
      await C.test('SEC-14','superadmin','Super Admin completes real browser MFA and can read SA-only API',async()=>{
        C.requireThat(token,'Browser MFA response did not issue a token');
        const response=await C.request('GET','/platform-tenant/api/admin/platform/ai/models',undefined,token);
        C.requireThat(response.status===200,'SA endpoint denied after browser MFA: HTTP '+response.status);
        return {protectedEndpointStatus:response.status,mfaCompleted:true};
      });
      const observations=[];
      for(const width of [1440,768,390]){await page.setViewportSize({width,height:1000});await page.waitForTimeout(700);const d=await page.evaluate(()=>({viewport:innerWidth,documentWidth:document.documentElement.scrollWidth}));C.requireThat(d.documentWidth<=d.viewport+1,'SA horizontal overflow at '+width);await page.screenshot({path:C.path.join(C.output,'sa-'+width+'.png'),fullPage:true});observations.push(d);}
      await context.close();return {url:page.url(),mfaCompleted:true,viewports:observations,note:'Full UI login/MFA with real backend; geometry checked and screenshots retained.'};
    });
  }finally{if(token)await C.request('POST','/iam/api/auth/logout',{},token).catch(()=>{});C.fs.rmSync(readyFile,{force:true});await browser.close();}
})().catch(e=>{console.error('SA browser execution failed');process.exitCode=1;});
