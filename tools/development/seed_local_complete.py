"""BizConnect LOCAL Development dataset, version 2026-10-13.

Run from the Backend root with the existing AI virtualenv:
  $env:BIZCONNECT_ENVIRONMENT = 'Development'
  $env:BIZCONNECT_LOCAL_PG_PASSWORD = '12345'
  services/ai-service/.venv/Scripts/python.exe tools/development/seed_local_complete.py --apply

Default is a full INSERT/constraint validation followed by ROLLBACK.
Exactly the nine named LOCAL databases/public schema; no DDL, migration,
TRUNCATE, HTTP/provider/email calls, generated live sessions or MFA secrets.
Deterministic identities, INSERT-only for new data; existing rows are not updated.
Existing accounts, passwords, Super Admin and real SMTP credentials are preserved.
Seed payment/AI history is simulated, never evidence of a real provider call.
Operational/security/retired tables intentionally excluded are listed in report.json.
The password of NEW demo accounts is TestPass123! (real IAM IdentityV3 hashing).
"""
from __future__ import annotations
import argparse
import asyncio
from collections import Counter
from datetime import date, datetime, timedelta, timezone
from decimal import Decimal
import hashlib
import json
import os
from pathlib import Path
import re
import subprocess
import uuid
import asyncpg

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / '.artifacts/local-full-seed'
NS = uuid.UUID('deee1013-ec28-45ce-90e3-f135084c7001')
MARK = '[DEMO LOCAL 2026-10-13]'
PASSWORD = 'TestPass123!'
DATABASES = ['iam_db', 'platform_tenant_db', 'company_membership_db',
             'community_event_db', 'b2b_networking_db', 'billing_payment_db',
             'notification_db', 'insights_audit_db', 'ai_db']
ACCOUNTS = [
    ('aa', 'za.9z.1230@gmail.com', 'Quản trị Hiệp hội Doanh nghiệp Hòa Bình', 'ASSOCIATION_ADMIN'),
    ('bo1', 'luutanh12@gmail.com', 'Lưu Tấn Anh - Doanh nghiệp Minh Phát', 'BUSINESS_OWNER'),
    ('bo2', 'tongion@gmail.com', 'Tống Giang - Doanh nghiệp An Việt', 'BUSINESS_OWNER'),
    ('staff', 'staff.hoabinh@example.test', 'Nguyễn Mai - Nhân sự hiệp hội mẫu', 'CUSTOM'),
    ('bo3', 'owner.logistics@example.test', 'Trần Bảo - Logistics Đông Nam', 'BUSINESS_OWNER'),
    ('bo4', 'owner.software@example.test', 'Lê Hương - Công nghệ Thiên Minh', 'BUSINESS_OWNER'),
    ('pending', 'business.pending@example.test', 'Phạm An - Hồ sơ đang chờ duyệt', None),
]

def uid(value): return uuid.uuid5(NS, str(value))
def q(value): return '"' + value.replace('"', '""') + '"'
def sha(value): return hashlib.sha256(value.encode('utf-8')).hexdigest()
def dumps(value): return json.dumps(value, ensure_ascii=False, default=str)

async def connect(db):
    return await asyncpg.connect(host='localhost', port=5432, user='postgres',
        password=os.environ['BIZCONNECT_LOCAL_PG_PASSWORD'], database=db, timeout=15,
        server_settings={'application_name':'bizconnect-local-complete-seed', 'search_path':'public'})

def iam_hash():
    """Execute the actual IAM AccountPasswordHasher; never print password/hash."""
    folder = OUT / 'password-hasher'
    folder.mkdir(parents=True, exist_ok=True)
    project = ROOT / 'services/iam-service/src/BizConnect.IAM.Infrastructure/BizConnect.IAM.Infrastructure.csproj'
    (folder/'Hasher.csproj').write_text(f'''<Project Sdk="Microsoft.NET.Sdk">
<PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net8.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings></PropertyGroup>
<ItemGroup><ProjectReference Include="{project.as_posix()}" /></ItemGroup></Project>''', encoding='utf-8')
    (folder/'Program.cs').write_text('''using BizConnect.IAM.Infrastructure.Security;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
var password = Console.ReadLine() ?? throw new InvalidOperationException();
var hasher = new AccountPasswordHasher(Options.Create(new PasswordHasherOptions { IterationCount = 210000 }));
var hashes = Enumerable.Range(0, 7).Select(_ => hasher.HashPassword(password)).ToArray();
if (hashes.Any(hash => hasher.Verify(hash, password) == BizConnect.IAM.Application.Abstractions.PasswordVerification.Failed)) throw new InvalidOperationException();
Console.WriteLine("SEED_HASH:" + System.Text.Json.JsonSerializer.Serialize(hashes));
''', encoding='utf-8')
    process = subprocess.run(['dotnet','run','--project',str(folder/'Hasher.csproj'),'-c','Release'],
        input=PASSWORD+'\n', capture_output=True, text=True, encoding='utf-8', errors='replace', cwd=ROOT)
    hashes = [x.removeprefix('SEED_HASH:') for x in process.stdout.splitlines() if x.startswith('SEED_HASH:')]
    if process.returncode or len(hashes) != 1:
        # Build errors are safe; stdout may contain a hash, so never echo it.
        errors = [x for x in process.stdout.splitlines() if ': error ' in x]
        raise RuntimeError('IAM password helper failed: ' + '; '.join(errors[:3]))
    return json.loads(hashes[0])

class Plan:
    def __init__(self, schema, now):
        self.schema, self.now, self.rows, self.files = schema, now, [], {}
    def add(self, db, table, **fields):
        if table not in self.schema[db]: raise RuntimeError(f'Missing existing table: {db}.{table}')
        meta = self.schema[db][table]
        columns = {c['column_name']:c for c in meta['columns']}
        unknown = set(fields)-columns.keys()
        if unknown: raise RuntimeError(f'Unknown columns {db}.{table}: {unknown}')
        for name,c in columns.items():
            if name in fields: continue
            if c.get('is_generated')=='ALWAYS' or c['is_nullable']=='YES' or c['column_default'] is not None: continue
            typ = c['udt_name']
            if typ=='timestamptz': fields[name]=self.now-timedelta(days=10)
            elif typ=='bool': fields[name]=False
            elif typ in ('int2','int4','int8'): fields[name]=1 if 'version' in name.lower() else 0
            elif typ in ('numeric','float8','float4'): fields[name]=Decimal(0)
            elif typ in ('json','jsonb'): fields[name]={'developmentSeed':MARK}
            else: raise RuntimeError(f'Explicit value required: {db}.{table}.{name} ({typ})')
        self.rows.append((db,table,fields))
    def pdf(self, kind, entity, label):
        # A real, small ASCII PDF with valid object offsets; clearly marked sample.
        text=f'DEVELOPMENT SAMPLE - NOT A LEGAL DOCUMENT - {label}'
        stream=f'BT /F1 11 Tf 35 780 Td ({text}) Tj ET'.encode()
        objects=[b'<< /Type /Catalog /Pages 2 0 R >>',b'<< /Type /Pages /Kids [3 0 R] /Count 1 >>',
            b'<< /Type /Page /Parent 2 0 R /MediaBox [0 0 595 842] /Resources << /Font << /F1 4 0 R >> >> /Contents 5 0 R >>',
            b'<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>',b'<< /Length '+str(len(stream)).encode()+b' >>\nstream\n'+stream+b'\nendstream']
        data=b'%PDF-1.4\n'; offsets=[0]
        for i,obj in enumerate(objects,1):
            offsets.append(len(data)); data+=f'{i} 0 obj\n'.encode()+obj+b'\nendobj\n'
        xref=len(data);data+=b'xref\n0 6\n0000000000 65535 f \n'
        data+=b''.join(f'{x:010} 00000 n \n'.encode() for x in offsets[1:])
        data+=f'trailer\n<< /Size 6 /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF\n'.encode()
        key=f'{kind}-{entity.hex}-{uid(label).hex}.bin'
        self.files[key]=data
        return key,hashlib.sha256(data).hexdigest()

async def inspect(connections):
    schema={}
    for db,c in connections.items():
        tables=await c.fetch("SELECT tablename FROM pg_tables WHERE schemaname='public'")
        schema[db]={}
        for row in tables:
            table=row['tablename']
            columns=await c.fetch("SELECT column_name,udt_name,is_nullable,column_default,character_maximum_length,is_generated FROM information_schema.columns WHERE table_schema='public' AND table_name=$1 ORDER BY ordinal_position",table)
            pk=await c.fetchval("SELECT array_agg(a.attname ORDER BY k.ord) FROM pg_constraint co JOIN pg_class cl ON cl.oid=co.conrelid JOIN pg_namespace n ON n.oid=cl.relnamespace CROSS JOIN LATERAL unnest(co.conkey) WITH ORDINALITY k(num,ord) JOIN pg_attribute a ON a.attrelid=cl.oid AND a.attnum=k.num WHERE n.nspname='public' AND cl.relname=$1 AND co.contype='p'",table)
            dependencies=await c.fetch("SELECT DISTINCT r.relname FROM pg_constraint co JOIN pg_class cl ON cl.oid=co.conrelid JOIN pg_namespace n ON n.oid=cl.relnamespace JOIN pg_class r ON r.oid=co.confrelid WHERE n.nspname='public' AND cl.relname=$1 AND co.contype='f'",table)
            schema[db][table]={'columns':[dict(x) for x in columns],'pk':pk or [],'dependencies':[r['relname'] for r in dependencies if r['relname']!=table]}
    return schema

