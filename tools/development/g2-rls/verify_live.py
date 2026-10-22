"""Read-only RLS verification through actual service roles from local user-secrets."""
import asyncio
import json
import os
from pathlib import Path
import uuid
import xml.etree.ElementTree as ET

import asyncpg
from apply_approved import ROOT, SERVICES


def quoted(value): return '"' + value.replace('"', '""') + '"'


async def main():
    results=[]
    for service,(name,database,role) in SERVICES.items():
        if not (ROOT/f'.artifacts/codex-g2/role-{service}-result.json').exists():
            results.append({'service':service,'status':'NOT_APPLIED'});continue
        project=ROOT/f'services/{service}-service/src/BizConnect.{name}.API/BizConnect.{name}.API.csproj'
        secret_id=ET.parse(project).getroot().findtext('.//UserSecretsId')
        values=json.loads((Path(os.environ['APPDATA'])/'Microsoft/UserSecrets'/secret_id/'secrets.json').read_text(encoding='utf-8-sig'))
        connection=values.get('ConnectionStrings:DefaultConnection') or values.get('ConnectionStrings',{}).get('DefaultConnection')
        fields={k.strip().lower():v.strip() for k,v in (item.split('=',1) for item in connection.split(';') if '=' in item)}
        if fields.get('database')!=database or fields.get('username')!=role:raise RuntimeError('Service connection identity mismatch.')
        db=await asyncpg.connect(host='127.0.0.1',port=5432,database=database,user=role,password=fields['password'])
        try:
            if await db.fetchval('SELECT rolsuper OR rolbypassrls FROM pg_roles WHERE rolname=current_user'):raise RuntimeError('Unexpected privileged role.')
            tables=await db.fetch("SELECT c.relname,c.relrowsecurity,c.relforcerowsecurity,a.attname FROM pg_class c JOIN pg_namespace n ON n.oid=c.relnamespace JOIN pg_attribute a ON a.attrelid=c.oid WHERE n.nspname='public' AND c.relkind IN ('r','p') AND a.attname IN ('TenantId','tenant_id') AND a.atttypid='uuid'::regtype")
            checked=0;empty=0
            for table in tables:
                if not table['relrowsecurity'] or not table['relforcerowsecurity']:raise RuntimeError('Missing enabled/FORCE RLS.')
                relation='public.'+quoted(table['relname']);column=quoted(table['attname'])
                await db.execute("SELECT set_config('app.tenant_scope','system',false),set_config('app.tenant_id','',false)")
                tenant=await db.fetchval(f'SELECT {column} FROM {relation} WHERE {column} IS NOT NULL LIMIT 1')
                if tenant is None:empty+=1;continue
                await db.execute("SELECT set_config('app.tenant_scope','tenant',false),set_config('app.tenant_id',$1,false)",str(tenant))
                if not await db.fetchval(f'SELECT count(*) FROM {relation} WHERE {column}=$1',tenant):raise RuntimeError('Own tenant data disappeared.')
                await db.execute("SELECT set_config('app.tenant_id',$1,false)",str(uuid.uuid4()))
                if await db.fetchval(f'SELECT count(*) FROM {relation} WHERE {column}=$1',tenant):raise RuntimeError('Foreign tenant data leaked.')
                checked+=1
            connections=await db.fetchval('SELECT count(*) FROM pg_stat_activity WHERE usename=current_user AND pid<>pg_backend_pid()')
            results.append({'service':service,'role':role,'superuser':False,'bypassrls':False,'rls_tables':len(tables),
                'tables_with_existing_tenant_rows_checked':checked,'tables_without_nonnull_tenant_rows':empty,'other_live_role_connections':connections,'status':'VERIFIED_READ_ONLY'})
        finally:await db.close()
    (ROOT/'.artifacts/codex-g2/rls-live-summary.json').write_text(json.dumps(results,indent=2))
    print(json.dumps(results))


if __name__=='__main__':
    try:asyncio.run(main())
    except Exception:raise SystemExit('Live RLS check failed; no raw connection, row data or driver error printed.') from None
