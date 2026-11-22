"""Exercise the actual restore in disposable Compose projects, never source DBs.

Results/logs stay in the ignored results directory. Leaves the successful fresh
project running for optional service smoke checks; --cleanup removes only its
positively identified test projects and volumes after checks.
"""
import argparse
import importlib.util
import json
import os
import re
from pathlib import Path
import shutil
import subprocess
import uuid
from pglast.parser import parse_sql_json

HERE=Path(__file__).resolve().parent
ROOT=HERE.parents[1]
spec=importlib.util.spec_from_file_location('snapshot_export',HERE/'export.py')
ex=importlib.util.module_from_spec(spec); spec.loader.exec_module(ex)


def require(condition,message):
    if not condition: raise RuntimeError(message)


class Project:
    def __init__(self,name,folder,bundle,extra=None):
        require(name.startswith('bizconnect-demo-check-'),'Unsafe test project')
        self.name=name; self.folder=folder
        self.base=['docker','compose','--env-file',str(bundle/'compose.env'),'-p',name,
                   '--project-directory',str(ROOT/'deploy'),'-f',str(ROOT/'deploy/docker-compose.yml'),
                   '-f',str(HERE/'compose.yml'),'-f',str(bundle/'runtime.compose.yml'),'-f',str(folder/'ports.yml')]
        if extra: self.base+=['-f',str(extra)]
        self.counter=0

    def call(self,*args,ok=True,stdin=None):
        self.counter+=1
        r=subprocess.run(self.base+list(args),capture_output=True,input=stdin)
        with (self.folder/(self.name+'-'+str(self.counter)+'.log')).open('ab') as log: log.write(r.stdout+r.stderr)
        if ok: require(r.returncode==0,'Compose failed in '+self.name+'; see private logs')
        return r

    def start(self):
        self.call('up','-d','--wait','--wait-timeout','90','postgres')
        self.container=self.call('ps','-q','postgres').stdout.decode().strip()
        require(bool(self.container),'No disposable postgres container')

    def sql(self,db,sql): return ex.query(self.container,db,sql)

    def restore(self,fail=None,ok=True):
        args=['run','--rm','--no-deps']
        if fail: args+=['-e','DEMO_TEST_FAIL_DB='+fail]
        r=self.call(*args,'demo-restore',ok=ok)
        if ok: print(r.stdout.decode(errors='replace').strip(),flush=True)
        return r

    def no_markers(self):
        return all(self.sql(db,"SELECT to_regclass('bizconnect_snapshot.completed') IS NULL")=='t' for db,_,_ in ex.DATABASES)

    def assets(self,script):
        return self.call('run','--rm','--no-deps','--entrypoint','bash','demo-restore','-s',stdin=script.encode())


def normalized_hash(project,table,db,manifest):
    expression='to_jsonb(t)'
    if db=='ai_db' and table['name']=='ai_providers':
        cases=' '.join('WHEN '+ex.literal(c['endpoint_before'])+' THEN '+ex.literal(c['endpoint_after']) for c in manifest['ai_relocations'])
        expression="jsonb_set(to_jsonb(t),'{base_url}',to_jsonb(CASE base_url "+cases+' ELSE base_url END))' if cases else expression
    elif db=='ai_db' and table['name'] in ['ai_context_embeddings','ai_match_unit_embeddings']:
        cases=' '.join('WHEN '+ex.literal(c['identity_before'])+' THEN '+ex.literal(c['identity_after']) for c in manifest['ai_relocations'] if c['kind']=='EMBEDDING')
        expression="jsonb_set(to_jsonb(t),'{model_identity}',to_jsonb(CASE model_identity "+cases+' ELSE model_identity END))' if cases else expression
    return expression


