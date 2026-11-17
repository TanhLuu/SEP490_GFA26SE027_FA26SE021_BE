"""Step 1 - Super Admin catalogs: SMTP off during the seed, industries, document types, features/quotas/plans, AI models,
platform receiving account."""
import api
import config
import state

CM, PT = "/company-membership/api", "/platform-tenant/api"

# Capabilities selected by these demo plans. System definitions are owned by each service seed.
FEATURES = ['ADVANCED_ANALYTICS', 'AI_ACCESS', 'B2B_NETWORKING', 'EVENT_CREATION', 'MEMBERSHIP_ACTIVATION', 'REPORT_EXPORT', 'SURVEYS', 'VOTING']
QUOTAS = ['ACTIVE_MEMBERS', 'AI_ANALYSES_PER_MONTH', 'AI_CONCURRENT_REQUESTS', 'AI_PRIORITY_WEIGHT', 'AI_QUESTIONS_PER_MEMBER_MONTH', 'AI_RESERVED_SLOTS', 'EVENTS_PER_MONTH']
QUOTA_OF_FEATURE = {"MEMBERSHIP_ACTIVATION": ["ACTIVE_MEMBERS"], "EVENT_CREATION": ["EVENTS_PER_MONTH"], "ADVANCED_ANALYTICS": ["AI_ANALYSES_PER_MONTH"],
                    "AI_ACCESS": ["AI_QUESTIONS_PER_MEMBER_MONTH", "AI_RESERVED_SLOTS", "AI_PRIORITY_WEIGHT", "AI_CONCURRENT_REQUESTS"]}
PLANS = [
    ("PRO_YEARLY", "Gói Chuyên nghiệp (năm)", "Gói năm cho hiệp hội: quản lý hội viên, sự kiện và điểm danh, biểu quyết, khảo sát, kết nối B2B, trợ lý AI và báo cáo nâng cao.",
     3600000, "YEARLY", {"ACTIVE_MEMBERS": 100, "EVENTS_PER_MONTH": 10, "AI_QUESTIONS_PER_MEMBER_MONTH": 100, "AI_ANALYSES_PER_MONTH": 60,
                         "AI_RESERVED_SLOTS": 10, "AI_PRIORITY_WEIGHT": 10, "AI_CONCURRENT_REQUESTS": 10}),
    ("STANDARD_MONTHLY", "Gói Tiêu chuẩn (tháng)", "Gói tháng cho hiệp hội: quản lý hội viên, sự kiện, biểu quyết, khảo sát, kết nối B2B và trợ lý AI.",
     10000, "MONTHLY", {"ACTIVE_MEMBERS": 100, "EVENTS_PER_MONTH": 10, "AI_QUESTIONS_PER_MEMBER_MONTH": 100, "AI_ANALYSES_PER_MONTH": 100}),
]
AI_PROVIDER, AI_CHAT, AI_EMBED = "ollama-local", "qwen-chat", "nomic-embed"


def smtp_off():
    a = api.sa()
    cfg = a.get("/notification/api/admin/email-configuration")
    c = cfg.get("configuration") if isinstance(cfg, dict) else None
    if c and c["status"] == "ACTIVE":
        a.post("/notification/api/admin/email-configuration/deactivate", {"version": c["version"]})
        print("  SMTP tạm tắt trong lúc seed")


def industries():
    a = api.sa()
    have = {i["code"] for i in api.items(a.get(f"{CM}/admin/industries/", params={"pageSize": 100}))}
    if not have:
        raise RuntimeError("Missing system industry catalog. Run tools/seed-system.ps1 before demo seed.")


def document_types():
    a = api.sa()
    documents = api.items(a.get(f"{CM}/admin/registration-document-types"))
    for d in documents:
        if d["code"] == "EVIDENCE" and (d["name"] != "Căn cước công dân của người đại diện theo pháp luật"
                                         or not d["forAssociation"] or not d["requiredForAssociation"]):
            a.put(f"{CM}/admin/registration-document-types/{d['documentTypeId']}", {
                "name": "Căn cước công dân của người đại diện theo pháp luật",
                "description": "Bản chụp hai mặt căn cước công dân còn hiệu lực của người đại diện theo pháp luật.", "status": "ACTIVE",
                "isRequired": d["isRequired"], "forBusiness": d["forBusiness"], "forAssociation": True,
                "requiredForAssociation": True, "version": d["version"]})
    if not any(d["name"] == "Quyết định thành lập hiệp hội" for d in documents):
        a.post(f"{CM}/admin/registration-document-types", {
            "name": "Quyết định thành lập hiệp hội", "description": "Quyết định thành lập dùng trong hồ sơ pháp lý hiệp hội demo.",
            "status": "ACTIVE", "isRequired": False, "forBusiness": False,
            "forAssociation": True, "requiredForAssociation": True})


