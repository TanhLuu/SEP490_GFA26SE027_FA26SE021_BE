"""Export an operator-authorized, private demo bundle. Source databases are read-only.

Requires Docker, Python 3.12 + cryptography, Windows user-secrets, stopped APIs.
No .env files are read. Never print subprocess stderr containing configuration/data.
"""
import argparse
import base64
import hashlib
import json
import os
from pathlib import Path
import re
import secrets
import stat
import subprocess
import tarfile
import uuid
import xml.etree.ElementTree as ET
import zipfile
from datetime import datetime, timedelta, timezone
from urllib.parse import urlsplit, urlunsplit

from cryptography import x509
from cryptography.hazmat.primitives import hashes, serialization
from cryptography.hazmat.primitives.asymmetric import rsa

ROOT = Path(__file__).resolve().parents[2]
HERE = Path(__file__).resolve().parent
NAMES = {'iam':'IAM', 'platform-tenant':'PlatformTenant', 'company-membership':'CompanyMembership',
         'community-event':'CommunityEvent', 'b2b-networking':'B2BNetworking', 'billing-payment':'BillingPayment',
         'notification':'Notification', 'insights-audit':'InsightsAudit', 'ai':'AI'}
DATABASES = [(n.replace('-', '_')+'_db', n.replace('-', '_')+'_user', n+'-service') for n in NAMES]
STORAGE = {'company-membership':('DocumentStorage:RootPath','.local/documents'),
           'platform-tenant':('PrivateFileStorage:RootPath','.local/private-files'),
           'community-event':('PrivateFileStorage:RootPath','.local/private-files'),
           'b2b-networking':('Messaging:AttachmentStoragePath','App_Data/PrivateMessageFiles'),
           'insights-audit':('Exports:Root',None)}


def run(args, data=None, output=None):
    result = subprocess.run(args, input=data, stdout=output or subprocess.PIPE, stderr=subprocess.PIPE)
    if result.returncode:
        # SQL stderr can contain rows/credentials; keep it private for diagnosis.
        raise RuntimeError('Command failed: '+args[0]+' (details suppressed)')
    return result.stdout


def query(container, db, sql):
    return run(['docker','exec','-i',container,'psql','-Xw','-U','postgres','-d',db,'-v','ON_ERROR_STOP=1','-At'],
               sql.encode()).decode().strip()


def prepare_seed_sql(container, dump):
    """Convert the frozen archive to a readable SQL seed, without opening a DB."""
    seed=dump.with_suffix('.sql'); temporary=seed.with_suffix('.sql.tmp')
    with temporary.open('wb') as output:
        run(['docker','exec','-i',container,'pg_restore','--no-owner','--no-acl','--file=-'],
            data=dump.read_bytes(),output=output)
    temporary.replace(seed); seed.chmod(0o600)
    return seed


def qi(s):
    return '"'+s.replace('"','""')+'"'


def literal(s):
    return "'"+str(s).replace("'","''")+"'"


def digest(file):
    with file.open('rb') as stream:
        return hashlib.file_digest(stream,'sha256').hexdigest()


def write(file,text):
    file.write_text(text,encoding='utf-8',newline='\n')


def flat(value, prefix=''):
    if isinstance(value, (dict,list)):
        pairs=value.items() if isinstance(value,dict) else enumerate(value)
        return {k:v for key,item in pairs for k,v in flat(item,(prefix+':'+str(key)).strip(':')).items()}
    return {prefix:'' if value is None else str(value).lower() if isinstance(value,bool) else str(value)}


def settings(name):
    api=ROOT/'services'/f'{name}-service'/'src'/f'BizConnect.{NAMES[name]}.API'
    config={}
    for file in [api/'appsettings.json', api/'appsettings.Development.json']:
        config.update(flat(json.loads(file.read_text(encoding='utf-8-sig'))))
    ident=re.search(r'<UserSecretsId>(.*?)</UserSecretsId>',next(api.glob('*.csproj')).read_text()).group(1)
    file=Path(os.environ['APPDATA'])/'Microsoft/UserSecrets'/ident/'secrets.json'
    config.update(flat(json.loads(file.read_text(encoding='utf-8-sig'))))
    return api,config


