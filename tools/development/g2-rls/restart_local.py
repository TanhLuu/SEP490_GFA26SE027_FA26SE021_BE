"""Restart only the named local API after build and recorded approval; preserve launch-profile ports."""
import argparse
import json
import os
from pathlib import Path
import subprocess
import time
from urllib.request import ProxyHandler, build_opener

ROOT = Path(__file__).resolve().parents[3]
SERVICES = {'billing-payment': 'BillingPayment', 'notification': 'Notification', 'insights-audit': 'InsightsAudit',
    'iam': 'IAM', 'platform-tenant': 'PlatformTenant', 'gateway': 'Gateway'}


def main(service, configuration='Release'):
    name = SERVICES[service]
    project = ROOT / ('gateway/src/BizConnect.Gateway' if service == 'gateway' else f'services/{service}-service/src/BizConnect.{name}.API')
    assembly = f'BizConnect.{name}' + ('' if service == 'gateway' else '.API')
    checkpoint = ROOT / f'.artifacts/codex-g2/role-{service}-result.json'
    if service != 'gateway' and not checkpoint.exists(): raise RuntimeError('Approved migration result required before restart.')
    binary = project / f'bin/{configuration}/net8.0/{assembly}.dll'
    if not binary.exists(): raise RuntimeError('Release build required before restart.')
    settings = json.loads((project / 'Properties/launchSettings.json').read_text(encoding='utf8'))
    urls = settings['profiles']['https']['applicationUrl']
    if service == 'gateway': urls = urls.replace('http://localhost:5001', 'http://0.0.0.0:5001')
    ports = [int(url.rsplit(':', 1)[1]) for url in urls.split(';')]
    script = '$ports=@(' + ','.join(map(str, ports)) + '); $rows=@(Get-NetTCPConnection -State Listen -ErrorAction SilentlyContinue | Where-Object LocalPort -in $ports | ForEach-Object { $p=Get-CimInstance Win32_Process -Filter ("ProcessId="+$_.OwningProcess); [pscustomobject]@{Pid=$p.ProcessId;Name=$p.Name;Command=$p.CommandLine} }); ConvertTo-Json -InputObject $rows -Compress'
    result = subprocess.run(['powershell', '-NoProfile', '-Command', script], capture_output=True, text=True)
    if result.returncode: raise RuntimeError('Could not inspect listener identity.')
    owners = json.loads(result.stdout or '[]'); pids = set()
    for owner in owners:
        if assembly.lower() not in ((owner.get('Name') or '') + ' ' + (owner.get('Command') or '')).lower():
            raise RuntimeError('Listener identity mismatch; no process stopped.')
        pids.add(owner['Pid'])
    output = ROOT / '.artifacts/codex-g2/runtime'; output.mkdir(parents=True, exist_ok=True)
    state = {'service': service, 'ports': ports, 'old_processes': sorted(pids), 'status': 'RESTARTING'}
    (output / f'{service}-state.json').write_text(json.dumps(state, indent=2))
    for pid in pids:
        killed = subprocess.run(['taskkill', '/PID', str(pid), '/T', '/F'], capture_output=True)
        if killed.returncode: raise RuntimeError('Unable to stop verified service process.')
    time.sleep(1)
    environment = dict(os.environ, ASPNETCORE_ENVIRONMENT='Development', DOTNET_ENVIRONMENT='Development')
    for key in list(environment):
        if key.lower() in ('connectionstrings__defaultconnection', 'connectionstrings:defaultconnection'):
            del environment[key]
    redis = Path(os.environ['LOCALAPPDATA']) / 'BizConnect/DevelopmentInfrastructure/redis.environment.json'
    if redis.exists():
        environment.update({k: str(v) for k, v in json.loads(redis.read_text(encoding='utf-8-sig')).items() if k.startswith('Redis__')})
    if service in ('gateway', 'iam', 'notification'): environment['Redis__Cache__Enabled'] = 'false'
    with (output / f'{service}.private.log').open('ab') as log:
        process = subprocess.Popen(['dotnet', str(binary), '--urls', urls], cwd=project, env=environment,
            stdin=subprocess.DEVNULL, stdout=log, stderr=log, creationflags=subprocess.CREATE_NO_WINDOW)
    state['new_process'] = process.pid
    http = next(url for url in urls.split(';') if url.startswith('http://')).replace('localhost', '127.0.0.1').replace('0.0.0.0', '127.0.0.1')
    opener = build_opener(ProxyHandler({}))
    for _ in range(45):
        if process.poll() is not None: break
        try:
            with opener.open(http + '/health/ready', timeout=2) as response:
                if response.status == 200:
                    state['status'] = 'READY'; break
        except OSError: pass
        time.sleep(1)
    (output / f'{service}-state.json').write_text(json.dumps(state, indent=2))
    if state['status'] != 'READY': raise RuntimeError('Restart did not reach readiness; inspect private log.')
    if checkpoint.exists():
        value = json.loads(checkpoint.read_text()); value['restarted'] = True; value['ready'] = True
        checkpoint.write_text(json.dumps(value, indent=2))
    print(json.dumps({'service': service, 'ports': ports, 'ready': True}))


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__); parser.add_argument('--service', choices=SERVICES, required=True)
    parser.add_argument('--configuration', choices=('Debug', 'Release'), default='Release')
    parser.add_argument('--approved-runtime', action='store_true'); args = parser.parse_args()
    if not args.approved_runtime: parser.error('Explicit runtime update authorization required.')
    try: main(args.service, args.configuration)
    except Exception: raise SystemExit('Local service restart stopped; no command line, credential or raw log printed.') from None
