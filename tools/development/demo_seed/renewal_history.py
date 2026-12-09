"""Simulated paid terms and engagement observations for the renewal demo.

What it writes, directly in the databases (the APIs cannot create terms dated in the past):
  * Company-Membership: for each eligible ACTIVE demo member, a chain of monthly PAID terms
    on the association's monthly package before the member's current term. A term is renewed when the
    next one starts at its end; it is not renewed when the member came back only 40-100 days later.
    Membership.starts_at moves back to the first term.
  * Insights: one engagement observation 18-29 days before each term end (and its evaluation run), with
    activity counts that make renewal more likely for active, growing members, plus noise.
It first removes the older "DEMO_ASSOCIATION_TRAINING" observations, which carry no renewal outcome.

Identifiers are derived from the member and the term. The demo markers keep simulated observations
out of OBSERVED training. The seed respects choices that associations already made about sharing.

  python renewal_history.py                    seed
  python renewal_history.py check              counts only
  python renewal_history.py mark-demo          preview tags for existing generated observations
  python renewal_history.py mark-demo --apply  apply those tags
"""
import argparse
import asyncio
import math
import random
import uuid
from datetime import date, datetime, time, timedelta, timezone

import db

NS = uuid.UUID("6b1f7c55-3d8e-4f0b-9f2a-8e5d2c1a9b70")
SEED = 20261118
TERM_DAYS = 30
OLDEST_START = date(2025, 12, 1)
LEGACY_DEMO_DATASET = "DEMO_ASSOCIATION_TRAINING_20261118"
DEMO_FEATURES = {"demoHistory": True, "demoDataset": "DEMO_RENEWAL_HISTORY_20261118"}
UNTAGGED_OBSERVATION = "features_json->>'demoHistory' IS DISTINCT FROM 'true' AND features_json->>'demoDataset' IS NULL"
LEGACY_OBSERVATION = """features_json->>'demoDataset'=$1
    OR (features_json->>'demoHistory'='true' AND features_json->>'demoDataset' IS NULL)"""
CODES = ("EVENTS_ATTENDED", "COMMUNITY_PARTICIPATIONS", "B2B_POSTS_PUBLISHED", "B2B_CONNECTIONS_MADE")
WEIGHTS = {"EVENTS_ATTENDED": 0.8, "COMMUNITY_PARTICIPATIONS": 1.2, "B2B_POSTS_PUBLISHED": 1.0, "B2B_CONNECTIONS_MADE": 0.9}
LABELS = {"EVENTS_ATTENDED": "sự kiện đã tham dự", "COMMUNITY_PARTICIPATIONS": "lượt tham gia cộng đồng",
          "B2B_POSTS_PUBLISHED": "bài đăng giao thương", "B2B_CONNECTIONS_MADE": "kết nối giao thương mới"}


def uid(*parts):
    return uuid.uuid5(NS, ":".join(str(p) for p in parts))


def at(day, hour=5):
    """05:00 UTC is 12:00 in Vietnam, so the Vietnam period date is the same calendar day."""
    return datetime.combine(day, time(hour), tzinfo=timezone.utc)


def poisson(rng, lam):
    limit, k, p = math.exp(-lam), 0, 1.0
    while True:
        p *= rng.random()
        if p <= limit:
            return k
        k += 1


def schema(tenant):
    return "t_" + str(tenant).replace("-", "")


def observation(rng, propensity, events):
    """30-day counts now and in the 30 days before, and the chance this member does not renew."""
    level = propensity * math.exp(rng.gauss(0, 0.35))
    trend = rng.gauss(-0.05, 0.55)
    previous, current = {}, {}
    for code in CODES:
        if code == "EVENTS_ATTENDED" and not events:
            previous[code] = current[code] = None
            continue
        previous[code] = poisson(rng, level * WEIGHTS[code])
        current[code] = poisson(rng, level * WEIGHTS[code] * math.exp(trend))
    now_total = sum(v for v in current.values() if v is not None)
    before_total = sum(v for v in previous.values() if v is not None)
    change = math.log1p(now_total) - math.log1p(before_total)
    risk = 1 / (1 + math.exp(-(0.35 - 1.0 * math.log1p(now_total) - 0.9 * change + rng.gauss(0, 0.7))))
    return previous, current, risk


