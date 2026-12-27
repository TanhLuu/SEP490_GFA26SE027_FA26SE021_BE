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
# Set by compose.server.yml from deploy/server.conf; `run` points the public links at that domain at start-up.
RUNTIME_KEYS={'BIZCONNECT_PUBLIC_URL','BIZCONNECT_DOMAIN'}
# Set by compose.server.yml at start-up, so they need no new bundle.
REDIS_KEYS={'Redis__Control__Enabled','Redis__AllowInsecure'}
ADDRESS_KEYS={f'ForwardedHeaders__KnownNetworks__{index}' for index in range(3)}
SERVER_KEYS={'rabbitmq':{'RABBITMQ_SERVER_ADDITIONAL_ERL_ARGS'},
             'gateway':ADDRESS_KEYS|{'RateLimiting__Enabled','Cloudflare__EntryPort'},
             'iam-service':REDIS_KEYS|ADDRESS_KEYS|{'Redis__Sessions__Enabled'},
             'platform-tenant-service':ADDRESS_KEYS,
             'insights-audit-service':ADDRESS_KEYS,
             'company-membership-service':REDIS_KEYS|{'Redis__Cache__Enabled'},
             'community-event-service':REDIS_KEYS|{'Redis__Cache__Enabled'}}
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


def write_config(target,local,server):
    # Server mode disables the single gateway profile. Both slots must still use
    # the exact public gateway environment from the local Compose definition.
    slots=('gateway-blue','gateway-green')
    if 'gateway' not in server and all(name in server for name in slots):
        if server[slots[0]]!=server[slots[1]]: raise RuntimeError('Gateway slot environments differ')
        server={**server,'gateway':server[slots[0]]}
    for name in sorted(set(local)|set(server)):
        # The optional load-test job targets a slot in server mode; it has no
        # private bundle environment and reads K6_BASE_URL from Compose directly.
        if name == 'k6': continue
        # Server-only services (web, traefik) take no configuration from the bundle.
        if name in WRAPPED or name not in local: continue
        flags=SERVER_KEYS.get(name,set())
        if local[name]=={key:value for key,value in server.get(name,{}).items() if key not in flags}: continue
        raise RuntimeError(name+' needs the bundle environment; add it to WRAPPED and compose.server.yml')
    for name in WRAPPED:
        env=local[name]
        flags=SERVER_KEYS.get(name,set())
        if set(server.get(name,{}))-set(env)-RUNTIME_KEYS-flags: raise RuntimeError(name+' has server-only variables')
        folder=target/name; folder.mkdir(parents=True)
        (folder/'env').write_bytes(b''.join((k+'='+env[k]).encode()+b'\0' for k in sorted(env)))
        shutil.copyfile(HERE/'run',folder/'run')
        if name in SHELL_ENV:
            if any(not re.fullmatch(r'[A-Za-z_][A-Za-z0-9_]*',k) for k in env): raise RuntimeError(name+' key is not shell-safe')
            (folder/'env.sh').write_text(''.join(f"export {k}='"+env[k].replace("'","'\\''")+"'\n" for k in sorted(env)),newline='\n')


def content_hash(stage):
    """Hash only files actually copied into the image, without logging private config."""
    digest=hashlib.sha256()
    for file in sorted(stage.rglob('*')):
        if not file.is_file(): continue
        name=file.relative_to(stage).as_posix().encode()
        digest.update(len(name).to_bytes(8,'big'))
        digest.update(name)
        digest.update(file.stat().st_size.to_bytes(8,'big'))
        with file.open('rb') as stream:
            digest.update(hashlib.file_digest(stream,'sha256').digest())
    return digest.hexdigest()


def existing_content(image):
    result=subprocess.run(['docker','manifest','inspect',image],capture_output=True,text=True,check=False)
    if result.returncode == 0: return True
    error=(result.stderr+'\n'+result.stdout).lower()
    if any(message in error for message in ('manifest unknown','manifest_unknown','no such manifest','not found')):
        return False
    # Auth/network failure is not evidence that the content is missing.
    raise RuntimeError('Cannot check demo-data content in registry; verify registry access before retrying')


def publish_stage(stage,image,tags,*,push=False,force=False):
    content_image=image+':inputs-'+content_hash(stage)
    if push and not force and existing_content(content_image):
        command=['docker','buildx','imagetools','create','--prefer-index=false']
        command += [x for tag in tags for x in ('--tag',tag)]
        if subprocess.run(command+[content_image]).returncode:
            raise RuntimeError('Cannot update demo-data tags from existing content')
        print('Demo-data content unchanged; reused published image without building')
        return False
    build_tags=list(dict.fromkeys(tags+[content_image]))
    build=['docker','build','--pull']+[x for tag in build_tags for x in ('-t',tag)]+[str(stage)]
    if subprocess.run(build).returncode: raise RuntimeError('docker build failed')
    if push:
        for tag in build_tags:
            if subprocess.run(['docker','push',tag]).returncode: raise RuntimeError('docker push failed for '+tag)
    return True


def main():
    parser=argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument('--push',action='store_true',help='push the image to GHCR (needs docker login ghcr.io)')
    parser.add_argument('--force',action='store_true',help='rebuild even when identical content is already published')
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
        for name in ['restore.sh','guard.sql','ownership.sql','repair_legacy_data.sh']: shutil.copyfile(HERE/name,stage/'demo'/name)
        write_config(stage/'config',local,server)
        (stage/'Dockerfile').write_text(DOCKERFILE,newline='\n')
        publish_stage(stage,image,tags,push=args.push,force=args.force)
    print('Demo-data image ready: '+', '.join(tags)+(' (pushed)' if args.push else ' (local only; add --push to publish)'))


if __name__=='__main__':
    try: main()
    except RuntimeError as error:
        print('Demo-data image failed: '+str(error))
        raise SystemExit(1)
