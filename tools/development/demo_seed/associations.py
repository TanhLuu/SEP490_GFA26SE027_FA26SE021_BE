"""Step 3 - associations aa1..aa30: created by the Super Admin, AA dossier approved, platform plan paid (payment result recorded),
identity, membership packages at 2,000 VND, PayOS receiving account, five staff roles and staff accounts."""
import base64
import subprocess
import time
import uuid

import api
import config
import dataset as D
import db
import docs
import pay
import session
import state
import totp

NS = uuid.UUID("6c1f0a3e-5d2b-4f7a-9e11-2026111500aa")
PT, CM = "/platform-tenant/api", "/company-membership/api"
COLORS = [("#1F4E79", "#F2A900"), ("#0B6E4F", "#F4D35E"), ("#7A1F2B", "#D4A373"), ("#14365D", "#4FB0C6"), ("#2E4057", "#F18F01"),
          ("#3D5A80", "#EE6C4D"), ("#22577A", "#57CC99"), ("#5E3023", "#C08552"), ("#1B4332", "#95D5B2"), ("#283618", "#DDA15E"),
          ("#264653", "#E9C46A"), ("#3A0CA3", "#F72585"), ("#9D0208", "#FFBA08"), ("#6A040F", "#E85D04"), ("#023E8A", "#00B4D8"),
          ("#5A189A", "#FF9E00"), ("#2B2D42", "#EF233C"), ("#004E64", "#25A18E"), ("#0A2463", "#3E92CC"), ("#4A4E69", "#C9ADA7"),
          ("#5F0F40", "#FB8B24"), ("#03045E", "#90E0EF"), ("#335C67", "#E09F3E"), ("#0D3B66", "#F95738"), ("#7B2CBF", "#E0AAFF"),
          ("#1D3557", "#E63946"), ("#386641", "#A7C957"), ("#6F1D1B", "#BB9457"), ("#003049", "#FCBF49"), ("#2D6A4F", "#B7E4C7")]
TAGLINES = ["Kết nối doanh nghiệp - Cùng nhau phát triển", "Đồng hành cùng hội viên trên mọi chặng đường", "Hợp tác bền vững, giao thương hiệu quả",
            "Nơi doanh nghiệp gặp gỡ và cùng lớn mạnh", "Chung sức kiến tạo cộng đồng doanh nghiệp vững mạnh"]


def aa_email(i):
    return f"aa{i}@gmail.com"


def tenant_id(i):
    return state.get(f"aa{i}", {}).get("tenantId")


def aa_login(email):
    """Signs an AA in; first time a TOTP factor is enrolled for the seed (removed by `finalize` so the user sets MFA up later)."""
    for attempt in range(2):
        try:
            res = session.login(email, config.PASSWORD)
            if "accessToken" in res:
                session.store_pair(email, res)
                return
            status, ch = res.get("authenticationStatus"), res["mfaChallengeToken"]
            if status in ("MFA_ENROLLMENT_REQUIRED", "MFA_ENROLL"):
                setup = session.mfa_post("/iam/api/auth/mfa/enroll/totp/setup", {"challengeToken": ch})
                totp.remember(email, setup["manualKey"], setup["factorId"])
                out = session.mfa_post("/iam/api/auth/mfa/enroll/totp/confirm", {"challengeToken": ch, "factorId": setup["factorId"],
                                                                                 "code": totp.fresh_code(setup["manualKey"])})
                session.store_pair(email, out["tokens"])
                return
            sec = totp.secret(email)
            if not sec:
                raise RuntimeError(f"{email} có MFA không do seed tạo")
            session.store_pair(email, session.mfa_post("/iam/api/auth/mfa/verify", {"challengeToken": ch, "code": totp.fresh_code(sec)}))
            return
        except RuntimeError as e:
            if attempt or "mfa" not in str(e).lower():
                raise
            time.sleep(31)