def verify_database(project,db,manifest,source):
    target=ex.inventory(project.container,db); expected=manifest['databases'][db]['tables']
    require(len(target)==len(expected),'Table count differs: '+db)
    # Compute exact expected hashes for the documented normalization only.
    selects=[]
    for t in expected:
        expression=normalized_hash(project,t,db,manifest)
        if expression!='to_jsonb(t)':
            table=ex.qi(t['schema'])+'.'+ex.qi(t['name'])
            selects.append(f"SELECT {ex.literal(table)} tab,md5(coalesce(string_agg(md5(({expression})::text),'' ORDER BY md5(({expression})::text)),'')) hash FROM {table} t")
    sql='\n'.join('SELECT jsonb_agg(x) FROM ('+' UNION ALL '.join(selects[i:i+48])+') x;' for i in range(0,len(selects),48))
    adjusted={r['tab']:r['hash'] for line in ex.query(source,db,sql).splitlines() for r in json.loads(line)} if selects else {}
    for t,e in zip(target,expected):
        require((t['schema'],t['name'],t['rows'],t['rls'],t['forced'])==(e['schema'],e['name'],e['rows'],e['rls'],e['forced']),'Data/RLS metadata differs: '+db)
        require(t['owner']==manifest['databases'][db]['owner'],'Wrong table owner: '+db)
        require(t['hash']==adjusted.get(ex.qi(e['schema'])+'.'+ex.qi(e['name']),e['hash']),'Row content differs: '+db+'.'+e['name'])
    def schema(container):
        value=ex.run(['docker','exec',container,'pg_dump','-w','-U','postgres','-d',db,'--schema-only','--no-owner','--no-acl','--exclude-schema=bizconnect_snapshot']).decode()
        # PG reparses array-wide varchar->text casts as element casts on restore.
        # Normalize this known equivalent spelling, while retaining every CHECK.
        value=re.sub(r'\(ARRAY\[(.*?)\]\)::text\[\]',lambda m:'ARRAY['+', '.join('('+x+')::text' for x in m.group(1).split(', '))+']',value)
        value='\n'.join(line for line in value.splitlines() if line.strip() and not line.startswith(('\\restrict ','\\unrestrict ','--')))
        def canonical(node):
            if isinstance(node,list): return [canonical(x) for x in node]
            if not isinstance(node,dict): return node
            result={k:canonical(v) for k,v in node.items() if k not in ['location','stmt_location','stmt_len','list_start','list_end']}
            if 'BoolExpr' in result:
                expr=result['BoolExpr']; args=[]
                for arg in expr.get('args',[]):
                    child=arg.get('BoolExpr',{}) if isinstance(arg,dict) else {}
                    if child.get('boolop')==expr.get('boolop') and expr.get('boolop') in ['AND_EXPR','OR_EXPR']:
                        args.extend(child['args'])
                    else: args.append(arg)
                expr['args']=args
            return result
        return canonical(json.loads(parse_sql_json(value)))
    require(schema(project.container)==schema(source),'Schema/policies/indexes differ: '+db)
    print(db+': exact normalized data, schema, table ownership and RLS verified',flush=True)
    return len(target)


def verify_assets(project,manifest):
    for name,asset in manifest['assets'].items():
        script='cd /assets/'+name+'/files\n'
        script+='\n'.join('test "$(sha256sum '+file+' | cut -d\' \' -f1)" = '+hash_value for file,hash_value in asset['files'].items())
        project.assets(script)
    print('All archived assets and portable key files match SHA-256 after restore',flush=True)


def update_checksums(bundle):
    ex.write(bundle/'checksums.sha256',''.join(ex.digest(p)+'  '+p.relative_to(bundle).as_posix()+'\n'
      for p in sorted(bundle.rglob('*')) if p.is_file() and p.name!='checksums.sha256'))


