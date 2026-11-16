"""Step 5 - community content authored by the staff whose role covers it (c1 news/notices/surveys, c2 events, c3 votes), then member
activity: survey answers, ballots, event registrations (paid tickets recorded, a few left unpaid), article reads."""
import random
import time
import uuid
from datetime import datetime, timedelta, timezone

import api
import associations as A
import content_text as X
import dataset as D
import db
import pay
import state

CE = "/community-event/api"


def staff(i, k):
    return api.Api(f"aa{i}c{k}@gmail.com")


def actor(i, kind):
    return staff(i, {"article": 1, "notice": 1, "survey": 1, "event": 2, "vote": 3}[kind])


def fmt(t, i):
    legal, short = D.ASSOCIATIONS[i - 1][:2]
    return t.format(name=legal, short=short)


def un(x):
    return api.unwrap(x, "article", "event", "survey", "session", "votingSession", "notice")


def articles(i, rich):
    T, c = A.tenant_id(i), actor(i, "article")
    have = {a["title"] for a in api.items(c.get(f"{CE}/tenants/{T}/articles/", params={"pageSize": 100}))}
    for title, summary, body in (X.ARTICLES if rich else X.ARTICLES[:3]):
        t = fmt(title, i)
        if t not in have:
            a = un(c.post(f"{CE}/tenants/{T}/articles/", {"title": t, "summary": fmt(summary, i), "body": fmt(body, i),
                                                         "visibility": "PUBLIC" if "Kế hoạch" in t else "MEMBERS_ONLY"}))
            c.post(f"{CE}/tenants/{T}/articles/{a['articleId']}/publish", {"version": a["version"], "notifyMembers": False})
    if rich:
        for (title, summary, body), archived in ((X.DRAFT_ARTICLE, False), (X.ARCHIVED_ARTICLE, True)):
            if title in have:
                continue
            a = un(c.post(f"{CE}/tenants/{T}/articles/", {"title": title, "summary": summary, "body": body, "visibility": "MEMBERS_ONLY"}))
            if archived:
                a = un(c.post(f"{CE}/tenants/{T}/articles/{a['articleId']}/publish", {"version": a["version"], "notifyMembers": False}))
                c.post(f"{CE}/tenants/{T}/articles/{a['articleId']}/archive", {"version": a["version"], "notifyMembers": False})


def notices(i, rich):
    T, c = A.tenant_id(i), actor(i, "notice")
    have = {n["title"] for n in api.items(c.get(f"{CE}/tenants/{T}/notices/", params={"pageSize": 100}))}
    for title, body, prio, aud in (X.NOTICES if rich else X.NOTICES[1:2]):
        if title in have:
            continue
        b = {"title": title, "body": body, "priority": prio, "audienceType": aud, **({"expiringWithinDays": 30} if aud == "EXPIRING_MEMBERS" else {})}
        try:
            c.post(f"{CE}/tenants/{T}/notices/", b)
        except api.ApiError as e:
            print(f"  aa{i}: bỏ qua thông báo {title} ({e.code()})")


def at(days, hour=8):
    d = datetime.now(timezone(timedelta(hours=7))) + timedelta(days=days)
    return d.replace(hour=hour, minute=30, second=0, microsecond=0).astimezone(timezone.utc)


def event_body(spec, i):
    title, desc, days, hours, paid, cap, venue, addr = spec
    s, e = at(days), at(days) + timedelta(hours=hours)
    body = {"title": title, "startsAt": s.isoformat(), "endsAt": e.isoformat(), "visibility": "MEMBERS_ONLY", "paymentRequired": paid, "capacity": cap,
            "registrationOpensAt": datetime.now(timezone.utc).isoformat(), "registrationClosesAt": (s - timedelta(hours=12)).isoformat(),
            "description": desc, "venueName": venue, "addressText": addr if "trụ sở" not in addr else D.ASSOCIATIONS[i - 1][3],
            "schedule": [{"title": "Đón khách và đăng ký", "startsAt": s.isoformat(), "endsAt": (s + timedelta(minutes=30)).isoformat(), "sortOrder": 1},
                         {"title": "Chương trình chính", "startsAt": (s + timedelta(minutes=30)).isoformat(), "endsAt": (e - timedelta(minutes=30)).isoformat(), "sortOrder": 2},
                         {"title": "Giao lưu kết nối", "startsAt": (e - timedelta(minutes=30)).isoformat(), "endsAt": e.isoformat(), "sortOrder": 3}]}
    return {**body, "feeAmount": 2000} if paid else body


