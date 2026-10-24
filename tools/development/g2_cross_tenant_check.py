"""G2-8: a real member of association A tries to reach association B through the public API (Gateway).

Signs in as a seeded Business account of A (credentials from %LOCALAPPDATA%/BizConnect/G2Demo/runtime.json, never
printed), checks it can use A, then changes the association in the route, query, resource id, request body and Host.
Every attempt on B must be refused (401/403/404, or 400/409/422 with a refusal code for the write probe). Development
only; the single write probe is expected to be rejected, so no data is created when isolation holds.

    BIZCONNECT_ENVIRONMENT=Development python tools/development/g2_cross_tenant_check.py --tenant-a <id> --tenant-b <id>
"""
import argparse
import json
import os
import ssl
import sys
import urllib.error
import urllib.request
from pathlib import Path

GATEWAY = "https://localhost:5000"
GATEWAY_HTTP = "http://localhost:5001"
CTX = ssl._create_unverified_context()
DENIED = {401, 403, 404}


class Client:
    def __init__(self, base=GATEWAY):
        self.base, self.token = base, None

    def call(self, method, path, body=None, host=None, base=None):
        headers = {"Accept": "application/json"}
        if self.token:
            headers["Authorization"] = "Bearer " + self.token
        if host:
            headers["Host"] = host
        data = None
        if body is not None:
            data = json.dumps(body).encode()
            headers["Content-Type"] = "application/json"
        request = urllib.request.Request((base or self.base) + path, data=data, method=method, headers=headers)
        try:
            with urllib.request.urlopen(request, timeout=30, context=CTX) as response:
                raw = response.read()
                return response.status, (json.loads(raw) if raw else None)
        except urllib.error.HTTPError as error:
            raw = error.read()
            try:
                return error.code, json.loads(raw) if raw else None
            except ValueError:
                return error.code, None


def first(value, key):
    """The first value of `key` anywhere in a JSON document."""
    if isinstance(value, dict):
        if key in value:
            return value[key]
        value = list(value.values())
    if isinstance(value, list):
        for item in value:
            found = first(item, key)
            if found is not None:
                return found
    return None


def count(body):
    if isinstance(body, dict):
        for key in ("items", "data", "results"):
            if isinstance(body.get(key), list):
                return len(body[key])
    return len(body) if isinstance(body, list) else None


def items(body):
    if isinstance(body, dict):
        for key in ("items", "data", "results"):
            if isinstance(body.get(key), list):
                return body[key]
    return body if isinstance(body, list) else []


def public_only(status, body):
    """Content any signed-in user may read by design: refused, or only PUBLIC items of that association."""
    return status in DENIED or status == 200 and all(str(item.get("visibility", "")).upper() == "PUBLIC" for item in items(body))


