"""Explicitly authorized disposable PostgreSQL/RabbitMQ fixture. No application broker/database is changed."""
import argparse
import socket
import json
import os
from pathlib import Path
import secrets
import subprocess
import time
import uuid
import xml.etree.ElementTree as ET

ROOT=Path(__file__).resolve().parents[2]
OUT=ROOT/'.artifacts/codex-g4/n8-notification'
LABEL='codex-g4-notification-tests';created={}
phase='preflight'


def run(args,**kwargs):
    return subprocess.run(args,capture_output=True,text=True,encoding='utf8',errors='replace',**kwargs)


def execute(args,**kwargs):
    result=run(args,**kwargs)
    if result.returncode:raise RuntimeError('Isolated fixture operation failed; raw diagnostics withheld.')
    return result.stdout.strip()


def main():
    global phase,OUT
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--authorized',action='store_true')
    parser.add_argument('--output',type=Path,default=OUT)
    args=parser.parse_args()
    if not args.authorized:parser.error('Explicit user authorization is required.')
    OUT=args.output.resolve();OUT.mkdir(parents=True,exist_ok=True)
    previous_results=set(OUT.glob('*.trx'))
    with socket.socket() as listener:
        listener.bind(('127.0.0.1',0));broker_port=listener.getsockname()[1]
    identifier=uuid.uuid4().hex;postgres='bizconnect-g4-notification-postgres-'+identifier;broker='bizconnect-g4-notification-tests-'+identifier
    admin=secrets.token_hex(32);password=secrets.token_hex(32)
    roles={role:(role+'-tests',secrets.token_hex(32)) for role in ('company','community','notification')}
    master=secrets.token_hex(32)
    environment=dict(os.environ,POSTGRES_PASSWORD=admin,RABBITMQ_DEFAULT_USER='n8-admin',RABBITMQ_DEFAULT_PASS=master,RABBITMQ_DEFAULT_VHOST='bizconnect')
    image='rabbitmq:4.3.4-management'
    try:
        phase='start-postgres'
        created[postgres]=execute(['docker','run','--detach','--name',postgres,'--label','bizconnect.purpose='+LABEL,
            '--publish','127.0.0.1::5432','--env','POSTGRES_PASSWORD','postgres:18'],env=environment,timeout=120)
        phase='start-broker'
        created[broker]=execute(['docker','run','--detach','--name',broker,'--label','bizconnect.purpose='+LABEL,
            '--publish',f'127.0.0.1:{broker_port}:5672','--env','RABBITMQ_DEFAULT_USER','--env','RABBITMQ_DEFAULT_PASS','--env','RABBITMQ_DEFAULT_VHOST',image],env=environment,timeout=120)
        phase='ready-postgres'
        for _ in range(90):
            if run(['docker','exec',postgres,'pg_isready','--host','127.0.0.1','-U','postgres','--quiet']).returncode==0:break
            time.sleep(.5)
        else:raise RuntimeError('Isolated PostgreSQL not ready.')
        phase='provision-test-database'
        execute(['docker','exec','-i',postgres,'psql','-X','-U','postgres','-v','ON_ERROR_STOP=1'],
            input=f"CREATE ROLE notification_user LOGIN PASSWORD '{password}' NOSUPERUSER NOCREATEDB NOCREATEROLE;\nCREATE DATABASE notification_db_test OWNER notification_user;\n")
        phase='ready-broker'
        for _ in range(60):
            if run(['docker','exec',broker,'rabbitmq-diagnostics','-q','check_running'],timeout=20).returncode==0:break
            time.sleep(.5)
        else:raise RuntimeError('Isolated RabbitMQ not ready.')
        phase='provision-test-broker-users'
        for user,key in roles.values():
            execute(['docker','exec',broker,'rabbitmqctl','add_user',user,key],timeout=30)
            execute(['docker','exec',broker,'rabbitmqctl','set_permissions','-p','bizconnect',user,'.*','.*','.*'],timeout=30)
        pg_port=int(execute(['docker','port',postgres,'5432/tcp']).rsplit(':',1)[1])
        broker_port=int(execute(['docker','port',broker,'5672/tcp']).rsplit(':',1)[1])
        connection=f'Host=127.0.0.1;Port={pg_port};Database=notification_db_test;Username=notification_user;Password={password}'
        environment=dict(os.environ,NOTIFICATION_TEST_DB_CONNECTION=connection,N8_TEST_ISOLATED='true',N8_TEST_BROKER_CONTAINER=broker,N8_TEST_PORT=str(broker_port))
        for role,(user,key) in roles.items():
            environment['N8_TEST_'+role.upper()+'_USER']=user;environment['N8_TEST_'+role.upper()+'_PASSWORD']=key
        phase='dotnet-test'
        logs=[];exit_code=0
        for service,test_filter in [('notification','NotificationBrokerTests'),('company-membership','NotificationOutboxBrokerTests')]:
            project='BizConnect.Notification' if service=='notification' else 'BizConnect.CompanyMembership'
            test=run(['dotnet','test',f'services/{service}-service/tests/{project}.IntegrationTests','-c','Release',
                '--filter','FullyQualifiedName~'+test_filter,'--logger','trx','--results-directory',str(OUT),'-v','quiet'],env=environment,cwd=ROOT,timeout=360)
            exit_code=exit_code or test.returncode;logs.append(test.stdout+test.stderr)
        log='\n'.join(logs)
        for secret in [admin,password,master,*[x[1] for x in roles.values()]]:log=log.replace(secret,'[REDACTED]')
        (OUT/'runner.private.log').write_text(log,encoding='utf8')
        results=[]
        for path in set(OUT.glob('*.trx'))-previous_results:
            results.extend({'test':x.get('testName'),'outcome':x.get('outcome')} for x in ET.parse(path).getroot().findall('.//{*}UnitTestResult'))
        if not results:raise RuntimeError('No current test results were produced.')
        summary=dict(exit_code=exit_code,results=results,isolated_postgres=True,isolated_broker=True,application_services_changed=False)
        (OUT/'summary.json').write_text(json.dumps(summary,indent=2),encoding='utf8');print(json.dumps(summary));return exit_code
    finally:
        for name,container_id in reversed(list(created.items())):
            state=json.loads(execute(['docker','inspect',name]))[0]
            if state['Id']!=container_id or state['Config']['Labels'].get('bizconnect.purpose')!=LABEL:raise RuntimeError('Cleanup identity mismatch.')
            execute(['docker','rm','--force','--volumes',name],timeout=60)


if __name__=='__main__':
    try:raise SystemExit(main())
    except Exception:raise SystemExit('N8 isolated test stopped at '+phase+'; credentials/driver diagnostics withheld.') from None