async def build(connections, schema, password_hash, now):
    p=Plan(schema,now); add=p.add; old=now-timedelta(days=25)
    tenant=uid('tenant:hoabinh'); pv=uid('plan-version:professional'); subscription=uid('subscription:hoabinh')
    sa=await connections['iam_db'].fetchval("SELECT a.account_id FROM account a JOIN account_role_assignment x USING(account_id) JOIN role r USING(role_id) WHERE r.code='SUPER_ADMIN' AND x.status='ACTIVE' AND a.status='ACTIVE' ORDER BY a.created_at LIMIT 1")
    if not sa: raise RuntimeError('Bootstrap a real Super Admin first; this seed never creates a Super Admin.')
    account_ids={key:uid('account:'+key) for key,*_ in ACCOUNTS}
    aa=account_ids['aa']; company_ids=[uid('company:'+str(i)) for i in range(1,6)]
    bo_ids=[account_ids['bo'+str(i)] for i in range(1,5)]+[account_ids['pending']]
    roles={r['code']:r['role_id'] for r in await connections['iam_db'].fetch("SELECT code,role_id FROM role WHERE role_type='SYSTEM'")}
    if set(roles)!={'SUPER_ADMIN','ASSOCIATION_ADMIN','BUSINESS_OWNER'}: raise RuntimeError('Canonical SYSTEM roles required.')
    for key,email,name,role in ACCOUNTS:
        existing=await connections['iam_db'].fetchrow('SELECT account_id,creation_source FROM account WHERE lower(email)=lower($1)',email)
        if existing and existing['account_id']!=account_ids[key]:
            raise RuntimeError(f'Existing real account email collision: {email}; password and role not overwritten.')
        add('iam_db','account',account_id=account_ids[key],email=email,display_name=name,phone='09000000'+str(10+len(p.rows)),
            status='ACTIVE',email_verified_at=old,creation_source='INVITATION' if role in ('ASSOCIATION_ADMIN','CUSTOM') else 'SELF_REGISTRATION',
            created_by_account_id=sa if role=='ASSOCIATION_ADMIN' else aa if role=='CUSTOM' else None,created_at=old,updated_at=old,status_changed_at=old)
        add('iam_db','account_security_state',account_id=account_ids[key],security_stamp=uid('stamp:'+key),updated_at=old)
        add('iam_db','password_credential',account_id=account_ids[key],password_hash=password_hash[list(account_ids).index(key)],algorithm='ASPNETCORE_IDENTITY_PBKDF2_V3',password_changed_at=old,must_change_password=False,credential_version=1)
    custom=uid('role:staff');add('iam_db','role',role_id=custom,code='HOABINH_OPERATIONS',name='Nhân sự vận hành',description=MARK+' Quản lý hội viên, sự kiện và thông báo.',role_type='CUSTOM',owner_scope_type='TENANT',owner_scope_id=tenant,status='ACTIVE',created_by_account_id=aa,created_at=old,updated_at=old)
    permissions=await connections['iam_db'].fetch("SELECT permission_id,code FROM permission WHERE status='ACTIVE' AND is_custom_assignable")
    allowed={'COMMUNITY_CONTENT_READ','COMMUNITY_CONTENT_MANAGE','COMMUNITY_EVENT_READ','COMMUNITY_EVENT_MANAGE','COMMUNITY_VOTING_READ','COMMUNITY_VOTING_MANAGE','INSIGHTS_REPORT_READ','TENANT_PROFILE_READ'}
    for r in permissions:
        if r['code'] in allowed:add('iam_db','role_permission',role_id=custom,permission_id=r['permission_id'],granted_by_account_id=aa,granted_at=old)
    for key,*_,role in ACCOUNTS:
        if role is None:continue
        scope='COMPANY' if role=='BUSINESS_OWNER' else 'TENANT'
        target=company_ids[int(key[-1])-1] if scope=='COMPANY' else tenant
        add('iam_db','account_role_assignment',assignment_id=uid('assignment:'+key),account_id=account_ids[key],role_id=custom if role=='CUSTOM' else roles[role],target_scope_type=scope,target_scope_id=target,status='ACTIVE',grant_source_type='DOMAIN_EVENT' if role!='CUSTOM' else 'MANUAL',grant_source_id=uid('grant:'+key),effective_from=old,created_at=old)
    add('iam_db','inbox_message',event_id=uid('aa-provenance'),event_type='platform.association-administrator-created.v1',producer_service='platform-tenant-service',aggregate_type='Account',aggregate_id=aa,payload_version=1,payload={'accountId':str(aa),'tenantId':str(tenant),'developmentSeed':MARK},occurred_at=old,received_at=old,processed_at=old,status='PROCESSED')
    context={'tenant':tenant,'aa':aa,'sa':sa,'companies':company_ids,'owners':bo_ids,'accounts':account_ids,'pv':pv,'subscription':subscription}
    await platform(p,context,connections,old,now)
    await company(p,context,old,now)
    await community(p,context,old,now)
    await billing(p,context,connections,old,now)
    await networking(p,context,old,now)
    await notification(p,context,connections,old,now)
    await ai(p,context,old,now)
    await insights(p,context,connections,old,now)
    return p,context

async def platform(p,x,connections,old,now):
    a=p.add;t=x['tenant'];aa=x['aa'];sa=x['sa'];pv=x['pv'];registration=uid('association-registration')
    a('platform_tenant_db','platform_plans',plan_id=uid('plan:professional'),code='DEMO_HOABINH_YEAR',name='Gói phát triển Hiệp hội - Mẫu',description=MARK+' Gói năm gồm sự kiện, Voting, B2B, AI và báo cáo.',status='ACTIVE',created_at=old)
    x['models']=[{'providerCode':'demo-ollama-local','modelCode':'demo-chat'},{'providerCode':'demo-ollama-local','modelCode':'demo-embedding'}]
    a('platform_tenant_db','plan_versions',plan_version_id=pv,plan_id=uid('plan:professional'),version_no=1,price_amount=Decimal(3600000),billing_period='YEARLY',effective_from=old,created_at=old,ai_model_policy_json=dumps([{'ProviderCode':v['providerCode'],'ModelCode':v['modelCode']} for v in x['models']]))
    feature_ids={r['code']:r['feature_id'] for r in await connections['platform_tenant_db'].fetch('SELECT code,feature_id FROM feature_definitions')}
    quota_ids={r['code']:r['quota_id'] for r in await connections['platform_tenant_db'].fetch('SELECT code,quota_id FROM quota_definitions')}
    x['quotas']={}
    limits={'ACTIVE_MEMBERS':100,'EVENTS_PER_MONTH':10,'AI_OUTPUT_TOKENS':1024,'AI_TOKENS_PER_DAY':50000,'AI_TOKENS_PER_MONTH':500000}
    for path in sorted((ROOT/'services').glob('*/contracts/package-capabilities.json')):
        catalog=json.loads(path.read_text(encoding='utf-8-sig'))
        for f in catalog['features']:
            fid=feature_ids.get(f['code'],uid('feature:'+f['code']))
            if f['code'] not in feature_ids:a('platform_tenant_db','feature_definitions',feature_id=fid,code=f['code'],name=f['name'],description=f['description'],status='ACTIVE')
            a('platform_tenant_db','plan_version_features',plan_version_id=pv,feature_id=fid)
        for z in catalog['quotas']:
            zid=quota_ids.get(z['code'],uid('quota:'+z['code']));x['quotas'][z['code']]=zid
            if z['code'] not in quota_ids:a('platform_tenant_db','quota_definitions',quota_id=zid,code=z['code'],name=z['name'],description=z['description'],unit=z['unit'])
            a('platform_tenant_db','plan_version_quotas',plan_version_id=pv,quota_id=zid,limit_value=Decimal(limits.get(z['code'],100)))
    a('platform_tenant_db','tenants',tenant_id=t,tenant_code='DEMO-HOABINH-20261013',legal_name='Hiệp hội Doanh nghiệp Hòa Bình (Dữ liệu mẫu)',status='ACTIVE',created_at=old,updated_at=old+timedelta(days=2),provisioned_at=old+timedelta(days=2),activated_at=old+timedelta(days=2))
    a('platform_tenant_db','tenant_profiles',tenant_id=t,display_name='Hiệp hội Doanh nghiệp Hòa Bình',short_name='HBBA',description=MARK+' Hiệp hội mô phỏng kết nối sản xuất, công nghệ và logistics.',website_url='https://hoabinh.example.test',contact_email='contact.hoabinh@example.test',contact_phone='0900000100',address_text='Địa chỉ mô phỏng: 123 Đường Kết Nối, TP. Hồ Chí Minh',updated_at=old)
    a('platform_tenant_db','tenant_branding',tenant_id=t,primary_color='#176B87',secondary_color='#64CCC5',updated_at=old)
    a('platform_tenant_db','association_registrations',association_registration_id=registration,submitted_by_account_id=aa,legal_name='Hiệp hội Doanh nghiệp Hòa Bình (Dữ liệu mẫu)',short_name='HBBA',contact_email='contact.hoabinh@example.test',contact_phone='0900000100',address_text='Địa chỉ hiệp hội mô phỏng',representative_name=ACCOUNTS[0][2],representative_email=ACCOUNTS[0][1],requested_plan_version_id=pv,status='ESTABLISHED',approved_tenant_id=t,established_at=old,established_by_account_id=sa,created_at=old,updated_at=old)
    a('platform_tenant_db','association_registration_history',association_registration_history_id=uid('association-history'),association_registration_id=registration,from_status='PENDING_CREATION',to_status='ESTABLISHED',changed_by_account_id=sa,changed_at=old)
    a('platform_tenant_db','tenant_subscriptions',subscription_id=x['subscription'],tenant_id=t,plan_version_id=pv,status='ACTIVE',starts_at=old+timedelta(days=2),ends_at=old+timedelta(days=367),auto_renew=False,billing_invoice_id=uid('invoice:platform'),operation='INITIAL',created_at=old,updated_at=old+timedelta(days=2))
    a('platform_tenant_db','tenant_status_history',history_id=uid('tenant-history'),tenant_id=t,from_status='PROVISIONING',to_status='ACTIVE',changed_by_account_id=sa,changed_at=old+timedelta(days=2),ip_address='127.0.0.1')
    for code,zid in x['quotas'].items():
        if code.startswith('AI_'):continue
        month=now.replace(day=1,hour=0,minute=0,second=0,microsecond=0)
        end=(month.replace(day=28)+timedelta(days=4)).replace(day=1)
        a('platform_tenant_db','tenant_usage_snapshots',usage_snapshot_id=uid('usage:'+code),tenant_id=t,quota_id=zid,usage_value=Decimal(2 if code=='ACTIVE_MEMBERS' else 3),period_start=month,period_end=end,captured_at=now)
    sr=uid('support-request');a('platform_tenant_db','support_requests',support_request_id=sr,tenant_id=t,requester_account_id=aa,category='TECHNICAL',subject=MARK+' Hướng dẫn cấu hình gói',description='Yêu cầu mẫu đã được giải quyết; không phải ticket thật.',status='RESOLVED',created_at=old+timedelta(days=3),resolved_at=old+timedelta(days=4))
    a('platform_tenant_db','support_access_grants',grant_id=uid('support-grant'),support_request_id=sr,granted_to_account_id=sa,scope_code='TENANT_PROFILE_READ',reason=MARK+' Quyền hỗ trợ đã hết hạn.',granted_at=old+timedelta(days=3),expires_at=old+timedelta(days=4),revoked_at=old+timedelta(days=4))

