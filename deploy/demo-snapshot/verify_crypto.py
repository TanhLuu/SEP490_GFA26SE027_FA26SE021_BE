"""Decrypt restored encrypted fields with exported keys; print counts only."""
import argparse
import base64
import hashlib
import importlib.util
import json
from pathlib import Path
import subprocess
import tarfile
from cryptography.hazmat.primitives.ciphers.aead import AESGCM

HERE=Path(__file__).resolve().parent
s=importlib.util.spec_from_file_location('ex',HERE/'export.py'); ex=importlib.util.module_from_spec(s); s.loader.exec_module(ex)


def check(container,folder):
    results={}; names={'iam':[('account','phone','iam.account.phone')],
      'platform-tenant':[('association_registrations',c,'platform.registration.'+c) for c in ['contact_email','contact_phone','representative_email']]
        +[('tenant_profiles',c,'platform.tenant.'+c) for c in ['contact_email','contact_phone']]
        +[('tenant_change_requests','proposed_'+c,'platform.tenant.'+c) for c in ['contact_email','contact_phone']]
        +[('tenant_profile_changes',c,'platform.tenant.profile_change') for c in ['old_value','new_value']],
      'company-membership':[('Company',c,'company.'+c) for c in ['tax_id','email','phone']]
        +[('CompanyVerificationCase','proposed_'+c,'company.'+c) for c in ['tax_id','email','phone']]}
    bundle=HERE/'bundle'
    resolved=json.loads(ex.run(['docker','compose','--env-file',str(bundle/'compose.env'),'--project-directory',str(ex.ROOT/'deploy'),
        '-f',str(ex.ROOT/'deploy/docker-compose.yml'),'-f',str(HERE/'compose.yml'),'-f',str(bundle/'runtime.compose.yml'),'config','--format','json']))
    configs={n:{k.replace('__',':'):v for k,v in resolved['services'][n+'-service']['environment'].items()} for n in ex.NAMES if n!='ai'}
    for name,mapping in names.items():
        db=name.replace('-','_')+'_db'; cfg=configs[name]; count=0
        for table,column,purpose in mapping:
            rows=json.loads(ex.query(container,db,f"SELECT coalesce(json_agg({ex.qi(column)}),'[]') FROM public.{ex.qi(table)} WHERE {ex.qi(column)} LIKE 'pd1:%'"))
            for value in rows:
                _,version,payload=value.split(':'); raw=base64.urlsafe_b64decode(payload+'='*((4-len(payload)%4)%4))
                key=base64.b64decode(cfg['PersonalData:Keys:'+version]); aad=('bizconnect.personal-data.v1\n'+purpose+'\n'+version).encode()
                AESGCM(key).decrypt(raw[:12],raw[12:],aad); count+=1
        results[name+'_personal_data']=count
    def envelopes(db,table,idcol,versioncol,col,section,purpose,extra=None):
        cfg=configs[db.removesuffix('_db').replace('_','-')]
        extra_sql=','+ex.qi(extra)+'::text extra' if extra else ''
        sql=f"SELECT coalesce(json_agg(x),'[]') FROM (SELECT {ex.qi(idcol)}::text id,{ex.qi(versioncol)} version,encode({ex.qi(col)},'base64') payload{extra_sql} FROM public.{ex.qi(table)} WHERE octet_length({ex.qi(col)}) > 0) x"
        rows=json.loads(ex.query(container,db,sql))
        for row in rows:
            raw=base64.b64decode(row['payload']); key=base64.b64decode(cfg[section+':Keys:'+row['version']])
            aad=(purpose.format(id=row['id'],version=row['version'],extra=row.get('extra'))).encode()
            AESGCM(key).decrypt(raw[1:13],raw[29:]+raw[13:29],aad)
        return len(rows)
    results['mfa']=envelopes('iam_db','mfa_factor','factor_id','encryption_key_version','secret_ciphertext','MfaEncryption','BizConnect:IAM:MFA:{id}:{extra}','account_id')
    results['smtp']=envelopes('notification_db','email_configuration','email_configuration_id','credential_key_version','credential_ciphertext','CredentialEncryption','Notification.SmtpCredential|{id}|{version}')
    results['billing']=envelopes('billing_payment_db','PayoutAccount','payout_account_id','credential_key_version','credential_ciphertext','CredentialEncryption','Billing.Payout|{id}|{version}')
    results['billing_empty_demo_bindings']=int(ex.query(container,'billing_payment_db','SELECT count(*) FROM public."PayoutAccount" WHERE octet_length(credential_ciphertext)=0'))
    tables=json.loads(ex.query(container,'notification_db',"SELECT json_agg(table_schema) FROM information_schema.tables WHERE table_name='device_token' AND table_type='BASE TABLE'"))
    tokens=[]
    for schema in tables:
        tokens+=json.loads(ex.query(container,'notification_db',f"SELECT coalesce(json_agg(json_build_object('Ciphertext',encode(token_ciphertext,'base64'),'Hash',encode(token_hash,'hex'))),'[]') FROM {ex.qi(schema)}.device_token"))
    (folder/'push-tokens.json').write_text(json.dumps(tokens))
    build=folder/'push-check'
    ex.run(['dotnet','build',str(HERE/'PushKeyCheck/PushKeyCheck.csproj'),'-c','Release','-o',str(build)])
    # Real Linux runtime, reading the restored key volume. No Windows DPAPI fallback.
    project=folder.name
    keys_volume='bizconnect-demo-check-'+project+'-fresh_demo-push-keys'
    output=ex.run(['docker','run','--rm','-v',str(build)+':/check:ro','-v',keys_volume+':/keys:ro',
       '-v',str(folder/'push-tokens.json')+':/tokens.json:ro','mcr.microsoft.com/dotnet/aspnet:8.0',
       'dotnet','/check/PushKeyCheck.dll','/keys/files','/tokens.json'])
    print(output.decode().strip(),flush=True); results['linux_push_tokens']=len(tokens)
    (folder/'crypto-verification.json').write_text(json.dumps(results,indent=2)+'\n')
    print('Encrypted field verification passed: '+json.dumps(results),flush=True)


if __name__=='__main__':
    try:
        p=argparse.ArgumentParser(); p.add_argument('--container',required=True); p.add_argument('--results-dir',type=Path,required=True)
        args=p.parse_args(); check(args.container,args.results_dir.resolve())
    except Exception as error:
        print('Crypto verification failed: '+type(error).__name__+' (values suppressed)',flush=True)
        raise SystemExit(1)