def reasons(previous, current, days, risk):
    now_total = sum(v for v in current.values() if v is not None)
    before_total = sum(v for v in previous.values() if v is not None)
    falling = now_total < before_total
    top = max((c for c in CODES if current[c] is not None), key=lambda c: current[c])
    out = [{"code": top.lower(), "text": f"{current[top]} {LABELS[top]} trong 30 ngày qua.", "effect": "LOWERS" if current[top] else "RAISES"},
           {"code": "activity_change",
            "text": f"Hoạt động {'giảm' if falling else 'giữ hoặc tăng'}: 30 ngày trước {before_total} lượt, 30 ngày qua {now_total} lượt.",
            "effect": "RAISES" if falling else "LOWERS"},
           {"code": "months_to_term_end", "text": f"Kỳ hội viên kết thúc sau {days} ngày.", "effect": "RAISES" if risk >= 0.5 else "LOWERS"}]
    return out


async def seed_tenants(ins, cm):
    schemas = await cm.fetch(
        "select distinct table_schema from information_schema.tables where table_name='Membership' and table_schema like 't\\_%'")
    opted_out = {r["tenant_id"] for r in await ins.fetch(
        "select tenant_id from engagement_tenant_settings where not share_for_training")}
    return [tenant for tenant in (uuid.UUID(row["table_schema"][2:]) for row in schemas) if tenant not in opted_out]


async def mark_demo_observations(ins, *, apply=False):
    """Identify generated rows by the original deterministic flag ID."""
    async with ins.transaction(readonly=not apply):
        observations = await ins.fetch(f"""select flag_id, membership_id, period_date
            from member_engagement_flags where {UNTAGGED_OBSERVATION}""")
        identifiers = [row["flag_id"] for row in observations
                       if row["flag_id"] == uid("flag", row["membership_id"], row["period_date"].isoformat())]
        if not apply or not identifiers:
            return len(identifiers)
        return await ins.fetchval(f"""with marked as (
            update member_engagement_flags set features_json = features_json || $2::jsonb
            where flag_id = any($1::uuid[]) and {UNTAGGED_OBSERVATION}
            returning flag_id
        ) select count(*) from marked""", identifiers, DEMO_FEATURES)


async def mark_existing(apply):
    ins = await db.connect("insights_audit_db")
    try:
        count = await mark_demo_observations(ins, apply=apply)
        print(f"Quan sát demo {'đã gắn nhãn' if apply else 'cần gắn nhãn'}: {count}")
    finally:
        await ins.close()


async def remove_legacy_observations(ins):
    async with ins.transaction():
        gone = await ins.fetch(f"""delete from member_engagement_flags
            where {LEGACY_OBSERVATION} returning evaluation_id""", LEGACY_DEMO_DATASET)
        # Runs that only held the removed demo observations go with them.
        await ins.execute("""delete from engagement_evaluations e where e.evaluation_id = any($1::uuid[]) and not exists
            (select 1 from member_engagement_flags f where f.evaluation_id=e.evaluation_id)""",
            list({row["evaluation_id"] for row in gone}))
        return len(gone)