async def company(p,x,old,now):
    # Preserve the deterministic ID of the old seed catalog after its rename.
    a=p.add;t=x['tenant'];aa=x['aa'];sa=x['sa'];x['members']=[];package=uid('tier:standard');x['package']=package;offer=uid('membership-package-version:standard:1');x['package_version']=offer
    a('company_membership_db','Industry',industry_id=uid('industry:manufacturing'),code='DEMO_MANUFACTURING',name='Sản xuất và dịch vụ (mẫu)',status='ACTIVE')
    a('company_membership_db','MembershipPackage',package_id=package,tenant_id=t,code='DEMO_STANDARD',name='Gói hội viên theo năm',description=MARK+' Phí hội viên 1.200.000 mỗi năm.',status='ACTIVE',created_at=old,updated_at=old,price=Decimal(1200000),billing_cycle='YEARLY',benefits='Kết nối doanh nghiệp và tham dự chương trình hội viên',current_version=1,current_version_id=offer)
    a('company_membership_db','MembershipPackageVersion',package_version_id=offer,package_id=package,version=1,name='Gói hội viên theo năm',description=MARK+' Gói hội viên theo năm.',benefits='Kết nối doanh nghiệp và tham dự chương trình hội viên',price=Decimal(1200000),billing_cycle='YEARLY',created_at=old)

    names=['Công ty Minh Phát','Công ty An Việt','Logistics Đông Nam','Công nghệ Thiên Minh','Doanh nghiệp Đang Hoàn Thiện']
    for i,(co,owner) in enumerate(zip(x['companies'],x['owners'])):
        reg=uid('registration:'+str(i));approved=i<4
        a('company_membership_db','Company',company_id=co,tax_id='99000000'+str(10+i),legal_name=names[i]+' (mẫu)',display_name=names[i],status='ACTIVE' if approved else 'PENDING_VERIFICATION',founded_date=date(2018+i,3,15),website_url=f'https://company-{i+1}.example.test',description=MARK+' Doanh nghiệp mô phỏng có nhu cầu kết nối, cung ứng và chuyển đổi số.',company_size='SMALL',verified_at=old if approved else None,created_at=old-timedelta(days=2),updated_at=old)
        a('company_membership_db','BusinessRegistration',registration_id=reg,applicant_account_id=owner,company_id=co,status='APPROVED' if approved else 'NEED_MORE_INFO',submitted_at=old-timedelta(days=1),reviewed_by_account_id=sa,reviewed_at=old if approved else None,decision_reason=None,created_at=old-timedelta(days=2),updated_at=old)
        key,checksum=p.pdf('registration',reg,'business-certificate-'+str(i))
        a('company_membership_db','BusinessRegistrationDocument',document_id=uid('business-document:'+str(i)),registration_id=reg,document_type='BUSINESS_REGISTRATION_CERTIFICATE',file_name=f'giay-dang-ky-mau-{i+1}.pdf',object_key=key,content_type='application/pdf',checksum_sha256=checksum,uploaded_at=old-timedelta(days=1))
        a('company_membership_db','BusinessRegistrationHistory',history_id=uid('business-history:'+str(i)),registration_id=reg,from_status='SUBMITTED',to_status='APPROVED' if approved else 'NEED_MORE_INFO',reason=None if approved else 'Vui lòng bổ sung thông tin đại diện doanh nghiệp.',changed_by_account_id=sa,changed_at=old)
        a('company_membership_db','CompanyRepresentative',representative_id=uid('representative:'+str(i)),company_id=co,account_id=owner,full_name_snapshot=names[i]+' - Đại diện mẫu',position_title='Giám đốc',is_primary=True,status='ACTIVE',created_at=old)
        a('company_membership_db','CompanyContact',company_contact_id=uid('contact:'+str(i)),company_id=co,contact_type='EMAIL',label='Liên hệ kinh doanh',value=f'contact-{i+1}@example.test',is_primary=True,visibility_level='PUBLIC',created_at=old,updated_at=old)
        a('company_membership_db','CompanyIndustry',company_id=co,industry_id=uid('industry:manufacturing'),is_primary=True)
        a('company_membership_db','CompanyMarket',company_market_id=uid('market:'+str(i)),company_id=co,market_type='DOMESTIC_REGION',market_code='VN-SOUTH',market_name='Miền Nam',is_primary=True)
        a('company_membership_db','CompanyCapability',capability_id=uid('capability:'+str(i)),company_id=co,name='Cung ứng và triển khai giải pháp',description=MARK+' Sản xuất, logistics, phần mềm và hỗ trợ chuyển đổi số.',visibility_level='PUBLIC',status='ACTIVE',created_at=old,updated_at=old)
        a('company_membership_db','ProductService',product_service_id=uid('product:'+str(i)),company_id=co,name='Giải pháp '+['thiết bị','bao bì','logistics','phần mềm','tư vấn'][i],description=MARK+' Sản phẩm/dịch vụ mô phỏng.',category_text='Dịch vụ doanh nghiệp',visibility_level='PUBLIC',status='ACTIVE',created_at=old,updated_at=old)
        for resource in ['PROFILE','CONTACT','PRODUCT_SERVICE','CAPABILITY']:
            a('company_membership_db','CompanyVisibilityPolicy',visibility_policy_id=uid('visibility:'+str(i)+resource),company_id=co,resource_type=resource,visibility_level='PUBLIC',updated_at=old)
        if not approved:continue
        invitation=uid('membership-invitation:'+str(i));app=uid('application:'+str(i));member=uid('membership:'+str(i))
        active=i<2
        a('company_membership_db','MembershipInvitation',invitation_id=invitation,tenant_id=t,company_id=co,proposed_package_id=package,invited_by_account_id=aa,status='ACCEPTED',expires_at=old+timedelta(days=15),responded_by_account_id=owner,responded_at=old+timedelta(days=2),created_at=old+timedelta(days=1))
        a('company_membership_db','MembershipApplication',application_id=app,tenant_id=t,company_id=co,status='APPROVED',submitted_by_account_id=owner,submitted_at=old+timedelta(days=3),reviewed_by_account_id=aa,reviewed_at=old+timedelta(days=4),created_at=old+timedelta(days=2),updated_at=old+timedelta(days=4),invitation_id=invitation)
        # These examples have already selected a package and obtained an invoice;
        # PENDING_FEE examples still have no paid term or active member access.
        a('company_membership_db','Membership',membership_id=member,tenant_id=t,company_id=co,package_id=package,source_type='APPLICATION',source_id=app,status='ACTIVE' if active else 'PENDING_FEE',starts_at=old+timedelta(days=5) if active else None,ends_at=old+timedelta(days=370) if active else None,activated_at=old+timedelta(days=5) if active else None,billing_invoice_id=uid('invoice:membership:'+str(i)),created_at=old+timedelta(days=4),updated_at=old+timedelta(days=5))
        a('company_membership_db','MembershipPackageSubscription',subscription_id=app,membership_id=member,package_version_id=offer,client_request_id=uid('package-purchase:'+str(i)),billing_invoice_id=uid('invoice:membership:'+str(i)),status='PAID' if active else 'PENDING',due_at=now+timedelta(days=15),starts_at=old+timedelta(days=5) if active else None,ends_at=old+timedelta(days=370) if active else None,created_at=old+timedelta(days=4))
        a('company_membership_db','MembershipHistory',history_id=uid('membership-history:'+str(i)),membership_id=member,event_type='ACTIVATED' if active else 'APPROVED_PENDING_FEE',from_status='PENDING_FEE' if active else None,to_status='ACTIVE' if active else 'PENDING_FEE',to_package_id=package if active else None,reason=MARK+' Lịch sử mô phỏng.',changed_by_account_id=aa,occurred_at=old+timedelta(days=5))
        a('company_membership_db','MembershipContact',membership_contact_id=uid('membership-contact:'+str(i)),membership_id=member,account_id=owner,full_name=names[i]+' - Đại diện',position_title='Giám đốc',email=ACCOUNTS[1+i][1] if i<2 else f'contact-{i+1}@example.test',phone='09000002'+str(10+i),is_primary=True,created_at=old)
        a('company_membership_db','MembershipChangeRequest',change_request_id=uid('membership-change:'+str(i)),membership_id=member,request_type='LEAVE_ASSOCIATION',requested_by_account_id=owner,reason=MARK+' Yêu cầu mẫu đã hủy.',status='CANCELLED',created_at=old+timedelta(days=6))
        if active:
            a('company_membership_db','MemberOffer',member_offer_id=uid('offer:'+str(i)),membership_id=member,title='Ưu đãi dành cho hội viên',description=MARK+' Giảm 10% phí tư vấn (mô phỏng).',valid_from=old,valid_to=now+timedelta(days=60),status='ACTIVE',created_by_account_id=owner,created_at=old,updated_at=old)
        x['members'].append({'company':co,'owner':owner,'member':member,'app':app,'active':active,'i':i})

