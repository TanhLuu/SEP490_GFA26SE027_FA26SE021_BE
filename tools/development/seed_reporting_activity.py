"""Opt-in, insert-only local Development fixtures for source-backed reporting.

Requires the AI service venv (asyncpg). Never creates DB/schema, emits outbox
messages, sends email, marks payments successful, or changes existing records.
"""
import argparse
import asyncio
from collections import Counter
from datetime import date, datetime, timedelta, timezone
from decimal import Decimal
import json
import os
from pathlib import Path
import uuid

import asyncpg

NAMESPACE = uuid.UUID('9ed91c79-dbb7-4567-bd80-299708d63b45')
TENANTS = [uuid.UUID(f'de900000-0000-4000-8000-00000000010{i}') for i in (1, 2)]
MARKER = '[SEED DEV]'


def identifier(anchor, name):
    return uuid.uuid5(NAMESPACE, f'reporting-activity-v1:{anchor}:{name}')


def quote(name):
    return '"' + name.replace('"', '""') + '"'


async def connect(database):
    return await asyncpg.connect(host='localhost', port=5432, database=database,
        user=os.environ.get('BIZCONNECT_LOCAL_PG_USER', 'postgres'),
        password=os.environ['BIZCONNECT_LOCAL_PG_PASSWORD'], timeout=10,
        server_settings={'application_name': 'bizconnect-development-reporting-seed', 'search_path': 'public'})


async def context():
    p, c, i = await connect('platform_tenant_db'), await connect('company_membership_db'), await connect('iam_db')
    try:
        async with p.transaction(readonly=True), c.transaction(readonly=True), i.transaction(readonly=True):
            tenants = await p.fetch('SELECT tenant_id,legal_name,status FROM public.tenants WHERE tenant_id=ANY($1::uuid[])', TENANTS)
            if len(tenants) != 2 or any(t['status'] != 'ACTIVE' for t in tenants):
                raise ValueError('Both existing development associations must be ACTIVE')
            members = [dict(r) for r in await c.fetch('''SELECT m.membership_id,m.tenant_id,m.company_id,m.tier_id,r.account_id
                FROM public."Membership" m JOIN public."Company" co USING(company_id)
                JOIN public."CompanyRepresentative" r USING(company_id)
                WHERE m.tenant_id=ANY($1::uuid[]) AND m.status='ACTIVE' AND co.status='ACTIVE' AND r.status='ACTIVE'
                ORDER BY m.tenant_id,m.company_id,r.account_id''', TENANTS)]
            admins = await i.fetch('''SELECT ar.target_scope_id,ar.account_id FROM public.account_role_assignment ar
                JOIN public.role r USING(role_id) JOIN public.account a USING(account_id)
                WHERE ar.target_scope_id=ANY($1::uuid[]) AND ar.target_scope_type='TENANT'
                AND ar.status='ACTIVE' AND a.status='ACTIVE' AND r.code='ASSOCIATION_ADMIN'
                AND ar.effective_from<=CURRENT_TIMESTAMP AND (ar.expires_at IS NULL OR ar.expires_at>CURRENT_TIMESTAMP)
                ORDER BY ar.account_id''', TENANTS)
            actors = {}
            for r in admins: actors.setdefault(r['target_scope_id'], r['account_id'])
            if any(t not in actors or not any(m['tenant_id'] == t for m in members) for t in TENANTS):
                raise ValueError('Existing AA and ACTIVE company representative required in each tenant')
            unique = {}
            for m in members: unique.setdefault((m['tenant_id'],m['company_id']),m)
            return list(unique.values()), actors
    finally:
        await p.close(); await c.close(); await i.close()


