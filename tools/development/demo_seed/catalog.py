"""Step 1 - Super Admin catalogs: SMTP off during the seed, industries, document types, features/quotas/plans, AI models,
platform receiving account."""
import api
import config
import state

CM, PT = "/company-membership/api", "/platform-tenant/api"

# Same list as the company-membership migration SeedIndustryCatalog, which creates it on a new system; this step only
# adds what an older database is missing.
INDUSTRIES = [
    ("MANUFACTURING", "Sản xuất công nghiệp"), ("FOOD_PROCESSING", "Chế biến nông sản và thực phẩm"), ("TEXTILE_GARMENT", "Dệt may và da giày"),
    ("CONSTRUCTION", "Xây dựng và vật liệu xây dựng"), ("REAL_ESTATE", "Bất động sản"), ("LOGISTICS", "Vận tải, kho bãi và logistics"),
    ("WHOLESALE_RETAIL", "Thương mại bán buôn và bán lẻ"), ("IMPORT_EXPORT", "Xuất nhập khẩu"), ("IT_SOFTWARE", "Công nghệ thông tin và phần mềm"),
    ("ELECTRONICS", "Điện và điện tử"), ("MECHANICAL", "Cơ khí và chế tạo máy"), ("CHEMICAL_PLASTIC", "Hóa chất, nhựa và cao su"),
    ("PACKAGING_PRINTING", "Bao bì và in ấn"), ("FINANCE_BANKING", "Tài chính, ngân hàng và bảo hiểm"),
    ("ACCOUNTING_LEGAL", "Kế toán, kiểm toán và tư vấn pháp lý"), ("MARKETING_MEDIA", "Truyền thông, quảng cáo và tiếp thị"),
    ("HOSPITALITY_TOURISM", "Du lịch, khách sạn và nhà hàng"), ("EDUCATION_TRAINING", "Giáo dục và đào tạo"), ("HEALTHCARE_PHARMA", "Y tế và dược phẩm"),
    ("AGRICULTURE_FISHERY", "Nông nghiệp và thủy sản"), ("ENERGY_ENVIRONMENT", "Năng lượng và môi trường"), ("FURNITURE_WOOD", "Gỗ và nội thất"),
    ("COSMETICS_CONSUMER", "Mỹ phẩm và hàng tiêu dùng"), ("HR_SERVICES", "Dịch vụ nhân sự và việc làm"),
]
FEATURES = [
    ("ADVANCED_ANALYTICS", "Phân tích nâng cao", "Dashboard, báo cáo và tính điểm mức độ tham gia; cấu hình riêng lượt AI giải thích cho hiệp hội."),
    ("AI_ACCESS", "Trợ lý AI", "Chatbox tư vấn cho hội viên từ tài liệu và thông tin của hiệp hội."),
    ("B2B_NETWORKING", "Xúc tiến và kết nối B2B", "Bài đăng, kết nối và matching AI đối tác; không giới hạn tổng lượt matching, vẫn kiểm soát tần suất và tải."),
    ("EVENT_CREATION", "Sự kiện và điểm danh", "Tạo, quản lý, đăng ký sự kiện; điểm danh QR, thủ công và đồng bộ offline."),
    ("MEMBERSHIP_ACTIVATION", "Quản lý hội viên cơ bản", "Có trong mọi gói hợp lệ: xét duyệt, kích hoạt và quản lý hội viên; hạn mức đếm ACTIVE và PENDING_FEE."),
    ("REPORT_EXPORT", "Xuất báo cáo", "Xuất và tải báo cáo CSV, Excel, PDF; vẫn yêu cầu quyền đọc dữ liệu tương ứng."),
    ("SURVEYS", "Khảo sát hội viên", "Tạo, quản lý, trả lời khảo sát và xem kết quả theo quyền và đối tượng tham gia."),
    ("VOTING", "Biểu quyết", "Cho phép sử dụng biểu quyết của hiệp hội."),
]
QUOTAS = [
    ("ACTIVE_MEMBERS", "Số hội viên tối đa", "hội viên", "Đếm ACTIVE và chỗ đã giữ cho PENDING_FEE, riêng từng hiệp hội."),
    ("AI_ANALYSES_PER_MONTH", "Lượt AI giải thích của hiệp hội/tháng", "lượt/tháng", "Chỉ AI giải thích thành công mới tính lượt. 0 = tắt AI giải thích."),
    ("AI_CONCURRENT_REQUESTS", "Yêu cầu AI chạy cùng lúc", "yêu cầu", "Số yêu cầu AI của hiệp hội được chạy cùng lúc trên một máy chủ model (1–16)."),
    ("AI_PRIORITY_WEIGHT", "Trọng số ưu tiên AI", "lần", "Phần lượt của hiệp hội trên các suất dùng chung khi nhiều hiệp hội cùng chờ (1–10)."),
    ("AI_QUESTIONS_PER_MEMBER_MONTH", "Lượt hỏi AI tư vấn mỗi hội viên/tháng", "lượt/hội viên/tháng", "AA chia cho gói hội viên không vượt mức này. 0 = tắt chatbox."),
    ("AI_RESERVED_SLOTS", "Suất AI giữ riêng", "suất", "Số suất trên máy chủ model chỉ dành cho hiệp hội này (0–16). 0 = dùng chung."),
    ("EVENTS_PER_MONTH", "Sự kiện mỗi tháng", "sự kiện/tháng", "Số sự kiện tạo trong tháng lịch UTC, kể cả DRAFT và CANCELLED."),
]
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
    have = {i["code"] for i in api.items(a.get(f"{CM}/admin/industries/", params={"pageSize": 200}))}
    for code, name in INDUSTRIES:
        if code not in have:
            a.post(f"{CM}/admin/industries/", {"code": code, "name": name, "status": "ACTIVE"})


