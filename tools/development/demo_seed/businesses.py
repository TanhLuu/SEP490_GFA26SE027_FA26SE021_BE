"""Step 2 - businesses b1..b105: sign-up (e-mail verified in IAM as the code would), company registration with documents,
Super Admin approval. b23 stays submitted so the Super Admin queue has a registration to review."""
from concurrent.futures import ThreadPoolExecutor

import api
import config
import dataset as D
import db
import docs
import session
import state

CM = "/company-membership/api"
PENDING = {23}


def industry_ids():
    return {i["code"]: i["industryId"] for i in api.items(api.sa().get(f"{CM}/admin/industries/", params={"pageSize": 100}))}


def sign_in(email):
    session.store_pair(email, session.login(email, config.PASSWORD))


def register(b):
    anon = api.Api(token="-")
    r = anon.http.post("/iam/api/auth/register", json={"email": b["email"], "password": config.PASSWORD, "displayName": b["owner"], "phone": b["phone"]})
    if r.status_code not in (200, 201, 202, 204) and db.account_id(b["email"]) is None:
        raise RuntimeError(f"register {b['email']}: {r.status_code} {r.text[:300]}")
    db.run(db.activate_account(b["email"]))


def mine(c, tax):
    return next((r for r in api.items(c.get(f"{CM}/business-registrations/mine")) if r["taxId"] == tax), None)


def upload(c, rid, version, doc_type, name, content):
    c.call("POST", f"{CM}/business-registrations/{rid}/documents/upload", data={"Version": str(version), "DocumentType": doc_type},
           files={"File": (name, content, "image/png")})


def onboard(n, ind):
    b = D.business_any(n)
    if state.is_done("businesses", str(n)):
        return "done"
    register(b)
    sign_in(b["email"])
    c = api.Api(b["email"])
    reg = mine(c, b["tax"])
    if reg is None:
        c.post(f"{CM}/business-registrations/", {
            "taxId": b["tax"], "legalName": b["legal"], "displayName": b["display"], "email": b["email"], "phone": b["phone"],
            "address": b["address"], "foundedDate": b["founded"].isoformat(), "description": b["description"],
            "industryIds": [ind[x] for x in b["industries"] if x in ind]})
        reg = mine(c, b["tax"])
    rid = reg["registrationId"]
    if reg["status"] == "DRAFT":
        have = {d.get("documentType") for d in c.get(f"{CM}/business-registrations/{rid}/documents")}
        if "BUSINESS_REGISTRATION_CERTIFICATE" not in have:
            upload(c, rid, mine(c, b["tax"])["version"], "BUSINESS_REGISTRATION_CERTIFICATE", "giay-chung-nhan-dkdn.png", docs.business_certificate(b))
        if "EVIDENCE" not in have:
            upload(c, rid, mine(c, b["tax"])["version"], "EVIDENCE", "cccd-nguoi-dai-dien.png", docs.representative_id(b["owner"], b["tax"], b["address"]))
        c.post(f"{CM}/business-registrations/{rid}/submit", {"version": mine(c, b["tax"])["version"]})
    if n not in PENDING:
        a = api.sa()
        cur = a.get(f"{CM}/admin/business-registrations/{rid}")["registration"]
        if cur["status"] == "SUBMITTED":
            a.post(f"{CM}/admin/business-registrations/{rid}/approve", {"version": cur["version"]})
    state.add_done("businesses", str(n))
    return "ok"


def run(numbers=None, workers=3):
    ind = industry_ids()
    numbers = numbers or D.BUSINESS_NUMBERS

    def one(n):
        try:
            return n, onboard(n, ind)
        except Exception as e:
            return n, "FAILED " + repr(e)[:300]
    with ThreadPoolExecutor(workers) as pool:
        for n, res in pool.map(one, numbers):
            if res != "done":
                print(f"  b{n}: {res}", flush=True)