def inventory(container, db):
    metadata=json.loads(query(container,db,"""SELECT coalesce(json_agg(x ORDER BY schema,name),'[]') FROM (
      SELECT n.nspname schema,c.relname name,c.relrowsecurity rls,c.relforcerowsecurity forced,
             pg_get_userbyid(c.relowner) owner FROM pg_class c JOIN pg_namespace n ON n.oid=c.relnamespace
      WHERE c.relkind='r' AND n.nspname NOT IN ('information_schema','bizconnect_snapshot') AND n.nspname !~ '^pg_'
      AND NOT EXISTS(SELECT 1 FROM pg_depend d WHERE d.classid='pg_class'::regclass AND d.objid=c.oid AND d.deptype='e')) x"""))
    expressions=[]
    for t in metadata:
        table=qi(t['schema'])+'.'+qi(t['name'])
        expressions.append(f"SELECT {literal(table)} tab,count(*) rows,md5(coalesce(string_agg(md5(to_jsonb(t)::text),'' ORDER BY md5(to_jsonb(t)::text)),'')) hash FROM {table} t")
    # Small UNION batches avoid pathological planner cost with hundreds of tenant tables.
    sql='\n'.join('SELECT jsonb_agg(x) FROM ('+' UNION ALL '.join(expressions[i:i+48])+') x;' for i in range(0,len(expressions),48))
    rows=[row for line in query(container,db,sql).splitlines() for row in json.loads(line)] if expressions else []
    rows={r['tab']:r for r in rows}
    for t in metadata:
        r=rows[qi(t['schema'])+'.'+qi(t['name'])]
        t.update(rows=r['rows'],hash=r['hash'])
    return metadata


def safe_files(root):
    if not root.exists(): return []
    for parent in [root,*root.parents]:
        if parent.is_symlink() or getattr(parent.stat(),'st_file_attributes',0)&stat.FILE_ATTRIBUTE_REPARSE_POINT:
            raise RuntimeError('Storage contains a reparse point')
    result=[]
    for p in sorted(root.rglob('*')):
        if p.is_symlink() or getattr(p.stat(),'st_file_attributes',0)&stat.FILE_ATTRIBUTE_REPARSE_POINT:
            raise RuntimeError('Storage contains a reparse point')
        if p.is_file():
            relative=p.relative_to(root).as_posix()
            if not re.fullmatch(r'[A-Za-z0-9_./-]+',relative) or '..' in relative.split('/'):
                raise RuntimeError('Unsafe asset name')
            result.append((p,relative))
    return result


def archive_assets(root, target):
    files=safe_files(root)
    with tarfile.open(target,'w:gz') as archive:
        for p,relative in files:
            entry=archive.gettarinfo(str(p),relative)
            entry.uid=entry.gid=1654; entry.uname=entry.gname='app'; entry.mode=0o600
            with p.open('rb') as stream: archive.addfile(entry,stream)
    return {relative:digest(p) for p,relative in files}


