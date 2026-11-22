// Consolidate observed physical-device evidence without reusing earlier runs.
const fs=require('node:fs'),path=require('node:path');
const id=fs.readFileSync(path.join(__dirname,'.local/current-rerun.txt'),'utf8').trim();
const dir=path.join(__dirname,'results',id);
const read=name=>JSON.parse(fs.readFileSync(path.join(dir,name),'utf8').replace(/^\uFEFF/,''));
const terminated=read('fcm-terminated.json');
const original=path.join(__dirname,'.local/fcm-tap.xml');
const xml=fs.readFileSync(original,'utf8');
if(!xml.includes(terminated.marker)||!xml.includes('Xóa lịch sử trò chuyện')||!xml.includes('Bao Bì Phương Nam'))throw new Error('Tap result does not match the expected test conversation');
fs.copyFileSync(original,path.join(dir,'fcm-tap-result.xml'));
fs.writeFileSync(path.join(dir,'fcm-device-tap.json'),JSON.stringify({runId:id,category:'fcm-device-tap',generatedAt:new Date().toISOString(),tests:[{id:'MOB-09',category:'fcm-device-tap',description:'Tapping the actual terminated-state Android notification restores the authenticated app and opens the expected B2B conversation',status:'PASS',evidence:{notificationId:terminated.notificationId,conversationId:terminated.conversationId,connectionId:terminated.connectionId,marker:terminated.marker,observedCompany:'Bao Bì Phương Nam',uiEvidence:'fcm-tap-result.xml',method:'ADB tapped the correlated expanded BizConnect notification in Android notification shade; captured restored conversation UI',scope:'Correct authenticated cold-start conversation routing only; does not cover every authorization edge case.'}}]},null,2)+'\n');
const build=read('android-build.json');
build.installed=true;build.adbAuthorized=true;build.installEvidence='ADB install -r completed with Success; newly installed app launched and registered for push on the physical Xiaomi device.';delete build.reason;
fs.writeFileSync(path.join(dir,'android-build.json'),JSON.stringify(build,null,2)+'\n');
const report=path.join(__dirname,'rerun-report.cjs');let src=fs.readFileSync(report,'utf8');
src=src.replace("'mobile.json','web.json'","'mobile.json','fcm-device.json','fcm-device-terminated.json','fcm-device-foreground.json','fcm-device-tap.json','web.json'");
const start=src.indexOf("add('Firebase và Android',[");const end=src.indexOf("add('AI và vận hành',[",start);
if(start<0||end<0)throw new Error('Report section boundaries missing');
src=src.slice(0,start)+`add('Firebase và Android',[
  \`Hai file Firebase khớp project fir-prj-ee2cb và package vn.bizconnect.bizconnect_mobile. API FCM runtime trả enabled=\${fcm?.enabled??'unknown'}, HTTP \${fcm?.status??'unknown'}. APK debug mới đã cài thành công trên Xiaomi Android 13 sau khi ADB được cấp quyền; Gateway qua USB reverse http://127.0.0.1:5001. Phiên demo b2 hiện có đã được khôi phục, quyền notification và đăng ký nhận push đã được kiểm tra.\`,
  \`FCM trên thiết bị thật: foreground \${tests.find(t=>t.id==='MOB-06')?.status}, background \${tests.find(t=>t.id==='MOB-07')?.status}, kết thúc tiến trình \${tests.find(t=>t.id==='MOB-08')?.status}, bấm thông báo \${tests.find(t=>t.id==='MOB-09')?.status}. Mỗi tin nhắn kiểm thử đi qua luồng B2B/Notification thật. Ở nền và sau kết thúc tiến trình, notificationId backend được đối chiếu chính xác với tag thông báo Android.\`,
  'Foreground có log native Firebase receiver mới trong cửa sổ gửi được kiểm soát; chưa instrument callback Dart onMessage và không khẳng định có popup hệ thống. Terminated dùng am kill khi app ở nền, không phải force-stop. Sau khi bấm thông báo, app khôi phục phiên và mở đúng cuộc trò chuyện với nội dung marker mới; không suy rộng thành mọi trường hợp phân quyền.',
  'Ca thiết bị từng bị chặn do unauthorized được giữ trong raw evidence để truy vết; matrix ưu tiên bằng chứng chạy lại mới hơn. Lỗi harness pidof trả exit 1 khi tiến trình không còn đã được sửa và ca terminated được chạy lại thành công. Camera QR chưa được quét lại trong lần chạy này; không dùng ảnh hay kết quả QR của lần trước.',
  'Khóa Firebase Admin nằm ngoài repository trong profile người vận hành; chỉ đường dẫn và project được cấu hình trong user-secrets Development. Báo cáo không chứa private key, OTP hoặc access token.',
]);
`+src.slice(end);
const old="Các mục BLOCKED không phải PASS và không được tính thành 100% đạt capstone. Để nghiệm thu phần Android cần cấp quyền ADB, cài APK mới, đăng nhập, đăng ký FCM và đo thực tế foreground/background/terminated/tap. Venue QR cần sự kiện hiện hành và registration hợp lệ.";
const replacement="Các mục BLOCKED không phải PASS và không được tính thành 100% đạt capstone. Phần FCM đã có bằng chứng mới trên thiết bị thật; các ca QR camera, độ trễ quét và venue check-in còn cần kiểm tra riêng. Venue QR cần sự kiện hiện hành và registration hợp lệ.";
if(!src.includes(old))throw new Error('Stale Android limitation paragraph missing');
src=src.replace(old,replacement);fs.writeFileSync(report,src);
console.log(JSON.stringify({runId:id,tap:'PASS',installed:true}));
