"""Step 6 - BUY/SELL posts for every business in all of its active associations; connections between matching posts with
conversations and meetings."""
import random
import time
from concurrent.futures import ThreadPoolExecutor
from datetime import datetime, timedelta, timezone

import api
import associations as A
import dataset as D
import db
import state

B2B, CM = "/b2b-networking/api", "/company-membership/api"


def catalog():
    units = {r["Code"]: str(r["MeasurementUnitId"]) for r in db.rows("b2b_networking_db", 'select "Code","MeasurementUnitId" from public."MeasurementUnit"')}
    cats = {r["Code"]: str(r["ProductCategoryId"]) for r in db.rows("b2b_networking_db", 'select "Code","ProductCategoryId" from public."ProductCategory"')}
    tonne = db.val("b2b_networking_db", 'select "Code" from public."MeasurementUnit" where lower("Name") in (\'tấn\',\'tan\') limit 1')
    if tonne:
        units.setdefault("DVT-30F0D8F754A94C43B5CE40A24777C5A5", units[tonne])
    return units, cats


def need_body(kind, item, tenants, rng, location, units, cats):
    title, cat, unit, qty, price, spec = item
    now = datetime.now(timezone.utc)
    start = now + timedelta(days=rng.randint(3, 20))
    desc = (f"Doanh nghiệp cần mua {title.lower()} cho kế hoạch sản xuất, kinh doanh quý tới. Yêu cầu: {spec}. Ưu tiên nhà cung cấp trong hiệp hội, có hóa đơn VAT và giao hàng đúng hạn."
            if kind == "BUY" else
            f"Cung cấp {title.lower()} số lượng lớn, giá cạnh tranh cho hội viên. Quy cách: {spec}. Có hóa đơn VAT, hỗ trợ giao hàng tại TP. Hồ Chí Minh và các tỉnh lân cận.")
    q = max(1, round(qty * rng.uniform(0.5, 1.2)))
    trade = {"price": price, "priceBasis": "PER_UNIT", "quantity": q, "unitId": units.get(unit), "location": location,
             "requiredFrom": start.isoformat(), "requiredUntil": (start + timedelta(days=rng.randint(20, 75))).isoformat(), "specification": spec}
    if kind == "SELL":
        trade["minOrderQuantity"] = max(1, round(q * 0.05))
    return {"title": title, "description": desc, "needType": kind, "associationScopeTenantIds": tenants, "trade": trade,
            "expiresAt": (now + timedelta(days=rng.randint(25, 45))).isoformat(), "productCategoryId": cats.get(cat)}


def publish(n, units, cats):
    if state.is_done("posts", str(n)):
        return 0
    b = D.business_any(n)
    c = api.Api(b["email"])
    company = str(db.company_of(b["email"]))
    tenants = [m["tenantId"] for m in api.items(c.get(f"{CM}/companies/{company}/memberships/", params={"pageSize": 100})) if m["status"] == "ACTIVE"]
    if not tenants:
        return 0
    existing = {(p["title"], p["needType"]): p for p in api.items(c.get(f"{B2B}/companies/{company}/b2b/needs", params={"pageSize": 100}))}
    rng = random.Random(b["email"])
    location = b["address"].split(", ")[-2] + ", TP. Hồ Chí Minh"
    made = 0
    for kind, rows in (("SELL", b["offers"]), ("BUY", b["wants"])):
        for item in rows:
            need = existing.get((item[0], kind))
            if need is None:
                body = need_body(kind, item, tenants, rng, location, units, cats)
                for attempt in range(5):
                    try:
                        need = api.unwrap(c.post(f"{B2B}/companies/{company}/b2b/needs", body), "need")
                        break
                    except api.ApiError as e:
                        # Serializable PostgreSQL transactions can abort even a new post.
                        if e.code() != "NEED_VERSION_CONFLICT" or attempt == 4:
                            raise
                        time.sleep(0.25 * (attempt + 1))
                made += 1
            if need.get("status") == "DRAFT":
                path = f"{B2B}/companies/{company}/b2b/needs/{need['businessNeedId']}"
                for attempt in range(3):
                    try:
                        c.post(path + "/activate", {"expectedVersion": need["version"]})
                        break
                    except api.ApiError as e:  # package limit of open posts: the post stays a draft
                        if e.code() == "MEMBERSHIP_BENEFIT_LIMIT_REACHED":
                            break
                        if e.code() != "NEED_VERSION_CONFLICT" or attempt == 2:
                            raise
                        need = api.unwrap(c.get(path), "need")
                        if need.get("status") != "DRAFT":
                            break
                        time.sleep(0.25 * (attempt + 1))
    state.add_done("posts", str(n))
    return made


def pairs(T):
    rows = db.rows("b2b_networking_db", """select n."BusinessNeedId" id, n."CompanyId" cid, n."NeedType" t, n."Title" title from public."BusinessNeed" n
        join public."BusinessNeedScope" s on s."BusinessNeedId"=n."BusinessNeedId" where s."TenantId"=$1 and n."Status"='ACTIVE'""", __import__("uuid").UUID(T))
    owners = {r["target_scope_id"]: r["email"] for r in db.rows("iam_db", """select a.email, ara.target_scope_id from account a
        join account_role_assignment ara using(account_id) join role r using(role_id) where r.code='BUSINESS_OWNER' and ara.status='ACTIVE'""")}
    sells, out, used = {}, [], set()
    for r in rows:
        if r["t"] == "SELL":
            sells.setdefault(r["title"], []).append(r)
    for r in rows:
        if r["t"] != "BUY":
            continue
        for s in sells.get(r["title"], []):
            key = tuple(sorted([str(r["cid"]), str(s["cid"])]))
            if s["cid"] == r["cid"] or key in used or r["cid"] not in owners or s["cid"] not in owners:
                continue
            used.add(key)
            out.append((owners[r["cid"]], str(r["cid"]), owners[s["cid"]], str(s["cid"]), str(s["id"]), r["title"]))
    return out[:6]