def verify_references(container,db,storage,inventory_rows,allow_missing=False):
    all_columns=json.loads(query(container,db,"""SELECT coalesce(json_agg(x),'[]') FROM (
       SELECT table_schema s,table_name t,column_name c FROM information_schema.columns
       WHERE table_schema NOT IN ('information_schema','bizconnect_snapshot') AND table_schema !~ '^pg_'
       ) x"""))
    columns=[c for c in all_columns if c['c'].lower().endswith('object_key') or c['c']=='ObjectKey']
    selects=[]
    for c in columns:
        table=qi(c['s'])+'.'+qi(c['t']); column=qi(c['c'])
        all_cols=[x['c'] for x in all_columns if x['s']==c['s'] and x['t']==c['t']]
        checksum=('ChecksumSha256' if 'ChecksumSha256' in all_cols else 'checksum_sha256' if 'checksum_sha256' in all_cols
                  else c['c'].replace('_object_key','_checksum') if c['c'].endswith('_object_key') and c['c'].replace('_object_key','_checksum') in all_cols else None)
        selects.append(f'SELECT {column} key,{qi(checksum) if checksum else "NULL::text"} checksum FROM {table} WHERE {column} IS NOT NULL')
    pairs=json.loads(query(container,db,'SELECT coalesce(json_agg(x),\'[]\') FROM ('+' UNION ALL '.join(selects)+') x')) if selects else []
    missing=[]
    for pair in pairs:
        # A company logo reference carries its checksum: "{file}#{sha256}".
        key,_,embedded=pair['key'].partition('#')
        file=key+'.bin' if db=='b2b_networking_db' else key
        pair['checksum']=pair['checksum'] or embedded
        if file not in inventory_rows:
            missing.append(file)
            if not allow_missing: raise RuntimeError('Missing referenced asset in '+db+' (object key suppressed)')
            continue
        if pair['checksum'] and inventory_rows[file]!=pair['checksum'].strip().lower(): raise RuntimeError('Asset checksum mismatch: '+db)
    return len(pairs),sorted(set(missing))


def write_env(file, config):
    # Single-quoted dotenv values preserve literal dollars and multiline PEMs.
    lines=[]
    for k,v in sorted(config.items()):
        lines.append(k.replace(':','__')+"='"+str(v).replace("'", "\\'")+"'")
    write(file,'\n'.join(lines)+'\n')


def make_certificates(bundle):
    key=rsa.generate_private_key(public_exponent=65537,key_size=2048)
    now=datetime.now(timezone.utc)
    subject=x509.Name([x509.NameAttribute(x509.NameOID.COMMON_NAME,'BizConnect private demo CA')])
    ca=(x509.CertificateBuilder().subject_name(subject).issuer_name(subject).public_key(key.public_key())
        .serial_number(x509.random_serial_number()).not_valid_before(now-timedelta(days=1)).not_valid_after(now+timedelta(days=3650))
        .add_extension(x509.BasicConstraints(ca=True,path_length=0),True).sign(key,hashes.SHA256()))
    folder=bundle/'keys'; folder.mkdir()
    (folder/'demo-ca.pem').write_bytes(ca.public_bytes(serialization.Encoding.PEM))
    server_key=rsa.generate_private_key(public_exponent=65537,key_size=2048)
    dns=[x509.DNSName(n+'-service') for n in NAMES]+[x509.DNSName('ai-demo-tls'),x509.DNSName('localhost')]
    cert=(x509.CertificateBuilder().subject_name(x509.Name([x509.NameAttribute(x509.NameOID.COMMON_NAME,'BizConnect demo services')]))
          .issuer_name(subject).public_key(server_key.public_key()).serial_number(x509.random_serial_number())
          .not_valid_before(now-timedelta(days=1)).not_valid_after(now+timedelta(days=3650))
          .add_extension(x509.SubjectAlternativeName(dns),False)
          .add_extension(x509.BasicConstraints(ca=False,path_length=None),True)
          .add_extension(x509.ExtendedKeyUsage([x509.oid.ExtendedKeyUsageOID.SERVER_AUTH]),False).sign(key,hashes.SHA256()))
    from cryptography.hazmat.primitives.serialization import pkcs12
    password=secrets.token_hex(24)
    (folder/'services.pfx').write_bytes(pkcs12.serialize_key_and_certificates(b'demo',server_key,cert,[ca],serialization.BestAvailableEncryption(password.encode())))
    (folder/'services.crt').write_bytes(cert.public_bytes(serialization.Encoding.PEM))
    (folder/'services.key').write_bytes(server_key.private_bytes(serialization.Encoding.PEM,serialization.PrivateFormat.PKCS8,serialization.NoEncryption()))
    return password


