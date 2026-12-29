# Gọi web + API liên tục, đếm lỗi và ghi thời điểm giao diện đổi bản. Dùng: python probe.py <giay> <file csv> <web url> <api url>
import sys, time, threading, urllib.request, urllib.error, hashlib, re, csv, collections
giay, out, web, api = float(sys.argv[1]), sys.argv[2], sys.argv[3], sys.argv[4]
het, rows, khoa = time.time() + giay, [], threading.Lock()
def goi(loai, url):
    while time.time() < het:
        t = time.time(); ma, ban = 0, ''
        try:
            q = urllib.request.Request(url, headers={'User-Agent': 'switch-probe', 'Cache-Control': 'no-cache'})
            with urllib.request.urlopen(q, timeout=10) as r:
                d = r.read(); ma = r.status; ban = next((v for k, v in r.headers.items() if k.lower().startswith('x-bizconnect')), '')
                if loai == 'web': ban = (ban + ' ').lstrip() + hashlib.sha256(b''.join(sorted(re.findall(rb'/assets/[^"\']+', d)))).hexdigest()[:8]
        except urllib.error.HTTPError as e: ma = e.code
        except Exception as e: ban = type(e).__name__
        with khoa: rows.append((t, loai, ma, round((time.time() - t) * 1000), ban))
        time.sleep(0.05)
ts = [threading.Thread(target=goi, args=a) for a in [('web', web)] * 3 + [('api', api)] * 2]
[t.start() for t in ts]; [t.join() for t in ts]; rows.sort()
with open(out, 'w', newline='') as f:
    w = csv.writer(f); w.writerow(['thoi_diem', 'loai', 'http', 'ms', 'ban_giao_dien_hoac_loi'])
    for t, *r in rows: w.writerow([time.strftime('%H:%M:%S', time.localtime(t)) + '.%03d' % (t % 1 * 1000), *r])
for loai in ('web', 'api'):
    x = [r for r in rows if r[1] == loai]; ms = sorted(r[3] for r in x); loi = [r for r in x if r[2] != 200]
    print(f'{loai}: {len(x)} lần gọi, lỗi {len(loi)}, mã {dict(collections.Counter(r[2] for r in x))}, giữa {ms[len(ms)//2]} ms, p95 {ms[int(len(ms)*.95)]} ms, chậm nhất {ms[-1]} ms')
truoc = None
for t, l, m, ms, b in rows:
    if l == 'web' and m == 200 and b != truoc: print(time.strftime('%H:%M:%S', time.localtime(t)), 'giao diện bản', b); truoc = b
