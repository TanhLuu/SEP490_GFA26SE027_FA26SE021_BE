"""Append deterministic demo companies, imported memberships and B2B BUY/SELL posts.

Each imported membership gets one PAID demo term with a PAID demo invoice (g2_paid_terms), marked
as demo data, because restore, renewal and plan changes require a paid term. No DDL, deletion,
mail, token or model output fabrication.
Company storage is resolved from the live tenant registry; global company profiles
remain public. Run twice with --apply to verify zero new rows on the second run.
"""
import argparse
import asyncio
from collections import Counter
from datetime import datetime, timedelta, timezone, date
from decimal import Decimal
import json
import os
from pathlib import Path
import secrets
import uuid
import xml.etree.ElementTree as ET

import asyncpg
import seed_local_complete as legacy
from g2_paid_terms import current_offer, demo_account, paid_term

ROOT=Path(__file__).resolve().parents[2]
OUT=ROOT/'.artifacts/codex-g2/demo-seed'
NS=uuid.UUID('3f209046-906e-4dab-8457-87422373ca5f')
MARK='[DEMO G2]'
PRODUCTS=('Thùng carton 5 lớp','Túi giấy kraft','Nhãn decal sản phẩm','Vận chuyển nội thành',
    'Phần mềm quản lý kho','Khay đựng thực phẩm','In catalogue','Đồng phục doanh nghiệp','Máy đóng gói','Dịch vụ kế toán')
DATABASES=('iam_db','company_membership_db','b2b_networking_db','billing_payment_db')


def uid(value):return uuid.uuid5(NS,value)
def q(value):return '"'+value.replace('"','""')+'"'


def pgpass_password(path):
    for line in path.read_text(encoding='utf-8-sig').splitlines():
        if not line or line.startswith('#'):continue
        fields=[];field='';escaped=False
        for char in line:
            if escaped:field+=char;escaped=False
            elif char=='\\':escaped=True
            elif char==':':fields.append(field);field=''
            else:field+=char
        fields.append(field)
        if len(fields)==5 and fields[3]=='postgres' and fields[1]=='5432':return fields[4]
    raise RuntimeError('No authorized local postgres credential in the selected pgpass file.')


def company_mode():
    project=ROOT/'services/company-membership-service/src/BizConnect.CompanyMembership.API/BizConnect.CompanyMembership.API.csproj'
    key=ET.parse(project).getroot().findtext('.//UserSecretsId')
    settings=json.loads((Path(os.environ['APPDATA'])/'Microsoft/UserSecrets'/key/'secrets.json').read_text(encoding='utf-8-sig'))
    return settings.get('TenantSchemas:Mode') or settings.get('TenantSchemas',{}).get('Mode','Shared')


async def namespace(connection,tenant,review):
    mode=company_mode()
    if review.get('confirmed_by')!='Claude' or review.get('tenant_id')!=str(tenant) or review.get('company_mode')!=mode:
        raise RuntimeError('Current Company storage must match the explicit handoff from Claude.')
    if mode=='Shared':return 'public'
    if mode!='Isolated':raise RuntimeError('Unsupported storage mode; seed stopped.')
    row=await connection.fetchrow('SELECT schema_name,status FROM public.membership_tenant_schemas WHERE tenant_id=$1 FOR SHARE',tenant)
    if row is None or row['status']!='READY' or row['schema_name']!='t_'+tenant.hex:raise RuntimeError('Tenant Company schema is not READY.')
    return row['schema_name']


async def require_unprotected_seed_schema(connection):
    # G3 personal-data protection owns encryption keys and blind indexes. This
    # older direct-SQL seed must never write clear values into that newer model.
    protected=await connection.fetchval("SELECT EXISTS(SELECT 1 FROM information_schema.columns WHERE table_schema='public' AND table_name='Company' AND column_name='tax_id_index')")
    if protected:raise RuntimeError('Personal-data protection is enabled; use the Company/IAM APIs instead of this legacy direct-SQL seed.')


