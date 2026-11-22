"""Step 4 - memberships: business applies, AA decides, business buys a package, payment result recorded, membership activated by
the real handlers. Associations 1 and 2 get the full case mix; a few terms are moved to end within days."""
import time
import uuid
from concurrent.futures import ThreadPoolExecutor
from datetime import datetime, timedelta, timezone

import api
import associations as A
import config
import db
import pay
import state

CM = "/company-membership/api"
NS = uuid.UUID("0b0c6d5e-11aa-4c3d-9f00-2026111600bb")
CODES = ["CO_BAN", "TIEU_CHUAN", "VANG", "THANG"]
CASES = {
    1: {"active": list(range(41, 61)), "submitted": [61, 62, 63], "draft": [64], "withdrawn": [65], "rejected": [66], "invite_pending": [67],
        "invite_accepted": [68], "pending_fee": [69, 70], "suspend": [60], "cancel": [], "expiring": [(58, 5), (59, 3)]},
    2: {"active": list(range(1, 23)) + list(range(24, 31)) + list(range(101, 106)), "submitted": [31, 32, 33], "draft": [34], "withdrawn": [35],
        "rejected": [36], "invite_pending": [37], "invite_accepted": [38], "pending_fee": [39, 40], "suspend": [19], "cancel": [14],
        "expiring": [(28, 5), (29, 2)]},
}
REJECT = "Doanh nghiệp chưa đáp ứng tiêu chí ngành nghề của hiệp hội trong đợt kết nạp này; mời đăng ký lại vào quý sau."
SUSPEND = "Tạm đình chỉ do chưa hoàn tất nghĩa vụ hội viên theo điều lệ; khôi phục khi doanh nghiệp bổ sung hồ sơ."
CANCEL = "Chấm dứt tư cách hội viên theo đề nghị của doanh nghiệp."


def plan():
    pairs = []
    for n in range(24, 101):
        a1, a2 = 3 + n % 28, 3 + (n * 5 + 11) % 28
        pairs.append((n, a1))
        if a2 != a1:
            pairs.append((n, a2))
    for n in range(1, 23):
        pairs.append((n, 3 + (n * 3) % 28))
    return pairs


def email(n):
    return f"b{n}@gmail.com"


def cid(n):
    return str(db.company_of(email(n)))


def application(c, company, T):
    live = [a for a in api.items(c.get(f"{CM}/companies/{company}/membership-applications")) if a["tenantId"] == T]
    return sorted(live, key=lambda a: a.get("createdAt", ""))[-1] if live else None


def apply(n, i, submit=True):
    c, company, T = api.Api(email(n)), cid(n), A.tenant_id(i)
    app = application(c, company, T)
    if app is None or app["status"] in ("WITHDRAWN", "REJECTED"):
        c.post(f"{CM}/companies/{company}/membership-applications", {"tenantId": T})
        app = application(c, company, T)
    if submit and app["status"] == "DRAFT":
        c.post(f"{CM}/membership-applications/{app['applicationId']}/submit", {"version": app["version"]})
        app = application(c, company, T)
    return app


def decide(i, app, approve=True):
    a, T = api.Api(A.aa_email(i)), A.tenant_id(i)
    cur = api.unwrap(a.get(f"{CM}/association/tenants/{T}/membership-applications/{app['applicationId']}"), "application")
    if cur["status"] != "SUBMITTED":
        return cur
    if approve:
        return a.post(f"{CM}/association/tenants/{T}/membership-applications/{app['applicationId']}/approve", {"version": cur["version"]})
    return a.post(f"{CM}/association/tenants/{T}/membership-applications/{app['applicationId']}/reject", {"version": cur["version"], "reason": REJECT})


def membership(c, company, T):
    return next((m for m in api.items(c.get(f"{CM}/companies/{company}/memberships/", params={"pageSize": 100})) if m["tenantId"] == T), None)


def package_version(c, company, T, code):
    opts = c.get(f"{CM}/companies/{company}/associations/{T}/membership-options")
    for p in (opts.get("packages", opts) if isinstance(opts, dict) else opts):
        if p.get("code") == code:
            return p.get("currentVersionId") or p.get("packageVersionId")
    raise RuntimeError(f"gói {code} không có ở {T}")


def purchase(n, i, code):
    c, company, T = api.Api(email(n)), cid(n), A.tenant_id(i)
    m = None
    for _ in range(20):
        m = membership(c, company, T)
        if m:
            break
        time.sleep(1.5)
    if m["status"] == "ACTIVE":
        return m

    def subs():
        return [x.get("subscription", x) for x in api.items(c.get(f"{CM}/companies/{company}/memberships/{m['membershipId']}/package-subscriptions/"))]
    open_sub = next((s for s in subs() if s["status"] == "PENDING"), None)
    if open_sub is None:
        c.post(f"{CM}/companies/{company}/memberships/{m['membershipId']}/package-subscriptions/", {
            "packageVersionId": package_version(c, company, T, code), "clientRequestId": str(uuid.uuid4())})
        open_sub = next(s for s in subs() if s["status"] == "PENDING")
    invoice = None
    for _ in range(30):
        invoice = next(s for s in subs() if s["subscriptionId"] == open_sub["subscriptionId"]).get("billingInvoiceId")
        if invoice:
            break
        time.sleep(1.5)
    db.run(pay.settle(invoice))
    for _ in range(40):
        m = membership(c, company, T)
        if m["status"] == "ACTIVE":
            return m
        time.sleep(1.5)
    raise RuntimeError(f"b{n}: hội viên ở aa{i} chưa kích hoạt ({m['status']})")


