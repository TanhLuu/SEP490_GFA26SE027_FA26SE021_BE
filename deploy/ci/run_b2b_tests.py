"""Run B2B tests against authorized disposable PostgreSQL and Redis containers.

Creates no database on application servers. The B2B fixture creates/drops its
own generated databases on this isolated server. Requires --authorized.
"""
import argparse
from datetime import datetime,timezone
import json
import os
from pathlib import Path
import secrets
import socket
import subprocess
import tempfile
import time
from xml.etree import ElementTree as ET

ROOT=Path(__file__).resolve().parents[2]
LABEL='codex-g1-b2b-tests'


def run(args,**kwargs):
    return subprocess.run(args,capture_output=True,text=True,encoding='utf8',errors='replace',**kwargs)


def free_port():
    with socket.socket() as port_socket:
        port_socket.bind(('127.0.0.1',0))
        return port_socket.getsockname()[1]


def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--authorized',action='store_true')
    parser.add_argument('--output',type=Path,default=ROOT/'.artifacts/codex-g1/b2b-postgres')
    args=parser.parse_args()
    if not args.authorized:parser.error('Explicit user authorization is required.')
    args.output.mkdir(parents=True,exist_ok=True)
    previous_results=set(args.output.glob('*.trx'))
    name='bizconnect-g1-b2b-tests-'+datetime.now(timezone.utc).strftime('%Y%m%d%H%M%S')
    if run(['docker','inspect',name]).returncode==0:raise RuntimeError('Existing container will not be modified.')
    admin=secrets.token_hex(32);password=secrets.token_hex(32)
    port=free_port();redis_port=free_port();redis_password=secrets.token_hex(32)
    redis_name=name+'-redis'
    if run(['docker','inspect',redis_name]).returncode==0:raise RuntimeError('Existing Redis container will not be modified.')
    created={}
    temporary=tempfile.TemporaryDirectory(prefix='bizconnect-g1-secrets-')
    try:
        env_file=Path(temporary.name)/'postgres.env'
        env_file.write_text('POSTGRES_PASSWORD='+admin+'\n',encoding='utf8');env_file.chmod(0o600)
        started=run(['docker','run','--detach','--name',name,'--label','bizconnect.purpose='+LABEL,
            '--publish',f'127.0.0.1:{port}:5432','--env-file',str(env_file),'postgres:18'],timeout=300)
        if started.returncode:raise RuntimeError('Disposable test container did not start; raw diagnostics withheld.')
        created[name]=started.stdout.strip()
        redis_config=Path(temporary.name)/'redis.conf'
        redis_config.write_text('bind 0.0.0.0\nprotected-mode yes\nport 6379\nsave ""\nappendonly no\nrequirepass '+redis_password+'\n',encoding='utf8')
        redis_config.chmod(0o644)
        started=run(['docker','run','--detach','--name',redis_name,'--label','bizconnect.purpose='+LABEL,
            '--publish',f'127.0.0.1:{redis_port}:6379','--read-only','--cap-drop=ALL','--security-opt=no-new-privileges:true',
            '--user','999:999','--mount','type=bind,source='+str(redis_config.resolve())+',target=/usr/local/etc/redis/test.conf,readonly',
            '--entrypoint','redis-server','redis:8.2-alpine','/usr/local/etc/redis/test.conf'],timeout=300)
        if started.returncode:raise RuntimeError('Isolated Redis test container did not start.')
        created[redis_name]=started.stdout.strip()
        for _ in range(60):
            if run(['docker','exec',name,'pg_isready','--host','127.0.0.1','-U','postgres','--quiet']).returncode==0:break
            time.sleep(1)
        else:raise RuntimeError('Disposable PostgreSQL readiness timed out.')
        provision=run(['docker','exec','-i',name,'psql','-X','-U','postgres','-v','ON_ERROR_STOP=1'],
            input="CREATE ROLE b2b_g1_test LOGIN PASSWORD '"+password+"' NOSUPERUSER CREATEDB NOCREATEROLE;\n")
        if provision.returncode:raise RuntimeError('Cannot provision isolated test role.')
        connection=f'Host=127.0.0.1;Port={port};Database=postgres;Username=b2b_g1_test;Password={password}'
        redis_env=Path(temporary.name)/'redis.env'
        redis_env.write_text(f'REDIS_CONTROL_PORT={redis_port}\nREDIS_CONTROL_PASSWORD={redis_password}\n',encoding='utf8');redis_env.chmod(0o600)
        env=dict(os.environ,B2B_POSTGRES_TEST_ADMIN=connection,BIZCONNECT_REDIS_TEST_ENV=str(redis_env.resolve()))
        print('Running B2B tests on isolated authorized PostgreSQL and Redis containers.',flush=True)
        tests=run(['dotnet','test','services/b2b-networking-service/BizConnect.B2BNetworking.sln',
            '--configuration','Release','--logger','trx','--results-directory',str(args.output.resolve()),'-v','minimal'],
            cwd=ROOT,env=env,timeout=600)
        log=(tests.stdout+tests.stderr).replace(connection,'[REDACTED_CONNECTION]')
        for secret in (admin,password,redis_password):log=log.replace(secret,'[REDACTED]')
        (args.output/'runner.private.log').write_text(log,encoding='utf8')
        ns={'t':'http://microsoft.com/schemas/VisualStudio/TeamTest/2010'};results=[]
        for path in set(args.output.glob('*.trx'))-previous_results:
            for result in ET.parse(path).getroot().findall('.//t:UnitTestResult',ns):
                results.append({'test':result.get('testName'),'outcome':result.get('outcome')})
        if not results:raise RuntimeError('No current test results were produced; previous runs cannot count as a pass.')
        summary={'exit_code':tests.returncode,'total':len(results),'passed':sum(x['outcome']=='Passed' for x in results),
            'failed':sum(x['outcome']=='Failed' for x in results),'not_executed':sum(x['outcome']=='NotExecuted' for x in results),
            'failed_tests':[x['test'] for x in results if x['outcome']=='Failed'],
            'isolated_postgres':True,'isolated_redis':True,'application_databases_used':False}
        (args.output/'summary.json').write_text(json.dumps(summary,indent=2),encoding='utf8')
        print(json.dumps(summary,ensure_ascii=False),flush=True)
        return tests.returncode
    finally:
        failures=[]
        for created_name,container_id in reversed(list(created.items())):
            found=run(['docker','inspect',created_name])
            if found.returncode==0:
                state=json.loads(found.stdout)[0]
                if state['Id']==container_id and state.get('Config',{}).get('Labels',{}).get('bizconnect.purpose')==LABEL:
                    removed=run(['docker','rm','--force','--volumes',created_name],timeout=60)
                    if removed.returncode:failures.append('Authorized test container cleanup failed.')
                else:failures.append('Test cleanup identity mismatch; container preserved.')
        temporary.cleanup()
        if failures:raise RuntimeError(' '.join(failures))


if __name__=='__main__':
    try:raise SystemExit(main())
    except (OSError,RuntimeError,ValueError,subprocess.TimeoutExpired):
        raise SystemExit('Isolated B2B test run stopped; no credentials or connection strings logged.') from None
