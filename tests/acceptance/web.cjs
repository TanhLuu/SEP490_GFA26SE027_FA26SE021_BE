const C = require('./common.cjs');
const os = require('node:os');
const { chromium } = require(process.env.PLAYWRIGHT_DIR || C.path.join(os.homedir(),'.cache/codex-runtimes/codex-primary-runtime/dependencies/node/node_modules/playwright'));
async function layout(page,name) {
  await page.waitForTimeout(300);
  const dimensions=await page.evaluate(()=>({viewport:innerWidth,documentWidth:document.documentElement.scrollWidth,bodyWidth:document.body.scrollWidth}));
  await page.screenshot({path:C.path.join(C.output,name+'.png'),fullPage:true});
  C.requireThat(dimensions.documentWidth<=dimensions.viewport+1 && dimensions.bodyWidth<=dimensions.viewport+1,'Horizontal overflow: '+JSON.stringify(dimensions));
  return dimensions;
}
(async()=>{
  const browser=await chromium.launch({channel:'chrome',headless:true});
  try {
    for(const width of [360,768,1440])await C.test('WEB-01-'+width,'web','Login page has no horizontal overflow at '+width+'px',async()=>{
      const context=await browser.newContext({viewport:{width,height:900},ignoreHTTPSErrors:true});
      try {const page=await context.newPage();const response=await page.goto((C.config.web||'http://localhost:5173')+'/login');C.requireThat(response.status()===200,'Web did not load');await page.getByLabel('Email',{exact:false}).waitFor();C.requireThat(await page.getByRole('button',{name:'Đăng nhập',exact:true}).isVisible(),'Login action unavailable');return {url:page.url(),...await layout(page,'login-'+width)};}finally{await context.close();}
    });
    await C.test('WEB-02','web','Actual custom Secretariat dashboard responds to desktop and narrow viewports',async()=>{
      if(!C.config.staff?.email)C.blocked('No staff account fixture');
      const context=await browser.newContext({viewport:{width:1440,height:1000},ignoreHTTPSErrors:true});let token;
      try {
        const page=await context.newPage();page.on('response',async r=>{if(r.url().endsWith('/iam/api/auth/login'))try{token=(await r.json()).accessToken;}catch{}});
        await page.goto((C.config.web||'http://localhost:5173')+'/login');
        await page.getByLabel('Email',{exact:false}).fill(C.config.staff.email);
        await page.locator('input[name="password"]').fill(C.config.staff.password);
        await page.getByRole('button',{name:'Đăng nhập',exact:true}).click();
        await page.waitForURL(url=>!url.pathname.startsWith('/login'),{timeout:20000}).catch(()=>C.blocked('Staff login did not reach an authenticated page; MFA or fixture setup required'));
        const url=page.url();C.requireThat(!url.includes('/business'),'Staff was routed to Business instead of administration');
        const observations=[];for(const width of [1440,768,390]){await page.setViewportSize({width,height:1000});observations.push(await layout(page,'staff-'+width));}
        return {url,viewports:observations,note:'Geometric overflow and authenticated landing only; screenshots retained for visual review.'};
      } finally {if(token)await C.request('POST','/iam/api/auth/logout',{},token).catch(()=>{});await context.close();}
    });
    await C.test('WEB-03','web','Super Admin dashboard responsive checks',async()=>C.blocked('Requires a Super Admin session after real MFA; no auth storage bypass or mocked role is used'));
  } finally {await browser.close();}
})().catch(e=>{console.error(e.message);process.exitCode=1;});
