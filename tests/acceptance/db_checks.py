"""Read-only database acceptance evidence and saved model inference. No unit runner is invoked."""
import asyncio, json, os, sys, time, math
from pathlib import Path
import asyncpg

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
CONFIG = json.loads(Path(os.environ.get('ACCEPTANCE_CONFIG', HERE / '.local/config.json')).read_text(encoding='utf-8-sig'))
RUN = os.environ.get('ACCEPTANCE_RUN_ID', 'acceptance-20261120-system')
OUT = HERE / 'results' / RUN
OUT.mkdir(parents=True, exist_ok=True)
tests = []
def save(): (OUT / 'database.json').write_text(json.dumps(dict(runId=RUN, category='database', tests=tests), ensure_ascii=False, indent=2), encoding='utf-8')
async def case(id, description, action):
    start=time.monotonic()
    try:
        evidence=await action()
        result=dict(id=id, category='database', description=description, status='PASS', evidence=evidence)
    except Exception as e:
        result=dict(id=id, category='database', description=description, status='BLOCKED' if isinstance(e, FileNotFoundError) else 'FAIL', reason=str(e)[:400])
    result['durationMs']=round((time.monotonic()-start)*1000); tests.append(result); save(); print(result['status'], id)
async def connect(name): return await asyncpg.connect(database=name, **CONFIG['db'], command_timeout=30)

async def main():
    async def discover():
        metadata={}
        for db in ['iam_db','company_membership_db','community_event_db','ai_db','b2b_networking_db']:
            c=await connect(db)
            try:
                async with c.transaction(readonly=True):
                    rows=await c.fetch("select table_schema,table_name,column_name,data_type from information_schema.columns where table_schema not in ('pg_catalog','information_schema') and (lower(column_name) like '%cipher%' or lower(column_name) like '%encrypt%' or lower(column_name) like '%password%' or lower(column_name) like '%salt%' or lower(column_name) like '%hash%') order by table_schema,table_name,column_name")
                    metadata[db]=[dict(r) for r in rows]
            finally: await c.close()
        (OUT / 'protected-column-inventory.json').write_text(json.dumps(metadata, indent=2), encoding='utf-8')
        return {'databases':len(metadata),'protectedColumnCount':sum(map(len,metadata.values())),'note':'Metadata inventory only; not proof that every user field is encrypted.'}
    await case('ENC-01','Inventory password and protected data columns without exposing values',discover)
    async def passwords():
        c=await connect('iam_db')
        try:
            cols=await c.fetch("select column_name,data_type from information_schema.columns where table_schema='public' and table_name='password_credential' and column_name like '%password%'")
            if not cols: raise FileNotFoundError('No password columns discovered')
            findings=[]
            async with c.transaction(readonly=True):
                for col in cols:
                    name=col['column_name']
                    if 'hash' not in name: continue
                    quoted='"'+name.replace('"','""')+'"'
                    row=await c.fetchrow(f'select count(*) filter(where {quoted} is not null) populated, min(octet_length({quoted})) bytes_min, count(*) filter(where {quoted}::text=$1) plaintext_matches from public.password_credential', CONFIG['business']['password'])
                    assert row['populated']>0 and row['plaintext_matches']==0, 'Populated password hashes must not equal fixture plaintext'
                    findings.append(dict(column=name,**dict(row)))
            if not findings: raise FileNotFoundError('No hash column found; require schema-specific inspection')
            return {'findings':findings,'limitation':'Non-equality to plaintext is a storage check, not a cryptographic strength audit; algorithm reviewed separately.'}
        finally: await c.close()
    await case('ENC-02','Persisted password hashes differ from demo plaintext',passwords)
    async def encrypted_factors():
        c=await connect('iam_db')
        try:
            async with c.transaction(readonly=True):
                r=await c.fetchrow("select count(*) total, count(*) filter(where octet_length(secret_ciphertext)>0 and encryption_key_version is not null) protected from public.mfa_factor")
            if r['total']==0: raise FileNotFoundError('No stored MFA factors available')
            assert r['total']==r['protected'], 'Missing MFA ciphertext or key version'
            return dict(factors=r['total'],protected=r['protected'],limitation='Ciphertext presence only; no secret decrypted or logged, no full key-management audit.')
        finally: await c.close()
    await case('ENC-03','MFA secrets persist with ciphertext and key version',encrypted_factors)
    async def model():
        sys.path.insert(0,str(ROOT / 'services/ai-service'))
        from app.features.engagement.renewal_model import probability, validate_artifact
        from app.features.engagement.renewal_features import MemberObservation, vector
        c=await connect('ai_db')
        try:
            async with c.transaction(readonly=True):
                row=await c.fetchrow('select model_version,source,coalesce(manual_threshold,trained_threshold) as threshold,model_artifact,training_rows from public.ai_engagement_models where is_active=true')
            if not row: raise FileNotFoundError('No active saved engagement model')
            artifact=row['model_artifact']; artifact=json.loads(artifact) if isinstance(artifact,str) else artifact
            validate_artifact(artifact)
            scenarios=[('high_activity',MemberObservation(10,15,8,5,25,90)),('declining_activity',MemberObservation(0,0,0,0,25,7)),('steady_low_activity',MemberObservation(0,1,0,0,1,30))]
            values=[dict(scenario=name,probability=probability(artifact,vector(obs,artifact["feature_version"]))) for name,obs in scenarios]
            assert all(math.isfinite(x['probability']) and 0<=x['probability']<=1 for x in values)
            return dict(modelVersion=row['model_version'],algorithm='logistic_regression',source=row['source'],synthetic=row['source']=='SYNTHETIC',threshold=row['threshold'],predictions=values,trainingRows=row['training_rows'],limitation='Real saved model artifact and serving inference on synthetic acceptance inputs; not an independent predictive accuracy benchmark or a Gateway end-to-end test.')
        finally: await c.close()
    await case('AI-07','Saved non-renewal classifier produces finite probabilities on curated scenarios',model)
    async def indexes():
        c=await connect('community_event_db')
        try:
            async with c.transaction(readonly=True):
                rows=await c.fetch("select schemaname,tablename,indexname,indexdef from pg_indexes where tablename='articles' order by schemaname,indexname")
            if not rows:raise FileNotFoundError('Article indexes were not discovered; inspect actual table names before a query-plan test')
            (OUT/'article-index-inventory.json').write_text(json.dumps([dict(r) for r in rows],indent=2),encoding='utf-8')
            return dict(indexes=len(rows),schemas=len(set(r['schemaname'] for r in rows)),limitation='Catalog evidence only, not EXPLAIN ANALYZE or proof that the slow 1000 VU requests use these indexes. No DB index was changed.')
        finally:await c.close()
    await case('PERF-INDEX','Capture actual article index metadata for latency diagnosis',indexes)

asyncio.run(main())
