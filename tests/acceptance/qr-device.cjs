// Observe real-camera results; never inject decoded QR payloads into the app.
const C=require('./common.cjs'),{execFileSync}=require('node:child_process'),crypto=require('node:crypto');
const adb=process.env.ADB||'C:/Users/Nguyen Phi Duy/AppData/Local/Android/sdk/platform-tools/adb.exe';
const serial=C.config.mobile.serial;
function a(...args){return execFileSync(adb,['-s',serial,...args],{encoding:'utf8',timeout:20000,stdio:['pipe','pipe','pipe']});}
function capture(name){
  C.requireThat(a('get-state').trim()==='device','Device not authorized');
  a('shell','uiautomator','dump','/sdcard/bizconnect-qr-result.xml');
  const xml=a('shell','cat','/sdcard/bizconnect-qr-result.xml');
  C.fs.writeFileSync(C.path.join(C.output,name+'.xml'),xml);
  const png=execFileSync(adb,['-s',serial,'exec-out','screencap','-p'],{timeout:20000});
  C.fs.writeFileSync(C.path.join(C.output,name+'.png'),png);
  return xml;
}
(async()=>{
  if(process.argv.includes('--valid'))await C.test('MOB-03','qr-device-valid','Physical camera resolves the fresh demo business card on the new APK',async()=>{
    const card=JSON.parse(C.fs.readFileSync(C.path.join(__dirname,'.local/card-response.private.json'),'utf8'));
    const xml=capture('mobile-card-result');
    C.requireThat(xml.includes('vn.bizconnect.bizconnect_mobile')&&xml.includes('DANH THIẾP DOANH NGHIỆP')&&xml.includes(card.details.companyDisplayName),'Expected resolved business card not observed');
    return {expectedCompanyId:card.details.companyId,expectedCompanyName:card.details.companyDisplayName,fixtureQrSha256:crypto.createHash('sha256').update(card.qrData).digest('hex'),evidenceFile:'mobile-card-result.xml',screenshot:'mobile-card-result.png',method:'ADB opened camera; operator presented freshly fetched permitted demo QR optically; ADB captured the resolved result',scope:'Business-card QR only; no event check-in or camera-latency benchmark'};
  });
  if(process.argv.includes('--invalid'))await C.test('MOB-04','qr-device-invalid','Physical camera rejects a non-BizConnect QR on the new APK',async()=>{
    const xml=capture('mobile-invalid-qr'),error='QR không hợp lệ hoặc doanh nghiệp hiện không khả dụng.';
    C.requireThat(xml.includes(error),'Expected invalid-QR error not observed');
    return {error,fixturePayload:'ACCEPTANCE-INVALID-BIZCONNECT-QR',evidenceFile:'mobile-invalid-qr.xml',screenshot:'mobile-invalid-qr.png',method:'Operator presented invalid fixture optically; ADB captured scanner rejection',scope:'Business-card QR validation only'};
  });
})().catch(e=>{console.error(e.message);process.exitCode=1;});
