"""Account sheet of the seeded data (markdown), read back from the databases."""
import config
import dataset as D
import db

OUT = config.HERE / "TAI_KHOAN_DEMO.md"
LAB = {"ACTIVE": "đang hoạt động", "SUSPENDED": "bị đình chỉ", "PENDING_FEE": "chờ đóng phí", "CANCELLED": "đã hủy", "EXPIRED": "hết hạn", "LEFT": "đã rời"}
CASES = [
    "## 5. Các trường hợp dữ liệu để thử", "",
    "### Hiệp hội 1 – Hiệp hội Doanh nghiệp Quận Tân Bình (`tanbinh`)", "", "| Trường hợp | Tài khoản |", "|---|---|",
    "| Hội viên đang hoạt động (đủ 4 gói) | b41 – b57 |", "| Hội viên sắp hết hạn (còn vài ngày) | b58, b59 |", "| Hội viên bị đình chỉ | b60 |",
    "| Đơn gia nhập chờ AA duyệt | b61, b62, b63, b68 (nhận lời mời) |", "| Đơn nháp | b64 |", "| Đơn đã rút | b65 |", "| Đơn bị từ chối (có lý do) | b66 |",
    "| Lời mời đang chờ doanh nghiệp phản hồi | b67 |", "| Đã duyệt, chờ đóng phí (thử thanh toán PayOS 2.000 đ) | b69, b70 |", "",
    "### Hiệp hội 2 – Hiệp hội Doanh nghiệp Hòa Bình (`hoabinh`)", "", "| Trường hợp | Tài khoản |", "|---|---|",
    "| Hội viên đang hoạt động | b1 – b13, b15 – b18, b20 – b22, b24 – b27, b30, b101 – b105 |", "| Hội viên sắp hết hạn | b28, b29 |",
    "| Hội viên bị đình chỉ | b19 |", "| Hội viên đã bị hủy | b14 |", "| Đơn chờ AA duyệt | b31, b32, b33, b38 (nhận lời mời) |", "| Đơn nháp | b34 |",
    "| Đơn đã rút | b35 |", "| Đơn bị từ chối | b36 |", "| Lời mời đang chờ | b37 |", "| Đã duyệt, chờ đóng phí (thử thanh toán PayOS 2.000 đ) | b39, b40 |", "",
    "### Nội dung", "",
    "- Hiệp hội 1 và 2: 6 bài đã đăng, 1 nháp, 1 lưu trữ; 3 thông báo; 4 sự kiện mở đăng ký (2 sự kiện thu phí 2.000 đ đã có vé đã thanh toán), 1 nháp, 1 đã hủy; "
    "khảo sát đang mở / đã đóng có kết quả / nháp; biểu quyết đang mở / đã công bố kết quả / nháp; yêu cầu hỗ trợ; tài liệu trợ lý AI (hiệp hội 1).",
    "- 28 hiệp hội còn lại: 4–7 hội viên, 3 bài viết, 1 thông báo, 2 sự kiện có người đăng ký, 1 khảo sát đang mở.",
    "- Kết nối B2B giữa các cặp mua – bán khớp nhau (đã kết nối có hội thoại và lịch hẹn, lời mời đang chờ, lời mời bị từ chối).",
    "- Hàng chờ SA: hồ sơ đăng ký b23; yêu cầu đổi địa chỉ của b21; yêu cầu đổi số điện thoại của Hiệp hội Doanh nghiệp Quận Gò Vấp.",
    "- Các thanh toán có sẵn được ghi nhận trực tiếp (không qua PayOS thật); thanh toán bạn tự làm sẽ đi qua PayOS.", ""]