def join(n, i, code):
    key = f"b{n}:{i}"
    if state.is_done("memberships", key):
        return
    decide(i, apply(n, i))
    purchase(n, i, code)
    state.add_done("memberships", key)


def invite(i, n):
    a, T, company = api.Api(A.aa_email(i)), A.tenant_id(i), cid(n)
    for inv in api.items(a.get(f"{CM}/association/tenants/{T}/membership-invitations/", params={"pageSize": 100})):
        inv = inv.get("invitation", inv)
        if inv["companyId"] == company and inv["status"] in ("PENDING", "ACCEPTED"):
            return inv
    return api.unwrap(a.post(f"{CM}/association/tenants/{T}/membership-invitations/", {
        "clientRequestId": str(uuid.uuid5(NS, f"invite:{i}:{n}")), "companyId": company,
        "expiresAt": (datetime.now(timezone.utc) + timedelta(days=14)).isoformat()}), "invitation")


def admin_action(i, n, action, reason):
    a, T = api.Api(A.aa_email(i)), A.tenant_id(i)
    m = membership(api.Api(email(n)), cid(n), T)
    if m and m["status"] == "ACTIVE":
        full = api.unwrap(a.get(f"{CM}/association/tenants/{T}/memberships/{m['membershipId']}"), "membership")
        a.post(f"{CM}/association/tenants/{T}/memberships/{m['membershipId']}/{action}",
               {"version": full["version"], "reason": reason, "cancelPendingPurchase": False})


async def _expire(i, n, days, company):
    T = A.tenant_id(i)
    S = "t_" + T.replace("-", "")
    cm, bp = await db.connect("company_membership_db"), await db.connect("billing_payment_db")
    try:
        m = await cm.fetchrow(f'select * from {S}."Membership" where company_id=$1 and status=\'ACTIVE\'', uuid.UUID(company))
        sub = await cm.fetchrow(f'select * from {S}."MembershipPackageSubscription" where membership_id=$1 and status=\'PAID\' order by starts_at desc limit 1',
                                m["membership_id"])
        end = db.now() + timedelta(days=days)
        start = end - (sub["ends_at"] - sub["starts_at"])
        shift = sub["starts_at"] - start
        await cm.execute(f'update {S}."MembershipPackageSubscription" set starts_at=$2, ends_at=$3, created_at=created_at-$4::interval, due_at=due_at-$4::interval where subscription_id=$1',
                         sub["subscription_id"], start, end, shift)
        await cm.execute(f'update {S}."Membership" set starts_at=$2, ends_at=$3, activated_at=$2, created_at=created_at-$4::interval where membership_id=$1',
                         m["membership_id"], start, end, shift)
        inv = sub["billing_invoice_id"]
        for sql in ('update "Invoice" set issued_at=issued_at-$2::interval, due_at=due_at-$2::interval, paid_at=paid_at-$2::interval, created_at=created_at-$2::interval where invoice_id=$1',
                    'update "PaymentTransaction" set occurred_at=occurred_at-$2::interval, verified_at=verified_at-$2::interval, created_at=created_at-$2::interval where invoice_id=$1',
                    'update "Receipt" set issued_at=issued_at-$2::interval where invoice_id=$1',
                    'update "PaymentIntent" set created_at=created_at-$2::interval, expires_at=expires_at-$2::interval where invoice_id=$1',
                    'update "InvoiceStatusHistory" set changed_at=changed_at-$2::interval where invoice_id=$1'):
            await bp.execute(sql, inv, shift)
    finally:
        await cm.close()
        await bp.close()


def cases(i):
    p = CASES[i]
    for n in p["active"]:
        join(n, i, CODES[n % 4])
    for n in p["submitted"]:
        apply(n, i)
    for n in p["draft"]:
        apply(n, i, submit=False)
    for n in p["withdrawn"]:
        app = application(api.Api(email(n)), cid(n), A.tenant_id(i)) or apply(n, i)
        if app["status"] == "SUBMITTED":
            api.Api(email(n)).post(f"{CM}/membership-applications/{app['applicationId']}/withdraw", {"version": app["version"]})
    for n in p["rejected"]:
        app = application(api.Api(email(n)), cid(n), A.tenant_id(i)) or apply(n, i)
        if app["status"] != "REJECTED":
            decide(i, app, approve=False)
    for n in p["invite_pending"]:
        invite(i, n)
    for n in p["invite_accepted"]:
        inv = invite(i, n)
        if inv.get("status") == "PENDING":
            api.Api(email(n)).post(f"{CM}/companies/{cid(n)}/membership-invitations/{inv['invitationId']}/accept", {})
    for n in p["pending_fee"]:
        decide(i, apply(n, i))
    for n in p["suspend"]:
        admin_action(i, n, "suspend", SUSPEND)
    for n in p["cancel"]:
        admin_action(i, n, "cancel", CANCEL)
    if not state.is_done("expiring", str(i)):
        for n, days in p["expiring"]:
            db.run(_expire(i, n, days, cid(n)))
        state.add_done("expiring", str(i))


def run(workers=3):
    for i in (1, 2):
        cases(i)
        print(f"  aa{i}: các trường hợp hội viên xong", flush=True)
    groups = {}
    for n, i in plan():
        groups.setdefault(i % workers, []).append((n, i))

    def worker(items):
        for n, i in items:
            try:
                join(n, i, CODES[(n + i) % 4])
            except Exception as e:
                print(f"  b{n}:aa{i} FAILED {repr(e)[:300]}", flush=True)
    with ThreadPoolExecutor(workers) as pool:
        list(pool.map(worker, groups.values()))
    print("  hội viên 3–30 xong:", len(state.get("memberships", [])), "lượt", flush=True)