def document_types():
    a = api.sa()
    for d in api.items(a.get(f"{CM}/admin/registration-document-types")):
        if d["code"] == "EVIDENCE" and d["name"] != "Căn cước công dân của người đại diện theo pháp luật":
            a.put(f"{CM}/admin/registration-document-types/{d['documentTypeId']}", {
                "name": "Căn cước công dân của người đại diện theo pháp luật",
                "description": "Bản chụp hai mặt căn cước công dân còn hiệu lực của người đại diện theo pháp luật.", "status": "ACTIVE",
                "isRequired": d["isRequired"], "forBusiness": d["forBusiness"], "forAssociation": d["forAssociation"],
                "requiredForAssociation": d["requiredForAssociation"], "version": d["version"]})


def units():
    """Tonne is used by the trade posts; created (1 tấn = 1000 kg) when the catalog does not have it."""
    a = api.sa()
    have = api.items(a.get("/b2b-networking/api/admin/measurement-units/", params={"pageSize": 200}))
    if any(u["name"].lower() == "tấn" for u in have):
        return
    kg = next(u for u in have if u["name"] == "kg")
    a.post("/b2b-networking/api/admin/measurement-units/", {"name": "Tấn", "isActive": True, "baseUnitId": kg["measurementUnitId"], "factorToBase": 1000})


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
    for code, name, desc in FEATURES:
        if code not in feats:
            a.post(f"{PT}/admin/platform/features", {"code": code, "name": name, "description": desc, "status": "ACTIVE"})
    quotas = {q["code"] for q in api.items(a.get(f"{PT}/admin/platform/quotas"))}
    for code, name, unit, desc in QUOTAS:
        if code not in quotas:
            a.post(f"{PT}/admin/platform/quotas", {"code": code, "name": name, "unit": unit, "description": desc})
    models = ai_models()
    existing = {p["name"]: p for p in api.items(a.get(f"{PT}/admin/platform/plans"))}
    result = {}
    for code, name, desc, price, period, limits in PLANS:
        plan = existing.get(name)
        if plan is None:
            features = [{"code": f, "quotas": [{"code": q, "limitValue": limits[q]} for q in QUOTA_OF_FEATURE.get(f, []) if q in limits]}
                        for f, _, _ in FEATURES]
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
