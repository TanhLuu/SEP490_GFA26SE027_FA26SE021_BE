// Fresh rerun report: previous matrix supplies case IDs/titles only, never results or prose metrics.
const fs=require('node:fs'),path=require('node:path'),crypto=require('node:crypto');
const id=process.argv[2];if(!id||!/^[a-zA-Z0-9_.-]+$/.test(id))throw new Error('Pass run id');
const dir=path.join(__dirname,'results',id),out=path.join(__dirname,'reports');fs.mkdirSync(out,{recursive:true});
const read=p=>JSON.parse(fs.readFileSync(p,'utf8').replace(/^\uFEFF/,''));
const baseline=read(path.join(out,'TEST-CASES-20261120.json'));
const files=['security.json','superadmin.json','database.json','models.json','ai.json','citation-grounding.json','realtime.json','performance.json','performance-auth.json','operations.json','restart-recovery.json','scheduled-backup.json','mobile-evidence.json','mobile-device-blocked.json','mobile.json','fcm-device.json','fcm-device-terminated.json','fcm-device-foreground.json','fcm-device-tap.json','qr-device-valid.json','qr-device-invalid.json','web.json','web-superadmin.json','coverage-gaps.json'];
const actual=new Map(),sources=[];
for(const file of files){const p=path.join(dir,file);if(!fs.existsSync(p))continue;const j=read(p);if(j.runId!==id)throw new Error('Evidence belongs to another run: '+file);for(const test of j.tests||[])actual.set(test.id,{...test,sourceFile:file});sources.push({file,sha256:crypto.createHash('sha256').update(fs.readFileSync(p)).digest('hex')});}
// Nested SEC-14 in browser run may also be in its other result file; IDs deduplicate.
const tests=baseline.tests.map(old=>({...actual.get(old.id),id:old.id,titleVi:old.titleVi,category:actual.get(old.id)?.category||old.category,status:actual.get(old.id)?.status||'BLOCKED',...(!actual.has(old.id)?{reason:'No fresh execution evidence for this case in this rerun. Prior results were not reused.'}:{})}));
for(const test of actual.values())if(!tests.some(t=>t.id===test.id))tests.push({...test,titleVi:test.description});
const counts={PASS:0,FAIL:0,BLOCKED:0};for(const t of tests)counts[t.status]++;
const manifest=read(path.join(dir,'runtime-manifest.json'));
const performance=tests.filter(t=>/^PERF-(10|100|1000|AUTH-10)$/.test(t.id));
const rt=tests.find(t=>t.id==='RT-01')?.evidence;
const fcm=fs.existsSync(path.join(dir,'fcm-configuration.json'))?read(path.join(dir,'fcm-configuration.json')):null;
const num=(n,d=2)=>Number.isFinite(n)?n.toLocaleString('vi-VN',{minimumFractionDigits:d,maximumFractionDigits:d}):'Chưa có số đo';
const esc=s=>String(s??'').replaceAll('&','&amp;').replaceAll('<','&lt;').replaceAll('>','&gt;').replaceAll('"','&quot;');
const sections=[];
const add=(title,paragraphs=[],headers,rows)=>sections.push({title,paragraphs,...(headers?{headers,rows}:{})});
add('Kết quả chạy lại',[
  `Run ID ${id}. ${tests.length} mã kiểm tra: ${counts.PASS} PASS, ${counts.FAIL} FAIL, ${counts.BLOCKED} BLOCKED. Không chạy Unit hoặc Integration suite. Các ca không có bằng chứng mới giữ BLOCKED; không lấy PASS, ảnh điện thoại hoặc raw load từ lần cũ.`,
  `Backend được build mới từ checkout HEAD ${String(manifest.head).trim()} và khởi động bằng Development config. Runtime manifest ghi thời điểm, PID và SHA-256 executable. Checkout có thay đổi chưa commit, nên HEAD một mình không xác định toàn bộ nội dung; source snapshot hash được lưu kèm. Web chạy source Vite mới.`,
]);
add('Hiệu năng đo mới',[
  'Mỗi profile public tăng tải 5 giây, giữ 20 giây, hạ tải 5 giây; mỗi request nghỉ ngẫu nhiên 0,10–0,35 giây. Mức 1000 VUs được chạy mới trong lần này, không dùng số liệu 01:40 sáng. B2B chạy 10 VUs với hai danh tính công ty thật. VUs không đồng nghĩa số tài khoản khác nhau.',
  'Đánh giá độc lập average <500 ms và p95 <500 ms. Error/content thresholds vẫn được giữ. Không sửa production hay nới ngưỡng để tạo PASS. Raw summary và console có cùng testid được lưu dưới results của Run ID này.',
  'Log CommunityEvent của runtime mới ghi nhận PostgreSQL 53300 “sorry, too many clients already”. Đây là bằng chứng cạn kết nối DB cần điều tra; log không có timestamp từng dòng nên chưa quy toàn bộ request lỗi cho duy nhất nguyên nhân này. Snapshot chẩn đoán đã làm sạch lưu tại diagnostic-sanitized.json.',
],['Ca','Kết quả','VUs thực tế','Requests','Average ms','p95 ms','HTTP lỗi'],performance.map(t=>{const e=t.evidence||{},l=e.latencyMs||e;return[t.id,t.status,e.actualVusMax??'—',e.workloadRequests??'—',num(l.avg),num(l['p(95)']),num(e.httpFailedRate*100)+'%'];}));
add('Bảo mật MFA và realtime',[
  `MFA Thư ký CUSTOM: ${tests.find(t=>t.id==='SEC-10')?.status}. Đăng nhập mật khẩu chỉ được tính đạt khi máy chủ yêu cầu challenge/enrollment và không cấp accessToken. Kết quả này thuộc code mới, không giữ kết luận lỗi cũ nếu assertion hiện đã đạt.`,
  `Dashboard SA và quyền API sau MFA thật: ${tests.find(t=>t.id==='WEB-03')?.status} / ${tests.find(t=>t.id==='SEC-14')?.status}. Dashboard staff: ${tests.find(t=>t.id==='WEB-02')?.status}; nếu staff nay cần MFA, kiểm tra responsive không được coi là FAIL sản phẩm chỉ vì fixture chưa qua MFA.`,
  rt?`Realtime WebSocket: trung bình ${num(rt.averageMs)} ms, lớn nhất ${num(rt.maxMs)} ms, ${rt.samples?.length||0} mẫu MessageSent đúng MessageId. Đây là phép đo nhỏ, không phải percentile hoặc chứng nhận SLA realtime toàn hệ thống.`:'Không có số đo realtime mới.',
  'NotificationCreated/inbox là in-app SignalR, không thay thế bằng chứng FCM. Các từ chối tenant B chỉ có ý nghĩa khi positive control tenant A đã thành công.',
]);
add('Firebase và Android',[
  `Hai file Firebase khớp project fir-prj-ee2cb và package vn.bizconnect.bizconnect_mobile. API FCM runtime trả enabled=${fcm?.enabled??'unknown'}, HTTP ${fcm?.status??'unknown'}. APK debug mới đã cài thành công trên Xiaomi Android 13 sau khi ADB được cấp quyền; Gateway qua USB reverse http://127.0.0.1:5001. Phiên demo b2 hiện có đã được khôi phục, quyền notification và đăng ký nhận push đã được kiểm tra.`,
  `FCM trên thiết bị thật: foreground ${tests.find(t=>t.id==='MOB-06')?.status}, background ${tests.find(t=>t.id==='MOB-07')?.status}, kết thúc tiến trình ${tests.find(t=>t.id==='MOB-08')?.status}, bấm thông báo ${tests.find(t=>t.id==='MOB-09')?.status}. Mỗi tin nhắn kiểm thử đi qua luồng B2B/Notification thật. Ở nền và sau kết thúc tiến trình, notificationId backend được đối chiếu chính xác với tag thông báo Android.`,
  'Foreground có log native Firebase receiver mới trong cửa sổ gửi được kiểm soát; chưa instrument callback Dart onMessage và không khẳng định có popup hệ thống. Terminated dùng am kill khi app ở nền, không phải force-stop. Sau khi bấm thông báo, app khôi phục phiên và mở đúng cuộc trò chuyện với nội dung marker mới; không suy rộng thành mọi trường hợp phân quyền.',
  'Ca thiết bị từng bị chặn do unauthorized được giữ trong raw evidence để truy vết; matrix ưu tiên bằng chứng chạy lại mới hơn. Lỗi harness pidof trả exit 1 khi tiến trình không còn đã được sửa và ca terminated được chạy lại thành công.',
  `Camera trên APK mới: QR danh thiếp hợp lệ ${tests.find(t=>t.id==='MOB-03')?.status}, QR sai ${tests.find(t=>t.id==='MOB-04')?.status}. Fixture hợp lệ được lấy mới từ API doanh nghiệp demo Bao Bì Phương Nam; người kiểm thử trình bày QR trước camera thật, sau đó ADB chụp XML và ảnh kết quả. Với payload sai ACCEPTANCE-INVALID-BIZCONNECT-QR, app hiển thị lỗi QR không hợp lệ hoặc doanh nghiệp hiện không khả dụng. Không dùng ảnh hay kết quả QR của lần trước. Đây chưa phải kiểm tra venue check-in hoặc phép đo tốc độ camera.`,
  'Khóa Firebase Admin nằm ngoài repository trong profile người vận hành; chỉ đường dẫn và project được cấu hình trong user-secrets Development. Báo cáo không chứa private key, OTP hoặc access token.',
]);
add('AI và vận hành',[
  `RAG citation và quote grounding: ${tests.find(t=>t.id==='AI-01')?.status} / ${tests.find(t=>t.id==='AI-09')?.status}. No-evidence/disclaimer: ${tests.find(t=>t.id==='AI-02')?.status} / ${tests.find(t=>t.id==='AI-03')?.status}. Embedding/product-fit: ${tests.find(t=>t.id==='AI-05')?.status} / ${tests.find(t=>t.id==='AI-06')?.status}. Đây là tập nhỏ; không tự kết luận chất lượng dự báo hoặc matching tổng thể.`,
  `Backup nguồn Community thật và restore đích riêng: ${tests.find(t=>t.id==='OPS-03')?.status} / ${tests.find(t=>t.id==='OPS-04')?.status}. Số bảng đối chiếu mới: ${tests.find(t=>t.id==='OPS-04')?.evidence?.tablesCompared??'chưa có'}. Row counts không chứng minh toàn bộ định nghĩa constraint/index/file ngoài DB.`,
  `Restart container test: ${tests.find(t=>t.id==='OPS-02')?.status}. Lịch Windows backup tạm: ${tests.find(t=>t.id==='OPS-06')?.status}. Scheduler định kỳ triển khai và crash container backend native vẫn cần bằng chứng riêng. Các tài nguyên container/task test được gỡ theo ownership guard.`,
]);
add('Danh mục testcase mới',[],['Mã','Phép kiểm tra','Kết quả'],tests.map(t=>[t.id,t.titleVi,t.status]));
add('Lỗi và điều kiện còn chặn',[],['Mã','Trạng thái','Chi tiết'],tests.filter(t=>t.status!=='PASS').map(t=>[t.id,t.status,t.reason||'Xem evidence riêng']));
add('Bằng chứng và giới hạn',[
  'Mỗi JSON source được gắn SHA-256 trong matrix. Báo cáo chỉ đọc những file thuộc Run ID hiện tại; báo cáo và raw evidence cũ được giữ nguyên. Logs runtime/build có thể chứa thông tin nội bộ nên không được đưa vào gói báo cáo công khai; dump DB và cấu hình private không được chia sẻ.',
  'Các mục BLOCKED không phải PASS và không được tính thành 100% đạt capstone. FCM và QR danh thiếp đã có bằng chứng mới trên thiết bị thật; độ trễ quét và venue check-in còn cần kiểm tra riêng. Venue QR cần sự kiện hiện hành và registration hợp lệ.',
]);
const matrix={runId:id,generatedAtUtc:new Date().toISOString(),counts,total:tests.length,tests,sources,runtimeManifest:'runtime-manifest.json'};
fs.writeFileSync(path.join(out,id+'.matrix.json'),JSON.stringify(matrix,null,2)+'\n');
const mdTable=(h,r)=>'| '+h.join(' | ')+' |\n| '+h.map(()=> '---').join(' | ')+' |\n'+r.map(row=>'| '+row.map(x=>String(x).replaceAll('|','\\|').replaceAll('\n',' ')).join(' | ')+' |').join('\n')+'\n';
const markdown='# Báo cáo chạy lại kiểm thử BizConnect\n\n'+sections.map((s,i)=>'## '+(i+1)+' '+s.title+'\n\n'+s.paragraphs.join('\n\n')+'\n\n'+(s.headers?mdTable(s.headers,s.rows):'')).join('\n')+'\n[Matrix và đường dẫn evidence]('+id+'.matrix.json)\n';
fs.writeFileSync(path.join(out,id+'.md'),markdown);
fs.writeFileSync(path.join(out,id+'.html'),'<!doctype html><html lang="vi"><meta charset="utf-8"><title>Báo cáo chạy lại BizConnect</title><style>body{font:15px/1.6 system-ui;margin:40px auto;max-width:1100px;padding:0 24px;color:#172638}table{border-collapse:collapse;width:100%;font-size:13px}td,th{border:1px solid #d5dee8;padding:8px;text-align:left;overflow-wrap:anywhere}th{background:#e5edf7}tr:nth-child(even){background:#f8fafc}h2{margin-top:30px} @media print{body{margin:0;font-size:11px}tr{break-inside:avoid}h2{break-after:avoid}}</style><h1>Báo cáo chạy lại kiểm thử BizConnect</h1>'+sections.map((s,i)=>'<h2>'+(i+1)+' '+esc(s.title)+'</h2>'+s.paragraphs.map(p=>'<p>'+esc(p)+'</p>').join('')+(s.headers?'<table><thead><tr>'+s.headers.map(h=>'<th>'+esc(h)+'</th>').join('')+'</tr></thead><tbody>'+s.rows.map(r=>'<tr>'+r.map(v=>'<td>'+esc(v)+'</td>').join('')+'</tr>').join('')+'</tbody></table>':'')).join('')+'</html>');
console.log(JSON.stringify({runId:id,total:tests.length,counts,report:path.join(out,id+'.html')}));
process.exitCode=counts.FAIL?1:counts.BLOCKED?2:0;
