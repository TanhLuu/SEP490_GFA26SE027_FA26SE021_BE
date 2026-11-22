"""Disposable PostgreSQL for regression tests only; never touches an application database."""
from pathlib import Path
import json,subprocess,time,uuid,sys
ROOT=Path(__file__).resolve().parents[4];OUT=ROOT/'services/insights-audit-service/.artifacts/enum-status-20261027'
OUT.mkdir(parents=True,exist_ok=True);phase=sys.argv[1];statefile=OUT/(phase+'-server.json')
if not statefile.exists():
 name='bizconnect-enum-test-'+uuid.uuid4().hex[:10]
 subprocess.run(['docker','run','-d','--name',name,'--label','bizconnect.purpose=enum-regression','-e','POSTGRES_HOST_AUTH_METHOD=trust','-p','127.0.0.1::5432','pgvector/pgvector:pg18'],capture_output=True,check=True)
 for _ in range(50):
  if subprocess.run(['docker','exec',name,'pg_isready','-U','postgres'],capture_output=True).returncode==0:break
  time.sleep(.2)
 else:raise RuntimeError('Disposable PostgreSQL not ready')
 state={'container':name,'port':int(json.loads(subprocess.check_output(['docker','inspect',name]))[0]['NetworkSettings']['Ports']['5432/tcp'][0]['HostPort'])}
 subprocess.run(['docker','exec','-i',name,'psql','-U','postgres','-v','ON_ERROR_STOP=1'],input=b'CREATE ROLE enum_test_user LOGIN;',capture_output=True,check=True)
 statefile.write_text(json.dumps(state),encoding='utf8')
state=json.loads(statefile.read_text())
databases={'insights':'insights_audit_db','community':'communityevent_test_'+uuid.uuid4().hex}
for database in databases.values():
 subprocess.run(['docker','exec',state['container'],'createdb','-U','postgres','-O','enum_test_user',database],capture_output=True,check=True)
connections={key:f'Host=127.0.0.1;Port={state["port"]};Database={db};Username='+('postgres' if key=='community' else 'enum_test_user') for key,db in databases.items()}
(OUT/(phase+'-test-connections.json')).write_text(json.dumps(connections),encoding='utf8')
print('Prepared isolated before/after regression databases; application databases unchanged.')