def portable_config(bundle,configs,cert_password,infrastructure=None):
    infra=infrastructure or {}
    passwords={db:infra.get(db.removesuffix('_db').upper()+'_DB_PASSWORD',secrets.token_hex(24)) for db,_,_ in DATABASES}
    admin=infra.get('POSTGRES_PASSWORD',secrets.token_hex(24)); broker=infra.get('RABBITMQ_DEFAULT_PASS',secrets.token_hex(24))
    cache=infra.get('REDIS_CACHE_PASSWORD',secrets.token_hex(24)); control=infra.get('REDIS_CONTROL_PASSWORD',secrets.token_hex(24))
    compose={'POSTGRES_PASSWORD':admin,'RABBITMQ_DEFAULT_USER':'demo_operator','RABBITMQ_DEFAULT_PASS':broker,
             'REDIS_CACHE_PASSWORD':cache,'REDIS_CONTROL_PASSWORD':control,'AI_BOOTSTRAP_LOCAL_MODELS':'false'}
    for db in passwords: compose[db.removesuffix('_db').upper()+'_DB_PASSWORD']=passwords[db]
    write_env(bundle/'compose.env',compose)
    ports={5100:'iam',5101:'iam',5200:'platform-tenant',5201:'platform-tenant',5300:'company-membership',5301:'company-membership',
           5400:'community-event',5401:'community-event',5500:'b2b-networking',5501:'b2b-networking',5600:'billing-payment',5601:'billing-payment',
           5700:'notification',5701:'notification',5800:'insights-audit',5801:'insights-audit',5900:'ai',5901:'ai'}
    runtime=['services:']; broker_users={'demo_operator':broker}; broker_vhosts={'bizconnect'}
    for _,source in configs.values():
        username=source.get('RabbitMQ:UserName'); password=source.get('RabbitMQ:Password')
        if username and password:
            if username in broker_users and broker_users[username]!=password: raise RuntimeError('Conflicting broker user credentials')
            broker_users[username]=password; broker_vhosts.add(source.get('RabbitMQ:VirtualHost') or 'bizconnect')
    for name,(api,source) in configs.items():
        cfg=source.copy(); db=name.replace('-','_')+'_db'; owner=name.replace('-','_')+'_user'
        cfg['ConnectionStrings:DefaultConnection']=f'Host=postgres;Port=5432;Database={db};Username={owner};Password={passwords[db]}'
        cfg['ConnectionStrings:DatabaseAdmin']=f'Host=postgres;Port=5432;Database={db};Username=postgres;Password={admin}'
        for k,v in list(cfg.items()):
            if (k.endswith('KeyPath') or k.endswith('PrivateKeyPath') or k.endswith('PublicKeyPath')) and v:
                p=Path(v); dest=f'{name}-{k.replace(":","-")}.pem'
                if not p.is_file(): raise RuntimeError('Missing signing key: '+name)
                (bundle/'keys'/dest).write_bytes(p.read_bytes()); cfg[k]='/run/demo-keys/files/'+dest
            if ('BaseUrl' in k or 'Authority' in k) and not any(x in k for x in ['Issuer','Web','Return','Cancel']):
                parsed=urlsplit(v if '://' in v else 'https://'+v)
                if parsed.hostname in ['localhost','127.0.0.1'] and parsed.port in ports:
                    target=ports[parsed.port]; host=target+'-service'; port=8443; scheme='https'
                    if target=='ai': port=5900 if 'Grpc' in k else 8080; scheme='http'
                    if k=='PlatformIntegration:AiBaseUrl': host='ai-demo-tls'; port=8443; scheme='https'
                    cfg[k]=(f'{host}:{port}' if 'Authority' in k else urlunsplit((scheme,f'{host}:{port}',parsed.path or '/',parsed.query,parsed.fragment)))
        cfg.update({'ASPNETCORE_ENVIRONMENT':'Development','DOTNET_ENVIRONMENT':'Development','HttpsRedirection:Enabled':'false',
                    'Kestrel:Endpoints:Http:Url':'http://0.0.0.0:8080','Kestrel:Endpoints:Http:Protocols':'Http1',
                    'Kestrel:Endpoints:Https:Url':'https://0.0.0.0:8443','Kestrel:Endpoints:Https:Protocols':'Http1AndHttp2',
                    'Kestrel:Endpoints:Https:Certificate:Path':'/run/demo-keys/files/services.pfx',
                    'Kestrel:Endpoints:Https:Certificate:Password':cert_password,'SSL_CERT_FILE':'/run/demo-keys/files/demo-ca.pem',
                    'DevelopmentSeed:Enabled':'false','BootstrapSuperAdmin:Enabled':'false','ReferenceSeed:Enabled':'false',
                    'IntegrationRetention:Enabled':'false',
                    'Redis:Cache:Connection':f'redis-cache:6379,password={cache}',
                    'Redis:Control:Connection':f'redis-control:6379,password={control}',
                    'Observability:Enabled':'true','Observability:MetricsEndpoint':'http://prometheus:9090/api/v1/otlp/v1/metrics',
                    'Observability:AllowDevelopmentHttp':'true'})
        for k in list(cfg):
            if k.startswith('Redis:') and k.endswith(('Connection','ConnectionString')):
                cfg[k]=f'redis-{"cache" if ":Cache:" in k else "control"}:6379,password={cache if ":Cache:" in k else control}'
        cfg['RabbitMQ:HostName']='rabbitmq'
        cfg['RabbitMQ:Port']='5672'; cfg['RabbitMQ:TlsEnabled']='false'
        if name in STORAGE: cfg[STORAGE[name][0]]='/app/demo-data/files'
        if name=='notification':
            cfg['Push:Fcm:Enabled']='false'; cfg['Push:Fcm:CredentialsPath']=''
            cfg['Push:Fcm:DataProtectionKeysPath']='/app/demo-push-keys/files'
        write_env(bundle/(name+'-service.env'),cfg)
        runtime += [f'  {name}-service:', '    environment: !override {}',
                    f'    env_file: ./demo-snapshot/bundle/{name}-service.env']
    ai={}
    environment=Path(os.environ['LOCALAPPDATA'])/'BizConnect/DevelopmentInfrastructure/ai.environment.json'
    if environment.exists(): ai.update(json.loads(environment.read_text(encoding='utf-8-sig')))
    ring=[]
    for name,prefix in [('platform-tenant','AiServiceAuthentication'),('company-membership','AiServiceAuthentication'),
                        ('insights-audit','OwnerSync'),('b2b-networking','AiServiceAuthentication')]:
        cfg=configs[name][1]; pem=cfg.get(prefix+':PrivateKeyPem')
        if not pem: pem=Path(cfg[prefix+':PrivateKeyPath']).read_text()
        key=serialization.load_pem_private_key(pem.encode(),None); file=f'ai-{name}-public.pem'
        (bundle/'keys'/file).write_bytes(key.public_key().public_bytes(serialization.Encoding.PEM,serialization.PublicFormat.SubjectPublicKeyInfo))
        ring.append({'kid':cfg[prefix+':KeyId'],'public_key_path':'/run/demo-keys/files/'+file})
        ai[{'platform-tenant':'AI_PLATFORM_ENTITLEMENT_KEY_ID','company-membership':'AI_COMPANY_CONTEXT_KEY_ID',
            'insights-audit':'AI_INSIGHTS_ENGAGEMENT_KEY_ID','b2b-networking':'AI_B2B_MATCHING_KEY_ID'}[name]]=cfg[prefix+':KeyId']
    platform=configs['platform-tenant'][1]; prefix='PlatformServiceCredentials'
    pem=platform.get(prefix+':PrivateKeyPem') or Path(platform[prefix+':PrivateKeyPath']).read_text()
    key=serialization.load_pem_private_key(pem.encode(),None)
    (bundle/'keys'/'ai-platform-storage.pem').write_bytes(key.public_key().public_bytes(serialization.Encoding.PEM,serialization.PublicFormat.SubjectPublicKeyInfo))
    ai.update({'AI_ENVIRONMENT':'Development','ConnectionStrings__DefaultConnection':f'postgresql+asyncpg://ai_user:{passwords["ai_db"]}@postgres:5432/ai_db',
               'ConnectionStrings__DatabaseAdmin':f'postgresql+asyncpg://postgres:{admin}@postgres:5432/ai_db',
               'AI_IAM_TRUSTED_KEYS_JSON':json.dumps(ring),'AI_IAM_ISSUER':configs['company-membership'][1]['AiServiceAuthentication:Issuer'],
               'AI_IAM_AUDIENCE':'ai-service','AI_ALLOWED_SERVICE_SUBJECTS':','.join(n+'-service' for n in ['platform-tenant','company-membership','insights-audit','b2b-networking']),
               'AI_PLATFORM_STORAGE_ISSUER':platform[prefix+':Issuer'],'AI_PLATFORM_STORAGE_KEY_ID':platform[prefix+':KeyId'],
               'AI_PLATFORM_STORAGE_PUBLIC_KEY_PATH':'/run/demo-keys/files/ai-platform-storage.pem',
               'AI_LOCAL_OLLAMA_URL':'http://ollama:11434','AI_GRPC_ENABLED':'true','AI_GRPC_PORT':'5900',
               'AI_GRPC_ALLOW_DEVELOPMENT_HTTP':'true','Database__AutoMigrate':'false','DevelopmentSeed__Enabled':'false',
               'AI_BOOTSTRAP_LOCAL_MODELS':'false'})
    write_env(bundle/'ai-service.env',ai)
    runtime += ['  ai-service:', '    environment: !override {}','    env_file: ./demo-snapshot/bundle/ai-service.env',
                '  ai-model-catalog-init:','    environment: !override {}','    env_file: ./demo-snapshot/bundle/ai-service.env']
    environments={
      'postgres':{'POSTGRES_USER':'postgres','POSTGRES_DB':'postgres','POSTGRES_PASSWORD':admin,
                  **{db.removesuffix('_db').upper()+'_DB_PASSWORD':pwd for db,pwd in passwords.items()}},
      'demo-restore':{'PGHOST':'postgres','PGPORT':'5432','PGPASSWORD':admin},
      'rabbitmq':{'RABBITMQ_DEFAULT_USER':'demo_operator','RABBITMQ_DEFAULT_PASS':broker,'RABBITMQ_DEFAULT_VHOST':'bizconnect',
                  'RABBITMQ_CONFIG_FILE':'/run/demo-broker/files/rabbitmq'},
      'redis-cache':{'REDIS_PASSWORD':cache,'REDIS_MEMORY':'256mb'},
      'redis-control':{'REDIS_PASSWORD':control,'REDIS_MEMORY':'128mb'}}
    for service,env in environments.items():
        write_env(bundle/(service+'.env'),env)
        runtime += ['  '+service+':','    environment: !override {}','    env_file: ./demo-snapshot/bundle/'+service+'.env']
    write(bundle/'runtime.compose.yml','\n'.join(runtime)+'\n')
    broker_folder=bundle/'broker'; broker_folder.mkdir(exist_ok=True)
    existing_users={}
    if (broker_folder/'definitions.json').exists():
        existing_users={u['name']:u for u in json.loads((broker_folder/'definitions.json').read_text())['users']}
    users=[]
    for username,password in broker_users.items():
        salt=secrets.token_bytes(4)
        if username in existing_users:
            old=base64.b64decode(existing_users[username]['password_hash'])
            if old[4:]==hashlib.sha256(old[:4]+password.encode()).digest(): salt=old[:4]
        users.append({'name':username,'password_hash':base64.b64encode(salt+hashlib.sha256(salt+password.encode()).digest()).decode(),
          'hashing_algorithm':'rabbit_password_hashing_sha256','tags':['administrator'] if username=='demo_operator' else []})
    definitions={'users':users,'vhosts':[{'name':v} for v in sorted(broker_vhosts)],
      'permissions':[{'user':u,'vhost':v,'configure':'.*','write':'.*','read':'.*'} for u in broker_users for v in sorted(broker_vhosts)]}
    write(broker_folder/'definitions.json',json.dumps(definitions))
    write(broker_folder/'rabbitmq.conf','definitions.import_backend = local_filesystem\ndefinitions.local.path = /run/demo-broker/files/definitions.json\n')