def wait_role(email):
    for _ in range(60):
        if db.val("iam_db", """select count(*) from account a join account_role_assignment ara using(account_id) join role r using(role_id)
                where lower(a.email)=lower($1) and r.code='ASSOCIATION_ADMIN' and ara.status='ACTIVE' and ara.effective_from <= now()""", email):
            return
        time.sleep(3)
    raise RuntimeError(email + ": quyền AA chưa được kích hoạt")


def create(i):
    rec = state.get(f"aa{i}", {})
    legal, short, sub, address, desc = D.ASSOCIATIONS[i - 1]
    email = aa_email(i)
    a = api.sa()
    if not rec.get("tenantId"):
        r = a.post(f"{PT}/admin/tenants/", {"clientRequestId": str(uuid.uuid5(NS, f"tenant:{i}")), "legalName": legal, "shortName": short,
                                           "contactEmail": email, "contactPhone": D.assoc_phone(i), "addressText": address,
                                           "administratorEmail": email, "administratorName": D.AA_NAMES[i - 1]})
        rec = state.update(f"aa{i}", tenantId=r["tenantId"], registrationId=r["registrationId"], aaAccountId=r["administratorAccountId"])
    db.run(db.set_password(email, db.hash_for(email)))
    aa_login(email)
    c = api.Api(email)
    base = f"{PT}/association-registrations/{rec['registrationId']}"
    view = c.get(base + "/legal-verification/")
    if not view.get("verifiedAt"):
        cur = view.get("current") or {}
        if (cur.get("verification") or {}).get("status") not in ("SUBMITTED",):
            have = {d["documentTypeCode"] for d in cur.get("documents", [])}
            for item in view["checklist"]:
                if item["code"] in have:
                    continue
                content = (docs.representative_id(D.AA_NAMES[i - 1], f"aa{i}", address, "Chủ tịch hiệp hội") if item["code"] == "EVIDENCE"
                           else docs.association_decision(legal, address, D.AA_NAMES[i - 1], f"dec{i}"))
                ver = ((view.get("current") or {}).get("verification") or {}).get("version")
                data = {"documentType": item["code"], **({"version": str(ver)} if ver else {})}
                view = c.call("POST", base + "/legal-verification/documents", data=data, files={"file": (item["code"].lower() + ".png", content, "image/png")})
            c.post(base + "/legal-verification/submit", {"version": view["current"]["verification"]["version"],
                                                       "taxId": D.ASSOCIATION_TAX_IDS[i - 1]})  # the AA declares its own tax ID
        lv = a.get(f"{PT}/admin/tenants/{rec['tenantId']}/legal-verification")["current"]["verification"]
        a.post(f"{PT}/admin/association-verifications/{lv['verificationId']}/approve", {"version": lv["version"], "reason": "Hồ sơ pháp lý đầy đủ, hợp lệ."})
    # platform plan (monthly for every fifth association), payment result recorded, provisioning by the platform
    # Use current versions if a plan was edited after catalog seeding.
    import catalog
    plans = catalog.plans()
    plan = plans["MONTHLY" if i % 5 == 0 else "YEARLY"]
    try:
        c.post(base + "/select-plan", {"planVersionId": plan})
    except api.ApiError as e:
        if e.status != 409:
            raise
    inv = c.get(base + "/initial-billing/invoice")["invoice"]
    if inv["status"] != "PAID":
        db.run(pay.settle(inv["invoiceId"]))
    for _ in range(60):
        if db.val("platform_tenant_db", "select status from tenants where tenant_id=$1", uuid.UUID(rec["tenantId"])) == "ACTIVE":
            break
        time.sleep(3)
    else:
        raise RuntimeError(f"aa{i}: hiệp hội chưa kích hoạt sau thanh toán")
    wait_role(email)
    aa_login(email)
    return rec


