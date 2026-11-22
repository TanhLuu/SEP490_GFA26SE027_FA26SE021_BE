"""Observe unless-stopped after terminating a healthy isolated PostgreSQL process."""
import json,os,subprocess,time,uuid
from pathlib import Path
HERE=Path(__file__).resolve().parent;RUN=os.environ.get('ACCEPTANCE_RUN_ID','acceptance-20261120-system');OUT=HERE/'results'/RUN
def docker(*args):return subprocess.run(['docker',*args],check=True,capture_output=True,text=True,timeout=30).stdout.strip()
name='bizconnect-restart-acceptance-'+uuid.uuid4().hex[:8];container=None
try:
    container=docker('run','-d','--name',name,'--label','bizconnect.acceptance.run='+RUN,'--restart','unless-stopped','-e','POSTGRES_HOST_AUTH_METHOD=trust','pgvector/pgvector:pg18')
    for _ in range(40):
        if subprocess.run(['docker','exec',container,'pg_isready','-h','127.0.0.1','-U','postgres'],capture_output=True).returncode==0:break
        time.sleep(.5)
    # The entrypoint initialization server is Unix-socket-only; wait for final TCP readiness.
    # Docker also requires a successful startup window before enabling restart monitoring.
    time.sleep(12)
    before=json.loads(docker('inspect',container))[0]['RestartCount']
    # Terminate the PostgreSQL process internally so Docker's restart policy stays active.
    trigger=subprocess.run(['docker','exec','-u','postgres',container,'sh','-c','pg_ctl -D "$PGDATA" stop -m immediate'],capture_output=True,text=True,timeout=15)
    recovered=False
    for _ in range(35):
        state=json.loads(docker('inspect',container))[0]
        if state['State']['Running'] and state['RestartCount']>before:
            recovered=subprocess.run(['docker','exec',container,'pg_isready','-h','127.0.0.1','-U','postgres'],capture_output=True).returncode==0
            if recovered:break
        time.sleep(1)
    result=dict(id='OPS-02',category='operations',description='Automatic restart after an isolated PostgreSQL process terminates',status='PASS' if recovered else 'FAIL',evidence=dict(restartPolicy='unless-stopped',restartCountBefore=before,restartCountAfter=state['RestartCount'],healthy=recovered,scope='Disposable PostgreSQL container only',trigger='pg_ctl stop -m immediate after final TCP startup and 12-second monitoring window',triggerExitCode=trigger.returncode,triggerStderr=trigger.stderr[-500:],supersedes='Earlier on-failure experiments do not prove a policy defect: PostgreSQL may exit with zero on an immediate shutdown. This run tests unless-stopped explicitly.'))
    (OUT/'restart-recovery.json').write_text(json.dumps(dict(runId=RUN,category='operations',tests=[result]),indent=2),encoding='utf-8');print(result['status'],'OPS-02')
finally:
    if container:
        data=json.loads(docker('inspect',container))[0]
        assert data['Config']['Labels'].get('bizconnect.acceptance.run')==RUN
        docker('rm','-f','-v',container)
