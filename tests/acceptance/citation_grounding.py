"""Check real answer excerpts against the exact stored tenant document version, read-only."""
import asyncio,hashlib,json,os,re,unicodedata,uuid
from pathlib import Path
import asyncpg
HERE=Path(__file__).resolve().parent;RUN=os.environ.get('ACCEPTANCE_RUN_ID','acceptance-20261120-system');OUT=HERE/'results'/RUN
CFG=json.loads((HERE/'.local/config.json').read_text(encoding='utf-8-sig'))
def normalize(value):return ' '.join(unicodedata.normalize('NFKC',value).split())
async def main():
    data=json.loads((OUT/'rag-answer-review.json').read_text(encoding='utf-8'))
    c=await asyncpg.connect(database='ai_db',**CFG['db'])
    try:
        async with c.transaction(readonly=True):
            checks=[]
            for citation in data['answer']['citations']:
                tenant=uuid.UUID(citation['externalSourceId']);schema='t_'+tenant.hex
                exists=await c.fetchval('select exists(select 1 from pg_namespace where nspname=$1)',schema)
                if not exists:schema='public'
                rows=await c.fetch(f'''select ch.content,ch.content_sha256 from "{schema}".ai_context_chunks ch
                    join "{schema}".ai_context_documents d on d.id=ch.document_id
                    join "{schema}".ai_context_sources s on s.id=d.source_id
                    where s.tenant_id=$1 and d.external_document_id=$2 and d.source_version=$3''',tenant,citation['externalDocumentId'],str(citation['sourceVersion']))
                assert rows,'No matching stored document version'
                match=next((r for r in rows if normalize(citation['excerpt']) in normalize(r['content'])),None)
                assert match,'Citation excerpt does not occur in the stored source chunks'
                assert hashlib.sha256(match['content'].encode()).hexdigest()==match['content_sha256'],'Stored source chunk hash mismatch'
                checks.append(dict(documentId=citation['externalDocumentId'],version=citation['sourceVersion'],excerptFound=True,chunkHashVerified=True))
        result=dict(id='AI-09',category='ai',description='Citation excerpt occurs in the exact stored tenant document version',status='PASS',evidence=dict(citations=checks,limitation='Verified the actual quote and source identity/version for one answer; not universal semantic accuracy.'))
    except Exception as e:result=dict(id='AI-09',category='ai',description='Citation excerpt occurs in stored document',status='FAIL',reason=str(e))
    finally:await c.close()
    (OUT/'citation-grounding.json').write_text(json.dumps(dict(runId=RUN,category='ai',tests=[result]),indent=2),encoding='utf-8');print(result['status'],'AI-09')
asyncio.run(main())