async def community(p,x,old,now):
    a=p.add;t=x['tenant'];aa=x['aa'];x['events']=[];category=uid('content-category')
    a('community_event_db','content_categories',category_id=category,tenant_id=t,name='Hoạt động hội viên',description=MARK,status='ACTIVE',created_at=old)
    for i,title in enumerate(['Hội thảo kết nối chuỗi cung ứng','Chuyển đổi số cho doanh nghiệp','Kế hoạch chương trình hội viên']):
        event=uid('event:'+str(i));past=i==0;start=now+timedelta(days=-7 if past else 10+i*4);end=start+timedelta(hours=3)
        a('community_event_db','events',event_id=event,tenant_id=t,title=MARK+' '+title,description='Chương trình mô phỏng phục vụ kiểm tra chức năng và thống kê.',visibility='MEMBERS_ONLY',status=['COMPLETED','OPEN','DRAFT'][i],venue_name='Trung tâm Hội nghị Hòa Bình (mẫu)',address_text='Địa chỉ hội nghị mô phỏng',capacity=100,registration_opens_at=old,registration_closes_at=start-timedelta(hours=1),starts_at=start,ends_at=end,payment_required=False,created_by_account_id=aa,created_at=now-timedelta(days=10),updated_at=now-timedelta(days=1))
        x['events'].append(event)
        a('community_event_db','event_schedule_items',schedule_item_id=uid('schedule:'+str(i)),event_id=event,title='Trao đổi và kết nối doanh nghiệp',description=MARK,starts_at=start,ends_at=end,sort_order=1)
        if i==2:continue
        for m in x['members'][:2]:
            reg=uid(f'event-registration:{i}:{m["i"]}')
            a('community_event_db','event_registrations',registration_id=reg,event_id=event,account_id=m['owner'],company_id=m['company'],membership_id=m['member'],status='CONFIRMED',registered_at=now-timedelta(days=9))
            if past:
                a('community_event_db','attendances',attendance_id=uid('attendance:'+str(m['i'])),event_id=event,registration_id=reg,checked_in_at=start+timedelta(minutes=10),method='MANUAL',checked_in_by_account_id=aa)
                a('community_event_db','offline_checkin_operations',client_operation_id=uid('offline:'+str(m['i'])),event_id=event,registration_id=reg,device_id='DEMO-STAFF-DEVICE',client_checked_in_at=start+timedelta(minutes=11),received_at=start+timedelta(minutes=12),result='DUPLICATE')
    article=uid('article');a('community_event_db','articles',article_id=article,tenant_id=t,category_id=category,title=MARK+' Lịch hoạt động và quyền lợi hội viên',summary='Thông tin mô phỏng về chương trình và quyền lợi.',body='Hiệp hội tổ chức kết nối doanh nghiệp, tập huấn chuyển đổi số và chia sẻ cơ hội hợp tác. Đây là dữ liệu mẫu.',status='PUBLISHED',visibility='TARGETED',author_account_id=aa,published_at=now-timedelta(days=6),created_at=now-timedelta(days=8),updated_at=now-timedelta(days=6))
    a('community_event_db','article_audiences',article_audience_id=uid('article-audience'),article_id=article,audience_type='MEMBERSHIP_PACKAGE',audience_id=x['package'])
    a('community_event_db','article_media',article_media_id=uid('article-media'),article_id=article,media_type='VIDEO_LINK',external_url='https://video.example.test/hoabinh-introduction',sort_order=1)
    survey=uid('survey');question=uid('survey-question');option=uid('survey-option')
    a('community_event_db','surveys',survey_id=survey,tenant_id=t,title=MARK+' Khảo sát nhu cầu hỗ trợ',description='Khảo sát mẫu đã đóng.',status='CLOSED',anonymous_response=False,opens_at=now-timedelta(days=15),closes_at=now-timedelta(days=3),created_by_account_id=aa,created_at=now-timedelta(days=16))
    a('community_event_db','survey_audiences',survey_audience_id=uid('survey-audience'),survey_id=survey,audience_type='ALL_MEMBERS')
    a('community_event_db','survey_questions',question_id=question,survey_id=survey,question_text='Doanh nghiệp ưu tiên hỗ trợ nào?',question_type='SINGLE_CHOICE',is_required=True,sort_order=1)
    a('community_event_db','survey_options',option_id=option,question_id=question,option_text='Kết nối đối tác và khách hàng',sort_order=1)
    for m in x['members'][:2]:
        response=uid('survey-response:'+str(m['i']));answer=uid('survey-answer:'+str(m['i']))
        a('community_event_db','survey_responses',response_id=response,survey_id=survey,account_id=m['owner'],company_id=m['company'],submitted_at=now-timedelta(days=5))
        a('community_event_db','survey_answers',answer_id=answer,response_id=response,question_id=question)
        a('community_event_db','survey_answer_options',answer_id=answer,option_id=option)
    for n in range(2):
        session=uid('voting:'+str(n));closed=n==0;opt=[uid(f'voting-option:{n}:{i}') for i in range(2)]
        a('community_event_db','voting_sessions',voting_session_id=session,tenant_id=t,title=MARK+(' Thông qua kế hoạch hoạt động' if closed else 'Chọn chủ đề hội thảo tiếp theo'),description='Biểu quyết mẫu: mỗi hội viên một phiếu.',status='CLOSED' if closed else 'OPEN',opens_at=now-timedelta(days=7),closes_at=now+timedelta(days=-2 if closed else 14),result_visibility='PUBLISHED_AFTER_CLOSE',decision_rule='SIMPLE_MAJORITY',eligibility_snapshotted_at=now-timedelta(days=8),closed_at=now-timedelta(days=2) if closed else None,published_at=now-timedelta(days=1) if closed else None,created_by_account_id=aa,created_at=now-timedelta(days=9))
        for i,text in enumerate(['Đồng ý','Không đồng ý'] if closed else ['Chuyển đổi số','Kết nối chuỗi cung ứng']):
            a('community_event_db','voting_options',voting_option_id=opt[i],voting_session_id=session,option_text=text,sort_order=i+1)
        for m in x['members'][:2]:
            eligibility=uid(f'eligibility:{n}:{m["i"]}');voted=now-timedelta(days=4) if closed else None
            a('community_event_db','vote_eligibilities',vote_eligibility_id=eligibility,voting_session_id=session,membership_id=m['member'],created_at=now-timedelta(days=8))
            a('community_event_db','vote_participations',vote_participation_id=uid(f'participation:{n}:{m["i"]}'),vote_eligibility_id=eligibility,has_voted=closed,voted_at=voted)
            if closed:a('community_event_db','ballots',ballot_id=uid('ballot:'+str(m['i'])),voting_session_id=session,voting_option_id=opt[0],submitted_at=voted)

async def billing(p,x,connections,old,now):
    a=p.add;t=x['tenant'];aa=x['aa'];channel=await connections['billing_payment_db'].fetchval("SELECT payment_channel_id FROM \"PaymentChannel\" WHERE code='PAYOS'")
    if not channel:
        channel=uid('payment-channel');a('billing_payment_db','PaymentChannel',payment_channel_id=channel,code='PAYOS',provider_code='PAYOS',channel_type='ONLINE_GATEWAY',display_name='PayOS',status='INACTIVE')
    cfg=uid('payment-configuration');a('billing_payment_db','TenantPaymentConfiguration',tenant_payment_configuration_id=cfg,tenant_id=t,payment_channel_id=channel,destination_type='MERCHANT_ACCOUNT',destination_reference='DEMO-NOT-A-REAL-MERCHANT',verification_method='WEBHOOK',is_default=False,status='INACTIVE',created_at=old,updated_at=old)
    a('billing_payment_db','ChargeRule',charge_rule_id=uid('event-charge-rule'),tenant_id=t,charge_type='EVENT_FEE',source_ref_id=x['events'][0],amount=Decimal(150000),billing_cycle='ONE_TIME',effective_from=old,status='INACTIVE',created_at=old)
    invoices=[(uid('invoice:platform'),'PLATFORM_SUBSCRIPTION',x['subscription'],'TENANT',t,'PLATFORM',None,3600000,True)]
    invoices += [(uid('invoice:membership:'+str(m['i'])),'MEMBERSHIP_FEE',m['app'],'COMPANY',m['company'],'TENANT',t,1200000,m['active']) for m in x['members']]
    x['transactions']=[]
    for n,(inv,source,source_id,payer,payer_id,payee,payee_id,amount,paid) in enumerate(invoices):
        a('billing_payment_db','Invoice',invoice_id=inv,tenant_id=t,payer_type=payer,payer_id=payer_id,payee_type=payee,payee_id=payee_id,source_type=source,source_id=source_id,invoice_number=f'DEMO-20261013-{n+1:03}',subtotal=Decimal(amount),total_amount=Decimal(amount),paid_amount=Decimal(amount if paid else 0),status='PAID' if paid else 'ISSUED',issued_at=old+timedelta(days=4),due_at=now+timedelta(days=15),paid_at=old+timedelta(days=5) if paid else None,created_at=old+timedelta(days=4),updated_at=old+timedelta(days=5))
        a('billing_payment_db','InvoiceLine',invoice_line_id=uid('invoice-line:'+str(n)),invoice_id=inv,description_snapshot=MARK+(' Phí gói nền tảng - một năm' if source=='PLATFORM_SUBSCRIPTION' else ' Phí gói hội viên - một năm'),quantity=Decimal(1),unit_price=Decimal(amount),amount=Decimal(amount),source_type='PLAN_VERSION' if source=='PLATFORM_SUBSCRIPTION' else 'MEMBERSHIP_PACKAGE_VERSION',source_id=x['pv'] if source=='PLATFORM_SUBSCRIPTION' else x['package_version'])
        a('billing_payment_db','InvoiceStatusHistory',invoice_status_history_id=uid('invoice-history:'+str(n)),invoice_id=inv,from_status='ISSUED' if paid else 'DRAFT',to_status='PAID' if paid else 'ISSUED',reason=MARK+' Lịch sử mô phỏng, không có giao dịch thật.',changed_by_type='SYSTEM',changed_at=old+timedelta(days=5))
        intent=uid('payment-intent:'+str(n));transaction=uid('payment-transaction:'+str(n))
        a('billing_payment_db','PaymentIntent',payment_intent_id=intent,invoice_id=inv,payment_channel_id=channel,tenant_payment_configuration_id=cfg if payer=='COMPANY' else None,destination_reference_snapshot='DEMO-NOT-A-REAL-MERCHANT',client_request_id=uid('payment-request:'+str(n)),requested_amount=Decimal(amount),status='SUCCEEDED' if paid else 'CANCELLED',provider_reference=str(202610130000001+n),expires_at=old+timedelta(days=6),created_at=old+timedelta(days=4),updated_at=old+timedelta(days=5))
        a('billing_payment_db','PaymentTransaction',payment_transaction_id=transaction,payment_intent_id=intent,payment_channel_id=channel,provider_transaction_id=f'DEMO-TRANSACTION-{n}',transaction_type='PAYMENT',amount=Decimal(amount),status='SUCCEEDED' if paid else 'FAILED',occurred_at=old+timedelta(days=5),verified_at=old+timedelta(days=5) if paid else None,failure_code=None if paid else 'DEMO_CANCELLED',created_at=old+timedelta(days=5))
        a('billing_payment_db','PaymentReminder',payment_reminder_id=uid('payment-reminder:'+str(n)),invoice_id=inv,reminder_type='UPCOMING_DUE',scheduled_at=now+timedelta(days=14),status='CANCELLED')
        if paid:
            a('billing_payment_db','PaymentAllocation',payment_allocation_id=uid('allocation:'+str(n)),payment_transaction_id=transaction,invoice_id=inv,allocated_amount=Decimal(amount),allocated_at=old+timedelta(days=5))
            a('billing_payment_db','Receipt',receipt_id=uid('receipt:'+str(n)),invoice_id=inv,payment_transaction_id=transaction,receipt_number=f'DEMO-RECEIPT-{n}',issued_at=old+timedelta(days=5))
            x['transactions'].append((transaction,amount))
    a('billing_payment_db','PaymentWebhookEvent',payment_webhook_event_id=uid('webhook'),provider_code='PAYOS',provider_event_id='DEMO-NON-PROVIDER-EVENT',event_type='DEMO_LOCAL_ONLY',payload={'developmentSeed':MARK,'isRealProviderPayment':False},signature_valid=False,received_at=old+timedelta(days=5),processed_at=old+timedelta(days=5),status='REJECTED')