def units():
    """Demo posts use the tonne unit supplied by B2BNetworkingSeed."""
    have = api.items(api.sa().get("/b2b-networking/api/admin/measurement-units/", params={"pageSize": 100}))
    if not any(u["name"].lower() == "tấn" for u in have):
        raise RuntimeError("Missing system measurement units. Run tools/seed-system.ps1 before demo seed.")


def ai_models():
    a = api.sa()
    providers = {p["code"] for p in api.items(a.get(f"{PT}/admin/platform/ai/providers"))}
    if not providers:
        a.put(f"{PT}/admin/platform/ai/providers/{AI_PROVIDER}", {"displayName": "Ollama nội bộ", "baseUrl": config.OLLAMA_URL, "isEnabled": True})
        providers = {AI_PROVIDER}
    models = api.items(a.get(f"{PT}/admin/platform/ai/models"))
    provider = next(iter(providers))
    if not any(m["modelKind"] == "CHAT" for m in models):
        a.put(f"{PT}/admin/platform/ai/models/{AI_CHAT}", {"providerCode": provider, "displayName": "Qwen2.5 3B (trả lời)", "providerModelName": config.CHAT_MODEL,
                                                           "modelKind": "CHAT", "contextWindow": 8192, "maxOutputTokens": 1024, "isEnabled": True})
    if not any(m["modelKind"] == "EMBEDDING" for m in models):
        a.put(f"{PT}/admin/platform/ai/models/{AI_EMBED}", {"providerCode": provider, "displayName": "Nomic Embed Text (nhúng văn bản)",
                                                            "providerModelName": config.EMBED_MODEL, "modelKind": "EMBEDDING", "contextWindow": 8192,
                                                            "maxOutputTokens": 1024, "isEnabled": True})
    models = api.items(a.get(f"{PT}/admin/platform/ai/models"))
    return [{"providerCode": next(p for p in providers), "modelCode": m["code"]} for m in models if m["isEnabled"]]


def plans():
    a = api.sa()
    feats = {f["code"] for f in api.items(a.get(f"{PT}/admin/platform/features"))}
    quotas = {q["code"] for q in api.items(a.get(f"{PT}/admin/platform/quotas"))}
    if not set(FEATURES).issubset(feats) or not set(QUOTAS).issubset(quotas):
        raise RuntimeError("Missing system feature/quota catalog. Run tools/seed-system.ps1 before demo seed.")
    models = ai_models()
    existing = {p["name"]: p for p in api.items(a.get(f"{PT}/admin/platform/plans"))}
    result = {}
    for code, name, desc, price, period, limits in PLANS:
        plan = existing.get(name)
        if plan is None:
            features = [{"code": f, "quotas": [{"code": q, "limitValue": limits[q]} for q in QUOTA_OF_FEATURE.get(f, []) if q in limits]}
                        for f in FEATURES]
            plan = a.post(f"{PT}/admin/platform/plans", {"code": code, "name": name, "description": desc, "status": "ACTIVE", "configuration": {
                "priceAmount": price, "billingPeriod": period, "effectiveFrom": None, "effectiveTo": None, "features": features, "aiModels": models}})
        detail = a.get(f"{PT}/admin/platform/plans/{plan['planId']}")
        current = next(v for v in detail["versions"] if v.get("effectiveTo") is None)
        result[period] = current["planVersionId"]
    state.put("plans", result)
    return result


def platform_payout():
    keys = config.payos()
    a = api.sa()
    cur = a.get("/billing-payment/api/admin/billing/payout-account")
    if (cur.get("current") or {}).get("status") == "ACTIVE":
        return "exists"
    if not keys:
        print("  CẢNH BÁO: chưa có SEED_PAYOS_*; nền tảng chưa có tài khoản nhận tiền nên hiệp hội không mua được gói nền tảng.")
        return "skipped"
    email = config.sa_email()
    code = config.ask_code(email, "xác thực lại để lưu tài khoản nhận tiền của nền tảng")
    tok = api.Api(email).post("/iam/api/accounts/me/step-up", {"purpose": "payout-account", "currentPassword": config.sa_password(), "code": code})
    a.put("/billing-payment/api/admin/billing/payout-account", {**keys, "expectedVersion": cur.get("version"), "stepUpToken": tok["token"]})
    return "created"


def run():
    smtp_off()
    industries()
    document_types()
    units()
    print("  gói nền tảng:", plans())
    print("  tài khoản nhận tiền nền tảng:", platform_payout())
