"""Read application revision metadata and BUILD offline SQL for review. Never applies application DDL/data changes."""
from pathlib import Path
import ast, json, os, re, subprocess

ROOT=Path(__file__).resolve().parents[2]
OUT=ROOT/'tools/development/enum-completion-20261027'
LOG=ROOT/'.artifacts/enum-completion-20261027'
OUT.mkdir(parents=True,exist_ok=True)
EF='E:/Project/SEP490/outputs/schema-cleanup-20261026/tools/dotnet-ef.exe'

def query(db,sql):
    p=subprocess.run(['docker','exec','-i','-e','PGOPTIONS=-c default_transaction_read_only=on -c statement_timeout=10000','postgres-pgvector','psql','-XqAt','-U','postgres','-d',db,'-v','ON_ERROR_STOP=1'],input=sql.encode(),capture_output=True,check=True)
    return json.loads(p.stdout)

def history(db,schema):
    assert schema=='public' or re.fullmatch(r't_[0-9a-f]{32}',schema)
    return query(db,f'''SELECT coalesce(json_agg("MigrationId" ORDER BY "MigrationId"),'[]') FROM "{schema}"."__EFMigrationsHistory"''')

def schemas(db):
    return query(db,"SELECT coalesce(json_agg(table_schema ORDER BY table_schema),'[]') FROM information_schema.tables WHERE table_name='__EFMigrationsHistory' AND table_schema ~ '^t_[0-9a-f]{32}$'")

services=[('platform-tenant','PlatformTenant','PlatformTenantDbContext','Infrastructure','platform_tenant_db'),
          ('company-membership','CompanyMembership','CompanyMembershipDbContext','API','company_membership_db'),
          ('b2b-networking','B2BNetworking','B2BNetworkingDbContext','Infrastructure','b2b_networking_db'),
          ('community-event','CommunityEvent','CommunityEventDbContext','API','community_event_db'),
          ('notification','Notification','NotificationDbContext','Infrastructure','notification_db'),
          ('insights-audit','InsightsAudit','InsightsAuditDbContext','Infrastructure','insights_audit_db')]
manifest=[]
for service,assembly,context,startup,db in services:
    env=dict(os.environ,ConnectionStrings__DefaultConnection=f'Host=127.0.0.1;Port=1;Database={db};Username='+('notification_user' if service=='notification' else 'design_time')+';Timeout=1')
    cases=[('public',context)]
    if service in ('company-membership','notification'):
        cases += [(schema,assembly+'AssociationDbContext') for schema in schemas(db)]
    elif service=='community-event':
        cases += [(schema,context) for schema in schemas(db)]
    for schema,ctx in cases:
        applied=history(db,schema);before=applied[-1] if applied else '0'
        filename=f'{service}-{schema}.sql';output=OUT/filename
        args=[EF,'migrations','script',before,'--project',f'services/{service}-service/src/BizConnect.{assembly}.Infrastructure',
              '--startup-project',f'services/{service}-service/src/BizConnect.{assembly}.{startup}','--context',ctx,'--configuration','Release','--output',str(output)]
        with (LOG/f'sql-{service}-{schema}.log').open('w',encoding='utf8') as f:
            result=subprocess.run(args,cwd=ROOT,env=env,stdout=f,stderr=subprocess.STDOUT)
        if result.returncode:raise RuntimeError(f'Offline SQL build failed for {service}/{schema}; inspect its sanitized build log locally')
        body=output.read_text(encoding='utf-8-sig')
        # EF's design-time contexts use the default history table. Association scripts run with this exact reviewed search path.
        prefix=f'-- REVIEW ONLY. Database: {db}; schema: {schema}.\nSET search_path TO "{schema}";\n'
        output.write_text(prefix+body+'\nRESET search_path;\n',encoding='utf8')
        manifest.append({'service':service,'database':db,'schema':schema,'from':before,'file':filename})
        print('Prepared',filename)

def prepare(table,schema='public'):
    return f'ALTER TABLE "{schema}"."{table}" ADD COLUMN IF NOT EXISTS object_key varchar(150), ADD COLUMN IF NOT EXISTS checksum_sha256 varchar(64), ADD COLUMN IF NOT EXISTS size integer;'

(OUT/'00-prepare-private-files-platform.sql').write_text('-- REVIEW ONLY. Add references; keep all original bytes until verified copy.\nBEGIN;\n'+prepare('tenant_change_attachments')+'\n'+prepare('support_attachments')+'\nCOMMIT;\n',encoding='utf8')
community_schemas=['public']+schemas('community_event_db')
(OUT/'00-prepare-private-files-community.sql').write_text('-- REVIEW ONLY. Add references; keep all original bytes until verified copy.\nBEGIN;\n'+'\n'.join(prepare('article_files',s) for s in community_schemas)+'\nCOMMIT;\n',encoding='utf8')

# These two new Alembic revisions contain only the same eight CREATE INDEX operations.
for kind,relative,revision in [('public','app/migrations/versions/a1c3e5f7b902_index_foreign_keys.py','a1c3e5f7b902'),('association','app/migrations_association/versions/b3d5f7a9c104_index_foreign_keys.py','b3d5f7a9c104')]:
    tree=ast.parse((ROOT/'services/ai-service'/relative).read_text(encoding='utf8'));indexes=next(ast.literal_eval(n.value) for n in tree.body if isinstance(n,ast.Assign) and any(isinstance(t,ast.Name) and t.id=='INDEXES' for t in n.targets))
    targets=['public'] if kind=='public' else query('ai_db',"SELECT coalesce(json_agg(schema_name ORDER BY schema_name),'[]') FROM public.ai_tenant_schemas WHERE status='READY'")
    sql='-- REVIEW ONLY. ai_db, foreign-key indexes; no model/provider policy data changes.\nBEGIN;\n'
    for schema in targets:
        assert schema=='public' or re.fullmatch(r't_[0-9a-f]{32}',schema)
        sql+='\n'.join(f'CREATE INDEX IF NOT EXISTS "ix_{table}_{column}" ON "{schema}"."{table}" ("{column}");' for table,column in indexes)+'\n'
        version=query('ai_db',f'SELECT json_agg(version_num) FROM "{schema}".alembic_version')[0]
        parent=next(ast.literal_eval(n.value) for n in tree.body if isinstance(n,ast.Assign) and any(isinstance(t,ast.Name) and t.id=='down_revision' for t in n.targets))
        if version != parent: raise RuntimeError('AI revision changed; stop and review the index migration boundary')
        # Never advance the journal if the live revision changed after this review bundle was generated.
        sql+=f"DO $$ BEGIN IF (SELECT version_num FROM \"{schema}\".alembic_version) IS DISTINCT FROM '{version}' THEN RAISE EXCEPTION 'AI migration revision changed; review required'; END IF; END $$;\n"
        sql+=f'UPDATE "{schema}".alembic_version SET version_num=\'{revision}\' WHERE version_num=\'{version}\';\n'
    sql+='COMMIT;\n';(OUT/f'ai-indexes-{kind}.sql').write_text(sql,encoding='utf8')
manifest_path=OUT/'manifest.json';manifest_path.write_text(json.dumps(manifest,indent=2),encoding='utf8')
print('SQL review bundle ready. No application migration was applied.')
