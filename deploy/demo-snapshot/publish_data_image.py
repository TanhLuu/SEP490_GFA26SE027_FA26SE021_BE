"""Build the private demo-data image used by the root compose.yml; --push publishes it to GHCR.

The image holds the snapshot bundle, the restore scripts and the environment every service
receives from the build-from-source entry point (compose.build.yml), so a server started from
the repository gets the same data and configuration as this machine. Keep the GHCR package private.
CI runs it from .github/workflows/demo-data-image.yml with the bundle attached to the demo-snapshot release.
"""
import argparse
import hashlib
import json
import os
from pathlib import Path
import re
import shutil
import subprocess
import tempfile

ROOT=Path(__file__).resolve().parents[2]
HERE=Path(__file__).resolve().parent
BUNDLE=HERE/'bundle'
# Services whose environment comes from the private bundle; compose.server.yml starts them through `run`.
WRAPPED=['postgres','rabbitmq','redis-cache','redis-control','demo-restore','iam-service','platform-tenant-service',
         'company-membership-service','community-event-service','b2b-networking-service','billing-payment-service',
         'notification-service','insights-audit-service','ai-service','ai-model-catalog-init']
SHELL_ENV={'redis-cache','redis-control'}   # Alpine images without bash read env.sh instead.
# Public links that must follow the deployed domain (deploy/server.conf); identifiers such as JWT issuers stay.
PUBLIC_URL_KEYS={'PayOS__ReturnUrl','PayOS__CancelUrl','PayOS__WebhookUrl','NotificationEmail__WebBaseUrl',
                 'NotificationMembership__WebOrigin'}
DOMAIN_KEYS={'PayOS__TenantBaseDomains__0'}
DOCKERFILE='FROM pgvector/pgvector:pg18\nCOPY snapshot /snapshot\nCOPY demo /opt/demo\nCOPY config /config\n'


def verify_bundle():
    for line in (BUNDLE/'checksums.sha256').read_text().splitlines():
        expected,name=line.split('  ',1); file=BUNDLE/name
        if not file.resolve().is_relative_to(BUNDLE.resolve()): raise RuntimeError('Unsafe bundle path')
        with file.open('rb') as f:
            if hashlib.file_digest(f,'sha256').hexdigest()!=expected: raise RuntimeError('Bundle checksum mismatch')


def environments(compose_file):
    raw=subprocess.run(['docker','compose','-f',compose_file,'config','--format','json'],cwd=ROOT,
                       capture_output=True,check=False)
    if raw.returncode: raise RuntimeError('docker compose config failed for '+compose_file)
    services=json.loads(raw.stdout)['services']
    return {name:{k:v.replace('$$','$') for k,v in (s.get('environment') or {}).items() if v is not None}
            for name,s in services.items()}


def server_setting(name):
    if os.environ.get(name): return os.environ[name]
    for line in (ROOT/'deploy/server.conf').read_text().splitlines():
        if line.startswith(name+'='): return line.split('=',1)[1].strip()
    raise RuntimeError('Missing '+name+' in deploy/server.conf')


def for_domain(env,public_url,domain):
    """Point the public links of the source machine at the deployed domain; other values stay identical."""
    if not public_url: return env
    out=dict(env)
    for k in PUBLIC_URL_KEYS & set(env): out[k]=re.sub(r'^https?://[^/]+',public_url,env[k])
    for k in DOMAIN_KEYS & set(env): out[k]=domain
    return out


def write_config(target,local,server,public_url='',domain=''):
    for name in sorted(set(local)|set(server)):
        # Server-only services (web, traefik) take no configuration from the bundle.
        if name in WRAPPED or name not in local or local[name]==server.get(name,{}): continue
        raise RuntimeError(name+' needs the bundle environment; add it to WRAPPED and compose.server.yml')
    for name in WRAPPED:
        env=for_domain(local[name],public_url,domain)
        if set(server.get(name,{}))-set(env): raise RuntimeError(name+' has server-only variables')
        folder=target/name; folder.mkdir(parents=True)
        (folder/'env').write_bytes(b''.join((k+'='+v).encode()+b'\0' for k,v in env.items()))
        shutil.copyfile(HERE/'run',folder/'run')
        if name in SHELL_ENV:
            if any(not re.fullmatch(r'[A-Za-z_][A-Za-z0-9_]*',k) for k in env): raise RuntimeError(name+' key is not shell-safe')
            (folder/'env.sh').write_text(''.join(f"export {k}='"+v.replace("'","'\\''")+"'\n" for k,v in env.items()),newline='\n')


def main():
    parser=argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument('--push',action='store_true',help='push the image to GHCR (needs docker login ghcr.io)')
    args=parser.parse_args()
    verify_bundle()
    local,server=environments('compose.build.yml'),environments('compose.yml')
    image=server_setting('BIZCONNECT_REGISTRY')+'/bizconnect-demo-data'
    snapshot=re.sub(r'[^A-Za-z0-9_.-]','-',(BUNDLE/'snapshot.id').read_text().strip())[:120]
    tags=[image+':'+server_setting('BIZCONNECT_DEMO_DATA_TAG'),image+':snapshot-'+snapshot]
    with tempfile.TemporaryDirectory() as tmp:
        stage=Path(tmp)
        shutil.copytree(BUNDLE,stage/'snapshot')
        (stage/'demo').mkdir()
        for name in ['restore.sh','guard.sql','ownership.sql']: shutil.copyfile(HERE/name,stage/'demo'/name)
        domain=server_setting('BIZCONNECT_DOMAIN')
        public_url=server_setting('BIZCONNECT_PUBLIC_URL').rstrip('/') if domain!='localhost' else ''
        write_config(stage/'config',local,server,public_url,domain)
        (stage/'Dockerfile').write_text(DOCKERFILE,newline='\n')
        build=['docker','build','--pull']+[x for tag in tags for x in ('-t',tag)]+[str(stage)]
        if subprocess.run(build).returncode: raise RuntimeError('docker build failed')
    if args.push:
        for tag in tags:
            if subprocess.run(['docker','push',tag]).returncode: raise RuntimeError('docker push failed for '+tag)
    print('Demo-data image ready: '+', '.join(tags)+(' (pushed)' if args.push else ' (local only; add --push to publish)'))


if __name__=='__main__':
    try: main()
    except RuntimeError as error:
        print('Demo-data image failed: '+str(error))
        raise SystemExit(1)