def write():
    tenants = {r["tenant_id"]: r for r in db.rows("platform_tenant_db",
               "select t.tenant_id, t.legal_name, t.subdomain, p.short_name from tenants t join tenant_profiles p using(tenant_id)")}
    accts = db.rows("iam_db", """select a.email, a.display_name, r.code role_code, r.name role_name, r.role_type, ara.target_scope_type, ara.target_scope_id,
            (select count(*) from mfa_factor m where m.account_id=a.account_id and m.status='ACTIVE') mfa
        from account a left join account_role_assignment ara on ara.account_id=a.account_id and ara.status='ACTIVE'
        left join role r on r.role_id=ara.role_id order by a.email""")
    demo_emails = {f"b{n}@gmail.com" for n in D.BUSINESS_NUMBERS}
    demo_emails.update(f"aa{i}@gmail.com" for i in range(1, 31))
    demo_emails.update(f"aa{i}c{k}@gmail.com" for i in range(1, 31) for k in range(1, 6))
    accts = [a for a in accts if a["email"].lower() in demo_emails]
    companies = {r["company_id"]: r for r in db.rows("company_membership_db", 'select company_id, legal_name from public."Company"')}
    members = {}
    for t in tenants.values():
        s = "t_" + str(t["tenant_id"]).replace("-", "")
        if db.val("company_membership_db", "select to_regclass($1)", f'{s}."Membership"'):
            for m in db.rows("company_membership_db", f'select company_id, status from {s}."Membership"'):
                members.setdefault(m["company_id"], []).append((t["short_name"], m["status"]))
    order = {a[0]: k for k, a in enumerate(D.ASSOCIATIONS, start=1)}
    L = ["# Tài khoản dữ liệu demo BizConnect", "", f"Mật khẩu chung: **{config.PASSWORD}** (trừ tài khoản SA của máy chạy seed).", "",
         "- AA (aa1–aa30) chưa cài MFA: lần đăng nhập đầu hệ thống yêu cầu cài ứng dụng xác thực. Nhân sự và Business không bắt buộc MFA.",
         "- Các email aaN@gmail.com, bN@gmail.com là hộp thư Gmail có thật của người khác: tránh dùng chức năng gửi email tới các tài khoản này.",
         "- Truy cập cổng hiệp hội: http://<subdomain>.localhost:5173", "",
         "## 1. Hiệp hội và AA", "", "| # | Hiệp hội | Subdomain | Email AA | Tên AA | Mật khẩu | MFA |", "|---|---|---|---|---|---|---|"]
    for a in sorted([x for x in accts if x["role_code"] == "ASSOCIATION_ADMIN"], key=lambda x: order.get(tenants[x["target_scope_id"]]["legal_name"], 99)):
        t = tenants[a["target_scope_id"]]
        L.append(f"| {order.get(t['legal_name'], '')} | {t['legal_name']} | {t['subdomain']} | {a['email']} | {a['display_name']} | {config.PASSWORD} | "
                 f"{'Có' if a['mfa'] else 'Chưa cài'} |")
    L += ["", "## 2. Nhân sự hiệp hội", "", "| Nhân sự | Vai trò | Việc chính |", "|---|---|---|"]
    L += [f"| c{k} | {name} | {desc} |" for k, (code, name, desc, perms) in enumerate(D.STAFF_ROLES, start=1)]
    L += ["", "| Email | Tên | Hiệp hội | Vai trò | Mật khẩu |", "|---|---|---|---|---|"]
    staff = [x for x in accts if x["role_type"] == "CUSTOM" and x["target_scope_type"] == "TENANT"]
    for a in sorted(staff, key=lambda x: (order.get(tenants[x["target_scope_id"]]["legal_name"], 99), x["email"])):
        L.append(f"| {a['email']} | {a['display_name']} | {tenants[a['target_scope_id']]['short_name']} | {a['role_name']} | {config.PASSWORD} |")
    L += ["", "## 3. Doanh nghiệp", "", "| Email | Chủ doanh nghiệp | Doanh nghiệp | Hội viên của | Mật khẩu |", "|---|---|---|---|---|"]
    biz = [x for x in accts if x["email"][0] == "b" and x["email"][1].isdigit()]
    for a in sorted(biz, key=lambda x: int(x["email"][1:].split("@")[0])):
        n = int(a["email"][1:].split("@")[0])
        comp = companies.get(a["target_scope_id"])
        name = comp["legal_name"] if comp else D.business_any(n)["legal"] + " (hồ sơ đăng ký chờ SA duyệt)"
        mem = ", ".join(f"{s} ({LAB.get(st, st)})" for s, st in members.get(a["target_scope_id"], [])) or "—"
        L.append(f"| {a['email']} | {a['display_name']} | {name} | {mem} | {config.PASSWORD} |")
    L += [""] + CASES
    OUT.write_text("\n".join(L), encoding="utf-8")
    print("  đã ghi", OUT)