def events(i, rich):
    T, c = A.tenant_id(i), actor(i, "event")
    have = {e["title"] for e in api.items(c.get(f"{CE}/tenants/{T}/events/", params={"pageSize": 100}))}
    for spec in (X.EVENTS if rich else [X.EVENTS[0], X.EVENTS[2]]):
        if spec[0] in have:
            continue
        ev = un(c.post(f"{CE}/tenants/{T}/events/", event_body(spec, i)))
        ev = un(c.post(f"{CE}/tenants/{T}/events/{ev['eventId']}/publish", {"version": ev["version"]}))
        c.post(f"{CE}/tenants/{T}/events/{ev['eventId']}/open", {"version": ev["version"]})
    if rich:
        if X.DRAFT_EVENT[0] not in have:
            c.post(f"{CE}/tenants/{T}/events/", event_body(X.DRAFT_EVENT, i))
        if X.CANCELLED_EVENT[0] not in have:
            ev = un(c.post(f"{CE}/tenants/{T}/events/", event_body(X.CANCELLED_EVENT, i)))
            ev = un(c.post(f"{CE}/tenants/{T}/events/{ev['eventId']}/publish", {"version": ev["version"]}))
            c.post(f"{CE}/tenants/{T}/events/{ev['eventId']}/cancel", {"version": ev["version"]})


def surveys(i, rich):
    T, c = A.tenant_id(i), actor(i, "survey")
    have = {s["title"] for s in api.items(c.get(f"{CE}/tenants/{T}/surveys/", params={"pageSize": 100}))}
    for k, (title, desc, qs) in enumerate(X.SURVEYS if rich else X.SURVEYS[:1]):
        if title in have:
            continue
        s = un(c.post(f"{CE}/tenants/{T}/surveys/", {
            "title": title, "description": desc, "anonymousResponse": False, "opensAt": datetime.now(timezone.utc).isoformat(),
            "closesAt": (datetime.now(timezone.utc) + timedelta(days=20)).isoformat(), "audiences": [{"audienceType": "ALL_MEMBERS"}],
            "questions": [{"questionText": q, "questionType": t, "isRequired": req, "sortOrder": n + 1,
                           "options": [{"optionText": o, "sortOrder": j + 1} for j, o in enumerate(opts)]} for n, (q, t, req, opts) in enumerate(qs)]}))
        if k < 2:
            c.post(f"{CE}/tenants/{T}/surveys/{s['surveyId']}/open")


def votes(i):
    T, c = A.tenant_id(i), actor(i, "vote")
    have = {v["title"] for v in api.items(c.get(f"{CE}/tenants/{T}/voting-sessions/", params={"pageSize": 100}))}
    for title, desc, opts in X.VOTES:
        if title in have:
            continue
        now = datetime.now(timezone.utc)
        c.post(f"{CE}/tenants/{T}/voting-sessions/", {
            "title": title, "description": desc, "opensAt": (now + timedelta(minutes=2)).isoformat(), "closesAt": (now + timedelta(days=10)).isoformat(),
            "resultVisibility": "PUBLISHED_AFTER_CLOSE", "decisionRule": "NONE", "minimumTurnoutPercent": 30,
            "options": [{"optionText": o, "sortOrder": j + 1} for j, o in enumerate(opts)]})


# ---------------------------------------------------------------- member activity
def member_emails(i):
    T = A.tenant_id(i)
    S = "t_" + T.replace("-", "")
    cids = [r["company_id"] for r in db.rows("company_membership_db", f'select company_id from {S}."Membership" where status=\'ACTIVE\'')]
    rows = db.rows("iam_db", """select a.email from account a join account_role_assignment ara using(account_id) join role r using(role_id)
        where r.code='BUSINESS_OWNER' and ara.status='ACTIVE' and ara.target_scope_id = any($1::uuid[])""", cids)
    return sorted(r["email"] for r in rows)


def answer(q, rng):
    t = q["questionType"]
    if t == "SINGLE_CHOICE":
        return {"questionId": q["questionId"], "optionIds": [rng.choice(q["options"])["optionId"]]}
    if t == "MULTIPLE_CHOICE":
        return {"questionId": q["questionId"], "optionIds": [o["optionId"] for o in rng.sample(q["options"], rng.randint(1, min(3, len(q["options"]))))]}
    if t in ("RATING", "NUMBER"):
        return {"questionId": q["questionId"], "numberValue": rng.choice([3, 4, 4, 5, 5]) if t == "RATING" else rng.randint(1, 8)}
    return {"questionId": q["questionId"], "textValue": rng.choice(X.TEXT_ANSWERS)}