def identity(i):
    T, c, a = tenant_id(i), api.Api(aa_email(i)), api.sa()
    legal, short, sub, address, desc = D.ASSOCIATIONS[i - 1]
    prof = api.unwrap(c.get(f"{PT}/tenants/{T}/profile"), "profile")
    if prof.get("description") != desc:
        c.put(f"{PT}/tenants/{T}/profile", {"description": desc, "expectedUpdatedAt": prof.get("updatedAt")})
    br = api.unwrap(c.get(f"{PT}/tenants/{T}/branding"), "branding")
    p, s = COLORS[i - 1]
    if (br.get("primaryColor") or "").upper() != p:
        c.put(f"{PT}/tenants/{T}/branding", {"primaryColor": p, "secondaryColor": s, "expectedUpdatedAt": br.get("updatedAt")})
    land = api.unwrap(c.get(f"{PT}/tenants/{T}/landing/"), "settings")
    tag = TAGLINES[(i - 1) % len(TAGLINES)]
    if land.get("tagline") != tag:
        c.put(f"{PT}/tenants/{T}/landing/", {"expectedVersion": None if land.get("isDefault") else land.get("version"), "tagline": tag,
                                             "showMemberCount": True, "showPackages": True, "showEvents": True, "showNews": True, "showFeaturedMembers": True})
    site = a.get(f"{PT}/admin/tenants/{T}/site/")
    if site["subdomain"] != sub:
        a.put(f"{PT}/admin/tenants/{T}/site/", {"subdomain": sub, "expectedVersion": site["version"]})


def packages(i):
    T, c = tenant_id(i), api.Api(aa_email(i))
    have = {p["code"] for p in api.items(c.get(f"{CM}/association/tenants/{T}/membership-packages/"))}
    for code, name, desc, cycle, ai, conn, meet, needs in D.PACKAGES:
        if code not in have:
            c.post(f"{CM}/association/tenants/{T}/membership-packages/", {
                "code": code, "name": name, "description": desc, "price": 2000, "billingCycle": cycle, "aiQuestionsPerMonth": ai,
                "connectionRequestsPerMonth": conn, "meetingRequestsPerMonth": meet, "maxOpenBusinessNeeds": needs})


def payout_first(i=1):
    """Association 1 submits the PayOS account (step-up with its TOTP) and the Super Admin approves it."""
    keys = config.payos()
    T, email = tenant_id(i), aa_email(i)
    c = api.Api(email)
    scope = {"tenantId": T, "iamScopeType": "TENANT", "iamScopeId": T}
    cur = c.get("/billing-payment/api/billing/payout-account", params=scope)
    if (cur.get("current") or {}).get("status") == "ACTIVE":
        return cur["current"]["payoutAccountId"]
    if not keys:
        print("  CẢNH BÁO: chưa có SEED_PAYOS_*; các hiệp hội chưa có tài khoản nhận tiền.")
        return None
    if not cur.get("request"):
        tok = c.post("/iam/api/accounts/me/step-up", {"purpose": "payout-account", "currentPassword": config.PASSWORD,
                                                       "code": totp.fresh_code(totp.secret(email))})
        c.put("/billing-payment/api/billing/payout-account", {**keys, "expectedVersion": cur.get("version"), "stepUpToken": tok["token"]},
              params=scope)
    a = api.sa()
    req = next(r for r in a.get("/billing-payment/api/admin/billing/payout-account-requests", params={"tenantId": T}) if r["status"] != "ACTIVE")
    a.post(f"/billing-payment/api/admin/billing/payout-account-requests/{req['payoutAccountId']}/approve",
           {"expectedVersion": req["version"], "reason": "Đã đối chiếu tài khoản nhận tiền với PayOS."})
    cur = c.get("/billing-payment/api/billing/payout-account", params=scope)
    return cur["current"]["payoutAccountId"]