def build_plan(anchor, members, actors):
    base = datetime.combine(date.fromisoformat(anchor), datetime.min.time(), timezone.utc)
    plan = []
    def add(db, table, pk, **values): plan.append((db,table,pk,values))
    def uid(name): return identifier(anchor,name)
    def at(days, hours=2): return base + timedelta(days=days,hours=hours)
    topics = ['Kết nối chuỗi cung ứng', 'Chuyển đổi số doanh nghiệp', 'Nâng cao năng lực xuất khẩu', 'Quản trị vận hành',
        'Gặp gỡ đối tác quý tới', 'Hội thảo phát triển thị trường', 'Tập huấn hồ sơ hội viên', 'Tọa đàm logistics']
    for ti, tenant in enumerate(TENANTS):
        actor = actors[tenant]
        active = [m for m in members if m['tenant_id'] == tenant]
        category = uid(f'category:{tenant}')
        add('community_event_db','content_categories','category_id',category_id=category,tenant_id=tenant,
            name=f'{MARKER} Hoạt động hội viên',description='Dữ liệu mô phỏng nghiệp vụ phục vụ kiểm tra local.',status='ACTIVE',created_at=at(-29))
        for n,topic in enumerate(topics):
            event = uid(f'event:{tenant}:{n}')
            past = n < 4
            start = at(-24 + n * 6 if past else 5+(n-4)*4,2)
            end = start + timedelta(hours=3)
            created = at(-29+n)
            state = 'COMPLETED' if past else ['OPEN','PUBLISHED','DRAFT','CANCELLED'][n-4]
            add('community_event_db','events','event_id',event_id=event,tenant_id=tenant,title=f'{MARKER} {topic}',
                description='Kịch bản mẫu: trao đổi kinh nghiệm, thảo luận tình huống và kết nối doanh nghiệp; không phải sự kiện thật.',
                visibility='MEMBERS_ONLY',status=state,venue_name='Phòng hội thảo hiệp hội',
                address_text='Địa điểm mô phỏng tại TP. Hồ Chí Minh',online_url=None,capacity=50+ti*20,
                registration_opens_at=created,registration_closes_at=start-timedelta(hours=1),starts_at=start,ends_at=end,
                payment_required=False,created_by_account_id=actor,created_at=created,
                updated_at=end+timedelta(hours=1) if past else at(-1),version=1)
            for si,title in enumerate(['Giới thiệu và cập nhật hoạt động','Trao đổi nhu cầu và kết nối']):
                add('community_event_db','event_schedule_items','schedule_item_id',schedule_item_id=uid(f'schedule:{event}:{si}'),
                    event_id=event,title=title,description=f'{MARKER} Nội dung chương trình mẫu',
                    starts_at=start+timedelta(minutes=si*80),ends_at=start+timedelta(minutes=(si+1)*80),sort_order=si+1)
            if past or state == 'OPEN':
                for mi,m in enumerate(active):
                    reg = uid(f'registration:{event}:{m["company_id"]}')
                    registered = created+timedelta(days=1,hours=1)
                    add('community_event_db','event_registrations','registration_id',registration_id=reg,event_id=event,
                        account_id=m['account_id'],company_id=m['company_id'],membership_id=m['membership_id'],
                        status='CONFIRMED',registered_at=registered,cancelled_at=None,billing_invoice_id=None,version=1)
                    # Some confirmed registrants do not attend; attendance is never invented for future events.
                    if past and (n+mi)%4 != 3:
                        add('community_event_db','attendances','attendance_id',attendance_id=uid(f'attendance:{reg}'),
                            event_id=event,registration_id=reg,checked_in_at=start+timedelta(minutes=10+mi*5),
                            method='MANUAL',checked_in_by_account_id=actor)
        for n in range(3):
            published = n != 2
            add('community_event_db','articles','article_id',article_id=uid(f'article:{tenant}:{n}'),tenant_id=tenant,
                category_id=category,title=f'{MARKER} '+['Tổng kết chương trình kết nối doanh nghiệp','Lịch hoạt động hiệp hội tháng tới','Dự thảo hướng dẫn hội viên'][n],
                summary='Nội dung mẫu có số liệu và kế hoạch để kiểm tra hiển thị.',body='Đây là dữ liệu Development. Hiệp hội cập nhật hoạt động, tiếp nhận nhu cầu hợp tác và hướng dẫn hội viên tham gia chương trình.',
                status='PUBLISHED' if published else 'DRAFT',visibility='MEMBERS_ONLY',author_account_id=actor,
                published_at=at(-8+n) if published else None,created_at=at(-10+n),updated_at=at(-8+n),version=1)
        for n in range(2):
            survey = uid(f'survey:{tenant}:{n}')
            add('community_event_db','surveys','survey_id',survey_id=survey,tenant_id=tenant,
                title=f'{MARKER} '+['Đánh giá chương trình hội viên','Khảo sát nhu cầu hỗ trợ doanh nghiệp'][n],
                description='Khảo sát mô phỏng, phản hồi gắn với doanh nghiệp hiện có.',status='CLOSED' if n==0 else 'OPEN',
                anonymous_response=False,opens_at=at(-15),closes_at=at(-2 if n==0 else 12),
                created_by_account_id=actor,created_at=at(-18))
            questions = [uid(f'question:{survey}:{q}') for q in range(2)]
            for q in range(2):
                add('community_event_db','survey_questions','question_id',question_id=questions[q],survey_id=survey,
                    question_text=['Mức độ hài lòng (1–5)','Nhu cầu ưu tiên trong kỳ tiếp theo'][q],question_type='RATING' if q==0 else 'TEXT',is_required=True,sort_order=q+1)
            for mi,m in enumerate(active):
                response = uid(f'response:{survey}:{m["company_id"]}')
                add('community_event_db','survey_responses','response_id',response_id=response,survey_id=survey,
                    account_id=m['account_id'],company_id=m['company_id'],submitted_at=at(-5+mi,4))
                for q in range(2):
                    add('community_event_db','survey_answers','answer_id',answer_id=uid(f'answer:{response}:{q}'),
                        response_id=response,question_id=questions[q],text_value=None if q==0 else 'Mong muốn thêm chương trình kết nối nhà cung cấp và tập huấn chuyển đổi số.',
                        number_value=Decimal(4+mi%2) if q==0 else None)
        for mi,m in enumerate(active):
            for n in range(2):
                need = uid(f'need:{tenant}:{m["company_id"]}:{n}')
                add('b2b_networking_db','BusinessNeed','BusinessNeedId',BusinessNeedId=need,CompanyId=m['company_id'],CreatedByAccountId=m['account_id'],
                    Title=f'{MARKER} '+['Tìm đối tác cung ứng bao bì thân thiện môi trường','Tìm đơn vị triển khai phần mềm quản lý kho'][n],
                    Description='Nhu cầu mẫu: thảo luận yêu cầu kỹ thuật, tiến độ triển khai và khả năng hợp tác; không phải đơn đặt hàng thật.',
                    NeedType='FIND_SUPPLIER' if n==0 else 'SERVICE',Visibility='ASSOCIATION_SCOPED',Status='ACTIVE' if n==0 else 'CLOSED',
                    ValidFrom=at(-20),ValidUntil=at(20),CreatedAt=at(-22),UpdatedAt=at(-3),Version=1)
                add('b2b_networking_db','BusinessNeedScope',('BusinessNeedId','TenantId'),BusinessNeedId=need,TenantId=tenant,AddedAt=at(-22))
        for n in range(2):
            add('b2b_networking_db','TradeOpportunity','TradeOpportunityId',TradeOpportunityId=uid(f'opportunity:{tenant}:{n}'),TenantId=tenant,
                CreatedByAccountId=actor,Title=f'{MARKER} '+['Kết nối nhà mua hàng ngành sản xuất','Chương trình giao thương và phân phối'][n],
                Description='Cơ hội thương mại mô phỏng do hiệp hội công bố; các doanh nghiệp có thể xem và trao đổi nhu cầu.',SourceType='PARTNER_ORG',
                ExternalPartyName='Đối tác mô phỏng Development',Visibility='MEMBERS_ONLY',Status='OPEN' if n==0 else 'DRAFT',ValidUntil=at(30),CreatedAt=at(-12),UpdatedAt=at(-3))
        if len(active) >= 2:
            a,b = sorted(active,key=lambda m:m['company_id'].int)[:2]
            connection = uid(f'connection:{tenant}')
            add('b2b_networking_db','Connection','ConnectionId',ConnectionId=connection,CompanyAId=a['company_id'],CompanyBId=b['company_id'],
                RequestedByCompanyId=a['company_id'],Status='CONNECTED',RequestedAt=at(-18),ConnectedAt=at(-17),ClosedAt=None,Version=1)
            add('b2b_networking_db','ConnectionContext','ConnectionContextId',ConnectionContextId=uid(f'context:{connection}'),ConnectionId=connection,
                TenantId=tenant,SourceType='DIRECT',SourceRefId=None,CreatedAt=at(-18))
            add('b2b_networking_db','Conversation','ConversationId',ConversationId=uid(f'conversation:{connection}'),ConnectionId=connection,
                CompanyAId=a['company_id'],CompanyBId=b['company_id'],Status='ACTIVE',CreatedAt=at(-17))
            for n,status in enumerate(['PENDING','CONNECTED']):
                add('b2b_networking_db','ConnectionHistory','ConnectionHistoryId',ConnectionHistoryId=uid(f'connection-history:{connection}:{n}'),
                    ConnectionId=connection,FromStatus=None if n==0 else 'PENDING',ToStatus=status,ChangedByAccountId=a['account_id'] if n==0 else b['account_id'],
                    Reason=f'{MARKER} Lịch sử kết nối mô phỏng',OccurredAt=at(-18+n))
            for n in range(3):
                meeting = uid(f'meeting:{connection}:{n}')
                start = at(-12+n*5) if n<2 else at(8)
                add('b2b_networking_db','Meeting','MeetingId',MeetingId=meeting,ConnectionId=connection,
                    Title=f'{MARKER} '+['Trao đổi yêu cầu hợp tác','Thảo luận phương án triển khai','Hẹn thống nhất kế hoạch'][n],Description='Buổi làm việc mô phỏng giữa hai hội viên cùng hiệp hội.',
                    MeetingType='OFFLINE',LocationText='Phòng làm việc hiệp hội (mẫu)',MeetingUrl=None,StartsAt=start,EndsAt=start+timedelta(hours=1),
                    Status='COMPLETED' if n<2 else 'PROPOSED',CreatedByAccountId=a['account_id'],CreatedAt=at(-16),Version=1)
                for participant in [a,b]:
                    accepted = n<2 or participant==a
                    add('b2b_networking_db','MeetingParticipant','MeetingParticipantId',MeetingParticipantId=uid(f'participant:{meeting}:{participant["company_id"]}'),
                        MeetingId=meeting,CompanyId=participant['company_id'],AccountId=participant['account_id'],ResponseStatus='ACCEPTED' if accepted else 'PENDING',
                        RespondedAt=at(-15) if accepted else None)
                add('b2b_networking_db','MeetingHistory','MeetingHistoryId',MeetingHistoryId=uid(f'meeting-history:{meeting}'),MeetingId=meeting,
                    EventType='COMPLETED' if n<2 else 'PROPOSED',Details=f'{MARKER} Lịch sử cuộc hẹn mô phỏng',ChangedByAccountId=a['account_id'],
                    OccurredAt=start+timedelta(hours=1) if n<2 else at(-16))
            for n,kind in enumerate(['FOLLOW_UP','POTENTIAL_PARTNER']):
                add('b2b_networking_db','ConnectionOutcome','ConnectionOutcomeId',ConnectionOutcomeId=uid(f'outcome:{connection}:{n}'),ConnectionId=connection,
                    ReportedByCompanyId=a['company_id'],OutcomeType=kind,Summary=f'{MARKER} Đã trao đổi yêu cầu; cần đánh giá năng lực trước khi ký hợp đồng.',ReportedAt=at(-11+n*5))
    # Imported prospective memberships, never activated without actual payment.
    companies = {m['company_id']:m for m in members}
    existing = {(m['tenant_id'],m['company_id']) for m in members}
    for tenant in TENANTS:
        tier = next(m['tier_id'] for m in members if m['tenant_id']==tenant)
        rule = uid(f'charge-rule:{tenant}')
        add('billing_payment_db','ChargeRule','charge_rule_id',charge_rule_id=rule,tenant_id=tenant,charge_type='MEMBERSHIP_FEE',source_ref_id=tier,
            amount=Decimal(600000 if tenant==TENANTS[0] else 900000),billing_cycle='YEARLY',effective_from=at(-30),effective_to=None,status='ACTIVE',created_at=at(-30))
        for ci,company in enumerate(sorted(companies,key=lambda c:c.int)):
            if (tenant,company) in existing: continue
            membership = uid(f'membership:{tenant}:{company}')
            invoice = uid(f'invoice:{membership}')
            overdue = ci==2
            due = at(-2 if overdue else 14)
            issued = at(-9)
            amount = Decimal(600000 if tenant==TENANTS[0] else 900000)
            add('company_membership_db','Membership','membership_id',membership_id=membership,tenant_id=tenant,company_id=company,tier_id=tier,
                source_type='ADMIN_IMPORT',source_id=None,status='PENDING_FEE',starts_at=None,ends_at=None,activated_at=None,billing_invoice_id=invoice,
                created_at=issued,updated_at=issued,version=1)
            add('company_membership_db','MembershipHistory','history_id',history_id=uid(f'membership-history:{membership}'),membership_id=membership,
                event_type='MembershipImported',from_status=None,to_status='PENDING_FEE',from_tier_id=None,to_tier_id=tier,
                reason=f'{MARKER} Hồ sơ nhập mẫu đang chờ thanh toán phí hội viên.',changed_by_account_id=actors[tenant],occurred_at=issued)
            add('billing_payment_db','Invoice','invoice_id',invoice_id=invoice,tenant_id=tenant,payer_type='COMPANY',payer_id=company,payee_type='TENANT',payee_id=tenant,
                source_type='MEMBERSHIP_FEE',source_id=membership,invoice_number=f'SEED-DEV-{anchor.replace("-","")}-{TENANTS.index(tenant)+1}-{ci+1}',
                subtotal=amount,total_amount=amount,paid_amount=Decimal(0),status='OVERDUE' if overdue else 'ISSUED',issued_at=issued,due_at=due,paid_at=None,
                created_at=issued,updated_at=due if overdue else issued,version=1)
            add('billing_payment_db','InvoiceLine','invoice_line_id',invoice_line_id=uid(f'line:{invoice}'),invoice_id=invoice,
                description_snapshot=f'Membership Fee for tier {tier}',quantity=Decimal(1),unit_price=amount,amount=amount,source_type='CHARGE_RULE',source_id=rule)
            for hi,status in enumerate(['DRAFT','ISSUED']+(['OVERDUE'] if overdue else [])):
                add('billing_payment_db','InvoiceStatusHistory','invoice_status_history_id',invoice_status_history_id=uid(f'invoice-history:{invoice}:{hi}'),
                    invoice_id=invoice,from_status=None if hi==0 else ['DRAFT','ISSUED'][hi-1],to_status=status,
                    reason=f'{MARKER} Hóa đơn mẫu, không có giao dịch thanh toán thật.',changed_by_type='SYSTEM',changed_by_id=None,
                    changed_at=due if hi==2 else issued+timedelta(seconds=hi))
    return plan