def answer_surveys(i, emails, rng):
    T, c = A.tenant_id(i), actor(i, "survey")
    for s in api.items(c.get(f"{CE}/tenants/{T}/surveys/", params={"pageSize": 50})):
        if s["status"] != "OPEN":
            continue
        for e in rng.sample(emails, max(1, int(len(emails) * 0.6))):
            b = api.Api(e)
            part = b.get(f"{CE}/tenants/{T}/surveys/{s['surveyId']}/participation")
            if part.get("hasResponded") or part.get("responded"):
                continue
            qs = part.get("questions") or (part.get("survey") or {}).get("questions") or []
            try:
                b.post(f"{CE}/tenants/{T}/surveys/{s['surveyId']}/responses", {"answers": [answer(q, rng) for q in qs if q["isRequired"] or rng.random() < 0.7]})
            except api.ApiError:
                pass
        if s["title"] == X.SURVEYS[1][0]:
            c.post(f"{CE}/tenants/{T}/surveys/{s['surveyId']}/close")


def cast_votes(i, emails, rng):
    T, c = A.tenant_id(i), actor(i, "vote")
    for v in api.items(c.get(f"{CE}/tenants/{T}/voting-sessions/", params={"pageSize": 50})):
        k = next((n for n, x in enumerate(X.VOTES) if x[0] == v["title"]), None)
        if k is None or k == 2:
            continue
        if v["status"] in ("DRAFT", "SCHEDULED"):
            while datetime.fromisoformat(v["opensAt"].replace("Z", "+00:00")) > datetime.now(timezone.utc):
                time.sleep(5)
            v = un(c.post(f"{CE}/tenants/{T}/voting-sessions/{v['votingSessionId']}/open", {}))
        weights = [0.75, 0.15, 0.10] if k == 0 else [0.5, 0.3, 0.2]
        for e in rng.sample(emails, max(1, int(len(emails) * 0.7))):
            b = api.Api(e)
            p = b.get(f"{CE}/tenants/{T}/voting-sessions/{v['votingSessionId']}/participation")
            if p.get("hasVoted") or not p.get("eligible", True):
                continue
            try:
                b.post(f"{CE}/tenants/{T}/voting-sessions/{v['votingSessionId']}/votes",
                       {"votingOptionId": rng.choices(p["options"], weights=weights[:len(p["options"])])[0]["votingOptionId"]})
            except api.ApiError:
                pass
        if k == 1:
            v = un(c.get(f"{CE}/tenants/{T}/voting-sessions/{v['votingSessionId']}"))
            if v["status"] == "OPEN":
                c.post(f"{CE}/tenants/{T}/voting-sessions/{v['votingSessionId']}/close")
            c.post(f"{CE}/tenants/{T}/voting-sessions/{v['votingSessionId']}/publish-results")


def register_events(i, emails, rng):
    T, c = A.tenant_id(i), actor(i, "event")
    for ev in api.items(c.get(f"{CE}/tenants/{T}/events/", params={"pageSize": 50})):
        if ev["status"] != "OPEN":
            continue
        for e in rng.sample(emails, max(1, int(len(emails) * (0.5 if ev.get("paymentRequired") else 0.7)))):
            try:
                api.Api(e).post(f"{CE}/tenants/{T}/events/{ev['eventId']}/registrations")
            except api.ApiError:
                pass
    time.sleep(5)
    S = "t_" + T.replace("-", "")
    for ev in db.rows("community_event_db", f"select event_id from {S}.events where payment_required and status='OPEN'"):
        regs = db.rows("community_event_db", f"select registration_id from {S}.event_registrations where event_id=$1 and status='PENDING_PAYMENT' order by registered_at",
                       ev["event_id"])
        for r in regs[:-2]:
            inv = db.val("billing_payment_db", "select invoice_id from \"Invoice\" where source_type='EVENT_FEE' and source_id=$1 and status='ISSUED'", r["registration_id"])
            if inv:
                db.run(pay.settle(inv))


def read_articles(i, emails, rng):
    T = A.tenant_id(i)
    for e in rng.sample(emails, max(1, int(len(emails) * 0.5))):
        b = api.Api(e)
        feed = api.items(b.get(f"{CE}/tenants/{T}/content/feed/", params={"pageSize": 20}))
        for a in rng.sample(feed, min(len(feed), rng.randint(1, 3))):
            try:
                b.post(f"{CE}/tenants/{T}/articles/read", params={"articleId": a["articleId"]})
            except api.ApiError:
                pass


def run(numbers=None):
    for i in numbers or range(1, 31):
        if state.is_done("content", str(i)):
            continue
        rich = i in (1, 2)
        try:
            articles(i, rich)
            notices(i, rich)
            events(i, rich)
            surveys(i, rich)
            if rich:
                votes(i)
            rng, emails = random.Random(i), member_emails(i)
            if emails:
                answer_surveys(i, emails, rng)
                if rich:
                    cast_votes(i, emails, rng)
                register_events(i, emails, rng)
                read_articles(i, emails, rng)
            state.add_done("content", str(i))
            print(f"  aa{i}: nội dung xong ({len(emails)} hội viên)", flush=True)
        except Exception as e:
            print(f"  aa{i}: FAILED {repr(e)[:400]}", flush=True)