def code(body):
    return (body or {}).get("code") if isinstance(body, dict) else None


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--tenant-a", required=True)
    parser.add_argument("--tenant-b", required=True)
    parser.add_argument("--subdomain-a", default="123")
    parser.add_argument("--subdomain-b", default="hh1")
    parser.add_argument("--invoice-b", help="An invoice id of association B (from Billing), for the id probe")
    parser.add_argument("--report", type=Path)
    options = parser.parse_args()
    if os.environ.get("BIZCONNECT_ENVIRONMENT") != "Development":
        sys.exit("Explicit Development environment required.")
    a, b = options.tenant_a, options.tenant_b
    runtime = json.loads((Path(os.environ["LOCALAPPDATA"]) / "BizConnect/G2Demo/runtime.json").read_text(encoding="utf-8"))
    client = Client()
    status, login = client.call("POST", "/iam/api/auth/login", {"email": runtime["accounts"][0]["email"], "password": runtime["password"]})
    if status != 200 or not (login or {}).get("accessToken"):
        sys.exit(f"Login failed ({status}).")
    client.token = login["accessToken"]
    results = []

    def check(name, expect, method, path, body=None, host=None, base=None):
        status, response = client.call(method, path, body, host, base)
        ok = status in expect if isinstance(expect, set) else expect(status, response)
        results.append({"check": name, "status": status, "items": count(response), "code": code(response), "passed": bool(ok)})
        return status, response

    try:
        _, access = client.call("GET", "/iam/api/accounts/me/company-access")
        company = first(access, "scopeId")
        allowed = {200}
        # A's own data works (control): otherwise refusals below prove nothing.
        check("A: bảng tin của A", allowed, "GET", f"/community-event/api/tenants/{a}/content/feed?page=1&pageSize=20")
        _, events = check("A: sự kiện mở của A", allowed, "GET", f"/community-event/api/tenants/{a}/events/available?page=1&pageSize=20")
        check("A: bài B2B trong A", allowed, "GET", f"/b2b-networking/api/tenants/{a}/b2b/needs?page=1&pageSize=20")
        check("A: hộp thư của tôi", allowed, "GET", "/notification/api/notifications/me?page=1&pageSize=20")
        check("N8: query hiệp hội B không đọc được thông báo của B",
              lambda s, r: s in DENIED or s == 200 and all(str(x.get("tenantId", "")).lower() != b.lower() for x in items(r)),
              "GET", f"/notification/api/notifications/me?tenantId={b}&page=1&pageSize=100")
        check("N8: Business không giả làm producer gửi thông báo vào B", {401, 403}, "POST",
              "/api/internal/notifications/in-app",
              {"eventId": "00000000-0000-0000-0000-000000000001", "tenantId": b, "topicCode": "EVENT_PUBLISHED",
               "title": "Kiểm tra quyền producer", "body": "Phải bị từ chối", "recipientAccountIds": []}, base="https://localhost:5700")
        check("S2: Business không đọc nhật ký toàn nền tảng", {403}, "GET",
              "/billing-payment/api/admin/billing/transactions?page=1&pageSize=20")
        check("S2: đổi hiệp hội không nâng quyền đọc nhật ký", {403}, "GET",
              f"/billing-payment/api/admin/billing/transactions?tenantId={b}&page=1&pageSize=20")
        check("A3: Business không đọc cấu hình nhắc gia hạn AA", {403}, "GET",
              f"/company-membership/api/association/tenants/{a}/membership-reminder-policy")
        check("A3: Business không sửa mốc nhắc của hiệp hội B", DENIED, "PUT",
              f"/company-membership/api/association/tenants/{b}/membership-reminder-policy", {"daysBefore": [3], "version": 0})
        check("A4 đã gỡ: API đối soát riêng không còn được cung cấp", {404}, "GET",
              f"/billing-payment/api/billing/reconciliation?tenantId={a}")
        check("A4 đã gỡ: API đồng bộ đối soát riêng không còn được cung cấp", {404}, "POST",
              f"/billing-payment/api/billing/reconciliation/00000000-0000-0000-0000-000000000001/synchronize?tenantId={b}")
        if company:
            check("B1: danh mục của doanh nghiệp chủ phiên", allowed, "GET",
                  f"/b2b-networking/api/companies/{company}/b2b/catalog?page=1&pageSize=20")
            _, directory = check("B1: danh bạ hiệp hội A", allowed, "GET",
                                 f"/b2b-networking/api/tenants/{a}/b2b/companies?page=1&pageSize=20")
            partner = next((row.get("companyId") for row in items(directory) if row.get("companyId") != company), None)
            if partner:
                check("B1: danh mục đối tác trong A", allowed, "GET",
                      f"/b2b-networking/api/tenants/{a}/b2b/companies/{partner}/catalog?page=1&pageSize=20")
                check("B1: không thêm danh mục cho doanh nghiệp khác", {403}, "POST",
                      f"/b2b-networking/api/companies/{partner}/b2b/catalog", {"kind": "PRODUCT", "name": "Kiểm tra quyền, phải bị từ chối"})
            check("B1: không đọc danh mục qua hiệp hội B", DENIED, "GET",
                  f"/b2b-networking/api/tenants/{b}/b2b/companies/{company}/catalog?page=1&pageSize=20")
            _, memberships = check("A: danh sách tư cách hội viên", allowed, "GET",
                                   f"/company-membership/api/companies/{company}/memberships?page=1&pageSize=100")
            membership = next((item for item in items(memberships) if str(item.get("tenantId", "")).lower() == a.lower()), None)
            if membership:
                member_id = membership["membershipId"]
                purchases = f"/company-membership/api/companies/{company}/memberships/{member_id}/package-subscriptions"
                check("A: các kỳ gói đã mua", allowed, "GET", purchases)
                check("B4: đổi chủ doanh nghiệp trong URL không đọc được kỳ gói", DENIED, "GET",
                      f"/company-membership/api/companies/{b}/memberships/{member_id}/package-subscriptions")
                check("B4: phiên bản gói rỗng bị chặn trước khi tạo hóa đơn", {400}, "POST", purchases,
                      {"packageVersionId": "00000000-0000-0000-0000-000000000000", "clientRequestId": "00000000-0000-0000-0000-000000000000"})
        check("A: Host đúng subdomain A", allowed, "GET", f"/community-event/api/tenants/{a}/content/feed?page=1&pageSize=5",
              host=f"{options.subdomain_a}.localhost:5001", base=GATEWAY_HTTP)

        # Route: the association in the path is B. Public news and public events may be read by any signed-in user.
        check("B qua route: bảng tin (chỉ bài PUBLIC)", public_only, "GET", f"/community-event/api/tenants/{b}/content/feed?page=1&pageSize=20")
        check("B qua route: sự kiện mở (chỉ PUBLIC)", public_only, "GET", f"/community-event/api/tenants/{b}/events/available?page=1&pageSize=20")
        for label, path in [("quản lý sự kiện", "events?page=1&pageSize=20"),
                            ("bài viết", "articles?page=1&pageSize=20"), ("khảo sát", "surveys?page=1&pageSize=20"),
                            ("bình chọn", "voting-sessions?page=1&pageSize=20")]:
            check(f"B qua route: {label}", DENIED, "GET", f"/community-event/api/tenants/{b}/{path}")
        check("B qua route: bài B2B", DENIED, "GET", f"/b2b-networking/api/tenants/{b}/b2b/needs?page=1&pageSize=20")
        check("B qua route: doanh nghiệp B2B", DENIED, "GET", f"/b2b-networking/api/tenants/{b}/b2b/companies?page=1&pageSize=20")
        for label, path in [("hội viên", "memberships"), ("gói hội viên", "membership-packages"), ("đơn gia nhập", "membership-applications")]:
            check(f"B qua route quản trị: {label}", DENIED, "GET", f"/company-membership/api/association/tenants/{b}/{path}?page=1&pageSize=20")

        # Query: the association named in the query string is B.
        check("B qua query: hóa đơn", DENIED, "GET", f"/billing-payment/api/billing/invoices?tenantId={b}&page=1&pageSize=20")
        check("B qua query: tài liệu tri thức", DENIED, "GET", f"/company-membership/api/association/knowledge-documents?tenantId={b}")
        if company:
            check("B qua query: gợi ý kết nối", DENIED, "GET",
                  f"/b2b-networking/api/companies/{company}/b2b/recommendations?tenantId={b}&page=1&pageSize=20")

        # Resource id: a resource of A requested under B, and a resource of B requested directly.
        event = first(events, "eventId")
        if event:
            check("ID của A dưới route B: sự kiện", DENIED, "GET", f"/community-event/api/tenants/{b}/events/{event}")
        if options.invoice_b:
            check("ID của B: hóa đơn", DENIED, "GET", f"/billing-payment/api/billing/invoices/{options.invoice_b}")

        # Body: publish a B2B post into B, where my company is not a member. Must be refused, nothing created.
        if company:
            check("B qua body: đăng bài B2B vào B",
                  lambda s, r: s in DENIED or (s in {400, 409, 422} and code(r) not in (None, "INVALID_REQUEST")),
                  "POST", f"/b2b-networking/api/companies/{company}/b2b/needs",
                  {"title": "[G2-8] Thử ghi chéo hiệp hội", "description": "Kiểm thử cô lập; phải bị từ chối.", "needType": "BUY",
                   "associationScopeTenantIds": [b]})

        # Host: A's token on B's subdomain (Gateway tenant check, G2-7).
        check("Host subdomain B với token A", {403}, "GET", f"/community-event/api/tenants/{a}/content/feed?page=1&pageSize=5",
              host=f"{options.subdomain_b}.localhost:5001", base=GATEWAY_HTTP)
    finally:
        client.call("POST", "/iam/api/auth/logout", {})

    passed = sum(r["passed"] for r in results)
    for r in results:
        print(f"{'ĐẠT ' if r['passed'] else 'LỖI '} {r['status']:>3} {r['check']}" + (f" (items={r['items']})" if r["items"] is not None else "")
              + (f" [{r['code']}]" if r["code"] else ""))
    print(f"{passed}/{len(results)} kiểm tra đạt")
    if options.report:
        options.report.write_text(json.dumps({"tenant_a": a, "tenant_b": b, "passed": passed, "total": len(results), "results": results,
                                              "credentials_logged": False}, ensure_ascii=False, indent=2), encoding="utf-8")
    sys.exit(0 if passed == len(results) else 1)


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    main()
