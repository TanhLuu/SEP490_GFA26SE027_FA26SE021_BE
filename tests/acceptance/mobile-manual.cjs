const C=require('./common.cjs');
(async()=>{
  await C.test('MOB-02','mobile-manual','Operator signs in to Business app on the physical device',async()=>{
    const source=C.path.join(C.output,'mobile-card-result.xml');if(!C.fs.existsSync(source))C.blocked('Capture fresh device evidence for this run before manual sign-in validation');
    const xml=C.fs.readFileSync(source,'utf8');
    C.requireThat(xml.includes('Danh thiếp')&&xml.includes('Hiệp hội'),'Authenticated Business navigation not observed');
    return {method:'Operator reported signing in as demo b1; ADB observed Business navigation and a resolved demo card',automationLimitation:'Xiaomi denied injected tap events; login was human operated, not an automated credential assertion'};
  });
  await C.test('MOB-04','mobile-manual','Physical camera rejects a non-BizConnect QR code',async()=>{
    const file=C.path.join(C.output,'mobile-invalid-qr.xml');if(!C.fs.existsSync(file))C.blocked('Capture a fresh invalid-QR error for this run');const xml=C.fs.readFileSync(file,'utf8');
    C.requireThat(xml.includes('QR không hợp lệ hoặc doanh nghiệp hiện không khả dụng.'),'Expected invalid-QR error not observed');
    return {method:'Operator scanned invalid fixture using the real camera; error verified through ADB UI hierarchy',error:'QR không hợp lệ hoặc doanh nghiệp hiện không khả dụng.',scope:'Business-card scanner; not venue check-in validation'};
  });
})().catch(e=>{console.error(e.message);process.exitCode=1});