def ai_relocation(container,bundle):
    models=json.loads(query(container,'ai_db',"""SELECT coalesce(json_agg(x),'[]') FROM (
      SELECT m.id model,p.id provider,m.provider_model_name name,m.model_kind kind,p.base_url endpoint
      FROM public.ai_models m JOIN public.ai_providers p ON p.id=m.provider_id) x"""))
    updates=[]; local_models=set(); relocation=[]
    for model in models:
        parsed=urlsplit(model['endpoint'])
        if parsed.hostname not in ['localhost','127.0.0.1']: continue
        if parsed.port!=11434: raise RuntimeError('Unrecognized local AI endpoint')
        endpoint=urlunsplit(('http','ollama:11434',parsed.path,parsed.query,parsed.fragment)).rstrip('/')
        def identity(ep):
            return hashlib.sha256(json.dumps({'model':model['model'],'provider':model['provider'],'name':model['name'],
                    'endpoint':ep,'adapter':'OPENAI_COMPATIBLE'},sort_keys=True).encode()).hexdigest()
        old,new=identity(model['endpoint'].rstrip('/')),identity(endpoint)
        relocation.append({'endpoint_before':model['endpoint'],'endpoint_after':endpoint,
                           'identity_before':old,'identity_after':new,'kind':model['kind']})
        updates.append(f"UPDATE public.ai_providers SET base_url={literal(endpoint)} WHERE id={literal(model['provider'])}::uuid;")
        if model['kind']=='EMBEDDING':
            updates.append(f"""DO $rekey$ DECLARE r record; BEGIN FOR r IN SELECT table_schema,table_name FROM information_schema.columns
               WHERE column_name='model_identity' AND table_schema !~ '^pg_' LOOP
               EXECUTE format('UPDATE %I.%I SET model_identity=$1 WHERE model_identity=$2',r.table_schema,r.table_name) USING {literal(new)},{literal(old)};
               END LOOP; END $rekey$;""")
        local_models.add(model['name'])
    if any(not re.fullmatch(r'[A-Za-z0-9_.:/-]+',m) for m in local_models): raise RuntimeError('Invalid model name')
    write(bundle/'ai-relocation.sql','\n'.join(updates)+'\n')
    write(bundle/'pull-models.sh','#!/bin/sh\nset -eu\n'+''.join(f'ollama pull {m}\n' for m in sorted(local_models)))
    return sorted(local_models),relocation


