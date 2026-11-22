# HealthRouter

Sức khỏe và readiness của AI service.

JSON, ID, token và chỉ số dưới đây là ví dụ minh họa cấu trúc; không phải kết quả chạy API. Thay bằng dữ liệu thực tế đã được service sở hữu kiểm tra.

[Hướng dẫn tích hợp và mục lục AI](README.md)

## Mục lục API

| # | Method | Route | Chức năng |
| --- | --- | --- | --- |
| 1 | `GET` | `/health` | [Kiểm tra tiến trình AI](#api-1) |
| 2 | `GET` | `/health/ready` | [Kiểm tra khả năng phục vụ](#api-2) |

<a id="api-1"></a>

## 1. GET /health

### Overview

Cho biết tiến trình HTTP của AI service đang trả lời. Dùng làm liveness; không kiểm tra database hay model.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/health` |
| URL Compose Development | `http://localhost:5901/health` |
| Địa chỉ trong mạng Compose | `http://ai-service:8080/health` |
| Gateway | API máy gọi trực tiếp private service; không có route AI công khai qua Gateway. |
| Xác thực | Công khai, không yêu cầu token. |
| Content-Type request | Không có body |
| HTTP thành công | 200 |
| Response | application/json |

### Request sample

```http
GET /health HTTP/1.1
Host: localhost:5901
Accept: application/json
```

Không có body.

### Response sample

```json
{
  "status": "healthy",
  "service": "ai-service"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `status` | Trạng thái kết quả | `string` | Bắt buộc | Xem Validation | `"healthy"` |
| `service` | Tên service | `string` | Bắt buộc | Xem Validation | `"ai-service"` |

### Validation

Không có dữ liệu đầu vào nghiệp vụ. GET /health trả trạng thái tiến trình; readiness có quy tắc riêng ở trên.

### Activity Diagram

![Activity Diagram](diagrams/HealthRouter-health-activity.svg)

[Mermaid](diagrams/HealthRouter-health-activity.mmd)

### Sequence Diagram

![Sequence Diagram](diagrams/HealthRouter-health-sequence.svg)

[Mermaid](diagrams/HealthRouter-health-sequence.mmd)

<a id="api-2"></a>

## 2. GET /health/ready

### Overview

Kiểm tra database và các model local đã được cấu hình cần dùng. Redis và schema hiệp hội được báo thêm để biết trạng thái vận hành.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/health/ready` |
| URL Compose Development | `http://localhost:5901/health/ready` |
| Địa chỉ trong mạng Compose | `http://ai-service:8080/health/ready` |
| Gateway | API máy gọi trực tiếp private service; không có route AI công khai qua Gateway. |
| Xác thực | Công khai, không yêu cầu token. |
| Content-Type request | Không có body |
| HTTP thành công | 200; health/ready có thể 503 khi chưa sẵn sàng. |
| Response | application/json |

### Request sample

```http
GET /health/ready HTTP/1.1
Host: localhost:5901
Accept: application/json
```

Không có body.

### Response sample

Các trường local_models/local_model_count chỉ có khi warmup được bật; cache chỉ có khi Redis được bật; tenant_storage chỉ được đọc khi các kiểm tra bắt buộc đạt. Ví dụ dưới đây minh họa môi trường đã bật các thành phần này.

```json
{
  "status": "ready",
  "service": "ai-service",
  "local_models": "ready",
  "local_model_count": 2,
  "cache": "available",
  "tenant_storage": "current"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `status` | Trạng thái kết quả | `string` | Bắt buộc | Xem Validation | `"ready"` |
| `service` | Tên service | `string` | Bắt buộc | Xem Validation | `"ai-service"` |
| `local_models` | Trạng thái model local | `string` | Có thể bỏ qua | Xem Validation | `"ready"` |
| `local_model_count` | Số model local được chọn | `integer` | Có thể bỏ qua | Xem Validation | `2` |
| `cache` | Trạng thái Redis cache | `string` | Có thể bỏ qua | Xem Validation | `"available"` |
| `tenant_storage` | Trạng thái các schema hiệp hội | `string` | Có thể bỏ qua | Xem Validation | `"current"` |

Ví dụ chưa sẵn sàng (HTTP 503):

```json
{
  "status": "not_ready",
  "service": "ai-service",
  "local_models": "warming",
  "local_model_count": 2
}
```

### Validation

HTTP 200 khi database và model bắt buộc sẵn sàng; HTTP 503 khi chưa sẵn sàng. cache=degraded hoặc tenant_storage=degraded có thể vẫn đi kèm HTTP 200.

Các nhánh lỗi thường gặp; những lỗi chọn model/quyền dùng chung được giải thích thêm ở [hướng dẫn AI](README.md).

| Status code | Code / loại | Description |
| --- | --- | --- |
| 503 | `Readiness chưa đạt` | Yêu cầu không thỏa điều kiện tương ứng; kiểm tra dữ liệu, cấu hình và giới hạn môi trường. |

Ví dụ body lỗi HTTP 503:

```json
{
  "code": "Readiness chưa đạt",
  "message": "Request could not be completed.",
  "correlation_id": "ai-example-001"
}
```

### Activity Diagram

![Activity Diagram](diagrams/HealthRouter-ready-activity.svg)

[Mermaid](diagrams/HealthRouter-ready-activity.mmd)

### Sequence Diagram

![Sequence Diagram](diagrams/HealthRouter-ready-sequence.svg)

[Mermaid](diagrams/HealthRouter-ready-sequence.mmd)