async def preflight(cm, ins):
    """What this machine's data allows, before anything is written. Returns False when seeding cannot run."""
    missing = [t for t in ("engagement_tenant_settings", "engagement_evaluations", "member_engagement_flags")
               if await ins.fetchval("select to_regclass($1)", f"public.{t}") is None]
    if missing:
        print("  THIẾU bảng Insights (chưa chạy migration của insights-audit-service):", ", ".join(missing))
        return False
    schemas = [r["table_schema"] for r in await cm.fetch(
        "select distinct table_schema from information_schema.tables where table_name='Membership' and table_schema like 't\\_%'")]
    shared = await cm.fetchval('select count(*) from public."Membership" where status=\'ACTIVE\'')
    with_monthly = members = seeded = 0
    no_monthly = []
    for s in schemas:
        if await cm.fetchval(f'''select count(*) from {s}."MembershipPackage" p join {s}."MembershipPackageVersion" v
                on v.package_version_id=p.current_version_id where v.billing_cycle='MONTHLY' ''') == 0:
            no_monthly.append(s)
            continue
        with_monthly += 1
        terms = await cm.fetch(f'''select t.membership_id, t.subscription_id, t.client_request_id from {s}."Membership" m
            join {s}."MembershipPackageSubscription" t on t.membership_id=m.membership_id
            where m.status='ACTIVE' and t.status='PAID' and t.starts_at is not null''')
        done = {t["membership_id"] for t in terms if t["client_request_id"] == uid("request", t["subscription_id"])}
        members += len({t["membership_id"] for t in terms})
        seeded += len(done)
    print(f"  hiệp hội có schema riêng: {len(schemas)}; có gói theo tháng: {with_monthly}")
    if no_monthly:
        print(f"  bỏ qua {len(no_monthly)} hiệp hội không có gói theo tháng")
    if shared:
        print(f"  bỏ qua {shared} hội viên nằm ở schema dùng chung (public); bước này chỉ seed hiệp hội có schema riêng")
    print(f"  hội viên đang hoạt động có kỳ đã thanh toán: {members}; đã có lịch sử: {seeded}; chưa có: {members - seeded}")
    print("  quan sát demo cần gắn nhãn:", await mark_demo_observations(ins))
    print("  quan sát demo cũ sẽ xóa:", await ins.fetchval(
        f"select count(*) from member_engagement_flags where {LEGACY_OBSERVATION}", LEGACY_DEMO_DATASET))
    if members - seeded < 40 and seeded == 0:
        print("  Ít hội viên đủ điều kiện tạo lịch sử demo")
    return True


