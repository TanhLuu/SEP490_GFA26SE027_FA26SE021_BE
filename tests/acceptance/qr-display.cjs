// Local optical-scanner fixture. Uses a real demo business card fetched beforehand.
const C=require('./common.cjs'),http=require('node:http');
const QR=require(C.path.resolve(C.root,'../SEP490_GFA26SE027_FA26SE021_FE_WEB/node_modules/qrcode'));
const file=C.path.join(__dirname,'.local/card-response.private.json');
if(!C.fs.existsSync(file))throw new Error('Fetch a permitted demo business card first');
const card=JSON.parse(C.fs.readFileSync(file,'utf8'));
(async()=>{
  const valid=await QR.toBuffer(card.qrData,{width:600,margin:4,errorCorrectionLevel:'M'});
  const invalid=await QR.toBuffer('ACCEPTANCE-INVALID-BIZCONNECT-QR',{width:600,margin:4});
  C.fs.writeFileSync(C.path.join(C.output,'qr-demo-business-card.png'),valid);C.fs.writeFileSync(C.path.join(C.output,'qr-invalid.png'),invalid);
  const server=http.createServer((req,res)=>{
    if(req.url==='/valid.png'||req.url==='/invalid.png'){res.writeHead(200,{'Content-Type':'image/png','Cache-Control':'no-store'});return res.end(req.url==='/valid.png'?valid:invalid);}
    res.writeHead(200,{'Content-Type':'text/html; charset=utf-8','Cache-Control':'no-store'});
    res.end('<!doctype html><html lang="vi"><meta charset="utf-8"><title>BizConnect camera acceptance</title><style>body{font:20px system-ui;text-align:center;background:white;color:#111}img{width:min(70vh,600px);max-width:94vw}button{font-size:20px;padding:12px;margin:8px}</style><h1>Kiểm tra camera QR trên máy thật</h1><p id="label">Danh thiếp demo hợp lệ</p><img id="qr" src="/valid.png"><p><button onclick="show(true)">QR hợp lệ</button><button onclick="show(false)">QR không hợp lệ</button></p><p>Đây là danh thiếp doanh nghiệp demo, không phải mã check-in sự kiện.</p><script>function show(valid){document.querySelector("#qr").src=valid?"/valid.png":"/invalid.png";document.querySelector("#label").textContent=valid?"Danh thiếp demo hợp lệ":"QR không hợp lệ";fetch("/event?mode="+(valid?"valid":"invalid"));}</script></html>');
  });
  server.listen(8641,'127.0.0.1',()=>console.log('QR_DISPLAY_READY http://127.0.0.1:8641'));
})().catch(e=>{console.error(e.message);process.exitCode=1});