def main():
    parser=argparse.ArgumentParser(description=__doc__); parser.add_argument('--source-container',required=True)
    parser.add_argument('--cleanup',action='store_true'); parser.add_argument('--results-dir',type=Path); args=parser.parse_args()
    bundle=HERE/'bundle'; manifest=json.loads((bundle/'manifest.json').read_text())
    folder=args.results_dir.resolve() if args.results_dir else HERE/'results'/uuid.uuid4().hex[:10]
    require(folder.is_relative_to((HERE/'results').resolve()),'Unsafe evidence directory')
    folder.mkdir(parents=True,exist_ok=True)
    (folder/'ports.yml').write_text('services:\n  postgres:\n    ports: !override ["127.0.0.1::5432"]\n')
    suffix=folder.name; projects=[]; results={}; fresh=Project('bizconnect-demo-check-'+suffix+'-fresh',folder,bundle)
    projects.append(fresh); fresh.start(); fresh.restore()
    results['fresh_restore']=True; results['seed_format']='SQL'
    results['tables']=sum(verify_database(fresh,db,manifest,args.source_container) for db,_,_ in ex.DATABASES)
    verify_assets(fresh,manifest); results['assets']=True
    source_smtp_active=ex.query(args.source_container,'notification_db',"SELECT count(*) FROM public.email_configuration WHERE status='ACTIVE'")
    restored_smtp_active=fresh.sql('notification_db',"SELECT count(*) FROM public.email_configuration WHERE status='ACTIVE'")
    require(restored_smtp_active==source_smtp_active,'SMTP status differs from source')
    results['smtp_status_preserved']=True
    results['smtp_active_configurations']=int(restored_smtp_active)
    fresh.sql('iam_db','CREATE TABLE public.demo_preservation_probe(value integer); INSERT INTO public.demo_preservation_probe VALUES (2718);')
    fresh.assets('printf sentinel >/assets/company-membership/files/verify-persistence.txt')
    fresh.restore()
    require(fresh.sql('iam_db','SELECT value FROM public.demo_preservation_probe')=='2718','Rerun overwrote DB changes')
    require(fresh.assets('cat /assets/company-membership/files/verify-persistence.txt').stdout==b'sentinel','Rerun overwrote files')
    results['rerun_preserves_changes']=True
    guard=Project('bizconnect-demo-check-'+suffix+'-guard',folder,bundle); projects.append(guard); guard.start()
    guard.sql('billing_payment_db','CREATE TABLE public.existing_data(value text); INSERT INTO public.existing_data VALUES (\'keep\');')
    r=guard.restore(ok=False)
    require(r.returncode!=0 and b'nonempty' in r.stderr and guard.no_markers(),'Nonempty database was not refused before any restore')
    require(guard.sql('billing_payment_db','SELECT value FROM public.existing_data')=='keep','Nonempty guard lost data')
    results['nonempty_refusal']=True
    corrupt=folder/'corrupt-bundle'; shutil.copytree(bundle,corrupt)
    with (corrupt/'databases/iam_db.sql').open('ab') as f: f.write(b'corruption')
    override=folder/'corrupt.yml'; override.write_text('services:\n  demo-restore:\n    volumes:\n      - type: bind\n        source: '+corrupt.as_posix()+'\n        target: /snapshot\n        read_only: true\n')
    corrupt_project=Project(guard.name,folder,bundle,override); corrupt_project.container=guard.container
    r=corrupt_project.restore(ok=False)
    require(r.returncode!=0 and b'checksum mismatch' in r.stderr and guard.no_markers(),'Corruption did not fail before DB writes')
    results['corrupt_refusal']=True
    guard.sql('billing_payment_db','DROP TABLE public.existing_data;')
    guard.assets('printf keep >/assets/community-event/unrelated.txt')
    r=guard.restore(ok=False)
    require(r.returncode!=0 and b'nonempty' in r.stderr and guard.no_markers(),'Nonempty file volume was not refused before DB writes')
    results['nonempty_assets_refusal']=True
    retry=Project('bizconnect-demo-check-'+suffix+'-retry',folder,bundle); projects.append(retry); retry.start()
    r=retry.restore(fail='company_membership_db',ok=False)
    require(r.returncode!=0,'Failure injection did not fail')
    require(retry.sql('company_membership_db',"SELECT count(*) FROM pg_class c JOIN pg_namespace n ON n.oid=c.relnamespace WHERE n.nspname !~ '^pg_' AND n.nspname <> 'information_schema' AND c.relkind='r'")=='0','Failed DB transaction left partial rows/schema')
    require(retry.sql('iam_db',"SELECT snapshot_id FROM bizconnect_snapshot.completed")==manifest['snapshot_id'],'Earlier committed DB was lost')
    retry.restore()
    for db,_,_ in ex.DATABASES: verify_database(retry,db,manifest,args.source_container)
    results['failure_rollback_and_retry']=True
    other=folder/'other-bundle'; shutil.copytree(bundle,other)
    ex.write(other/'snapshot.id',str(uuid.uuid4())+'\n'); update_checksums(other)
    override=folder/'other.yml'; override.write_text('services:\n  demo-restore:\n    volumes:\n      - type: bind\n        source: '+other.as_posix()+'\n        target: /snapshot\n        read_only: true\n')
    different=Project(fresh.name,folder,bundle,override)
    r=different.restore(ok=False)
    require(r.returncode!=0 and b'different snapshot' in r.stderr,'Different snapshot was not refused')
    results['different_snapshot_refusal']=True
    # Prove the source was unchanged across the whole verification run.
    for db,_,_ in ex.DATABASES: require(ex.inventory(args.source_container,db)==manifest['databases'][db]['tables'],'Source changed during checks: '+db)
    results['source_unchanged']=True
    results['fresh_project']=fresh.name; results['projects']=[p.name for p in projects]; results['source_container']=args.source_container
    (folder/'verification.json').write_text(json.dumps(results,indent=2)+'\n')
    (HERE/'results/latest.json').write_text(json.dumps({'directory':str(folder),'fresh_project':fresh.name},indent=2)+'\n')
    if args.cleanup:
        for project in projects: project.call('down','--volumes','--remove-orphans')
    print('All restore scenarios passed; evidence: '+str(folder/'verification.json'),flush=True)


if __name__=='__main__':
    try: main()
    except Exception as error:
        print('Verification failed: '+(str(error) if isinstance(error,RuntimeError) else type(error).__name__),flush=True)
        raise SystemExit(1)
