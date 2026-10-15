"""Read-only local schema inventory; never reads credentials or row contents."""
import asyncio, json, os
from pathlib import Path
import asyncpg

DATABASES = ['iam_db','platform_tenant_db','company_membership_db','community_event_db',
             'b2b_networking_db','billing_payment_db','notification_db','insights_audit_db','ai_db']
async def main():
    result = {}
    for name in DATABASES:
        c = await asyncpg.connect(host='localhost',port=5432,user='postgres',password=os.environ['BIZCONNECT_LOCAL_PG_PASSWORD'],database=name,timeout=10)
        try:
            async with c.transaction(readonly=True):
                tables = await c.fetch("SELECT tablename FROM pg_tables WHERE schemaname='public' ORDER BY tablename")
                result[name] = {}
                for row in tables:
                    table = row['tablename']
                    columns = await c.fetch("SELECT column_name,udt_name,is_nullable,column_default,character_maximum_length FROM information_schema.columns WHERE table_schema='public' AND table_name=$1 ORDER BY ordinal_position",table)
                    constraints = await c.fetch("SELECT conname,contype::text,pg_get_constraintdef(co.oid) AS definition FROM pg_constraint co JOIN pg_class cl ON co.conrelid=cl.oid JOIN pg_namespace n ON n.oid=cl.relnamespace WHERE n.nspname='public' AND cl.relname=$1",table)
                    count = await c.fetchval('SELECT count(*) FROM public."'+table.replace('"','""')+'"')
                    result[name][table] = {'columns':[dict(r) for r in columns], 'constraints':[dict(r) for r in constraints], 'count':count}
        finally: await c.close()
    out=Path(__file__).resolve().parents[2]/'.artifacts/local-full-seed/schema.json'
    out.parent.mkdir(parents=True,exist_ok=True)
    out.write_text(json.dumps(result,ensure_ascii=False,indent=2),encoding='utf-8')
    for name,tables in result.items(): print(name,len(tables),'tables',sum(t['count'] for t in tables.values()),'rows')
asyncio.run(main())