class Writer:
    def __init__(self,connections):self.connections=connections;self.counts=Counter();self.metadata={}
    async def insert(self,database,schema,table,**values):
        key=(database,schema,table);connection=self.connections[database]
        if key not in self.metadata:
            rows=await connection.fetch('SELECT column_name,udt_name,is_nullable,column_default FROM information_schema.columns WHERE table_schema=$1 AND table_name=$2',schema,table)
            columns={r['column_name']:r for r in rows}
            pk=await connection.fetchval("SELECT array_agg(a.attname ORDER BY k.ord) FROM pg_constraint co JOIN pg_class c ON c.oid=co.conrelid JOIN pg_namespace n ON n.oid=c.relnamespace CROSS JOIN LATERAL unnest(co.conkey) WITH ORDINALITY k(num,ord) JOIN pg_attribute a ON a.attrelid=c.oid AND a.attnum=k.num WHERE n.nspname=$1 AND c.relname=$2 AND co.contype='p'",schema,table)
            self.metadata[key]=(columns,pk)
        columns,pk=self.metadata[key]
        if not pk or set(values)-set(columns) or not set(pk)<=set(values):raise RuntimeError('Seed contract differs from live table metadata: '+table+'; unknown fields='+','.join(sorted(set(values)-set(columns)))+'; missing keys='+','.join(sorted(set(pk or [])-set(values))))
        missing=[name for name,c in columns.items() if c['is_nullable']=='NO' and c['column_default'] is None and name not in values]
        if missing:raise RuntimeError('Required seed fields missing for '+table+': '+','.join(missing))
        names=list(values);args=[values[k] for k in names]
        sql=f'INSERT INTO {q(schema)}.{q(table)} ({",".join(map(q,names))}) VALUES ({",".join("$"+str(i+1) for i in range(len(args)))}) ON CONFLICT ({",".join(map(q,pk))}) DO NOTHING'
        result=await connection.execute(sql,*args);self.counts[database+'.'+schema+'.'+table]+=int(result.rsplit(' ',1)[-1])