def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--container',required=True); parser.add_argument('--output',type=Path,default=HERE/'bundle')
    parser.add_argument('--allow-missing-assets',action='store_true',help='Preserve explicitly accepted preexisting missing references in manifest')
    args=parser.parse_args(); bundle=args.output.resolve()
    if bundle.exists(): raise RuntimeError('Output already exists; choose a new private export directory')
    # Refuse accidental unignored exports inside the working tree.
    if bundle.is_relative_to(ROOT):
        run(['git','check-ignore',str(bundle/'manifest.json')])
    config={n:settings(n) for n in NAMES if n!='ai'}
    writers=query(args.container,'postgres',"""SELECT count(*) FROM pg_stat_activity WHERE datname IN
       ('iam_db','platform_tenant_db','company_membership_db','community_event_db','b2b_networking_db','billing_payment_db','notification_db','insights_audit_db','ai_db')
       AND backend_type='client backend' AND usename <> 'postgres'""")
    if writers!='0': raise RuntimeError('Stop source APIs/writers before exporting')
    bundle.mkdir(parents=True,mode=0o700); (bundle/'databases').mkdir(); (bundle/'assets').mkdir()
    manifest={'format':1,'seed_format':'SQL','snapshot_id':str(uuid.uuid4()),'created_utc':datetime.now(timezone.utc).isoformat(),
              'databases':{},'assets':{},'normalizations':['SMTP configuration status preserved; FCM disabled',
              'Integration retention disabled; private demo broker users provisioned','AI local endpoint and vector identities relocated']}
    cert_password=make_certificates(bundle); portable_config(bundle,config,cert_password)
    for db,owner,service in DATABASES:
        before=inventory(args.container,db)
        target=bundle/'databases'/(db+'.dump')
        with target.open('wb') as output:
            run(['docker','exec',args.container,'pg_dump','-w','-U','postgres','-d',db,'-Fc','--no-owner','--no-acl','--exclude-schema=bizconnect_snapshot'],output=output)
        after=inventory(args.container,db)
        if before!=after: raise RuntimeError('Source changed during export: '+db)
        seed=prepare_seed_sql(args.container,target)
        manifest['databases'][db]={'owner':owner,'service':service,'tables':before,'sha256':digest(target),
                                  'seed_sql':{'file':seed.relative_to(bundle).as_posix(),'sha256':digest(seed)}}
        print(db+': '+str(len(before))+' tables, '+str(sum(x['rows'] for x in before))+' rows',flush=True)
    for name,(key,default) in STORAGE.items():
        api,cfg=config[name]
        source=Path(cfg[key]) if cfg.get(key) else (api/default if default else Path(os.environ['LOCALAPPDATA'])/'BizConnect/InsightsExports')
        files=archive_assets(source,bundle/'assets'/(name+'.tar.gz'))
        referenced,missing=verify_references(args.container,name.replace('-','_')+'_db',source,files,args.allow_missing_assets)
        manifest['assets'][name]={'files':files,'referenced':referenced,'missing':missing}
        print(name+': '+str(len(files))+' files, '+str(referenced)+' references, '+str(len(missing))+' preexisting missing',flush=True)
    push=Path(config['notification'][1]['Push:Fcm:DataProtectionKeysPath'])
    for p,_ in safe_files(push):
        if p.suffix=='.xml' and any('encryptedSecret' in node.tag for node in ET.parse(p).iter()):
            raise RuntimeError('DPAPI-protected push key needs portable export before snapshot')
    manifest['assets']['push-keys']={'files':archive_assets(push,bundle/'assets/push-keys.tar.gz')}
    manifest['local_models'],manifest['ai_relocations']=ai_relocation(args.container,bundle)
    manifest['assets']['runtime-keys']={'files':archive_assets(bundle/'keys',bundle/'assets/runtime-keys.tar.gz')}
    manifest['assets']['rabbitmq-config']={'files':archive_assets(bundle/'broker',bundle/'assets/rabbitmq-config.tar.gz')}
    # Cross-database exports require stopped writers; compare the entire source again.
    for db,_,_ in DATABASES:
        if inventory(args.container,db)!=manifest['databases'][db]['tables']: raise RuntimeError('Source changed: '+db)
    write(bundle/'snapshot.id',manifest['snapshot_id']+'\n')
    write(bundle/'format','1\n')
    write(bundle/'manifest.json',json.dumps(manifest,indent=2)+'\n')
    checks=[(digest(p),p.relative_to(bundle).as_posix()) for p in sorted(bundle.rglob('*')) if p.is_file()]
    write(bundle/'checksums.sha256',''.join(f'{h}  {name}\n' for h,name in checks))
    for p in bundle.rglob('*'):
        if p.is_file(): p.chmod(0o600)
    archive=bundle.parent/(bundle.name+'.zip')
    if archive.exists(): raise RuntimeError('Transfer archive already exists')
    with zipfile.ZipFile(archive,'w',zipfile.ZIP_DEFLATED) as output:
        for p in sorted(bundle.rglob('*')):
            if p.is_file(): output.write(p,'bundle/'+p.relative_to(bundle).as_posix())
    print('Private bundle and transfer archive ready (never commit them).')


if __name__=='__main__':
    try: main()
    except Exception as error:
        # Avoid tracebacks containing local configuration material.
        print('Export failed: '+(str(error) if isinstance(error,RuntimeError) else type(error).__name__))
        raise SystemExit(1)
