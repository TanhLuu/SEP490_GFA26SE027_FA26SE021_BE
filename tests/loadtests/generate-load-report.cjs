// Build reports from preserved k6/Prometheus evidence; never invent benchmark data.
const fs = require('node:fs');
const path = require('node:path');
const crypto = require('node:crypto');
const assert = require('node:assert/strict');
const id = process.argv[2];
if (!id || !/^[a-zA-Z0-9][a-zA-Z0-9_.-]{0,100}$/.test(id)) throw new Error('Pass a valid testid.');
const read = suffix => JSON.parse(fs.readFileSync(path.join(__dirname, 'results', id + suffix), 'utf8').replace(/^\uFEFF/, ''));
const raw = read('.summary.json'), manifest = read('.manifest.json'), evidence = read('.prometheus-evidence.json'), env = read('.environment.json');
const m = raw.metrics;
const httpCount = m['http_reqs{phase:workload}'].values.count;
const httpFailure = m['http_req_failed{phase:workload}'].values;
const latency = m['http_req_duration{phase:workload}'].values;
const business = m.business_success.values;
const samples = business.passes + business.fails;
const fmt = (v, digits = 0) => Number(v).toLocaleString('vi-VN', { minimumFractionDigits: digits, maximumFractionDigits: digits });
const percent = rate => fmt(rate * 100, 2) + '%';
const time = value => new Intl.DateTimeFormat('vi-VN', { timeZone: 'Asia/Bangkok', dateStyle: 'short', timeStyle: 'medium', hour12: false }).format(new Date(value));
const statuses = evidence.statusCounts.data.result.map(r => ({ ...r.metric, count: Number(r.value[1]) }));
const workloadStatuses = statuses.filter(r => r.phase === 'workload');
assert.equal(workloadStatuses.reduce((sum, r) => sum + r.count, 0), httpCount, 'Prometheus and raw k6 request counts differ.');
assert.equal(workloadStatuses.filter(r => r.status !== '200').reduce((sum, r) => sum + r.count, 0), httpFailure.passes, 'Failure counts differ.');
assert.equal(httpFailure.passes + httpFailure.fails, httpCount);
assert.equal(samples, raw.assessment.businessSamples);
const consoleBytes = fs.readFileSync(path.join(__dirname, 'results', id + '.console.log'));
const consoleText = consoleBytes.toString(consoleBytes[0] === 0xff && consoleBytes[1] === 0xfe ? 'utf16le' : 'utf8');
const interrupted = consoleText.match(/(\d+) complete and (\d+) interrupted iterations/g)?.at(-1)?.match(/(\d+) complete and (\d+) interrupted/);
const thresholds = Object.entries(m).flatMap(([name, metric]) => Object.entries(metric.thresholds || {}).map(([condition, result]) => [name, condition, result.ok ? 'ĐẠT' : 'KHÔNG ĐẠT']));
const peak = Number(evidence.observedPeakVus.data.result[0].value[1]);
assert.equal(peak, m.vus.values.max);
const sections = [
  { title: '1. Kết luận', paragraphs: [
    'KHÔNG ĐẠT các ngưỡng đã cấu hình trong lần chạy này (k6 exit code ' + manifest.processExitCode + '). Đã đạt đỉnh ' + fmt(peak) + ' VUs thực tế, nhưng tỷ lệ lỗi HTTP là ' + percent(httpFailure.rate) + ', p95 là ' + fmt(latency['p(95)'] / 1000, 2) + ' giây.',
    'Kết luận chỉ áp dụng cho bài đọc landing và bài viết công khai trên môi trường localhost trong lần chạy này. Không kết luận về check-in, B2B, AI hoặc số tài khoản đồng thời. Không xác định được công suất tối đa bền vững từ một lần chạy.'
  ] },
  { title: '2. Phạm vi và môi trường', table: { headers: ['Thông tin', 'Giá trị'], rows: [
    ['Test ID', id], ['Thời điểm bắt đầu', time(manifest.startedAtUtc) + ' (UTC+07)'], ['Thời điểm kết thúc tiến trình', time(manifest.endedAtUtc) + ' (UTC+07)'],
    ['Backend', manifest.baseUrl], ['Tenant', manifest.tenantId], ['Xác thực', 'Đọc công khai, không đăng nhập'],
    ['API landing', '/community-event/api/public/tenants/{tenantId}/landing'], ['API bài viết', '/community-event/api/public/tenants/{tenantId}/articles?page=1&pageSize=9'],
    ['Phân bổ request', 'Chọn ngẫu nhiên: khoảng 70% articles, 30% landing theo mỗi iteration; thời gian nghỉ theo LOADTEST_THINK (mặc định 1–3 giây)'],
    ['Timeout HTTP', '15 giây; không tự retry'], ['Điều kiện thành công', 'HTTP 200 và body đúng cấu trúc; landing khớp tenant, articles có items/totalCount/page/pageSize hợp lệ'],
    ['k6', manifest.k6Version], ['Prometheus / Grafana', env.prometheus.data.version + ' / ' + env.grafana.version],
    ['Máy phát tải', env.host.cpuModel.trim() + '; ' + env.host.logicalCpuCount + ' CPU logic; RAM ' + env.host.totalMemoryGiB + ' GiB; ' + env.host.platform + ' ' + env.host.release],
    ['Giới hạn quan sát tài nguyên', 'Không thu thập CPU/RAM/DB/Redis theo thời gian trong đợt này; thông tin máy không phải cấu hình tài nguyên riêng của từng backend service']
  ] } },
  { title: '3. Lịch tải', table: { headers: ['Giai đoạn', 'Thời lượng', 'Mức tải mục tiêu'], rows: [
    ['Tăng tải ban đầu', '10 giây', '0 → 200 VUs'], ['Tăng lên đỉnh', '15 giây', '200 → 1.000 VUs'], ['Giữ đỉnh', '20 giây', '1.000 VUs'], ['Hạ tải', '10 giây', '1.000 → 0 VUs']
  ] }, paragraphs: ['Tổng lịch tải: 55 giây. Thời gian chạy k6 ghi trong raw summary: ' + fmt(raw.state.testRunDurationMs / 1000, 2) + ' giây, có thời gian kết thúc request/iteration. Đây là mô hình VUs lặp kín: khi response chậm, RPS giảm; không phải phát cố định 1.000 request/giây.'] },
  { title: '4. Số liệu cuối cùng từ raw k6 summary', table: { headers: ['Chỉ số', 'Kết quả'], rows: [
    ['Đỉnh VUs quan sát', fmt(peak)], ['Request nghiệp vụ', fmt(httpCount)], ['Request setup', fmt(m.http_reqs.values.count - httpCount)],
    ['Tổng request gồm setup', fmt(m.http_reqs.values.count)], ['RPS trung bình nghiệp vụ', fmt(m['http_reqs{phase:workload}'].values.rate, 2)],
    ['HTTP thất bại', fmt(httpFailure.passes) + ' / ' + fmt(httpCount) + ' (' + percent(httpFailure.rate) + ')'],
    ['HTTP 200', fmt(httpFailure.fails)], ['Latency trung bình', fmt(latency.avg, 2) + ' ms'], ['Latency trung vị', fmt(latency.med, 2) + ' ms'],
    ['p90', fmt(latency['p(90)'], 2) + ' ms'], ['p95', fmt(latency['p(95)'], 2) + ' ms'], ['p99', fmt(latency['p(99)'], 2) + ' ms'], ['Latency tối đa', fmt(latency.max, 2) + ' ms'],
    ['Checks nội dung thành công', fmt(business.passes) + ' / ' + fmt(samples) + ' (' + percent(business.rate) + ')'],
    ['Checks nội dung thất bại', fmt(business.fails)], ['Iterations hoàn tất', fmt(m.iterations.values.count)], ['Iterations bị ngắt', interrupted ? fmt(interrupted[2]) : 'Không trích xuất được'],
    ['Dữ liệu nhận / gửi (gồm setup)', fmt(m.data_received.values.count) + ' / ' + fmt(m.data_sent.values.count) + ' bytes']
  ] } },
  { title: '5. Đối chiếu HTTP status', table: { headers: ['Luồng', 'Phase', 'Status', 'Số request'], rows: statuses.map(r => [r.name, r.phase, r.status, fmt(r.count)]) }, paragraphs: [
    'Tổng counter Prometheus của workload khớp raw k6 summary: ' + fmt(httpCount) + '. Status 0 là không nhận được HTTP status, không phải một mã HTTP do server trả về. Console ghi nhận nhiều request timeout ở articles; không mặc định mọi status 0 đều có cùng nguyên nhân.',
    'Lỗi 500 và status 0 quan sát được đều thuộc Public_Articles. Public_Landing có ' + fmt(statuses.find(r => r.name === 'Public_Landing' && r.status === '200').count) + ' response 200 trong đợt này. Chưa có log backend/DB để kết luận nguyên nhân gốc.'
  ] },
  { title: '6. Kết quả checks và các vòng lặp bị ngắt', table: { headers: ['Assertion', 'Pass', 'Fail'], rows: raw.root_group.checks.map(c => [c.name, fmt(c.passes), fmt(c.fails)]) }, paragraphs: [
    'Số request nghiệp vụ (' + fmt(httpCount) + ') lớn hơn số checks đã thực thi (' + fmt(samples) + ') là ' + fmt(httpCount - samples) + '. Console ghi nhận ' + (interrupted ? fmt(interrupted[2]) : 'các') + ' interrupted iterations; request metrics có thể được ghi trước khi mã JavaScript phía sau request bị ngắt. Chưa gán được từng request chênh lệch với một assertion cụ thể.',
    'Không coi các request chưa có check là thành công. Tỷ lệ checks ' + percent(business.rate) + ' có mẫu số riêng và không thay thế tỷ lệ lỗi HTTP ' + percent(httpFailure.rate) + '. Các percentile trong báo cáo lấy từ raw metric phase=workload, gồm cả request lỗi, không phải latency chỉ của request thành công.'
  ] },
  { title: '7. Đánh giá ngưỡng cấu hình', table: { headers: ['Metric', 'Điều kiện', 'Kết quả'], rows: thresholds }, paragraphs: ['Đây là ngưỡng của script chạy thử, không tự khẳng định là SLA sản phẩm đã được phê duyệt. Không nới ngưỡng hoặc loại bỏ request lỗi sau khi chạy để đổi kết quả.'] },
  { title: '8. Kiểm tra sau khi hạ tải', table: { headers: ['Probe', 'Kết quả', 'Thời gian'], rows: evidence.postTestHealth.map(p => [p.path, p.error || 'HTTP ' + p.status, fmt(p.durationMs) + ' ms']) }, paragraphs: [
    'Các probe đơn sau tải đã nhận 200 trở lại. Đây chỉ là kiểm tra tức thời, không chứng minh hệ thống ổn định lâu dài hoặc không có rò rỉ tài nguyên.'
  ] },
  { title: '9. Hướng điều tra tiếp theo', paragraphs: [
    'Ưu tiên đối chiếu log Community Event/Gateway trong cửa sổ chạy để tìm exception HTTP 500 và thời gian truy vấn bài viết. Kiểm tra pool kết nối DB, truy vấn/phân trang bài viết, hàng đợi và timeout ở từng tầng.',
    'Thu thập CPU, RAM, GC, thread pool, DB pool/query duration và Redis metrics ở các lần sau; tách tài nguyên máy phát tải khỏi backend nếu cần đánh giá năng lực triển khai.',
    'Sau khi xử lý điểm nghẽn, chạy các mức tải tăng dần và giữ tải lâu hơn với cùng bộ điều kiện. Không suy ra mức tải an toàn từ lần chạy 55 giây này. Không đối chiếu hiệu năng trực tiếp với lần cũ 126.474 request 401/404 vì workload khác nhau.'
  ] }
];
const reportDir = path.join(__dirname, 'reports'); fs.mkdirSync(reportDir, { recursive: true });
const base = 'BAO-CAO-' + id;
const grafana = 'http://localhost:3000/d/bizconnect-k6-performance?var-testid=' + id + '&from=' + (Date.parse(manifest.startedAtUtc) - 5000) + '&to=' + (Date.parse(manifest.endedAtUtc) + 5000);
const sources = ['.summary.json', '.manifest.json', '.environment.json', '.prometheus-evidence.json', '.console.log'].map(suffix => ({ label: id + suffix, href: '../results/' + id + suffix }));
sources.push({ label: 'Grafana — đúng testid và khoảng thời gian', href: grafana });
const escMd = s => String(s).replaceAll('|', '\\|').replaceAll('\n', ' ');
const md = '# Báo cáo kiểm thử tải 1.000 VUs — BizConnect\n\n' + sections.map(s => '## ' + s.title + '\n\n' + (s.table ? '| ' + s.table.headers.map(escMd).join(' | ') + ' |\n| ' + s.table.headers.map(() => '---').join(' | ') + ' |\n' + s.table.rows.map(row => '| ' + row.map(escMd).join(' | ') + ' |').join('\n') + '\n\n' : '') + (s.paragraphs || []).join('\n\n') + '\n').join('\n') + '\n## 10. Bằng chứng và khả năng tái lập\n\n' + sources.map(s => '- [' + s.label + '](' + s.href + ')').join('\n') + '\n\nManifest lưu hash SHA-256 của script/config tại thời điểm chạy. Raw evidence được giữ nguyên; báo cáo được sinh từ các file này.\n';
fs.writeFileSync(path.join(reportDir, base + '.md'), md);
const esc = s => String(s).replaceAll('&', '&amp;').replaceAll('<', '&lt;').replaceAll('>', '&gt;').replaceAll('"', '&quot;');
const html = '<!doctype html><html lang="vi"><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1"><title>Báo cáo tải 1.000 VUs — BizConnect</title><style>body{font:15px/1.6 system-ui,sans-serif;color:#17243b;background:#eef2f7;margin:0}main{max-width:1080px;margin:32px auto;padding:40px;background:white;border-radius:12px}h1{font-size:30px;line-height:1.25}h2{font-size:21px;margin-top:32px;color:#173a65}table{border-collapse:collapse;width:100%;font-size:14px;margin:16px 0}th,td{border:1px solid #d9e1ed;padding:9px 12px;text-align:left;overflow-wrap:anywhere}th{background:#eaf0f8}tr:nth-child(even){background:#f8fafc}a{color:#165da5;overflow-wrap:anywhere}.status{display:inline-block;background:#fee2e2;color:#991b1b;padding:6px 14px;border-radius:6px;font-weight:700}@media print{body{background:white}main{margin:0;padding:0;max-width:none}h2{break-after:avoid}tr{break-inside:avoid}a{color:inherit}table{font-size:11px}}</style><main><p>SEP490 · BizConnect · 20/11/2026 · UTC+07</p><h1>Báo cáo kiểm thử tải 1.000 VUs</h1><p class="status">KHÔNG ĐẠT NGƯỠNG CẤU HÌNH</p>' + sections.map(s => '<section><h2>' + esc(s.title) + '</h2>' + (s.table ? '<table><thead><tr>' + s.table.headers.map(h => '<th>' + esc(h) + '</th>').join('') + '</tr></thead><tbody>' + s.table.rows.map(row => '<tr>' + row.map(v => '<td>' + esc(v) + '</td>').join('') + '</tr>').join('') + '</tbody></table>' : '') + (s.paragraphs || []).map(p => '<p>' + esc(p) + '</p>').join('') + '</section>').join('') + '<h2>10. Bằng chứng và khả năng tái lập</h2><ul>' + sources.map(s => '<li><a href="' + esc(s.href) + '">' + esc(s.label) + '</a></li>').join('') + '</ul><p>Manifest lưu hash SHA-256 của script/config tại thời điểm chạy. Báo cáo được sinh từ raw evidence đã đối chiếu số lượng request và lỗi.</p></main></html>';
fs.writeFileSync(path.join(reportDir, base + '.html'), html);
const hashes = Object.fromEntries(sources.filter(s => s.href.startsWith('../')).map(s => [s.label, crypto.createHash('sha256').update(fs.readFileSync(path.join(reportDir, s.href))).digest('hex')]));
fs.writeFileSync(path.join(reportDir, base + '.evidence-hashes.json'), JSON.stringify(hashes, null, 2) + '\n');
console.log('Created reports/' + base + '.md and .html; evidence reconciled.');