async def seed(options):
    if os.environ.get('BIZCONNECT_ENVIRONMENT')!='Development':raise RuntimeError('Explicit Development environment required.')
    tenant=uuid.UUID(options.tenant);review=json.loads(options.storage_review.read_text(encoding='utf8'))
    OUT.mkdir(parents=True,exist_ok=True)
    anchor_path=OUT/'anchor.json'
    if anchor_path.exists():anchor=datetime.fromisoformat(json.loads(anchor_path.read_text())['anchor'])
    else:
        anchor=datetime.now(timezone.utc).replace(microsecond=0);anchor_path.write_text(json.dumps({'anchor':anchor.isoformat()}))
    runtime=Path(os.environ['LOCALAPPDATA'])/'BizConnect/G2Demo/runtime.json';runtime.parent.mkdir(parents=True,exist_ok=True)
    if runtime.exists():credentials=json.loads(runtime.read_text(encoding='utf8'))
    else:
        credentials={'password':secrets.token_urlsafe(24),'accounts':[{'email':f'business-{i+1:02d}@g2-demo.example.test','companyId':str(uid(f'company:{i}'))} for i in range(20)]}
        runtime.write_text(json.dumps(credentials,indent=2));runtime.chmod(0o600)
    legacy.PASSWORD=credentials['password'];hashes=legacy.iam_hash(20)
    password=pgpass_password(options.pgpass);connections={};transactions={};committed=[]
    try:
        for database in DATABASES:
            connection=await asyncpg.connect(host='127.0.0.1',port=5432,user='postgres',password=password,database=database)
            connections[database]=connection;tx=connection.transaction();await tx.start();transactions[database]=tx
            await connection.execute("SET LOCAL lock_timeout='10s'")
            await connection.execute('SELECT pg_advisory_xact_lock(21102026,9)')
        company=connections['company_membership_db'];storage=await namespace(company,tenant,review)
        await require_unprotected_seed_schema(company)
        if not await company.fetchval(f'SELECT count(*) FROM {q(storage)}."MembershipPackage" WHERE tenant_id=$1 AND status=\'ACTIVE\'',tenant):raise RuntimeError('Existing active membership package required; no fake free or paid package created.')
        package=await company.fetchval(f'SELECT package_id FROM {q(storage)}."MembershipPackage" WHERE tenant_id=$1 AND status=\'ACTIVE\' ORDER BY package_id LIMIT 1',tenant)
        industries=await company.fetch('SELECT industry_id,name FROM public."Industry" WHERE status=\'ACTIVE\' ORDER BY code')
        if not industries:raise RuntimeError('Existing industry catalog required.')
        role=await connections['iam_db'].fetchval("SELECT role_id FROM public.role WHERE code='BUSINESS_OWNER' AND role_type='SYSTEM' AND status='ACTIVE'")
        if role is None:raise RuntimeError('Canonical Business role required.')
        unit=await connections['b2b_networking_db'].fetchval('SELECT "MeasurementUnitId" FROM public."MeasurementUnit" WHERE "IsActive" ORDER BY "Name" LIMIT 1')
        version,price=await current_offer(company,storage,package)
        writer=Writer(connections);payout=await demo_account(connections['billing_payment_db'],writer,tenant);old=anchor-timedelta(days=7);end=anchor+timedelta(days=365)
        for i,account in enumerate(credentials['accounts']):
            company_id=uid(f'company:{i}');owner=uid(f'account:{i}');member=uid(f'member:{tenant}:{i}');need=uid(f'need:{tenant}:{i}')
            existing=await connections['iam_db'].fetchval('SELECT account_id FROM public.account WHERE lower(email)=lower($1)',account['email'])
            if existing is not None and existing!=owner:raise RuntimeError('Demo email belongs to another account; no row modified.')
            product=PRODUCTS[i//2];direction='BUY' if i%2==0 else 'SELL';name=f'{MARK} Doanh nghiệp {i+1:02d} - {product}'
            industry=industries[(i//2)%len(industries)]
            await writer.insert('iam_db','public','account',account_id=owner,email=account['email'],display_name=f'{MARK} Chủ doanh nghiệp {i+1:02d}',phone=f'090980{i+1:04d}',status='ACTIVE',email_verified_at=old,creation_source='SELF_REGISTRATION',created_at=old,updated_at=old,status_changed_at=old)
            await writer.insert('iam_db','public','account_security_state',account_id=owner,security_stamp=uid(f'stamp:{i}'),updated_at=old)
            await writer.insert('iam_db','public','password_credential',account_id=owner,password_hash=hashes[i],algorithm='ASPNETCORE_IDENTITY_PBKDF2_V3',password_changed_at=old,must_change_password=False,credential_version=1)
            await writer.insert('iam_db','public','account_role_assignment',assignment_id=uid(f'assignment:{i}'),account_id=owner,role_id=role,target_scope_type='COMPANY',target_scope_id=company_id,status='ACTIVE',grant_source_type='DOMAIN_EVENT',grant_source_id=uid(f'import:{i}'),effective_from=old,created_at=old)
            await writer.insert('company_membership_db','public','Company',company_id=company_id,tax_id=f'999980{i+1:04d}',legal_name=name,display_name=name,email=f'contact-{i+1:02d}@g2-demo.example.test',phone=f'090980{i+1:04d}',address='TP. Hồ Chí Minh',status='ACTIVE',description=f'{MARK} Hồ sơ giả lập để demo giao thương về {product.lower()}. Không phải doanh nghiệp hoặc thông tin liên hệ thật.',founded_date=date(2020,1,1),verified_at=old,created_at=old,updated_at=old,version=1)
            await writer.insert('company_membership_db','public','CompanyIndustry',company_id=company_id,industry_id=industry['industry_id'])
            # Imported member with its PAID demo term for the same period (demo invoice, no real payment).
            await writer.insert('company_membership_db',storage,'Membership',membership_id=member,tenant_id=tenant,company_id=company_id,package_id=package,source_type='ADMIN_IMPORT',source_id=uid('import-batch'),status='ACTIVE',starts_at=old,ends_at=end,activated_at=old,created_at=old,updated_at=old,version=1)
            await paid_term(writer,storage,tenant,i,member,company_id,version,price,old,end,payout)
            await writer.insert('b2b_networking_db','public','CompanySearchProjection',CompanyId=company_id,DisplayName=name,Description=f'{MARK} {product}. Sản xuất, cung ứng và hợp tác cùng hội viên.',Status='ACTIVE',SourceVersion=1,UpdatedAt=old)
            await writer.insert('b2b_networking_db','public','CompanyIndustryProjection',CompanyId=company_id,IndustryId=industry['industry_id'],IndustryName=industry['name'])
            await writer.insert('b2b_networking_db','public','CompanyMembershipProjection',MembershipId=member,TenantId=tenant,CompanyId=company_id,PackageId=package,Status='ACTIVE',SourceVersion=1,UpdatedAt=old)
            fields=dict(BusinessNeedId=need,CompanyId=company_id,CreatedByAccountId=owner,Title=f'{"Cần mua" if direction=="BUY" else "Cung cấp"} {product.lower()} {MARK}',Description=f'{MARK} Tìm đối tác {"cung cấp" if direction=="BUY" else "có nhu cầu"} {product.lower()} trong hiệp hội. Trao đổi quy cách và lịch thực hiện qua kết nối.',NeedType=direction,Status='ACTIVE',PublishedAt=old,CreatedAt=old,UpdatedAt=old,Version=1,ExpiresAt=anchor+timedelta(days=30),Price=Decimal(100000+(i//2)*25000),PriceBasis='TOTAL',RequiredFrom=anchor+timedelta(days=7),RequiredUntil=anchor+timedelta(days=21))
            if unit:fields.update(Quantity=Decimal(100),UnitId=unit)
            await writer.insert('b2b_networking_db','public','BusinessNeed',**fields)
            await writer.insert('b2b_networking_db','public','BusinessNeedScope',BusinessNeedId=need,TenantId=tenant,AddedAt=old)
        if company_mode()!=review['company_mode']:raise RuntimeError('Storage mode changed during seed; rolled back.')
        if options.apply:
            for database in ('billing_payment_db','company_membership_db','b2b_networking_db','iam_db'):
                await transactions.pop(database).commit();committed.append(database)
        else:
            for tx in transactions.values():await tx.rollback()
            transactions.clear()
        report={'applied':options.apply,'tenant_id':str(tenant),'company_schema':storage,'companies_in_dataset':20,'business_posts_in_dataset':20,'new_rows':dict(writer.counts),'new_rows_total':sum(writer.counts.values()),'only_inserts':True,'demo_paid_terms':True,'mail_sent':False,'committed_databases':committed}
        path=OUT/('apply-'+str(len(list(OUT.glob('apply-*.json')))+1)+'.json' if options.apply else 'preview.json')
        path.write_text(json.dumps(report,indent=2));print(json.dumps(report))
    finally:
        for tx in transactions.values():
            try:await tx.rollback()
            except Exception:pass
        for connection in connections.values():await connection.close()


if __name__=='__main__':
    parser=argparse.ArgumentParser(description=__doc__);parser.add_argument('--apply',action='store_true')
    parser.add_argument('--tenant',required=True);parser.add_argument('--pgpass',type=Path,required=True);parser.add_argument('--storage-review',type=Path,required=True)
    args=parser.parse_args()
    try:asyncio.run(seed(args))
    except Exception as error:
        print('Seed stopped:',type(error).__name__,'SQLSTATE',getattr(error,'sqlstate',None),'constraint',getattr(error,'constraint_name',None))
        raise SystemExit('No secret, hash or row data printed. Any committed seed rows are retained for an idempotent retry.') from None
