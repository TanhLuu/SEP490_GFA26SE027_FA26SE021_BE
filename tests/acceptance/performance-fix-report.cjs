const fs=require('node:fs'),path=require('node:path'),crypto=require('node:crypto');
const id=process.argv[2];if(!id||!/^[a-zA-Z0-9_-]+$/.test(id))throw new Error('Pass run id');
const dir=path.join(__dirname,'results',id),out=path.join(__dirname,'reports');
const read=(folder,file)=>JSON.parse(fs.readFileSync(path.join(folder,file),'utf8').replace(/^\uFEFF/,''));
const baselineId='acceptance-rerun-20261120-114014';
const baseline=read(path.join(__dirname,'results',baselineId),'performance.json').tests.find(t=>t.id==='PERF-1000');
const ladder=read(dir,'performance.json'),sustained=read(dir,'performance-sustained.json'),safety=read(dir,'public-performance-safety.json');
for(const j of [ladder,sustained,safety])if(j.runId!==id)throw new Error('Evidence run mismatch');
const monitor=read(dir,'postgres-monitor.json'),snapshot=read(dir,'performance-fix-snapshot.json');
const all=[...ladder.tests,...sustained.tests,...safety.tests];
const counts={PASS:all.filter(t=>t.status==='PASS').length,FAIL:all.filter(t=>t.status==='FAIL').length,BLOCKED:all.filter(t=>t.status==='BLOCKED').length};
const status=counts.FAIL?'FAIL':counts.BLOCKED?'INCOMPLETE':'PASS';
const fmt=n=>Number.isFinite(n)?n.toLocaleString('vi-VN',{maximumFractionDigits:2}):'—';
const row=t=>{const e=t.evidence||{};return[t.id,t.status,e.actualVusMax??'—',fmt(e.workloadRequests),fmt(e.avg),fmt(e['p(95)']),fmt(e['p(99)']),fmt(e.httpFailedRate*100)+'%'];};
const sources=['performance.json','performance-sustained.json','public-performance-safety.json','postgres-monitor.json','performance-fix-snapshot.json','runtime-manifest.json','readiness.json'].map(file=>({file,sha256:crypto.createHash('sha256').update(fs.readFileSync(path.join(dir,file))).digest('hex')}));
const sections=[
  {title:'Kết luận và phạm vi',paragraphs:[
    `Kết quả kiểm chứng bản sửa: ${status}. Run ID ${id}; baseline ${baselineId}. ${counts.PASS} phép kiểm tra PASS, ${counts.FAIL} FAIL, ${counts.BLOCKED} BLOCKED trong đợt kiểm chứng hiệu năng này. Đây không phải lần chạy lại toàn bộ 59 testcase acceptance.`,
    'Phạm vi: hai API public CommunityEvent (landing và articles) đi qua Gateway; cùng dữ liệu fixture và validator nội dung như baseline. 1.000 VUs là số người dùng ảo đồng thời, không phải 1.000 tài khoản đăng nhập. Không suy rộng kết quả sang AI, ghi nghiệp vụ, QR check-in hoặc toàn hệ thống.',
    'Ngưỡng giữ nguyên: average <500 ms, p95 <500 ms, HTTP failed rate <1%, checks và business_success 100%, p99 <2500 ms. Kết quả không đạt và log các lần trung gian được giữ riêng; không dùng raw cũ thay cho lần đo mới.'
  ]},
  {title:'Thay đổi đã áp dụng',paragraphs:[
    'Khởi động Redis cache và Redis control bằng compose hiện có, image pin digest, mật khẩu riêng và bind loopback. Nạp cấu hình Redis thực vào runtime; dùng cơ chế cache nội dung, tenant key và invalidation sẵn có. Không cache quyết định quyền của người dùng.',
    'Đặt main pool Development: CommunityEvent 20, IAM 8, sáu service .NET còn lại mỗi service 4, tổng 52. Registry pool tách biệt tối đa 4 mỗi service. PostgreSQL max_connections vẫn 100; cần tính lại ngân sách khi thêm replica, workload khác, worker, backup hoặc admin pool.',
    'Tách endpoint nội bộ đọc trạng thái tenant khỏi tính toán đầy đủ quota/subscription. Public middleware vốn chỉ sử dụng trạng thái tenant; các kiểm tra operational/package vẫn giữ luồng cũ. Route mới giữ xác thực máy và đối chiếu tenant trong token.',
    'Gộp duy nhất các lookup trạng thái đang chồng lấp của cùng tenant. Không giữ kết quả sau khi tác vụ hoàn tất, không thêm TTL cho quyết định trạng thái và không cho phép truy cập khi lookup thất bại. Mỗi tác vụ tiếp theo sau khi hoàn tất phải hỏi lại service sở hữu.',
    'Launcher kiểm chứng nạp Redis config như launcher Development, kiểm tra ownership PID trước khi restart, lưu hash assembly và chờ readiness/preflight trước tải. Script k6 mặc định luôn chạy mới 10/100/1000 VUs; không thay thế bằng summary cũ.'
  ]},
  {title:'Đối chiếu trước và sau ở 1.000 VUs',headers:['Bản đo','Kết quả','VUs thực','Requests','Average ms','p95 ms','p99 ms','HTTP lỗi'],rows:[['Trước sửa',...row(baseline).slice(1)],['Sau sửa: hold 20s',...row(ladder.tests.find(t=>t.id==='PERF-1000')).slice(1)],['Sau sửa: hold 60s',...row(sustained.tests.find(t=>t.id==='PERF-1000')).slice(1)]],paragraphs:['Baseline và bài sau sửa ngắn đều ramp 5 giây, hold 20 giây, giảm 5 giây, nghỉ ngẫu nhiên 0,10–0,35 giây mỗi request. Bài dài giữ tải 60 giây và chờ 35 giây sau preflight để vượt TTL cache nội dung 30 giây; thời gian setup không tính vào độ trễ request workload. Đây là kiểm tra thêm qua expiry dưới tải, không phải soak test kéo dài nhiều giờ.']},
  {title:'Các mức tải sau sửa',headers:['Ca','Kết quả','VUs thực','Requests','Average ms','p95 ms','p99 ms','HTTP lỗi'],rows:ladder.tests.map(row),paragraphs:[]},
  {title:'Kiểm tra bảo vệ luồng public',headers:['Ca','Kiểm tra','Kết quả'],rows:safety.tests.map(t=>[t.id,t.description,t.status]),paragraphs:['Các probe acceptance gửi HTTP thật: tenant active trả đúng nội dung, tenant không tồn tại bị từ chối, endpoint status nội bộ không cho anonymous truy cập và không được Gateway công bố. Đây là kiểm tra tập trung cho bản sửa, chưa bao phủ toàn bộ cạnh tranh với thao tác suspend/revoke trong thời gian tải. Không chạy Unit hoặc Integration suite.']},
  {title:'Quan sát hạ tầng và bằng chứng',paragraphs:[
    `PostgreSQL: đỉnh quan sát ${monitor.maxClientConnections} kết nối client trong snapshot mỗi giây, bao gồm kết nối monitor. Có thể bỏ lỡ đỉnh ngắn hơn một giây. Không dùng số đo này để chứng minh không còn mọi kiểu chờ trong ứng dụng.`,
    `Redis cache có ${fmt(snapshot.redis.cache.keyspace_hits)} keyspace hits và ${fmt(snapshot.redis.cache.keyspace_misses)} misses tại thời điểm snapshot. Đây là counter cộng dồn của container local, không phải tỷ lệ cache hit riêng cho từng API.`,
    `Số log “too many clients already” trong runtime cuối: ${snapshot.logDiagnostics.reduce((n,x)=>n+x.postgresTooManyClients,0)}. Mốc kiểm thử, PID, SHA-256 assembly/source và raw k6 summary được lưu trong results/${id}. Các tệp private log và secret không nằm trong báo cáo chia sẻ.`,
    'Các lần trung gian: performance-fixed-20261120-121803 (cache bật nhưng bước serialize pool chưa hiệu lực), performance-fixed-20261120-122327 (pool đã áp dụng, hết lỗi HTTP nhưng latency còn cao), performance-fixed-20261120-122642 (preflight không thành công trong giai đoạn thay runtime, không được coi là tải hợp lệ). Các kết quả đó được giữ nguyên.',
    'Triển khai PlatformTenant trước rồi CommunityEvent vì client mới gọi route status mới. Đây là cấu hình một máy Development; cần đo lại trên hạ tầng triển khai và các luồng nghiệp vụ khác trước khi tuyên bố sức chịu tải toàn hệ thống.'
  ]}
];
const mdTable=(headers,rows)=>'| '+headers.join(' | ')+' |\n| '+headers.map(()=> '---').join(' | ')+' |\n'+rows.map(r=>'| '+r.map(v=>String(v).replaceAll('|','\\|')).join(' | ')+' |').join('\n');
const md='# Kết quả tối ưu public API cho 1.000 VUs\n\n'+sections.map(s=>'## '+s.title+'\n\n'+s.paragraphs.join('\n\n')+'\n\n'+(s.headers?mdTable(s.headers,s.rows):'')).join('\n\n');
const esc=s=>String(s).replaceAll('&','&amp;').replaceAll('<','&lt;').replaceAll('>','&gt;').replaceAll('"','&quot;');
const html='<!doctype html><html lang="vi"><meta charset="utf-8"><title>Kiểm chứng tối ưu 1000 VUs</title><style>body{font:15px/1.6 system-ui;max-width:1100px;margin:36px auto;padding:0 24px;color:#172638}table{border-collapse:collapse;width:100%;font-size:13px}td,th{border:1px solid #d5dee8;padding:8px;text-align:left}th{background:#e5edf7}h2{margin-top:30px} @media print{tr{break-inside:avoid}}</style><h1>Kết quả tối ưu public API cho 1.000 VUs</h1>'+sections.map(s=>'<h2>'+esc(s.title)+'</h2>'+s.paragraphs.map(p=>'<p>'+esc(p)+'</p>').join('')+(s.headers?'<table><thead><tr>'+s.headers.map(v=>'<th>'+esc(v)+'</th>').join('')+'</tr></thead><tbody>'+s.rows.map(r=>'<tr>'+r.map(v=>'<td>'+esc(v)+'</td>').join('')+'</tr>').join('')+'</tbody></table>':'')).join('')+'</html>';
fs.mkdirSync(out,{recursive:true});for(const [ext,text] of [['md',md],['html',html],['json',JSON.stringify({runId:id,status,counts,baselineId,ladder:ladder.tests,sustained:sustained.tests,safety:safety.tests,sources},null,2)]])fs.writeFileSync(path.join(out,id+'.'+ext),text+'\n');
console.log(JSON.stringify({runId:id,status,counts,report:path.join(out,id+'.html')}));
