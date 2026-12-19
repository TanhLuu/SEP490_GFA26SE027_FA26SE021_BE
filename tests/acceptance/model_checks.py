"""Acceptance of real local embedding/chat providers using the application's product-fit prompt.
This does not evaluate the full saved B2B recommendation pipeline or claim population accuracy.
"""
import asyncio,json,os,sys,time,math
from pathlib import Path
import httpx
HERE=Path(__file__).resolve().parent;ROOT=HERE.parents[1]
sys.path.insert(0,str(ROOT/'services/ai-service'))
from app.features.matching.product_relevance import product_fit_messages,ProductFitValidator
RUN=os.environ.get('ACCEPTANCE_RUN_ID','acceptance-20261120-system');OUT=HERE/'results'/RUN;OUT.mkdir(parents=True,exist_ok=True)
tests=[]
def save(): (OUT/'models.json').write_text(json.dumps(dict(runId=RUN,category='models',tests=tests),ensure_ascii=False,indent=2),encoding='utf-8')
async def test(id,description,action):
    start=time.monotonic()
    try: r=dict(id=id,category='models',description=description,status='PASS',evidence=await action())
    except Exception as e:r=dict(id=id,category='models',description=description,status='FAIL',reason=str(e)[:300])
    r['durationMs']=round((time.monotonic()-start)*1000);tests.append(r);save();print(r['status'],id,flush=True)
def cosine(a,b): return sum(x*y for x,y in zip(a,b))/(math.sqrt(sum(x*x for x in a))*math.sqrt(sum(y*y for y in b)))
async def main():
    async with httpx.AsyncClient(base_url=os.environ.get('OLLAMA_URL','http://localhost:11434'),timeout=150) as client:
        async def embed():
            texts=['search_query: water based printing ink for packaging','search_document: water based printing ink for packaging','search_document: coffee beans Robusta grade 1','search_document: warehouse inventory management software']
            r=await client.post('/api/embed',json=dict(model='qwen3-embedding:0.6b',input=texts));r.raise_for_status();vectors=r.json()['embeddings']
            assert len(vectors)==4 and len(set(map(len,vectors)))==1 and all(math.isfinite(x) for v in vectors for x in v)
            scores=[cosine(vectors[0],v) for v in vectors[1:]];assert scores[0]>max(scores[1:]),'Related ink text did not outrank unrelated products'
            return dict(model=r.json().get('model'),dimensions=len(vectors[0]),matchingCosine=scores[0],unrelatedCosines=scores[1:],limitation='Four controlled texts; not a benchmark of the full B2B engine.')
        await test('AI-05','Real embeddings and cosine rank the matching product above unrelated products',embed)
        async def fit():
            pairs=[('Mực in gốc nước cho bao bì','Water based printing ink for packaging',True),('Mực in gốc nước cho bao bì','Cà phê nhân Robusta loại 1',False),('Cà phê nhân Robusta loại 1','Robusta green coffee beans grade 1',True),('Cà phê nhân Robusta loại 1','Máy rang cà phê công nghiệp',False)]
            rows=[]
            for buy,sell,expected in pairs:
                payload=dict(subject=dict(direction='BUY',text=buy),candidates=[dict(direction='SELL',text=sell)])
                messages=[m.model_dump() for m in product_fit_messages(payload)]
                r=await client.post('/api/chat',json=dict(model='qwen2.5:3b',messages=messages,format=ProductFitValidator(1).schema,stream=False,options=dict(temperature=0,num_ctx=8192,num_predict=96)));r.raise_for_status()
                checked=json.loads(ProductFitValidator(1).validate(r.json()['message']['content']))['compatible'][0]
                rows.append(dict(buy=buy,sell=sell,expected=expected,actual=checked,passed=checked==expected))
            (OUT/'product-fit-cases.json').write_text(json.dumps(rows,ensure_ascii=False,indent=2),encoding='utf-8')
            assert all(r['passed'] for r in rows),f"{sum(r['passed'] for r in rows)}/{len(rows)} product pairs matched expected labels"
            return dict(model='qwen2.5:3b',correct=len(rows),total=len(rows),prompt='recommendation.product-fit direct-product-v1',limitation='Small development acceptance set with fixed labels, not independent test accuracy; same product-fit prompt, not full recommendation execution.')
        await test('AI-06','Real chat model product-fit decisions match four declared BUY SELL labels',fit)
asyncio.run(main())