def social(i):
    T = A.tenant_id(i)
    for k, (buyer, bcid, seller, scid, post, title) in enumerate(pairs(T)):
        cb, cs = api.Api(buyer), api.Api(seller)
        conns = api.items(cb.get(f"{B2B}/companies/{bcid}/b2b/connections", params={"pageSize": 100, "tenantId": T}))
        conn = next((x for x in conns if scid in (x.get("targetCompanyId"), x.get("requesterCompanyId"), x.get("otherCompanyId"))), None)
        if conn is None:
            conn = api.unwrap(cb.post(f"{B2B}/companies/{bcid}/b2b/connections", {"targetCompanyId": scid, "tenantId": T, "sourceType": "BUSINESS_NEED",
                                                                                 "sourceRefId": post, "reason": f"Chúng tôi đang có nhu cầu mua {title.lower()}, mong được trao đổi báo giá."}))
        cid = conn["connectionId"]
        if k == 4:  # left pending
            continue
        cur = api.unwrap(cs.get(f"{B2B}/companies/{scid}/b2b/connections/{cid}"))
        if cur["status"] == "PENDING":
            if k == 5:
                cs.post(f"{B2B}/companies/{scid}/b2b/connections/{cid}/decline", {"expectedVersion": cur["version"]})
                continue
            cs.post(f"{B2B}/companies/{scid}/b2b/connections/{cid}/accept", {"expectedVersion": cur["version"]})
        cv = api.unwrap(cb.post(f"{B2B}/companies/{bcid}/b2b/connections/{cid}/conversation"))["conversationId"]
        if not api.items(cb.get(f"{B2B}/companies/{bcid}/b2b/conversations/{cv}/messages")):
            for c_, id_, text in [(cb, bcid, f"Chào anh/chị, bên em quan tâm tin đăng {title.lower()}. Anh/chị gửi giúp báo giá và quy cách chi tiết nhé."),
                                  (cs, scid, "Chào anh/chị, bên em gửi báo giá trong hôm nay. Anh/chị dự kiến lấy số lượng bao nhiêu và giao ở đâu ạ?"),
                                  (cb, bcid, "Bên em cần giao theo 2 đợt trong tháng tới, giao tại kho Quận Tân Phú."),
                                  (cs, scid, "Dạ được ạ. Bên em có thể giao đợt đầu sau 5 ngày kể từ khi chốt đơn, giá đã gồm VAT."),
                                  (cb, bcid, "Cảm ơn anh/chị, bên em sẽ phản hồi sau khi duyệt nội bộ.")]:
                c_.post(f"{B2B}/companies/{id_}/b2b/conversations/{cv}/messages", {"messageType": "TEXT", "content": text})
        if k in (0, 1):
            parts = api.items(cb.get(f"{B2B}/companies/{bcid}/b2b/connections/{cid}/participants"))
            other = next((p for p in parts if p.get("companyId") == scid), {})
            start = (datetime.now(timezone.utc) + timedelta(days=3 + k * 2)).replace(hour=2, minute=0, second=0, microsecond=0)
            body = {"title": f"Trao đổi đơn hàng {title.lower()}", "description": "Thống nhất số lượng, giá và lịch giao hàng.",
                    "meetingType": "OFFLINE" if k == 0 else "ONLINE", "startsAt": start.isoformat(), "endsAt": (start + timedelta(hours=1)).isoformat(),
                    "invitedParticipants": [{"companyId": scid, "accountId": other.get("accountId")}], "tenantId": T,
                    **({"locationText": "Văn phòng hiệp hội"} if k == 0 else {"meetingUrl": "https://meet.google.com/bcx-hqtd-kmn"})}
            try:
                mt = api.unwrap(cb.post(f"{B2B}/companies/{bcid}/b2b/connections/{cid}/meetings", body))
                if k == 0:
                    cs.post(f"{B2B}/companies/{scid}/b2b/meetings/{mt['meetingId']}/accept", {"expectedVersion": mt["version"]})
            except api.ApiError:
                pass


def run(workers=3):
    units, cats = catalog()
    numbers = [n for n in D.BUSINESS_NUMBERS if n != 23]

    def one(n):
        try:
            return n, publish(n, units, cats)
        except Exception as e:
            return n, "FAILED " + repr(e)[:300]
    with ThreadPoolExecutor(workers) as pool:
        for n, res in pool.map(one, numbers):
            if isinstance(res, str):
                print(f"  b{n}: {res}", flush=True)
    for i in range(1, 31):
        if state.is_done("social", str(i)):
            continue
        try:
            social(i)
            state.add_done("social", str(i))
        except Exception as e:
            print(f"  aa{i}: kết nối B2B FAILED {repr(e)[:300]}", flush=True)
    print("  bài đăng và kết nối B2B xong", flush=True)
