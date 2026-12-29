"""Do toc do token cua Ollama. python bench.py <ten> <url> <so lan> ; chi dung thu vien chuan.
So lieu lay tu chinh Ollama: prompt_eval_count/duration, eval_count/duration. TTFT do phia client (stream)."""
import json,sys,time,urllib.request,random,subprocess,threading,statistics as st
ten,url,lan=sys.argv[1],sys.argv[2],int(sys.argv[3])
CHAT,EMB='qwen2.5:3b','qwen3-embedding:0.6b'
RA=128
viec=['nộp hội phí','đăng ký sự kiện','cử người đại diện','gửi báo cáo năm','xin miễn giảm phí','đổi thông tin công ty','bỏ phiếu bầu ban chấp hành','xin rút khỏi hiệp hội','mượn phòng họp','đề nghị khen thưởng','khiếu nại quyết định','tham gia đoàn xúc tiến thương mại']
noi=['văn phòng hiệp hội','ban thư ký','ban kiểm tra','ban chấp hành','bộ phận tài chính','ban đối ngoại']
def dieu(r,i): return f'Điều {i}. Hội viên muốn {r.choice(viec)} phải gửi đơn tới {r.choice(noi)} trước {r.randint(3,45)} ngày, kèm {r.randint(1,5)} bản sao giấy tờ. {r.choice(noi).capitalize()} trả lời trong {r.randint(2,20)} ngày làm việc; mức phí là {r.randint(2,90)*50}.000 đồng. '
def van(r,n): return ''.join(dieu(r,i+1) for i in range(n))
def goi(duong,body,stream=False,to=280):
    q=urllib.request.Request(url+duong,json.dumps(body).encode(),{'Content-Type':'application/json'});t=time.perf_counter();dau=None
    with urllib.request.urlopen(q,timeout=to) as f:
        if not stream: return json.load(f),None,time.perf_counter()-t
        for l in f:
            d=json.loads(l)
            if dau is None and d.get('response'): dau=time.perf_counter()-t
            if d.get('done'): return d,dau,time.perf_counter()-t
def chat(r,n,ra=RA):
    p=f'[Mã lượt {r.random():.12f}] Đây là quy chế của hiệp hội.\n{van(r,n)}\nDựa vào quy chế trên, hãy viết bài hướng dẫn chi tiết, đầy đủ từng bước cho hội viên mới, ít nhất 400 từ.'
    return goi('/api/generate',dict(model=CHAT,prompt=p,stream=True,keep_alive=-1,options=dict(temperature=0,seed=42,num_predict=ra)),True)
ra=open(f'raw-{ten}.jsonl','w',encoding='utf8');KQ=[]
def ghi(**k): ra.write(json.dumps(k,ensure_ascii=False)+'\n');ra.flush();KQ.append(k)
r=random.Random(20261229 if ten=='gpu' else 20261230)
t0=time.time()
d,_,s=goi('/api/embed',dict(model=EMB,input='ready',keep_alive=-1));ghi(bai='nap',model=EMB,giay=round(s,2),load_s=round(d.get('load_duration',0)/1e9,2))
d,_,s=chat(r,1,8);ghi(bai='nap',model=CHAT,giay=round(s,2),load_s=round(d['load_duration']/1e9,2))
ps=json.load(urllib.request.urlopen(url+'/api/ps'))['models'];ghi(bai='ps',models=[dict(name=m['name'],size=m['size'],vram=m['size_vram'],ctx=m.get('context_length')) for m in ps])
for nhan,n in(('ngan',1),('vua',14),('dai',42)):
    for i in range(lan):
        d,tt,s=chat(r,n);ghi(bai='chat',muc=nhan,lan=i+1,vao=d['prompt_eval_count'],ra=d['eval_count'],doc_tps=round(d['prompt_eval_count']/d['prompt_eval_duration']*1e9,1),viet_tps=round(d['eval_count']/d['eval_duration']*1e9,2),ttft=round(tt,3),tong=round(s,2),ket=d['done_reason'])
for i in range(lan):
    v=[f'[{r.random():.10f}] '+van(r,4) for _ in range(8)]
    d,_,s=goi('/api/embed',dict(model=EMB,input=v,keep_alive=-1));ghi(bai='embed',lan=i+1,doan=8,vao=d['prompt_eval_count'],tong=round(s,3),tps=round(d['prompt_eval_count']/s,1),dim=len(d['embeddings'][0]))
print(ten,round(time.time()-t0),'giây');print(json.dumps(KQ[:3],ensure_ascii=False))
for m in('ngan','vua','dai'):
    x=[k for k in KQ if k['bai']=='chat' and k['muc']==m];f=lambda c:f"{st.median(k[c] for k in x):g} [{min(k[c] for k in x):g}-{max(k[c] for k in x):g}]"
    print(m,'vào',f('vao'),'ra',f('ra'),'| đọc tok/s',f('doc_tps'),'| viết tok/s',f('viet_tps'),'| TTFT',f('ttft'),'| tổng',f('tong'))
x=[k for k in KQ if k['bai']=='embed'];print('embed vào',[k['vao'] for k in x],'tok/s',[k['tps'] for k in x])
