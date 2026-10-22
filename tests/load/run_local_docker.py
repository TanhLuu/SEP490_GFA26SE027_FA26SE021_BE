"""Run authorized local k6 baselines with credentials only in an ephemeral env file.

Runtime JSON outside Git: email, password, tenantId. No response/token/secret output.
"""
import argparse
import json
from pathlib import Path
import subprocess
import tempfile

ROOT = Path(__file__).resolve().parents[2]


def main(runtime, vus, duration, output):
    settings = json.loads(runtime.read_text(encoding='utf8'))
    if not settings.get('email') or not settings.get('password'):
        raise RuntimeError('Explicit test account required.')
    output = output.resolve(); output.mkdir(parents=True, exist_ok=True)
    fixture = output / 'fixture.local.json'
    fixture.write_text(json.dumps({'testOnly': True, 'tenantId': settings['tenantId']}))
    report = output / f'summary-{vus}vu.json'
    if report.exists(): raise RuntimeError('Existing load evidence preserved; choose another output directory.')
    values = dict(BIZCONNECT_ENVIRONMENT='Development', LOAD_DOCKER='1', LOAD_BASE_URL='http://host.docker.internal:5001',
        LOAD_EMAIL=settings['email'], LOAD_PASSWORD=settings['password'], LOAD_FIXTURE_FILE='/fixture/fixture.local.json',
        LOAD_VUS=str(vus), LOAD_DURATION=duration, LOAD_REPORT=f'/results/{report.name}', LOAD_VERIFICATION_KIND='APPLICATION',
        LOAD_PAYMENT='0', LOAD_AI='0', LOAD_MATCHING_AI='0')
    if any('\n' in str(value) or '\r' in str(value) for value in values.values()): raise RuntimeError('Invalid environment value.')
    with tempfile.TemporaryDirectory(prefix='bizconnect-k6-') as temporary:
        envfile = Path(temporary) / 'runtime.env'
        envfile.write_text('\n'.join(k + '=' + str(v) for k, v in values.items()) + '\n', encoding='utf8'); envfile.chmod(0o600)
        result = subprocess.run(['docker', 'run', '--rm', '--add-host', 'host.docker.internal:host-gateway',
            '--env-file', str(envfile), '--mount', f'type=bind,source={ROOT / "tests/load"},target=/scripts,readonly',
            '--mount', f'type=bind,source={fixture},target=/fixture/fixture.local.json,readonly',
            '--mount', f'type=bind,source={output},target=/results',
            'grafana/k6:2.3.0', 'run', '--quiet', '/scripts/business.js'], capture_output=True, text=True, encoding='utf8', errors='replace', timeout=300)
    # k6 script prints no request/response; redact supplied credentials defensively.
    log = result.stdout + result.stderr
    for key in ('email', 'password'): log = log.replace(settings[key], '[REDACTED]')
    (output / f'runner-{vus}vu.private.log').write_text(log, encoding='utf8')
    if not report.exists(): raise RuntimeError('No application load report produced; inspect private startup log.')
    summary = json.loads(report.read_text()); metrics = summary['metrics']
    printed = {'vus': vus, 'duration': duration, 'exit_code': result.returncode, 'read_only_business_requests': True,
        'payment_measured': False, 'ai_measured': False, 'metrics': {name: value.get('values', {}) for name, value in metrics.items()}}
    print(json.dumps(printed))
    return result.returncode


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__); parser.add_argument('--authorized', action='store_true')
    parser.add_argument('--runtime', required=True, type=Path); parser.add_argument('--vus', required=True, type=int, choices=(1, 5))
    parser.add_argument('--duration', choices=('30s', '2m'), default='2m'); parser.add_argument('--output', type=Path, required=True); args = parser.parse_args()
    if not args.authorized: parser.error('User permission for local k6 containers required.')
    try: raise SystemExit(main(args.runtime, args.vus, args.duration, args.output))
    except Exception: raise SystemExit('Local load run stopped; no secret or raw HTTP response printed.') from None