async def run(args):
    if args.environment != 'Development': raise ValueError('Development only')
    if os.getenv('ASPNETCORE_ENVIRONMENT', 'Development') != 'Development': raise ValueError('Development only')
    anchor = date.fromisoformat(args.anchor_date)
    if anchor != datetime.now(timezone.utc).date() and args.apply:
        # The fixed dated dataset can be rerun later, but cannot originate in the future.
        if anchor > datetime.now(timezone.utc).date(): raise ValueError('Future seed anchor forbidden')
    members, actors = await context()
    plan = build_plan(args.anchor_date,members,actors)
    counts = Counter(f'{db}/{table}' for db,table,_,_ in plan)
    print(json.dumps({'anchor_date':args.anchor_date,'planned':dict(counts),'records':len(plan)},ensure_ascii=True))
    if not args.apply: return
    connections, transactions = {}, {}
    inserted = Counter(); skipped = Counter()
    try:
        # Validate all schemas and write constraints before committing any source database.
        for database in sorted({r[0] for r in plan}):
            conn = connections[database] = await connect(database)
            tx = transactions[database] = conn.transaction()
            await tx.start()
            await conn.execute("SET LOCAL lock_timeout='5s'")
            await conn.execute("SET LOCAL statement_timeout='20s'")
            await conn.execute('SELECT pg_advisory_xact_lock($1)', 910112026)
        for database,table,pk,values in plan:
            conn=connections[database]
            keys=[pk] if isinstance(pk,str) else list(pk)
            where=' AND '.join(f'{quote(k)}=${n+1}' for n,k in enumerate(keys))
            if await conn.fetchval(f'SELECT EXISTS(SELECT 1 FROM public.{quote(table)} WHERE {where})',*[values[k] for k in keys]):
                skipped[f'{database}/{table}']+=1
                continue  # Preserve even user-edited seed records; never UPDATE.
            columns=list(values)
            query=f'INSERT INTO public.{quote(table)} ({",".join(quote(c) for c in columns)}) VALUES ({",".join("$"+str(n+1) for n in range(len(columns)))})'
            await conn.execute(query,*values.values())
            inserted[f'{database}/{table}']+=1
        # Every pending membership points at its own unpaid invoice; source scope and payer match.
        pending=[r[3] for r in plan if r[1]=='Membership']
        for m in pending:
            invoice=await connections['billing_payment_db'].fetchrow('SELECT * FROM public."Invoice" WHERE invoice_id=$1',m['billing_invoice_id'])
            if invoice is None or invoice['payer_id']!=m['company_id'] or invoice['tenant_id']!=m['tenant_id'] or invoice['source_id']!=m['membership_id']:
                raise ValueError('Pending membership invoice mismatch')
        for database in sorted(transactions): await transactions[database].commit()
        evidence={'dataset':'reporting-activity-v1','anchor_date':args.anchor_date,'inserted':dict(inserted),'existing_preserved':dict(skipped),
            'tenant_ids':[str(t) for t in TENANTS],'new_accounts':0,'new_databases':0,'schema_changed':False,'payment_transactions_created':0,
            'note':'Synthetic Development source records. No real payment, email, or AI engagement result is fabricated.'}
        args.evidence.parent.mkdir(parents=True,exist_ok=True)
        args.evidence.write_text(json.dumps(evidence,indent=2),encoding='utf-8')
        print(json.dumps(evidence,ensure_ascii=True))
    except Exception:
        for tx in transactions.values():
            try: await tx.rollback()
            except asyncpg.InterfaceError: pass
        raise
    finally:
        for conn in connections.values(): await conn.close()


if __name__ == '__main__':
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--environment',required=True,choices=['Development'])
    parser.add_argument('--anchor-date',required=True,help='UTC date; reuse this date for idempotent reruns')
    parser.add_argument('--apply',action='store_true')
    parser.add_argument('--evidence',type=Path,default=Path('.artifacts/insights-hardening/seed-report.json'))
    try: asyncio.run(run(parser.parse_args()))
    except Exception as error:
        # Avoid printing connection secrets, SQL values, or driver diagnostics.
        print('SEED_FAILED: '+type(error).__name__)
        raise SystemExit(1)