async def networking(p,x,old,now):
    a=p.add;t=x['tenant'];co=x['companies'];owners=x['owners'];x['needs']=[]
    for m in x['members']:
        i=m['i'];company=m['company']
        a('b2b_networking_db','CompanySearchProjection',CompanyId=company,DisplayName=['Công ty Minh Phát','Công ty An Việt','Logistics Đông Nam','Công nghệ Thiên Minh'][i],Description=MARK+' Sản xuất logistics phần mềm kết nối doanh nghiệp',ProfileVisibility='PUBLIC',Status='ACTIVE',SourceVersion=1,UpdatedAt=old)
        a('b2b_networking_db','CompanyIndustryProjection',CompanyId=company,IndustryId=uid('industry:manufacturing'),IndustryName='Sản xuất và dịch vụ',IsPrimary=True)
        a('b2b_networking_db','CompanyCapabilityProjection',CapabilityId=uid('capability:'+str(i)),CompanyId=company,Name='Cung ứng và triển khai giải pháp',Description=MARK+' Sản xuất logistics phần mềm',VisibilityLevel='PUBLIC',Status='ACTIVE',SourceVersion=1,UpdatedAt=old)
        a('b2b_networking_db','CompanyMembershipProjection',MembershipId=m['member'],TenantId=t,CompanyId=company,PackageId=x['package'],Status='ACTIVE' if m['active'] else 'PENDING_FEE',SourceVersion=1,UpdatedAt=old)
        if not m['active']:continue
        need=uid('need:'+str(i));x['needs'].append(need)
        a('b2b_networking_db','BusinessNeed',BusinessNeedId=need,CompanyId=company,CreatedByAccountId=m['owner'],Title=MARK+(' Cần mua giải pháp sản xuất và logistics' if i==0 else ' Cung cấp giải pháp sản xuất và logistics'),Description='Cần kết nối doanh nghiệp cùng hiệp hội để triển khai giải pháp sản xuất, phần mềm và logistics.',NeedType='BUY' if i==0 else 'SELL',Visibility='ASSOCIATION_SCOPED',Status='ACTIVE',ValidFrom=old,ValidUntil=now+timedelta(days=90),PublishedAt=old,CreatedAt=old,UpdatedAt=old)
        a('b2b_networking_db','BusinessNeedScope',BusinessNeedId=need,TenantId=t,AddedAt=old)
        a('b2b_networking_db','NeedRecommendationSet',BusinessNeedId=need,TenantId=t,Attempts=0,SubjectVersion=1,CandidateSetVersion=sha('seed-candidates'),AiRecommendationRunId=uid('ai-run:'+str(i)),GeneratedAt=now,Version=1)
        recommended=co[1-i];values=dict(BusinessNeedId=need,TenantId=t,CompanyId=recommended,LexicalScore=0.75,CandidateSourceVersion=1)
        if any(c['column_name']=='ScoreKind' for c in p.schema['b2b_networking_db']['NeedRecommendationItem']['columns']):values['ScoreKind']='LEXICAL_FTS'
        a('b2b_networking_db','NeedRecommendationItem',**values)
        a('b2b_networking_db','NeedRecommendationFeedback',BusinessNeedId=need,RecommendedCompanyId=recommended,FirstRecommendedAt=now,SeenAt=now)
        a('b2b_networking_db','BusinessCard',BusinessCardId=uid('business-card:'+str(i)),CompanyId=company,OwnerAccountId=m['owner'],DisplayName=ACCOUNTS[i+1][2],PositionTitle='Giám đốc',QrTokenHash=hashlib.sha256(os.urandom(32)).digest(),Status='REVOKED',IssuedAt=old,ExpiresAt=old+timedelta(days=1))
    a('b2b_networking_db','SavedPost',SavedPostId=uid('saved-post'),AccountId=owners[0],CompanyId=co[0],BusinessNeedId=x['needs'][1],SavedAt=now)
    connection=uid('connection');conversation=uid('conversation');first,second=sorted(co[:2],key=lambda c:c.int)
    a('b2b_networking_db','Connection',ConnectionId=connection,CompanyAId=first,CompanyBId=second,RequestedByCompanyId=co[0],Status='CONNECTED',RequestedAt=old+timedelta(days=10),ConnectedAt=old+timedelta(days=11),Version=1)
    a('b2b_networking_db','ConnectionContext',ConnectionContextId=uid('connection-context'),ConnectionId=connection,TenantId=t,SourceType='DIRECT',CreatedAt=old+timedelta(days=10))
    a('b2b_networking_db','ConnectionHistory',ConnectionHistoryId=uid('connection-history'),ConnectionId=connection,FromStatus='PENDING',ToStatus='CONNECTED',ChangedByAccountId=owners[1],Reason=MARK,OccurredAt=old+timedelta(days=11))
    a('b2b_networking_db','Conversation',ConversationId=conversation,ConnectionId=connection,CompanyAId=first,CompanyBId=second,Status='ACTIVE',CreatedAt=old+timedelta(days=11))
    for i,content in enumerate(['Chào anh/chị, doanh nghiệp chúng tôi muốn trao đổi cơ hội hợp tác.','Chúng tôi sẵn sàng trao đổi nhu cầu và tổ chức buổi gặp mặt.']):
        message=uid('message:'+str(i));a('b2b_networking_db','Message',MessageId=message,ConversationId=conversation,SenderAccountId=owners[i],SenderCompanyId=co[i],MessageType='TEXT',Content=MARK+' '+content,SentAt=now-timedelta(days=3)+timedelta(minutes=i))
        a('b2b_networking_db','MessageReceipt',MessageId=message,RecipientAccountId=owners[1-i],DeliveredAt=now-timedelta(days=3)+timedelta(minutes=i+1),ReadAt=now-timedelta(days=3)+timedelta(minutes=i+2))
    meeting=uid('meeting');a('b2b_networking_db','Meeting',MeetingId=meeting,ConnectionId=connection,Title=MARK+' Trao đổi phương án hợp tác',Description='Cuộc hẹn trực tiếp mô phỏng.',MeetingType='OFFLINE',LocationText='Phòng họp hiệp hội (mẫu)',StartsAt=now+timedelta(days=5),EndsAt=now+timedelta(days=5,hours=1),Status='CONFIRMED',CreatedByAccountId=owners[0],CreatedAt=now-timedelta(days=1),Version=1)
    for i in range(2):a('b2b_networking_db','MeetingParticipant',MeetingParticipantId=uid('meeting-participant:'+str(i)),MeetingId=meeting,CompanyId=co[i],AccountId=owners[i],ResponseStatus='ACCEPTED',RespondedAt=now-timedelta(days=1))
    a('b2b_networking_db','MeetingHistory',MeetingHistoryId=uid('meeting-history'),MeetingId=meeting,EventType='CONFIRMED',Details=MARK,ChangedByAccountId=owners[1],OccurredAt=now-timedelta(days=1))
    outcome=uid('outcome');a('b2b_networking_db','ConnectionOutcome',ConnectionOutcomeId=outcome,ConnectionId=connection,ReportedByCompanyId=co[0],OutcomeType='POTENTIAL_PARTNER',Summary=MARK+' Hai doanh nghiệp đang đánh giá cơ hội hợp tác.',ReportedAt=now)
    a('b2b_networking_db','OutcomeConfirmation',OutcomeConfirmationId=uid('outcome-confirmation'),ConnectionOutcomeId=outcome,CompanyId=co[1],Status='CONFIRMED',Comment='Thông tin mẫu được hai bên xác nhận.',ConfirmedAt=now)

