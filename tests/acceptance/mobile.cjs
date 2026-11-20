// Device acceptance probes. Never reset app data or bypass the Android lock screen.
const { execFileSync } = require('node:child_process');
const C = require('./common.cjs');
const adb = process.env.ADB || 'C:/Users/Nguyen Phi Duy/AppData/Local/Android/sdk/platform-tools/adb.exe';
const serial = C.config.mobile?.serial;
const pkg = C.config.mobile?.package || 'vn.bizconnect.bizconnect_mobile';
if (!serial) throw new Error('Set mobile.serial in private config');
function command(...args) {
  try { return execFileSync(adb, ['-s', serial, ...args], { encoding: 'utf8', timeout: 20000, stdio: ['pipe','pipe','pipe'] }); }
  catch(e) { if(/INJECT_EVENTS/.test(String(e.stderr))) C.blocked('Xiaomi blocks ADB input injection; enable USB debugging security settings or operate the device manually.'); throw e; }
}
const wait = ms => new Promise(r => setTimeout(r, ms));
function decode(s) { return s.replaceAll('&amp;','&').replaceAll('&quot;','"').replaceAll('&apos;',"'").replaceAll('&#10;','\n'); }
function snapshot(name) {
  command('shell','uiautomator','dump','/sdcard/bizconnect-acceptance.xml');
  const xml = command('shell','cat','/sdcard/bizconnect-acceptance.xml');
  C.fs.writeFileSync(C.path.join(C.output, name + '.xml'), xml);
  const nodes = [...xml.matchAll(/<node\b([^>]+)>?/g)].map(([,attrs]) => Object.fromEntries([...attrs.matchAll(/([\w-]+)="([^"]*)"/g)].map(([,k,v])=>[k,decode(v)])));
  return nodes;
}
function tap(node) { const b=node.bounds?.match(/\[(\d+),(\d+)\]\[(\d+),(\d+)\]/); if(!b)throw new Error('Missing control bounds'); command('shell','input','tap',String((+b[1]+ +b[3])>>1),String((+b[2]+ +b[4])>>1)); }
function enter(value) { command('shell','input','text',"'"+value.replace(/'/g,"'\\''")+"'"); }
(async()=>{
  await C.test('MOB-01','mobile','Real Android device and installed BizConnect app',async()=>{
    const state=command('get-state').trim();C.requireThat(state==='device','Android device unavailable');
    const packages=command('shell','pm','list','packages',pkg);C.requireThat(packages.includes(pkg),'App not installed');
    const version=command('shell','dumpsys','package',pkg).match(/versionName=([^\r\n]+)/)?.[1];
    command('shell','am','start','-n',pkg+'/.MainActivity');await wait(1000);
    const nodes=snapshot('device-app');if(nodes.some(n=>n.package==='com.android.systemui'))C.blocked('Unlock Android manually; no lock-screen bypass attempted');
    C.requireThat(nodes.some(n=>n.package===pkg),'BizConnect is not foreground');return {deviceModel:command('shell','getprop','ro.product.model').trim(),androidVersion:command('shell','getprop','ro.build.version.release').trim(),package:pkg,version};
  });
  if(process.argv.includes('--login'))await C.test('MOB-02','mobile','Business login on physical device',async()=>{
    let nodes=snapshot('before-login');let edits=nodes.filter(n=>n.class==='android.widget.EditText');
    if(edits.length<2){const button=nodes.find(n=>(n['content-desc']||n.text)==='Đăng nhập'&&n.clickable==='true');if(button){tap(button);await wait(800);nodes=snapshot('login-form');edits=nodes.filter(n=>n.class==='android.widget.EditText');}}
    if(edits.length<2)C.blocked('Login form unavailable or app already signed in; inspect current screenshot before further actions');
    tap(edits[0]);enter(C.config.business.email);tap(edits[1]);enter(C.config.business.password);command('shell','input','keyevent','4');
    nodes=snapshot('login-filled');const submit=nodes.find(n=>(n['content-desc']||n.text)==='Đăng nhập'&&n.clickable==='true');if(!submit)C.blocked('Cannot find login submit control');tap(submit);await wait(2500);
    nodes=snapshot('after-login');const labels=nodes.map(n=>n['content-desc']||n.text).filter(Boolean);C.requireThat(!nodes.some(n=>n.class==='android.widget.EditText'&&n.password==='true'),'Device remains on login form');
    return {visibleLabels:labels.slice(0,20),note:'App login only; does not prove QR/FCM delivery'};
  });
  const nodes=snapshot('mobile-current');console.log(JSON.stringify(nodes.filter(n=>n.text||n['content-desc']).map(n=>({label:n['content-desc']||n.text,clickable:n.clickable,bounds:n.bounds})),null,2));
  const png=execFileSync(adb,['-s',serial,'exec-out','screencap','-p'],{timeout:15000});C.fs.writeFileSync(C.path.join(C.output,'device-screen.png'),png);
})().catch(e=>{console.error(e.message);process.exitCode=1;});
