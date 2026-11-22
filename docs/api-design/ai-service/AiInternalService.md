# AiInternalService — gRPC

Hai phương thức đồng bộ nội bộ dạng unary. Dữ liệu protobuf đi trên HTTP/2; các JSON dưới đây minh họa cách biểu diễn protobuf JSON.

[Hướng dẫn và mục lục AI](README.md)

## Mục lục phương thức

| # | RPC | Caller |
| --- | --- | --- |
| 1 | [SyncEntitlements](#rpc-1) | platform-tenant-service |
| 2 | [SyncCompanyMembership](#rpc-2) | company-membership-service |

<a id="rpc-1"></a>

## 1. SyncEntitlements

### Overview

Platform đồng bộ quyền AI, danh sách model theo gói và hạn mức cho hiệp hội. AI kiểm tra revision để không ghi đè bằng snapshot cũ.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| gRPC service | `bizconnect.ai.v1.AiInternalService` |
| RPC | `SyncEntitlements` — unary request/response |
| Địa chỉ Development | `localhost:5900` hoặc `ai-service:5900` trong Compose |
| Giao thức | HTTP/2; TLS theo cấu hình. Plaintext chỉ khi Development bật cho phép. |
| Caller | `platform-tenant-service`; dùng đúng khóa Platform entitlement. |
| Metadata | `authorization: Bearer SERVICE_JWT`, `x-correlation-id`; idempotency-key tùy chọn. |
| Thành công | gRPC status OK và protobuf response |

### Request sample

Metadata (không phải dữ liệu trong message):

```text
authorization: Bearer SERVICE_JWT
x-correlation-id: ai-sync-001
```

```json
{
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "capabilityCode": "AI_ACCESS",
  "isEntitled": true,
  "effectiveFrom": "2026-11-22T02:00:00Z",
  "effectiveUntil": "2026-11-22T02:05:00Z",
  "sourceSubscriptionId": "22222222-2222-4222-8222-222222222222",
  "sourcePlanVersionId": "33333333-3333-4333-8333-333333333333",
  "sourceRevision": "1",
  "sourceEvaluatedAt": "2026-11-22T02:00:00Z",
  "aiModelsJson": "[{\"provider_code\": \"ollama\", \"model_code\": \"qwen2.5:3b\"}, {\"provider_code\": \"ollama\", \"model_code\": \"nomic-embed-text\"}]",
  "aiUsageLimitsJson": "{\"analyses_per_month\": 20, \"max_concurrent_requests\": 2, \"reserved_slots\": 0, \"priority_weight\": 1}"
}
```

Protobuf field dùng snake_case; protobuf JSON dùng tên camelCase như ví dụ. Số int64 được biểu diễn bằng chuỗi trong protobuf JSON. Trường chưa có presence dùng giá trị mặc định protobuf nếu bỏ qua.

| Protobuf field | JSON field | Kiểu wire | Ý nghĩa / ràng buộc |
| --- | --- | --- | --- |
| `tenant_id` | `tenantId` | `string` | ID hiệp hội; đối chiếu tenant đã xác thực |
| `capability_code` | `capabilityCode` | `string` | Khả năng AI của gói |
| `is_entitled` | `isEntitled` | `bool` | Quyền sử dụng còn hiệu lực |
| `effective_from` | `effectiveFrom` | `string` | Bắt đầu hiệu lực |
| `effective_until` | `effectiveUntil` | `string` | Hết hiệu lực lease |
| `source_subscription_id` | `sourceSubscriptionId` | `string` | ID đăng ký gói nguồn |
| `source_plan_version_id` | `sourcePlanVersionId` | `string` | ID phiên bản gói nguồn |
| `source_revision` | `sourceRevision` | `int64` | Revision quyền do Platform phát hành |
| `source_evaluated_at` | `sourceEvaluatedAt` | `string` | Thời điểm Platform đánh giá quyền |
| `ai_models_json` | `aiModelsJson` | `string; optional có presence` | Chuỗi JSON chứa danh sách model được gói cho phép |
| `ai_usage_limits_json` | `aiUsageLimitsJson` | `string; optional có presence` | Chuỗi JSON chứa hạn mức theo gói |

ai_models_json/ai_usage_limits_json là **chuỗi chứa JSON**, không phải object protobuf. Không gửi hai trường optional này nghĩa là không yêu cầu cập nhật phần chính sách tương ứng. Presence được trả lại qua model_policy_applied/usage_limits_applied.

Nội dung của ai_models_json:

```json
[
  {
    "provider_code": "ollama",
    "model_code": "qwen2.5:3b"
  },
  {
    "provider_code": "ollama",
    "model_code": "nomic-embed-text"
  }
]
```

Nội dung của ai_usage_limits_json:

```json
{
  "analyses_per_month": 20,
  "max_concurrent_requests": 2,
  "reserved_slots": 0,
  "priority_weight": 1
}
```

Danh sách tối đa 8 model, không lặp cặp provider_code/model_code. analyses_per_month: 0–9007199254740991; max_concurrent_requests: 1–16; reserved_slots: 0–16; priority_weight: 1–10. Các giới hạn được đối chiếu chính sách/capacity khi sử dụng.

### Response sample

```json
{
  "success": true,
  "message": "Entitlements synchronized successfully",
  "modelPolicyApplied": true,
  "usageLimitsApplied": true
}
```

| Protobuf field | JSON field | Kiểu | Ý nghĩa |
| --- | --- | --- | --- |
| `success` | `success` | `bool` | Kết quả thao tác |
| `message` | `message` | `string` | Thông báo |
| `model_policy_applied` | `modelPolicyApplied` | `bool` | Đã áp dụng danh sách model của request |
| `usage_limits_applied` | `usageLimitsApplied` | `bool` | Đã áp dụng hạn mức của request |

### Validation

Machine JWT RS256 được verifier tin cậy, caller đúng service, x-correlation-id bắt buộc và hợp lệ. ID không được là UUID rỗng.

capability_code chỉ AI_ACCESS, B2B_NETWORKING hoặc ADVANCED_ANALYTICS. source_revision >0. Thời gian kèm múi giờ; effective_until > effective_from nếu có cả hai; quyền cho phép phải có ngày kết thúc và hai ID nguồn. Lease không vượt 1 giờ kể từ source_evaluated_at. Model/hạn mức trong JSON phải hợp lệ.

| gRPC status | Tình huống |
| --- | --- |
| UNAUTHENTICATED | Token thiếu hoặc không hợp lệ. |
| PERMISSION_DENIED | Caller, khóa ký hoặc quyền không được phép. |
| UNAVAILABLE | Cấu hình khóa tin cậy chưa sẵn sàng. |
| INVALID_ARGUMENT | Header/message/JSON hoặc dữ liệu đầu vào không hợp lệ. |
| NOT_FOUND | Tài nguyên được xử lý yêu cầu không tồn tại nếu có nhánh lỗi 404. |
| FAILED_PRECONDITION | Snapshot/chính sách xung đột nếu có nhánh lỗi 409. |
| RESOURCE_EXHAUSTED | Vượt hạn mức nếu có nhánh lỗi 429. |
| INTERNAL | Lỗi domain khác hoặc lỗi xử lý chưa được ánh xạ. |

Lỗi gRPC trả mã an toàn trong status detail, ví dụ AI_INVALID_INPUT; không trả body lỗi HTTP. Không dùng status HTTP để xử lý lỗi gRPC.

### Activity Diagram

![Activity Diagram](diagrams/AiInternalService-SyncEntitlements-activity.svg)

[Mermaid](diagrams/AiInternalService-SyncEntitlements-activity.mmd)

### Sequence Diagram

![Sequence Diagram](diagrams/AiInternalService-SyncEntitlements-sequence.svg)

[Mermaid](diagrams/AiInternalService-SyncEntitlements-sequence.mmd)

<a id="rpc-2"></a>

## 2. SyncCompanyMembership

### Overview

Company đồng bộ tư cách hội viên và thông tin hồ sơ tối thiểu. Khi eligible=false, snapshot chỉ chứa ID/phiên bản; dữ liệu hồ sơ trước đó được ngừng sử dụng.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| gRPC service | `bizconnect.ai.v1.AiInternalService` |
| RPC | `SyncCompanyMembership` — unary request/response |
| Địa chỉ Development | `localhost:5900` hoặc `ai-service:5900` trong Compose |
| Giao thức | HTTP/2; TLS theo cấu hình. Plaintext chỉ khi Development bật cho phép. |
| Caller | `company-membership-service`; được verifier tin cậy. |
| Metadata | `authorization: Bearer SERVICE_JWT`, `x-correlation-id`; idempotency-key tùy chọn. |
| Thành công | gRPC status OK và protobuf response |

### Request sample

Metadata (không phải dữ liệu trong message):

```text
authorization: Bearer SERVICE_JWT
x-correlation-id: ai-sync-001
```

```json
{
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "companyId": "22222222-2222-4222-8222-222222222222",
  "membershipId": "33333333-3333-4333-8333-333333333333",
  "companyVersion": "1",
  "membershipVersion": "1",
  "eligible": true,
  "displayName": "Doanh nghiệp mẫu",
  "description": "Cung cấp bao bì giấy.",
  "industries": [
    "Bao bì"
  ]
}
```

Protobuf field dùng snake_case; protobuf JSON dùng tên camelCase như ví dụ. Số int64 được biểu diễn bằng chuỗi trong protobuf JSON. Trường chưa có presence dùng giá trị mặc định protobuf nếu bỏ qua.

| Protobuf field | JSON field | Kiểu wire | Ý nghĩa / ràng buộc |
| --- | --- | --- | --- |
| `tenant_id` | `tenantId` | `string` | ID hiệp hội; đối chiếu tenant đã xác thực |
| `company_id` | `companyId` | `string` | ID doanh nghiệp |
| `membership_id` | `membershipId` | `string` | ID tư cách hội viên |
| `company_version` | `companyVersion` | `int64` | Phiên bản doanh nghiệp |
| `membership_version` | `membershipVersion` | `int64` | Phiên bản hội viên |
| `eligible` | `eligible` | `bool` | Có đủ điều kiện được sử dụng |
| `display_name` | `displayName` | `string` | Tên hiển thị |
| `description` | `description` | `string` | Mô tả |
| `industries` | `industries` | `string repeated` | Danh sách ngành nghề |

### Response sample

```json
{
  "success": true,
  "message": "Membership synchronized successfully"
}
```

| Protobuf field | JSON field | Kiểu | Ý nghĩa |
| --- | --- | --- | --- |
| `success` | `success` | `bool` | Kết quả thao tác |
| `message` | `message` | `string` | Thông báo |

### Validation

Machine JWT RS256 được verifier tin cậy, caller đúng service, x-correlation-id bắt buộc và hợp lệ. ID không được là UUID rỗng.

company_version/membership_version là số nguyên không âm. eligible=false không gửi display_name/description/industries có nội dung. display_name tối đa 255 ký tự, description tối đa 4000 ký tự, industries tối đa 20 tên, mỗi tên 1–160 ký tự.

| gRPC status | Tình huống |
| --- | --- |
| UNAUTHENTICATED | Token thiếu hoặc không hợp lệ. |
| PERMISSION_DENIED | Caller, khóa ký hoặc quyền không được phép. |
| UNAVAILABLE | Cấu hình khóa tin cậy chưa sẵn sàng. |
| INVALID_ARGUMENT | Header/message/JSON hoặc dữ liệu đầu vào không hợp lệ. |
| NOT_FOUND | Tài nguyên được xử lý yêu cầu không tồn tại nếu có nhánh lỗi 404. |
| FAILED_PRECONDITION | Snapshot/chính sách xung đột nếu có nhánh lỗi 409. |
| RESOURCE_EXHAUSTED | Vượt hạn mức nếu có nhánh lỗi 429. |
| INTERNAL | Lỗi domain khác hoặc lỗi xử lý chưa được ánh xạ. |

Lỗi gRPC trả mã an toàn trong status detail, ví dụ AI_INVALID_INPUT; không trả body lỗi HTTP. Không dùng status HTTP để xử lý lỗi gRPC.

### Activity Diagram

![Activity Diagram](diagrams/AiInternalService-SyncCompanyMembership-activity.svg)

[Mermaid](diagrams/AiInternalService-SyncCompanyMembership-activity.mmd)

### Sequence Diagram

![Sequence Diagram](diagrams/AiInternalService-SyncCompanyMembership-sequence.svg)

[Mermaid](diagrams/AiInternalService-SyncCompanyMembership-sequence.mmd)
