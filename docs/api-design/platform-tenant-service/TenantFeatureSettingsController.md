# TenantFeatureSettingsController

Platform-Tenant — nền tảng và hiệp hội.
Nhóm API `TenantFeatureSettingsController`.

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `GET` | `/api/tenants/{tenantId}/feature-settings` | `Get` | [Chi tiết](#1-get-apitenantstenantidfeature-settings) |

## 1. GET /api/tenants/{tenantId}/feature-settings

Action: `Get`.

### Overview

Đọc/tra cứu thao tác `Get` của `TenantFeatureSettingsController`. Luồng được xử lý bởi `GetTenantFeatureSettingsQuery`.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/api/tenants/{tenantId:guid}/feature-settings` |
| URL service (Compose Development) | `http://localhost:5201/api/tenants/{tenantId}/feature-settings` |
| URL Gateway | `http://localhost:5001/platform-tenant/api/tenants/{tenantId}/feature-settings` |
| Xác thực / permission | Yêu cầu xác thực; policy: `TenantScopedOperator` |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

Kiểm tra quyền truy cập:
| Quyền/điều kiện truy cập |
| --- |
| `TENANT_FEATURE_READ` |

### Request sample

```http
GET /api/tenants/11111111-1111-4111-8111-111111111111/feature-settings HTTP/1.1
Host: localhost:5201
Accept: application/json
Authorization: Bearer EXAMPLE_ACCESS_OR_SERVICE_TOKEN
```

| Field | Vị trí | Data type | Default/null | Ràng buộc |
| --- | --- | --- | --- | --- |
| `tenantId` | route | `string (GUID)` | Default: Không khai báo | Theo route constraint: `/api/tenants/{tenantId:guid}/feature-settings` |

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `EffectiveEntitlementsResponse` (ví dụ):
```json
{
  "tenantId": "11111111-1111-4111-8111-111111111111",
  "tenantOperational": false,
  "evaluatedAt": "2026-11-22T09:00:00+07:00",
  "features": [
    {
      "featureId": "11111111-1111-4111-8111-111111111111",
      "code": "EXAMPLE",
      "name": "Ví dụ",
      "isEnabled": true,
      "source": "Ví dụ",
      "tenantEnabled": false,
      "operationalEnabled": false,
      "platformEnabled": false
    }
  ]
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `tenantId` | ID hiệp hội | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `tenantOperational` | Trường `TenantOperational` của `EffectiveEntitlementsResponse` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `evaluatedAt` | Trường `EvaluatedAt` của `EffectiveEntitlementsResponse` | `string (ISO-8601)` | Không nullable theo kiểu | Xem Validation | `"2026-11-22T09:00:00+07:00"` |
| `features` | Trường `Features` của `EffectiveEntitlementsResponse` | `array<EffectiveFeatureResponse>` | Không nullable theo kiểu | Xem Validation | `Xem JSON mẫu` |
| `features[].featureId` | Trường `FeatureId` của `EffectiveEntitlementsResponse` | `string (GUID)` | Không nullable theo kiểu | Xem Validation | `"11111111-1111-4111-8111-111111111111"` |
| `features[].code` | Mã | `string` | Không nullable theo kiểu | Xem Validation | `"EXAMPLE"` |
| `features[].name` | Tên | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `features[].isEnabled` | Bật/tắt | `boolean` | Không nullable theo kiểu | Xem Validation | `true` |
| `features[].source` | Trường `Source` của `EffectiveEntitlementsResponse` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `features[].tenantEnabled` | Trường `TenantEnabled` của `EffectiveEntitlementsResponse` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `features[].operationalEnabled` | Trường `OperationalEnabled` của `EffectiveEntitlementsResponse` | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |
| `features[].platformEnabled` | Trường `PlatformEnabled` của `EffectiveEntitlementsResponse`. // Keep IsEnabled as the legacy platform-entitlement alias, not operational availability. | `boolean` | Không nullable theo kiểu | Xem Validation | `false` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| 404 | Route constraint | Giá trị không khớp constraint có thể không match route |
| 401 | Authentication | Chưa xác thực hoặc credential không hợp lệ |
| 403 | Authorization | Đã xác thực nhưng chưa đạt policy/quyền |
| 403 | `ForbiddenException` | The requested tenant permission is not available. |
| 403 | `ForbiddenException` | The authenticated account does not have access to this tenant. |
| 404 | `NotFoundException` | Không thỏa điều kiện thực hiện thao tác; xem mã lỗi tương ứng. |
| 409 | `ConflictException` | Tenant has no ACTIVE subscription for entitlement resolution. |
| 409 | `ConflictException` | Inconsistent subscription state: multiple ACTIVE terms overlap at the requested time. |

Ví dụ ProblemDetails cho một nhánh lỗi (giá trị traceId là minh họa):
```json
{
  "status": 403,
  "title": "Access denied",
  "instance": "/api/tenants/{tenantId}/feature-settings",
  "detail": "The requested tenant permission is not available."
}
```

Chi tiết shape/mapping lỗi chung theo middleware của service; một số nhánh bổ sung field/correlationId hoặc body validation riêng.

### Activity Diagram

![Activity Diagram](diagrams/TenantFeatureSettingsController-Get-bfcc9ca43101-activity.svg)

<details><summary>Nguồn Mermaid</summary>

```mermaid
flowchart TD
    Start(("Start"))
    N0["Tiếp nhận request"]
    Start --> N0
    N1["ASP.NET: route và model binding"]
    N0 --> N1
    N2["Xác thực và kiểm tra policy"]
    N1 --> N2
    N3["TenantFeatureSettingsController.Get"]
    N2 --> N3
    N4["GetTenantFeatureSettingsQueryHandler.Handle"]
    N3 --> N4
    N5["Kiểm tra điều kiện nghiệp vụ"]
    N4 --> N5
    N6["TenantOperationsActions.ResolveTenantFeaturesAsync"]
    N5 --> N6
    N7["TenantOperationsStore.TenantAsync"]
    N6 --> N7
    N8["PostgreSQL"]
    N7 --> N8
    N9["Trả HTTP 200"]
    N8 --> N9
    Failure["Trả lỗi theo Validation"]
    N1 -->|Lỗi| Failure
    N2 -->|Không đủ quyền| Failure
    N5 -->|Không thỏa điều kiện| Failure
    End(("End"))
    N9 --> End
    Failure --> End
```

</details>

### Sequence Diagram

![Sequence Diagram](diagrams/TenantFeatureSettingsController-Get-bfcc9ca43101-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| TenantFeatureSettingsController | `Get` |
| GetTenantFeatureSettingsQueryHandler | `Handle` |
| TenantOperationsActions | `ResolveTenantFeaturesAsync` |
| TenantOperationsStore | `TenantAsync` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as TenantFeatureSettingsController
    participant P2 as GetTenantFeatureSettingsQueryHandler
    participant P3 as TenantOperationsActions
    participant P4 as TenantOperationsStore
    participant P5 as PostgreSQL
    P0->>P1: GET Get
    P1->>P2: Handle
    P2->>P3: ResolveTenantFeaturesAsync
    P3->>P4: TenantAsync
    P4->>P5: Truy vấn / lưu theo method source
    P4-->>P3: Trả kết quả / lỗi
    P3-->>P2: Trả kết quả / lỗi
    P2-->>P1: Trả kết quả / lỗi
    P1-->>P0: HTTP 200
```

</details>