async def notification(p,x,connections,old,now):
    a=p.add;existing={r['code']:dict(r) for r in await connections['notification_db'].fetch('SELECT notification_topic_id,code FROM notification_topic')}
    topic=uid('notification-topic:community')
    a('notification_db','notification_topic',notification_topic_id=topic,code='DEMO_COMMUNITY_ACTIVITY',name='Hoạt động hội viên (mẫu)',is_mandatory=False,status='ACTIVE')
    template=uid('notification-template');version=uid('notification-version')
    a('notification_db','notification_template',notification_template_id=template,notification_topic_id=topic,code='DEMO_COMMUNITY_ACTIVITY',name='Thông báo hoạt động hội viên',status='ACTIVE')
    a('notification_db','notification_template_version',template_version_id=version,notification_template_id=template,version_no=1,channel='IN_APP',subject_template=None,body_template='Hiệp hội có chương trình mới dành cho hội viên.',created_at=old,activated_at=old,is_active=True)
    for i,key in enumerate(['aa','bo1','bo2','staff']):
        notification_id=uid('notification:'+key);recipient=uid('notification-recipient:'+key)
        a('notification_db','notification',notification_id=notification_id,tenant_id=x['tenant'],notification_topic_id=topic,template_code='DEMO_COMMUNITY_ACTIVITY',title=MARK+' Lịch hoạt động hiệp hội',body='Chương trình mẫu: kết nối doanh nghiệp và chia sẻ kinh nghiệm.',source_service='community-event-service',source_event_id=uid('notification-source:'+key),source_object_type='Event',source_object_id=x['events'][1],created_at=now-timedelta(days=1))
        a('notification_db','notification_recipient',notification_recipient_id=recipient,notification_id=notification_id,account_id=x['accounts'][key],in_app_status='UNREAD' if i%2==0 else 'READ',read_at=None if i%2==0 else now,created_at=now-timedelta(days=1))
        a('notification_db','delivery_attempt',delivery_attempt_id=uid('notification-delivery:'+key),notification_recipient_id=recipient,channel='IN_APP',attempt_no=1,status='DELIVERED',attempted_at=now-timedelta(days=1),delivered_at=now-timedelta(days=1))
        a('notification_db','notification_preference',notification_preference_id=uid('notification-preference:'+key),account_id=x['accounts'][key],notification_topic_id=topic,channel='IN_APP',is_enabled=True,updated_at=now)
    a('notification_db','notification_schedule',notification_schedule_id=uid('notification-schedule'),tenant_id=x['tenant'],topic_code='DEMO_COMMUNITY_ACTIVITY',source_object_type='Event',source_object_id=x['events'][1],scheduled_at=now+timedelta(days=9),status='CANCELLED',created_at=now)

