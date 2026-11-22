"""Actual backup/restore and process recovery in a disposable, unexposed PostgreSQL container.
The application PostgreSQL server is read-only throughout this test.
"""
import asyncio, hashlib, json, os, subprocess, time, uuid
from pathlib import Path
import asyncpg
HERE=Path(__file__).resolve().parent
CFG=json.loads((HERE/'.local/config.json').read_text(encoding='utf-8-sig'))
RUN=os.environ.get('ACCEPTANCE_RUN_ID','acceptance-20261120-system')
OUT=HERE/'results'/RUN; OUT.mkdir(parents=True,exist_ok=True)
PRIVATE=HERE/'.local/backup'/RUN; PRIVATE.mkdir(parents=True,exist_ok=True)
tests=[]
def write(): (OUT/'operations.json').write_text(json.dumps(dict(runId=RUN,category='operations',tests=tests),indent=2),encoding='utf-8')
def result(id,description,status,evidence=None,reason=None):
    tests.append(dict(id=id,category='operations',description=description,status=status,**({'evidence':evidence} if evidence is not None else {}),**({'reason':reason} if reason else {})));write();print(status,id,flush=True)
def command(args,**kw): return subprocess.run(args,check=True,capture_output=True,text=True,timeout=120,**kw).stdout.strip()
def docker(*args): return command(['docker',*args])
name='bizconnect-acceptance-'+uuid.uuid4().hex[:10]
target='bizconnect_restore_acceptance_'+uuid.uuid4().hex[:10]
created=None
async def main():
    global created
    try:
        configurations=[]
        for container in ['k6-grafana','k6-prometheus']:
            data=json.loads(docker('inspect',container))[0]
            configurations.append(dict(name=container,restartPolicy=data['HostConfig']['RestartPolicy']['Name']))
        result('OPS-01','Inspect restart policies of running monitoring containers','PASS' if all(c['restartPolicy'] in ['always','unless-stopped','on-failure'] for c in configurations) else 'FAIL',dict(containers=configurations,limitation='Application services run natively here; no deployed application-container restart was tested.'))
        created=docker('run','-d','--name',name,'--label','bizconnect.acceptance.run='+RUN,'--restart','on-failure:3','-e','POSTGRES_HOST_AUTH_METHOD=trust','-e','POSTGRES_DB='+target,'pgvector/pgvector:pg18')
        for _ in range(40):
            ready=subprocess.run(['docker','exec',created,'pg_isready','-U','postgres','-d',target],capture_output=True).returncode==0
            if ready:break
            await asyncio.sleep(.5)
        if not ready:raise RuntimeError('Isolated PostgreSQL did not become ready')
        archive=PRIVATE/'community.snapshot.dump'
        source=await asyncpg.connect(database='community_event_db',**CFG['db'],command_timeout=90)
        try:
            async with source.transaction(isolation='repeatable_read',readonly=True):
                snapshot=await source.fetchval('select pg_export_snapshot()')
                tables=await source.fetch("select schemaname,tablename from pg_tables where schemaname not in ('pg_catalog','information_schema') order by schemaname,tablename")
                source_counts={}
                for t in tables:
                    identifier='"'+t['schemaname'].replace('"','""')+'"."'+t['tablename'].replace('"','""')+'"'
                    source_counts[t['schemaname']+'.'+t['tablename']]=await source.fetchval('select count(*) from '+identifier)
                sqlenv=dict(os.environ,PGPASSWORD=CFG['db']['password'])
                pgdump=Path(os.environ.get('PG_DUMP','C:/Program Files/PostgreSQL/18/bin/pg_dump.exe'))
                args=[str(pgdump),'-h',CFG['db']['host'],'-p',str(CFG['db']['port']),'-U',CFG['db']['user'],'-d','community_event_db','-Fc','--no-owner','--no-acl','--snapshot',snapshot,'--file',str(archive)]
                await asyncio.to_thread(command,args,env=sqlenv)
        finally:await source.close()
        digest=hashlib.sha256(archive.read_bytes()).hexdigest()
        result('OPS-03','Export a real application database using a consistent read-only snapshot','PASS',dict(database='community_event_db',tables=len(source_counts),bytes=archive.stat().st_size,sha256=digest,privateArchive='Not committed or included in public report'))
        docker('cp',str(archive),created+':/tmp/acceptance.dump')
        docker('exec',created,'pg_restore','-U','postgres','-d',target,'--exit-on-error','--single-transaction','--no-owner','--no-acl','/tmp/acceptance.dump')
        restored={}
        for key in source_counts:
            schema,table=key.split('.',1);identifier='"'+schema.replace('"','""')+'"."'+table.replace('"','""')+'"'
            restored[key]=int(docker('exec',created,'psql','-U','postgres','-d',target,'-At','-c','select count(*) from '+identifier))
        assert restored==source_counts,'Restored table row counts differ from exported source snapshot'
        (OUT/'restore-counts.json').write_text(json.dumps(dict(sourceSnapshot=source_counts,restored=restored),indent=2),encoding='utf-8')
        result('OPS-04','Restore the real backup into a new isolated database and compare every table count','PASS',dict(tablesCompared=len(restored),allCountsMatch=True,targetDatabase=target,container=name,limitation='Row counts only; indexes/constraints, file storage, privileges and cross-service consistency require additional comparison.'))
        # Restart behavior is measured separately by restart_recovery.py after final TCP
        # readiness, using unless-stopped and an internal process termination.
        result('OPS-05','Scheduled production database backup execution','BLOCKED',reason='No deployed backup scheduler is running on this machine; a one-shot dump does not prove a scheduled backup. deploy/backup/compose.yml is a prepared deployment only.')
    except Exception as e:result('OPS-ERROR','Backup/recovery harness execution','FAIL',reason=str(e)[:500])
    finally:
        if created:
            data=json.loads(docker('inspect',created))[0]
            if data['Config']['Labels'].get('bizconnect.acceptance.run')!=RUN:raise RuntimeError('Container ownership guard failed; refusing cleanup')
            docker('rm','-f','-v',created)
            (OUT/'isolated-cleanup.json').write_text(json.dumps(dict(container=name,removed=True,appDatabaseUnchanged=True)),encoding='utf-8')
asyncio.run(main())
