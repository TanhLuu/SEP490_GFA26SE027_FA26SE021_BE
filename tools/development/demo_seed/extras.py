"""Step 7 - support requests (business -> association / platform, association -> platform), AI knowledge document, and items left
waiting in the Super Admin queues (company and association change requests)."""
import uuid

import api
import associations as A
import config
import dataset as D
import db
import docs
import state

PT, CM = "/platform-tenant/api", "/company-membership/api"
TO_AA = [
    ("Xin xác nhận hội viên để tham gia đấu thầu", "Doanh nghiệp cần giấy xác nhận là hội viên của hiệp hội để bổ sung hồ sơ dự thầu. Nhờ Văn phòng hỗ trợ cấp xác nhận.",
     ["Văn phòng đã nhận yêu cầu. Doanh nghiệp vui lòng cho biết tên gói thầu và thời hạn nộp hồ sơ.", "Gói thầu cung cấp bao bì cho nhà máy, hạn nộp ngày 28 tháng này.",
      "Hiệp hội đã cấp giấy xác nhận, doanh nghiệp nhận bản điện tử trong mục Tài liệu."], True),
    ("Đăng ký tham gia gian hàng hội chợ", "Doanh nghiệp muốn đăng ký một gian hàng tại hội chợ hàng Việt do hiệp hội phối hợp tổ chức.",
     ["Hiệp hội đang tổng hợp danh sách, doanh nghiệp vui lòng gửi thông tin sản phẩm trưng bày.", "Chúng tôi trưng bày bao bì giấy và túi kraft, cần gian 9 m²."], False),
    ("Đề nghị giới thiệu đối tác logistics", "Doanh nghiệp đang tìm đơn vị vận tải hàng lạnh trong hiệp hội, nhờ Văn phòng giới thiệu.", [], False),
]
TO_SA_FROM_BIZ = [
    ("Không xem được biên lai phí hội viên", "Sau khi thanh toán hội phí, doanh nghiệp chưa tải được biên lai trên ứng dụng.",
     ["Quản trị nền tảng đã kiểm tra, biên lai đã được phát hành. Doanh nghiệp vui lòng cập nhật ứng dụng lên phiên bản mới nhất."], True),
    ("Đổi người đại diện nhận thông báo", "Doanh nghiệp muốn đổi email nhận thông báo sang kế toán trưởng.", [], False),
]
TO_SA_FROM_AA = [
    ("Đề nghị tăng hạn mức sự kiện mỗi tháng", "Hiệp hội dự kiến tổ chức nhiều sự kiện cuối năm, đề nghị tư vấn gói nền tảng có hạn mức sự kiện cao hơn.",
     ["Hiệp hội có thể nâng cấp lên Gói Chuyên nghiệp (năm), hạn mức 10 sự kiện mỗi tháng."], True),
    ("Hướng dẫn xuất báo cáo hội viên theo quý", "Nhờ hướng dẫn xuất báo cáo danh sách hội viên và tình trạng hội phí theo quý.", [], False),
]


def _reply(side, path, body):
    cur = api.unwrap(side.get(path))
    side.post(path + "/messages", {"clientRequestId": str(uuid.uuid4()), "version": cur["version"], "body": body})


def _resolve(side, path, body):
    cur = api.unwrap(side.get(path))
    side.post(path + "/resolve", {"clientRequestId": str(uuid.uuid4()), "version": cur["version"], "body": body})


def biz_request(n, i, spec):
    email, (subject, desc, replies, resolve) = f"b{n}@gmail.com", spec
    T = A.tenant_id(i) if i else None
    c, company = api.Api(email), str(db.company_of(email))
    if any(x.get("subject") == subject for x in api.items(c.get(f"{PT}/companies/{company}/support-requests/", params={"pageSize": 50}))):
        return
    r = api.unwrap(c.post(f"{PT}/companies/{company}/support-requests/", {"subject": subject, "description": desc, "recipientTenantId": T}))
    rid = r.get("supportRequestId") or r.get("requestId") or r.get("id")
    receiver = api.Api(A.aa_email(i)) if T else api.sa()
    rpath = f"{PT}/tenants/{T}/support-inbox/{rid}" if T else f"{PT}/admin/support-requests/{rid}"
    for k, body in enumerate(replies):
        _reply(receiver, rpath, body) if k % 2 == 0 else _reply(c, f"{PT}/companies/{company}/support-requests/{rid}", body)
    if resolve:
        _resolve(receiver, rpath, "Yêu cầu đã được giải quyết.")