async def ai(p,x,old,now):
    a=p.add;t=x['tenant'];provider=uid('ai-provider');chat=uid('ai-model:chat');embedding=uid('ai-model:embedding')
    # No credential or network call is performed. Operator enables installed models explicitly.
    a('ai_db','ai_providers',id=provider,code='demo-ollama-local',display_name='Ollama local - Dữ liệu mẫu',provider_kind='LOCAL',adapter_type='OPENAI_COMPATIBLE',base_url='http://localhost:11434/v1',is_enabled=False,created_at=old,updated_at=old)
    for mid,code,name,kind in [(chat,'demo-chat','qwen2.5:3b','CHAT'),(embedding,'demo-embedding','nomic-embed-text','EMBEDDING')]:
        a('ai_db','ai_models',id=mid,provider_id=provider,code=code,display_name=MARK+' '+name,provider_model_name=name,model_kind=kind,context_window=8192,max_output_tokens=1024,is_enabled=False,created_at=old,updated_at=old)
    a('ai_db','ai_entitlement_projections',tenant_id=t,capability_code='AI_ACCESS',is_entitled=True,effective_from=now,effective_until=now+timedelta(minutes=5),source_subscription_id=x['subscription'],source_plan_version_id=x['pv'],source_revision=1,source_evaluated_at=now,synced_at=now,ai_models=[{'provider_code':v['providerCode'],'model_code':v['modelCode']} for v in x['models']],ai_token_policy={'max_output_tokens':1024,'daily_total_token_budget':50000,'monthly_total_token_budget':500000})
    source=uid('ai-context-source');document=uid('ai-context-document');content=MARK+' Hiệp hội Hòa Bình hỗ trợ kết nối doanh nghiệp, hội thảo và chuyển đổi số. Hội viên tiêu chuẩn có phí 1.200.000 mỗi năm.'
    a('ai_db','ai_context_sources',id=source,tenant_id=t,source_type='TENANT_DOCUMENT',external_source_id='demo-local-guide',display_name='Hướng dẫn hội viên (mẫu)',is_active=True,created_at=old,updated_at=old)
    a('ai_db','ai_context_documents',id=document,source_id=source,external_document_id='demo-member-guide',source_version='1',title='Quyền lợi hội viên - Mẫu',content_sha256=sha(content),is_active=True,created_at=old,updated_at=old)
    a('ai_db','ai_context_chunks',id=uid('ai-context-chunk'),document_id=document,chunk_index=0,content=content,content_sha256=sha(content),character_count=len(content),token_estimate=len(content)//4,created_at=old)
    for i,m in enumerate(x['members'][:2]):
        profile=MARK+' Doanh nghiệp sản xuất, logistics và công nghệ thuộc hiệp hội Hòa Bình.'
        a('ai_db','ai_match_candidates',id=uid('ai-candidate:'+str(i)),tenant_id=t,candidate_type='COMPANY',external_candidate_id='b2b:'+str(m['company']),source_version='1',display_name=['Công ty Minh Phát','Công ty An Việt'][i],profile_text=profile,profile_sha256=sha(profile),is_active=True,expires_at=now+timedelta(minutes=5),created_at=old,updated_at=old)
    for i,subject in enumerate(x['needs']):
        suffix=str(i);run=uid('ai-run:'+suffix);candidate=uid('ai-candidate:'+str(1-i));result=uid('ai-result:'+suffix)
        a('ai_db','ai_recommendation_runs',id=run,tenant_id=t,subject_type='NEED',external_subject_id=str(subject),subject_version='1',query_sha256=sha('seed query'),request_fingerprint=sha('seed request '+suffix),candidate_set_fingerprint=sha('seed candidates'),idempotency_key='DEMO:'+suffix,top_k=10,status='SUCCEEDED',candidate_count=1,started_at=now-timedelta(hours=1),completed_at=now-timedelta(hours=1)+timedelta(seconds=1),created_at=now-timedelta(hours=1),updated_at=now-timedelta(hours=1))
        a('ai_db','ai_recommendation_results',id=result,recommendation_run_id=run,candidate_id=candidate,rank=1,score=0.75,score_kind='LEXICAL_FTS',reason_code='LEXICAL_MATCH',created_at=now-timedelta(hours=1))
    day=now.replace(hour=0,minute=0,second=0,microsecond=0);month=day.replace(day=1);next_month=(month.replace(day=28)+timedelta(days=4)).replace(day=1)
    for kind,start,end in [('DAILY',day,day+timedelta(days=1)),('MONTHLY',month,next_month)]:
        a('ai_db','ai_token_usage_periods',id=uid('ai-period:'+kind),tenant_id=t,period_kind=kind,period_start_utc=start,period_end_utc=end,used_tokens=1000,reserved_tokens=0,created_at=now,updated_at=now)
    conversation=uid('ai-conversation');a('ai_db','ai_conversations',id=conversation,tenant_id=t,owner_service_subject='company-membership-service',external_actor_id=str(x['aa']),is_active=False,expires_at=now+timedelta(days=30),created_at=now-timedelta(days=1),updated_at=now)
    execution_ids=[]
    for i,capability in enumerate(['assistant.answer','b2b.recommendation.explain']):
        execution=uid('ai-execution:'+str(i));execution_ids.append(execution)
        a('ai_db','ai_executions',id=execution,tenant_id=t,capability=capability,provider_id=provider,model_id=chat,correlation_id='DEMO-LOCAL-NO-PROVIDER-CALL:'+str(i),idempotency_key='DEMO:execution:'+str(i),status='SUCCEEDED',started_at=now-timedelta(hours=2),completed_at=now-timedelta(hours=2)+timedelta(seconds=2),input_tokens=300,output_tokens=200,total_tokens=500,request_fingerprint=sha('sample execution:'+str(i)),context_fingerprint=sha(content),retrieved_chunk_count=1,prompt_key='DEMO_LOCAL_ONLY',prompt_version='1',created_at=now-timedelta(hours=2),updated_at=now-timedelta(hours=2))
        a('ai_db','ai_token_budget_reservations',id=uid('ai-reservation:'+str(i)),execution_id=execution,tenant_id=t,daily_period_id=uid('ai-period:DAILY'),monthly_period_id=uid('ai-period:MONTHLY'),estimated_input_tokens=300,reserved_output_tokens=200,reserved_total_tokens=500,final_accounted_tokens=500,accounting_source='ESTIMATED_RESERVATION',status='FINALIZED',finalized_at=now-timedelta(hours=2)+timedelta(seconds=2),created_at=now-timedelta(hours=2),updated_at=now-timedelta(hours=2))
    for n,(role,text) in enumerate([('USER',MARK+' Hiệp hội hỗ trợ doanh nghiệp như thế nào?'),('ASSISTANT',MARK+' Hội viên có thể tham gia hoạt động kết nối, hội thảo và nhận thông tin cơ hội hợp tác. Đây là câu trả lời mẫu, không do provider tạo.')],1):
        a('ai_db','ai_conversation_messages',id=uid('ai-conversation-message:'+str(n)),conversation_id=conversation,sequence_number=n,role=role,content=text,content_sha256=sha(text),execution_id=execution_ids[0],created_at=now-timedelta(hours=2)+timedelta(seconds=n))
    explanation=MARK+' Gợi ý mẫu dựa trên thông tin ngành và nhu cầu; chưa gọi AI provider.'
    a('ai_db','ai_recommendation_explanations',id=uid('ai-explanation'),tenant_id=t,recommendation_run_id=uid('ai-run:0'),recommendation_result_id=uid('ai-result:0'),execution_id=execution_ids[1],idempotency_key='DEMO:explanation',input_fingerprint=sha(explanation),prompt_key='DEMO_LOCAL_ONLY',prompt_version='1',explanation_text=explanation,explanation_sha256=sha(explanation),created_at=now-timedelta(hours=2)+timedelta(seconds=3))

async def insights(p,x,connections,old,now):
    a=p.add;t=x['tenant'];aa=x['aa'];sa=x['sa'];start=now.replace(hour=0,minute=0,second=0,microsecond=0)-timedelta(days=1);end=start+timedelta(days=1)
    for i,(action,actor,resource,target,category) in enumerate([('TENANT_CREATED',sa,'Tenant',t,'ADMIN'),('BUSINESS_REGISTRATION_APPROVED',sa,'Company',x['companies'][0],'BUSINESS'),('MEMBERSHIP_APPROVED',aa,'Membership',x['members'][0]['member'],'BUSINESS'),('VOTING_OPENED',aa,'VotingSession',uid('voting:1'),'BUSINESS')]):
        a('insights_audit_db','AuditEvent',audit_event_id=uid('audit:'+str(i)),tenant_id=None if actor==sa else t,category=category,action=action,actor_type='ACCOUNT',actor_id=actor,resource_type=resource,resource_id=target,result='SUCCESS',ip_address='127.0.0.1',correlation_id=uid('audit-correlation:'+str(i)),metadata={'developmentSeed':MARK,'simulated':True,'actorDisplayName':'Super Admin' if actor==sa else ACCOUNTS[0][2]},occurred_at=start+timedelta(hours=i+1),ingested_at=now)
    definitions=await connections['insights_audit_db'].fetch('SELECT metric_definition_id,code,domain,unit FROM "MetricDefinition" WHERE status=\'ACTIVE\'')
    # Source-backed snapshots are normally generated by OwnerSyncWorker. Never
    # invent values under canonical codes: gather current counts after insertion.
    x['metric_definitions']=[dict(d) for d in definitions]
    # Export jobs retain demonstrably empty/failed histories, no nonexistent files.
    a('insights_audit_db','ReportExportJob',report_export_job_id=uid('report-export'),tenant_id=t,requested_by_account_id=aa,report_code='membership',filter_json={'developmentSeed':MARK},format='CSV',status='FAILED',requested_at=old,completed_at=old+timedelta(minutes=1))
    a('insights_audit_db','AuditExportJob',audit_export_job_id=uid('audit-export'),tenant_id=t,requested_by_account_id=aa,filter_json={'developmentSeed':MARK},status='FAILED',requested_at=old,completed_at=old+timedelta(minutes=1))

# These tables are NOT sample business data. Leaving them empty (or preserving
# existing real rows) is required to avoid invalid secrets, fake login sessions,
# obsolete per-tenant overrides and startup/retry/email side effects.
EXCLUSIONS={
    'billing_payment_db':{'MerchantCredential'},
    'iam_db':{'account_action_token','device','session','refresh_token','mfa_factor','mfa_recovery_code'},
    'platform_tenant_db':{'tenant_settings','tenant_feature_overrides','tenant_quota_overrides'},
    'community_event_db':{'checkin_tokens'},
    'b2b_networking_db':{'AiCandidateSync','MessageAttachment'},
    'notification_db':{'device_token'},
    'ai_db':{'ai_tenant_configurations','ai_engagement_analyses'},
    'insights_audit_db':{'EngagementRiskProjection'},
}

async def execute(plan,connections):
    counts=Counter()
    depths={}
    def depth(db,table,visiting=()):
        key=(db,table)
        if key in depths:return depths[key]
        if table in visiting:raise RuntimeError(f'Cyclic seed dependencies: {db}.{table}')
        depths[key]=1+max([depth(db,d,visiting+(table,)) for d in plan.schema[db][table]['dependencies']],default=0)
        return depths[key]
    ordered=sorted(plan.rows,key=lambda row:(DATABASES.index(row[0]),depth(row[0],row[1])))
    for db,table,values in ordered:
        meta=plan.schema[db][table];pk=meta['pk']
        if not pk or not set(pk)<=values.keys():raise RuntimeError(f'Missing PK {db}.{table}')
        names=list(values);args=[]
        for name in names:
            v=values[name];col=next(c for c in meta['columns'] if c['column_name']==name)
            if col['udt_name'] in ('json','jsonb') and not isinstance(v,str):v=dumps(v)
            args.append(v)
        sql=f'INSERT INTO public.{q(table)} ({",".join(map(q,names))}) VALUES ({",".join("$"+str(i+1) for i in range(len(names)))}) ON CONFLICT ({",".join(map(q,pk))}) DO NOTHING'
        try: result=await connections[db].execute(sql,*args)
        except Exception as error:
            # Never print parameters/password/ciphertext or server DETAIL.
            raise RuntimeError(f'{db}.{table}: {type(error).__name__}, constraint={getattr(error,"constraint_name",None)}') from None
        counts[db+'.'+table]+=int(result.rsplit(' ',1)[-1])
    return counts

async def metrics(connections,plan,x,now):
    """Use owner HTTP-independent SQL aggregates; only recognized real metrics."""
    company=connections['company_membership_db'];community=connections['community_event_db'];b2b=connections['b2b_networking_db'];billing_db=connections['billing_payment_db'];platform_db=connections['platform_tenant_db']
    tenant=x['tenant'];defs={d['code']:d for d in x['metric_definitions']};inserted=0
    flows=[
        ('MEMBERSHIP_CREATED',company,'SELECT count(*) FROM "Membership" WHERE tenant_id=$1 AND created_at >= $2 AND created_at < $3'),
        ('EVENT_CREATED',community,'SELECT count(*) FROM events WHERE tenant_id=$1 AND created_at >= $2 AND created_at < $3'),
        ('ATTENDANCE_RECORDED',community,'SELECT count(*) FROM attendances a JOIN events e USING(event_id) WHERE e.tenant_id=$1 AND a.checked_in_at >= $2 AND a.checked_in_at < $3'),
        ('SURVEY_RESPONSES',community,'SELECT count(*) FROM survey_responses r JOIN surveys s USING(survey_id) WHERE s.tenant_id=$1 AND r.submitted_at >= $2 AND r.submitted_at < $3'),
        ('OUTCOMES',b2b,'SELECT count(*) FROM "ConnectionOutcome" o WHERE EXISTS(SELECT 1 FROM "ConnectionContext" c WHERE c."ConnectionId"=o."ConnectionId" AND c."TenantId"=$1) AND o."ReportedAt" >= $2 AND o."ReportedAt" < $3'),
        ('PAYMENT_COLLECTED',billing_db,'SELECT sum(a.allocated_amount) FROM "PaymentAllocation" a JOIN "PaymentTransaction" t USING(payment_transaction_id) JOIN "Invoice" i USING(invoice_id) WHERE i.tenant_id=$1 AND t.transaction_type=\'PAYMENT\' AND t.status=\'SUCCEEDED\' AND t.verified_at >= $2 AND t.verified_at < $3'),
    ]
    stocks=[
        ('MEMBERSHIP_ACTIVE',company,'SELECT count(*) FROM "Membership" WHERE tenant_id=$1 AND status=\'ACTIVE\''),
        ('MEMBERSHIP_SUSPENDED',company,'SELECT count(*) FROM "Membership" WHERE tenant_id=$1 AND status=\'SUSPENDED\''),
        ('EVENT_TOTAL',community,'SELECT count(*) FROM events WHERE tenant_id=$1'),
        ('REGISTRATION_CONFIRMED',community,'SELECT count(*) FROM event_registrations r JOIN events e USING(event_id) WHERE e.tenant_id=$1 AND r.status=\'CONFIRMED\''),
        ('CONTENT_PUBLISHED',community,'SELECT count(*) FROM articles WHERE tenant_id=$1 AND status=\'PUBLISHED\''),
        ('BUSINESS_NEEDS',b2b,'SELECT count(*) FROM "BusinessNeed" n WHERE EXISTS(SELECT 1 FROM "BusinessNeedScope" s WHERE s."BusinessNeedId"=n."BusinessNeedId" AND s."TenantId"=$1)'),
        ('CONNECTIONS',b2b,'SELECT count(*) FROM "Connection" n WHERE n."Status"=\'CONNECTED\' AND EXISTS(SELECT 1 FROM "ConnectionContext" s WHERE s."ConnectionId"=n."ConnectionId" AND s."TenantId"=$1)'),
        ('MEETINGS',b2b,'SELECT count(*) FROM "Meeting" n WHERE EXISTS(SELECT 1 FROM "ConnectionContext" s WHERE s."ConnectionId"=n."ConnectionId" AND s."TenantId"=$1)'),
        ('INVOICE_PAID',billing_db,'SELECT count(*) FROM "Invoice" WHERE tenant_id=$1 AND status=\'PAID\''),
        ('INVOICE_UNPAID',billing_db,'SELECT count(*) FROM "Invoice" WHERE tenant_id=$1 AND status IN (\'ISSUED\',\'OVERDUE\',\'PARTIALLY_PAID\')'),
    ]
    sql='INSERT INTO "MetricSnapshot" (metric_snapshot_id,metric_definition_id,tenant_id,dimension_type,period_start,period_end,numeric_value,captured_at) VALUES($1,$2,$3,\'NONE\',$4,$5,$6,$7) ON CONFLICT DO NOTHING'
    async def save(code,scope,start,end,value):
        nonlocal inserted
        if code not in defs or value is None:return
        result=await connections['insights_audit_db'].execute(sql,uid(f'metric:{code}:{scope}:{start}'),defs[code]['metric_definition_id'],scope,start,end,Decimal(value),now)
        inserted+=int(result.rsplit(' ',1)[-1])
    today=now.replace(hour=0,minute=0,second=0,microsecond=0)
    for days in range(28,-1,-1):
        start=today-timedelta(days=days);end=start+timedelta(days=1)
        for code,db,query in flows:await save(code,tenant,start,end,await db.fetchval(query,tenant,start,end))
    for code,db,query in stocks:await save(code,tenant,today,today+timedelta(days=1),await db.fetchval(query,tenant))
    for code,query in [
        ('TENANTS_TOTAL','SELECT count(*) FROM tenants WHERE $1::uuid IS NULL OR tenant_id=$1'),
        ('TENANTS_ACTIVE','SELECT count(*) FROM tenants WHERE ($1::uuid IS NULL OR tenant_id=$1) AND status=\'ACTIVE\''),
        ('SUBSCRIPTIONS_ACTIVE','SELECT count(*) FROM tenant_subscriptions WHERE ($1::uuid IS NULL OR tenant_id=$1) AND status=\'ACTIVE\' AND starts_at<=CURRENT_TIMESTAMP AND ends_at>CURRENT_TIMESTAMP')]:
        for scope in (None,tenant):await save(code,scope,today,today+timedelta(days=1),await platform_db.fetchval(query,scope))
    return inserted

async def remove_old(connections,plan):
    """Remove ONLY prior demo owners with exact known ID/code ownership."""
    removed=Counter()
    iam=connections['iam_db']
    # The retired IAM fixtures were BOOTSTRAP accounts with these exact IDs/emails.
    # Reject removal if a role/MFA/session was subsequently granted by a user.
    emails=['dev.active1@example.test','dev.active2@example.test','dev.pending@example.test','dev.locked@example.test','dev.suspended@example.test','dev.deactivated@example.test']
    for i,email in enumerate(emails,1):
        account=uuid.UUID(f'10000000-0000-0000-0000-{i:012}')
        exists=await iam.fetchval("SELECT EXISTS(SELECT 1 FROM account WHERE account_id=$1 AND email=$2 AND creation_source='BOOTSTRAP')",account,email)
        if not exists:continue
        linked=await iam.fetchval('SELECT EXISTS(SELECT 1 FROM account_role_assignment WHERE account_id=$1) OR EXISTS(SELECT 1 FROM session WHERE account_id=$1) OR EXISTS(SELECT 1 FROM mfa_factor WHERE account_id=$1)',account)
        if linked:raise RuntimeError('Old IAM demo fixture was used after seeding; preserved, manual review required.')
        for table in ['password_credential','account_security_state','account']:
            result=await iam.execute(f'DELETE FROM {q(table)} WHERE account_id=$1',account);removed['iam_db.'+table]+=int(result.rsplit(' ',1)[-1])
    # Old Billing fixture identity owns only its dedicated fictitious tenant.
    bill=connections['billing_payment_db'];tenant=uuid.UUID('51050000-0000-0000-0000-000000001001')
    for table in ['ChargeRule','TenantPaymentConfiguration']:
        for row in await bill.fetch(f'SELECT * FROM {q(table)} WHERE tenant_id=$1',tenant):
            expected={'51050000-0000-0000-0000-000000004001','51050000-0000-0000-0000-000000004002','51050000-0000-0000-0000-000000005001'}
            pk='charge_rule_id' if table=='ChargeRule' else 'tenant_payment_configuration_id'
            if str(row[pk]) not in expected:continue
            if await bill.fetchval('SELECT EXISTS(SELECT 1 FROM "Invoice" WHERE tenant_id=$1)',tenant):raise RuntimeError('Old Billing fixtures have real invoice dependencies; preserved.')
            result=await bill.execute(f'DELETE FROM {q(table)} WHERE {q(pk)}=$1',row[pk]);removed['billing_payment_db.'+table]+=int(result.rsplit(' ',1)[-1])
    return removed


async def normalize_demo_order_codes(connections,plan):
    """Repair only untouched demo order codes; never delete invoices or payment evidence."""
    bill=connections['billing_payment_db'];changed=0
    invoices={v['invoice_id']:v for db,table,v in plan.rows if db=='billing_payment_db' and table=='Invoice'}
    transactions={v['payment_transaction_id']:v for db,table,v in plan.rows if db=='billing_payment_db' and table=='PaymentTransaction'}
    for db,table,values in plan.rows:
        if db!='billing_payment_db' or table!='PaymentIntent':continue
        existing=await bill.fetchrow('SELECT i.provider_reference,i.destination_reference_snapshot,i.invoice_id,c.provider_code,'
            'v.invoice_number FROM "PaymentIntent" i JOIN "Invoice" v ON v.invoice_id=i.invoice_id '
            'JOIN "PaymentChannel" c ON c.payment_channel_id=i.payment_channel_id WHERE i.payment_intent_id=$1',values['payment_intent_id'])
        if existing is None or existing['provider_reference']==values['provider_reference']:continue
        invoice=invoices[values['invoice_id']]
        index=int(invoice['invoice_number'].rsplit('-',1)[-1])-1
        if (existing['invoice_id']!=values['invoice_id'] or existing['invoice_number']!=invoice['invoice_number']
            or existing['provider_code']!='PAYOS' or existing['destination_reference_snapshot']!='DEMO-NOT-A-REAL-MERCHANT'
            or existing['provider_reference']!=f'DEMO-PAYMENT-{index}'):
            raise RuntimeError('Seed payment ownership changed; preserved, manual review required.')
        rows=await bill.fetch('SELECT payment_transaction_id,provider_transaction_id FROM "PaymentTransaction" '
            'WHERE payment_intent_id=$1',values['payment_intent_id'])
        for row in rows:
            expected=transactions.get(row['payment_transaction_id'])
            if expected is None or row['provider_transaction_id']!=expected['provider_transaction_id']:
                raise RuntimeError('Seed payment has non-demo transaction evidence; preserved, manual review required.')
        changed+=int((await bill.execute('UPDATE "PaymentIntent" SET provider_reference=$1 '
            'WHERE payment_intent_id=$2',values['provider_reference'],values['payment_intent_id'])).rsplit(' ',1)[-1])
    return changed

async def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--apply',action='store_true',help='Commit into the existing LOCAL databases.')
    options=parser.parse_args()
    if os.environ.get('BIZCONNECT_ENVIRONMENT')!='Development':raise RuntimeError('Set BIZCONNECT_ENVIRONMENT=Development explicitly.')
    if not os.environ.get('BIZCONNECT_LOCAL_PG_PASSWORD'):raise RuntimeError('Set BIZCONNECT_LOCAL_PG_PASSWORD.')
    OUT.mkdir(parents=True,exist_ok=True)
    anchor_file=OUT/'anchor.json'
    if anchor_file.exists():now=datetime.fromisoformat(json.loads(anchor_file.read_text())['anchor'])
    else:
        now=datetime.now(timezone.utc).replace(microsecond=0)
        anchor_file.write_text(dumps({'anchor':now.isoformat(),'dataset':MARK}),encoding='utf-8')
    hashed=iam_hash();connections={};transactions={};committed=[]
    try:
        for db in DATABASES:
            c=await connect(db);connections[db]=c
            if await c.fetchval('SELECT current_database()')!=db:raise RuntimeError('Wrong database.')
            tx=c.transaction();await tx.start();transactions[db]=tx
            await c.execute("SET LOCAL lock_timeout='10s'")
            await c.execute('SELECT pg_advisory_xact_lock(13102026,1)')
        schema=await inspect(connections)
        plan,x=await build(connections,schema,hashed,now)
        removed=await remove_old(connections,plan)
        normalized=await normalize_demo_order_codes(connections,plan)
        inserted=await execute(plan,connections)
        inserted['insights_audit_db.MetricSnapshot']=await metrics(connections,plan,x,now)
        manifest=[{'database':db,'table':table,'pk':{k:str(values[k]) for k in schema[db][table]['pk']}} for db,table,values in plan.rows]
        if options.apply:
            # Write real evidence files before committing references; a rollback
            # can leave harmless seed-owned files, never dangling document rows.
            project=ROOT/'services/company-membership-service/src/BizConnect.CompanyMembership.API'
            config=json.loads((project/'appsettings.Development.json').read_text(encoding='utf-8-sig'))
            root=config.get('DocumentStorage',{}).get('RootPath')
            storage=(Path(root) if Path(root).is_absolute() else project/root).resolve() if root else project/'.local/documents'
            storage.mkdir(parents=True,exist_ok=True)
            for parent in [storage,*storage.parents]:
                if parent.is_symlink() or parent.is_junction():raise RuntimeError('Unsafe document path.')
            for key,data in plan.files.items():
                target=storage/key
                if target.exists() and target.read_bytes()!=data:raise RuntimeError('Seed document ownership collision.')
                target.write_bytes(data)
            # Commit IAM last so a failing service transaction never exposes new
            # login accounts early. These are separate databases, not XA atomic.
            for db in [d for d in DATABASES if d!='iam_db']+['iam_db']:
                await transactions[db].commit();committed.append(db);transactions.pop(db)
            (OUT/'manifest.json').write_text(dumps(manifest),encoding='utf-8')
        else:
            for tx in transactions.values():await tx.rollback()
            transactions={}
        coverage=[]
        for db,tables in schema.items():
            touched={table for d,table,_ in plan.rows if d==db}
            if db=='insights_audit_db':touched.add('MetricSnapshot')
            for table in sorted(tables):
                reason='SEEDED' if table in touched else 'PRESERVED REFERENCE/REAL CONFIG' if table in ('permission','permission_scope','role_permission','notification_provider','email_configuration','MetricDefinition') else 'MIGRATION HISTORY' if table in ('__EFMigrationsHistory','alembic_version') else 'SECURITY/RUNTIME/LEGACY - NOT FABRICATED' if table in EXCLUSIONS.get(db,set()) or 'inbox' in table.lower() or 'outbox' in table.lower() else 'SOURCE SYNC / EXISTING DATA'
                coverage.append({'database':db,'table':table,'status':reason})
        report={'mode':'APPLIED' if options.apply else 'ROLLBACK VALIDATED','dataset':MARK,'new_rows':dict(inserted),'old_demo_rows_deleted':dict(removed),'demo_order_codes_normalized':normalized,'accounts':[{'role':r,'email':e,'password':PASSWORD,'accountId':str(x['accounts'][k])} for k,e,_,r in ACCOUNTS],'tenantId':str(x['tenant']),'schemaChanged':False,'mailSent':False,'realProviderCalled':False,'demoProviderEnabled':False,'coverage':coverage,'committedDatabases':committed}
        (OUT/'report.json').write_text(dumps(report),encoding='utf-8')
        print(report['mode'],sum(inserted.values()),'insertions;',len({(db,t) for db,t,_ in plan.rows}),'tables in 9 databases; no mail/DDL.')
    except Exception:
        if committed:print('PARTIAL COMMIT:',','.join(committed),'remaining databases rolled back; do not assume completion.')
        raise
    finally:
        for tx in transactions.values():
            try:await tx.rollback()
            except Exception:pass
        for c in connections.values():await c.close()

if __name__=='__main__':
    try:asyncio.run(main())
    except Exception as error:
        if isinstance(error,RuntimeError):print(str(error))
        else:print('Seed failed:',type(error).__name__,'(values/secrets suppressed)')
        raise SystemExit(1) from None