async def seed(check_only=False):
    rng = random.Random(SEED)
    today = datetime.now(timezone.utc).date()
    cm = await db.connect("company_membership_db")
    ins = await db.connect("insights_audit_db")
    try:
        if not await preflight(cm, ins) or check_only:
            return
        marked = await mark_demo_observations(ins, apply=True)
        print(f"  đã gắn nhãn {marked} quan sát lịch sử demo")
        removed = await remove_legacy_observations(ins)
        print(f"  đã xóa {removed} quan sát demo cũ không có kỳ gia hạn để đối soát")

        tenants = await seed_tenants(ins, cm)
        terms_added = flags_added = members = 0
        stats = {0: 0, 1: 0}
        for tenant in sorted(tenants, key=str):
            s = schema(tenant)
            exists = await cm.fetchval("select to_regclass($1)", f'{s}."Membership"')
            if exists is None:
                continue
            monthly = await cm.fetchval(f'''select v.package_version_id from {s}."MembershipPackage" p
                join {s}."MembershipPackageVersion" v on v.package_version_id=p.current_version_id
                where v.billing_cycle='MONTHLY' order by p.created_at limit 1''')
            if monthly is None:
                continue
            events = await ins.fetchval("""select coalesce(bool_or(a->>'current' is not null), false) from member_engagement_flags f,
                jsonb_array_elements(f.features_json->'activities') a where f.tenant_id=$1 and a->>'code'='EVENTS_ATTENDED'""", tenant)
            terms = await cm.fetch(f'''select m.membership_id, m.company_id, t.subscription_id, t.client_request_id, t.starts_at
                from {s}."Membership" m join {s}."MembershipPackageSubscription" t on t.membership_id=m.membership_id
                where m.status='ACTIVE' and t.status='PAID' and t.starts_at is not null order by m.membership_id, t.starts_at''')
            rows = {}
            for t in terms:
                row = rows.setdefault(t["membership_id"], {"company_id": t["company_id"], "current_start": None, "seeded": False})
                # A seeded term's request id is derived from its own id; a member that has one is already done.
                if t["client_request_id"] == uid("request", t["subscription_id"]):
                    row["seeded"] = True
                elif row["current_start"] is None:
                    row["current_start"] = t["starts_at"]
            evaluations = {}
            for member, row in rows.items():
                if row["seeded"] or row["current_start"] is None:
                    continue
                company = row["company_id"]
                propensity = math.exp(rng.gauss(0.2, 0.7))
                chain = []
                next_start = row["current_start"].date()
                for _ in range(rng.randint(3, 10)):
                    previous, current, risk = observation(rng, propensity, events)
                    lapsed = rng.random() < risk
                    end = next_start - timedelta(days=rng.randint(40, 100) if lapsed else 0)
                    start = end - timedelta(days=TERM_DAYS)
                    if start < OLDEST_START:
                        break
                    chain.append((start, end, previous, current, risk, lapsed))
                    next_start = start
                if not chain:
                    continue
                members += 1
                chain.reverse()
                async with cm.transaction():
                    for i, (start, end, *_rest) in enumerate(chain):
                        sid = uid("term", member, start.isoformat())
                        inserted = await cm.execute(f'''insert into {s}."MembershipPackageSubscription"(subscription_id, membership_id,
                            package_version_id, client_request_id, billing_invoice_id, status, due_at, starts_at, ends_at, created_at,
                            discount_amount, purchase_kind, operation)
                            values($1,$2,$3,$4,null,'PAID',$5,$5,$6,$7,0,$8,$9) on conflict (subscription_id) do nothing''',
                            sid, member, monthly, uid("request", sid), at(start), at(end), at(start - timedelta(days=1)),
                            "NEW_PURCHASE" if i == 0 else "RENEWAL", "PURCHASE" if i == 0 else "RENEW")
                        terms_added += inserted.endswith(" 1")
                    await cm.execute(f'''update {s}."Membership" set starts_at=$2, version=version+1, updated_at=now()
                        where membership_id=$1 and (starts_at is null or starts_at > $2)''', member, at(chain[0][0]))
                for start, end, previous, current, risk, lapsed in chain:
                    days = rng.randint(18, 29)
                    period = end - timedelta(days=days)
                    if end + timedelta(days=30) <= today:
                        stats[int(lapsed)] += 1
                    evaluations.setdefault(period, []).append(dict(
                        flag=uid("flag", member, period.isoformat()), company=company, member=member, risk=risk,
                        features={**DEMO_FEATURES,
                                  "activities": [{"code": c, "current": current[c], "previous": previous[c]} for c in CODES],
                                  "daysToTermEnd": days, "previousTotal": sum(v for v in previous.values() if v is not None),
                                  "alreadyRenewed": False},
                        reasons=reasons(previous, current, days, risk)))
            async with ins.transaction():
                for period, flags in sorted(evaluations.items()):
                    run = at(period, 19)  # 02:00 the next morning in Vietnam, as the scheduled run
                    evaluation = await ins.fetchval("""insert into engagement_evaluations(evaluation_id, tenant_id, period_date, window_start,
                        window_end, evaluated_at, model_version, algorithm, model_json, members, needs_attention, insufficient_data, skipped)
                        values($1,$2,$3,$4,$5,$5,null,null,null,$6,$7,0,0) on conflict (tenant_id, period_date) do nothing returning evaluation_id""",
                        uid("evaluation", tenant, period.isoformat()), tenant, period, run - timedelta(days=30), run,
                        len(flags), sum(f["risk"] >= 0.5 for f in flags))
                    if evaluation is None:
                        evaluation = await ins.fetchval("select evaluation_id from engagement_evaluations where tenant_id=$1 and period_date=$2",
                                                        tenant, period)
                    for f in flags:
                        result = await ins.execute("""insert into member_engagement_flags(flag_id, evaluation_id, tenant_id, company_id, membership_id,
                            period_date, classification, probability, features_json, reasons_json, evaluated_at, alerted_at)
                            values($1,$2,$3,$4,$5,$6,$7,$8,$9,$10,$11,null) on conflict do nothing""",
                            f["flag"], evaluation, tenant, f["company"], f["member"], period,
                            "NEEDS_ATTENTION" if f["risk"] >= 0.5 else "NORMAL", round(f["risk"], 4), f["features"], f["reasons"], run)
                        flags_added += result.endswith(" 1")
        print(f"  {members} hội viên: thêm {terms_added} kỳ cũ, {flags_added} quan sát")
        print(f"  kỳ đã có kết quả (hết hạn ≥ 30 ngày): {stats[0]} gia hạn, {stats[1]} không gia hạn")
    finally:
        await cm.close()
        await ins.close()


def run():
    asyncio.run(seed())


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("command", nargs="?", default="seed", choices=("seed", "check", "mark-demo"))
    parser.add_argument("--apply", action="store_true", help="Apply the tags when running mark-demo")
    args = parser.parse_args()
    if args.apply and args.command != "mark-demo":
        parser.error("--apply is only used with mark-demo")
    if args.command == "mark-demo":
        asyncio.run(mark_existing(args.apply))
    else:
        asyncio.run(seed(check_only=args.command == "check"))
