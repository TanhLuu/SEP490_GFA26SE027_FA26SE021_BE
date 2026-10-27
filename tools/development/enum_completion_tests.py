"""Run regression tests on disposable, loopback-only PostgreSQL/Redis, never application DBs."""
from pathlib import Path
import json, os, re, subprocess, sys, time, uuid

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / '.artifacts/enum-completion-20261027'
OUT.mkdir(parents=True, exist_ok=True)
STATE = OUT / 'test-environment.json'
EF = Path('E:/Project/SEP490/outputs/schema-cleanup-20261026/tools/dotnet-ef.exe')

def command(args, **kwargs):
    return subprocess.run(args, capture_output=True, check=True, **kwargs)

def setup():
    if STATE.exists():
        state = json.loads(STATE.read_text())
        for name, port in [('postgres', 5432), ('redis', 6379)]:
            data = json.loads(command(['docker', 'inspect', state[name]['container']]).stdout)[0]
            if data['Config']['Labels'].get('bizconnect.purpose') != 'enum-completion-test':
                raise RuntimeError('Refusing an unowned test container')
            if not data['State']['Running']:
                raise RuntimeError('Disposable test container is stopped')
            state[name]['port'] = int(data['NetworkSettings']['Ports'][f'{port}/tcp'][0]['HostPort'])
        STATE.write_text(json.dumps(state), encoding='utf8')
        return state
    tag = uuid.uuid4().hex[:10]
    state = {}
    for name, image, port in [('postgres', 'pgvector/pgvector:pg18', 5432), ('redis', 'redis:8.2-alpine', 6379)]:
        container = f'bizconnect-enum-completion-{name}-{tag}'
        args = ['docker', 'run', '-d', '--name', container, '--label', 'bizconnect.purpose=enum-completion-test', '-p', f'127.0.0.1::{port}']
        if name == 'postgres': args += ['-e', 'POSTGRES_HOST_AUTH_METHOD=trust']
        command(args + [image])
        data = json.loads(command(['docker', 'inspect', container]).stdout)[0]
        state[name] = {'container': container, 'port': int(data['NetworkSettings']['Ports'][f'{port}/tcp'][0]['HostPort'])}
    STATE.write_text(json.dumps(state), encoding='utf8')
    for _ in range(80):
        if subprocess.run(['docker','exec',state['postgres']['container'],'pg_isready','-U','postgres'],capture_output=True).returncode == 0: break
        time.sleep(.2)
    else: raise RuntimeError('Disposable PostgreSQL not ready')
    role_dbs = {'iam_test_user':['iam_db'], 'platform_test_user':['platform_tenant_db_test'], 'company_test_user':['company_membership_db'],
                'notification_user':['notification_db_test'], 'enum_test_user':['insights_audit_db']}
    sql = ''
    for role, dbs in role_dbs.items():
        sql += f'CREATE ROLE {role} LOGIN;\n'
        for db in dbs: sql += f'CREATE DATABASE {db} OWNER {role};\n'
    sql += 'CREATE DATABASE ai_test OWNER postgres;\n'
    ai_root=ROOT/'services/ai-service/tests'
    names={"entitlement_projection","entitlement_ordering","entitlement_gate","entitlement_usage"}
    for file in ai_root.glob('*.py'):
        names.update(re.findall(r'(?:test_)?database_url\([\"\x27]([a-z0-9_]+)',file.read_text(encoding='utf8')))
    for name in names: sql += f'CREATE DATABASE ai_test_{name} OWNER postgres;\n'
    command(['docker','exec','-i',state['postgres']['container'],'psql','-Xq','-U','postgres','-v','ON_ERROR_STOP=1'],input=sql.encode())
    return state

def environment(service):
    s=setup(); env=dict(os.environ)
    env['Redis__ConnectionString']=f'127.0.0.1:{s["redis"]["port"]}'
    env['IntegrationRetention__Enabled']='false'
    db,role={'iam':('iam_db','iam_test_user'),'billing':('postgres','postgres'),'community':('communityevent_test_'+uuid.uuid4().hex,'postgres'),'b2b':('postgres','postgres'),'platform':('platform_tenant_db_test','platform_test_user'),'company':('company_membership_db','company_test_user'),
             'notification':('notification_db_test','notification_user'),'insights':('insights_audit_db','enum_test_user')}.get(service,('ai_test','postgres'))
    conn=f'Host=127.0.0.1;Port={s["postgres"]["port"]};Database={db};Username={role};Search Path=public'
    env['ConnectionStrings__DefaultConnection']=conn
    if service=='community':
        command(['docker','exec',s['postgres']['container'],'createdb','-U','postgres',db])
        env['COMMUNITYEVENT_POSTGRES_TEST_CONNECTION']=conn
    if service=='b2b': env['B2B_POSTGRES_TEST_ADMIN']=conn
    if service=='iam':env['IAM_TEST_DB_CONNECTION']=conn
    if service=='company':
        env['BIZCONNECT_LOCAL_PACKAGE_TEST_CONNECTION']=conn
        env['BIZCONNECT_TEST_ISOLATED']='true'
    if service=='notification': env['NOTIFICATION_TEST_DB_CONNECTION']=conn
    if service=='insights': env['INSIGHTS_TEST_DB_CONNECTION']=conn
    env['AI_TEST_ISOLATED_DB']='true'
    env['AI_TEST_DB_CONNECTION']=f'postgresql+asyncpg://postgres@127.0.0.1:{s["postgres"]["port"]}/ai_test'
    if service=='ai': env['ConnectionStrings__DefaultConnection']=env['AI_TEST_DB_CONNECTION']
    return env

def run(service,phase):
    env=environment(service)
    name={'platform':'platform-tenant-service','company':'company-membership-service','notification':'notification-service','insights':'insights-audit-service','ai':'ai-service','community':'community-event-service','b2b':'b2b-networking-service','iam':'iam-service','billing':'billing-payment-service'}[service]
    cwd=ROOT/'services'/name
    path=OUT/f'{phase}-{service}';path.mkdir(exist_ok=True)
    if service=='ai':
        args=[str(cwd/'.venv/Scripts/python.exe'),'-m','pytest','-q','--junitxml='+str(path/'tests.xml')]
    else:
        if service=='company':
            project='src/BizConnect.CompanyMembership.Infrastructure'
            with (path/'migration.log').open('w',encoding='utf8') as f:
                result=subprocess.run([str(EF),'database','update','--project',project,'--startup-project','src/BizConnect.CompanyMembership.API','--context','CompanyMembershipDbContext','--configuration','Release'],cwd=cwd,env=env,stdout=f,stderr=subprocess.STDOUT)
            if result.returncode: raise RuntimeError('Disposable Company migration failed; see migration.log')
        sln=next(cwd.glob('*.sln'))
        args=['dotnet','test',sln.name,'-c','Release','--no-restore','-m:1','--logger','trx','--results-directory',str(path)]
    with (path/'test.log').open('w',encoding='utf8') as f:
        result=subprocess.run(args,cwd=cwd,env=env,stdout=f,stderr=subprocess.STDOUT)
    print(f'{service}: exit={result.returncode}; log={path / "test.log"}')
    sys.exit(result.returncode)

if __name__=='__main__':
    if sys.argv[1]=='setup': setup();print('Disposable PostgreSQL/Redis prepared; application databases unchanged.')
    else: run(sys.argv[1],sys.argv[2])
