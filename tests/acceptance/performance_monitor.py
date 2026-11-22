"""Read-only PostgreSQL connection sampling during a real k6 run; no SQL text or credentials saved."""
import asyncio, json, os, time
from pathlib import Path
import asyncpg
HERE=Path(__file__).resolve().parent
RUN=os.environ['ACCEPTANCE_RUN_ID']
if not RUN.replace('-','').replace('_','').isalnum(): raise ValueError('Invalid run id')
OUT=HERE/'results'/RUN
CONFIG=json.loads((HERE/'.local/config.json').read_text(encoding='utf-8-sig'))
async def main():
    samples=[]
    c=await asyncpg.connect(database='community_event_db',**CONFIG['db'],command_timeout=10)
    settings=[dict(r) for r in await c.fetch("select name,setting from pg_settings where name in ('max_connections','superuser_reserved_connections','reserved_connections')")]
    start=time.monotonic()
    try:
        while time.monotonic()-start<600 and not (OUT/'monitor.stop').exists():
            rows=await c.fetch("select datname,state,wait_event_type,count(*)::int n from pg_stat_activity where backend_type='client backend' group by datname,state,wait_event_type")
            samples.append(dict(atUtc=__import__('datetime').datetime.now(__import__('datetime').timezone.utc).isoformat(),connections=[dict(r) for r in rows]))
            await asyncio.sleep(1)
    finally:
        await c.close()
        result=dict(runId=RUN,settings=settings,sampleIntervalSeconds=1,samples=samples,maxClientConnections=max((sum(r['n'] for r in s['connections']) for s in samples),default=0),note='Includes monitoring connection. One-second snapshots can miss shorter peaks; not a measurement of all queued application requests.')
        (OUT/'postgres-monitor.json').write_text(json.dumps(result,indent=2),encoding='utf-8')
        print(json.dumps({k:v for k,v in result.items() if k!='samples'}))
asyncio.run(main())