def aa_request(i, spec):
    subject, desc, replies, resolve = spec
    T = A.tenant_id(i)
    if db.val("platform_tenant_db", "select count(*) from support_requests where tenant_id=$1 and subject=$2", uuid.UUID(T), subject):
        return
    r = api.unwrap(api.Api(A.aa_email(i)).post(f"{PT}/tenants/{T}/support-requests/", {"subject": subject, "description": desc}))
    rid = r.get("supportRequestId") or r.get("requestId") or r.get("id")
    for body in replies:
        _reply(api.sa(), f"{PT}/admin/support-requests/{rid}", body)
    if resolve:
        _resolve(api.sa(), f"{PT}/admin/support-requests/{rid}", "Đã hướng dẫn hiệp hội.")


def knowledge(i=1):
    T, a = A.tenant_id(i), api.Api(A.aa_email(i))
    if api.items(a.get(f"{CM}/association/knowledge-documents/", params={"tenantId": T})):
        return
    text = (config.HERE / "assets" / "quy-che-hoi-vien.txt").read_text(encoding="utf-8")
    a.call("POST", f"{CM}/association/knowledge-documents/", params={"tenantId": T}, data={"Title": "Quy chế hội viên năm 2027"},
           files={"File": ("quy-che-hoi-vien-2027.txt", text.encode("utf-8"), "text/plain")})


def pending_cases():
    # company change request (new address) submitted, not decided
    email = "b21@gmail.com"
    c, company = api.Api(email), str(db.company_of(email))
    cases = c.get(f"{CM}/companies/{company}/verification-cases")
    if not any(x["case"]["kind"] == "CHANGE_REQUEST" and x["case"]["status"] == "SUBMITTED" for x in cases):
        addr = "Số 18 Đường số 7, Khu công nghiệp Tân Bình, Phường Tây Thạnh, Quận Tân Phú, TP. Hồ Chí Minh"
        ch = api.unwrap(c.post(f"{CM}/companies/{company}/change-requests", {"reason": "Doanh nghiệp chuyển trụ sở chính sang địa điểm mới từ tháng 12.", "address": addr}))
        cur = api.unwrap(c.get(f"{CM}/companies/{company}/verification-cases/{ch['caseId']}"))
        c.call("POST", f"{CM}/companies/{company}/verification-cases/{ch['caseId']}/documents/upload",
               data={"Version": str(cur["version"]), "DocumentType": "BUSINESS_REGISTRATION_CERTIFICATE"},
               files={"File": ("gcn-dkdn.png", docs.business_certificate(dict(D.business_any(21), address=addr)), "image/png")})
        cur = api.unwrap(c.get(f"{CM}/companies/{company}/verification-cases/{ch['caseId']}"))
        c.post(f"{CM}/companies/{company}/verification-cases/{ch['caseId']}/submit", {"version": cur["version"]})
    # association change request (contact phone) submitted, not decided
    i = 7
    T, a = A.tenant_id(i), api.Api(A.aa_email(i))
    reqs = [api.unwrap(x) for x in api.items(a.get(f"{PT}/tenants/{T}/change-requests"))]
    if not any(x["status"] not in ("APPROVED", "REJECTED", "CANCELLED") for x in reqs):
        rid = api.unwrap(a.post(f"{PT}/tenants/{T}/change-requests", {"reason": "Cập nhật số điện thoại liên hệ của Văn phòng hiệp hội.",
                                                                      "contactPhone": "0938456712"}))["requestId"]
        get = lambda: api.unwrap(a.get(f"{PT}/tenants/{T}/change-requests/{rid}"))
        try:
            a.post(f"{PT}/tenants/{T}/change-requests/{rid}/submit", {"version": get()["version"]})
        except api.ApiError:
            a.call("POST", f"{PT}/tenants/{T}/change-requests/{rid}/attachments", data={"version": str(get()["version"]), "documentType": "EVIDENCE"},
                   files={"file": ("cccd.png", docs.representative_id(D.AA_NAMES[i - 1], f"cr{i}", D.ASSOCIATIONS[i - 1][3], "Chủ tịch hiệp hội"), "image/png")})
            a.post(f"{PT}/tenants/{T}/change-requests/{rid}/submit", {"version": get()["version"]})


def run():
    if not state.is_done("extras", "support"):
        for i, senders in ((1, [41, 42, 43, 44, 45]), (2, [24, 25, 26, 27, 28])):
            for spec, n in zip(TO_AA, senders):
                biz_request(n, i, spec)
            for spec, n in zip(TO_SA_FROM_BIZ, senders[3:]):
                biz_request(n, None, spec)
            for spec in TO_SA_FROM_AA:
                aa_request(i, spec)
        state.add_done("extras", "support")
    knowledge(1)
    pending_cases()
    print("  hỗ trợ, tài liệu AI, mục chờ SA duyệt xong", flush=True)