async def _copy_payout(source_id, tenant, aa_id, sa_id):
    c = await db.connect("billing_payment_db")
    try:
        if await c.fetchval("""select count(*) from "PayoutAccount" where tenant_id=$1 and status='ACTIVE'""", uuid.UUID(tenant)):
            return "exists"
        src = await c.fetchrow('select * from "PayoutAccount" where payout_account_id=$1', uuid.UUID(str(source_id)))
        new_id = uuid.uuid4()
        line = f"{src['payout_account_id']}|{base64.b64encode(src['credential_ciphertext']).decode()}|{src['credential_key_version']}\n{new_id}\n"
        exe = config.STATE_DIR / "bin" / "rewrap" / "Rewrap.exe"
        tid, cipher, version = subprocess.run([str(exe)], input=line, capture_output=True, text=True, check=True).stdout.strip().split("|")
        t = db.now()
        await c.execute("""insert into "PayoutAccount"(payout_account_id, scope_type, tenant_id, merchant_id, credential_ciphertext, credential_key_version,
            status, created_at, updated_at, version, review_status, bank_bin, bank_name, account_number, account_holder, provider_bank_bin,
            provider_account_number, provider_account_name, provider_checked_at, submitted_by, submitted_at, reviewed_by, reviewed_at, review_note)
            values($1,'TENANT',$2,$3,$4,$5,'ACTIVE',$6,$6,$7,'APPROVED',$8,$9,$10,$11,$12,$13,$14,$6,$15,$6,$16,$6,$17)""",
                        new_id, uuid.UUID(tenant), src["merchant_id"], base64.b64decode(cipher), version, t, uuid.uuid4(), src["bank_bin"],
                        src["bank_name"], src["account_number"], src["account_holder"], src["provider_bank_bin"], src["provider_account_number"],
                        src["provider_account_name"], uuid.UUID(aa_id), uuid.UUID(sa_id), "Đã đối chiếu tài khoản nhận tiền với PayOS.")
        return "copied"
    finally:
        await c.close()


def payout(i):
    if i == 1:
        source = payout_first(1)
        state.put("payoutSource", str(source) if source else None)
        return
    source = state.get("payoutSource")
    if source:
        db.run(_copy_payout(source, tenant_id(i), str(state.get(f"aa{i}")["aaAccountId"]), str(db.account_id(config.sa_email()))))


def staff(i):
    T, c = tenant_id(i), api.Api(aa_email(i))
    roles = {r["code"]: r for r in api.items(c.get("/iam/api/roles/", params={"ownerScopeType": "TENANT", "ownerScopeId": T}))}
    for k, (code, name, desc, perms) in enumerate(D.STAFF_ROLES, start=1):
        role = roles.get(code)
        if role is None:
            role = c.post("/iam/api/roles/", {"code": code, "name": name, "description": desc, "ownerScopeType": "TENANT", "ownerScopeId": T})
        assigned = c.get(f"/iam/api/roles/{role['roleId']}/permissions")
        if {p["code"] for p in assigned} != set(perms):
            cur = c.get(f"/iam/api/roles/{role['roleId']}")
            c.put(f"/iam/api/roles/{role['roleId']}/permissions", {"version": cur["version"], "permissionCodes": perms})
        email = f"aa{i}c{k}@gmail.com"
        if db.account_id(email) is None:
            c.post("/iam/api/staff-accounts/", {"email": email, "displayName": D.staff_name(i, k), "phone": D.assoc_phone(i * 10 + k),
                                                "roleId": role["roleId"], "targetScopeType": "TENANT", "targetScopeId": T})
        db.run(db.set_password(email, db.hash_for(email)))


def run(numbers=None):
    for i in numbers or range(1, 31):
        if state.is_done("associations", str(i)):
            continue
        t = time.time()
        try:
            create(i)
            identity(i)
            packages(i)
            payout(i)
            staff(i)
            state.add_done("associations", str(i))
            print(f"  aa{i}: ok ({time.time() - t:.0f}s)", flush=True)
        except Exception as e:
            print(f"  aa{i}: FAILED {repr(e)[:400]}", flush=True)
