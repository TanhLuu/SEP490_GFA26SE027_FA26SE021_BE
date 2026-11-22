# SigningKeysController

IAM — tài khoản và phân quyền.
Nhóm API `SigningKeysController`.

Các JSON dưới đây dùng dữ liệu minh họa. Thay ID/token bằng dữ liệu hợp lệ của môi trường; ví dụ không phải kết quả chạy API.

## Mục lục API

| # | Method | Route | Action | Tài liệu |
| --- | --- | --- | --- | --- |
| 1 | `GET` | `/.well-known/jwks.json` | `Get` | [Chi tiết](#1-get-well-knownjwksjson) |

## 1. GET /.well-known/jwks.json

Action: `Get`.

### Overview

Đọc/tra cứu thao tác `Get` của `SigningKeysController`. Luồng được xử lý bởi controller và thành phần được gọi trực tiếp.

### API Specification

| Thuộc tính | Giá trị |
| --- | --- |
| HTTP method | `GET` |
| Route tại service | `/.well-known/jwks.json` |
| URL service (Compose Development) | `http://localhost:5101/.well-known/jwks.json` |
| URL Gateway | `http://localhost:5001/iam/.well-known/jwks.json` |
| Xác thực / permission | Công khai theo metadata ASP.NET. |
| Content-Type request | Không có body JSON |
| HTTP thành công | 200 |
| Response | JSON / DTO |

### Request sample

```http
GET /.well-known/jwks.json HTTP/1.1
Host: localhost:5101
Accept: application/json
```

Không có body theo chữ ký action; dùng path/query/header trong bảng trên.

### Response sample

Schema `` (ví dụ):
```json
{
  "keys": [
    {
      "kty": "RSA",
      "use": "sig",
      "alg": "RS256",
      "kid": "Ví dụ",
      "n": "Ví dụ",
      "e": "Ví dụ"
    }
  ]
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `keys` | Trường `keys` của `` | `array<>` | Không nullable theo kiểu | Xem Validation | `[{"kty":"RSA","use":"sig","alg":"RS256","kid":"Ví dụ","n":"Ví dụ","e":"Ví dụ"}]` |
| `keys[].kty` | Trường `kty` của `` | `string` | Không nullable theo kiểu | Xem Validation | `"RSA"` |
| `keys[].use` | Trường `use` của `` | `string` | Không nullable theo kiểu | Xem Validation | `"sig"` |
| `keys[].alg` | Trường `alg` của `` | `string` | Không nullable theo kiểu | Xem Validation | `"RS256"` |
| `keys[].kid` | Trường `kid` của `` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `keys[].n` | Trường `n` của `` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `keys[].e` | Trường `e` của `` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |

Schema `` (ví dụ):
```json
{
  "kty": "RSA",
  "use": "sig",
  "alg": "RS256",
  "kid": "Ví dụ",
  "n": "Ví dụ",
  "e": "Ví dụ"
}
```

| Field | Description | Data type | Null/required | Ràng buộc | Example |
| --- | --- | --- | --- | --- | --- |
| `kty` | Trường `kty` của `` | `string` | Không nullable theo kiểu | Xem Validation | `"RSA"` |
| `use` | Trường `use` của `` | `string` | Không nullable theo kiểu | Xem Validation | `"sig"` |
| `alg` | Trường `alg` của `` | `string` | Không nullable theo kiểu | Xem Validation | `"RS256"` |
| `kid` | Trường `kid` của `` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `n` | Trường `n` của `` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |
| `e` | Trường `e` của `` | `string` | Không nullable theo kiểu | Xem Validation | `"Ví dụ"` |

### Validation

| Status code | Code / loại | Description |
| --- | --- | --- |
| Theo source | Luồng xử lý | Lỗi runtime/boundary được middleware xử lý |

### Activity Diagram

![Activity Diagram](diagrams/SigningKeysController-Get-84e8b5d5436a-activity.svg)

<details><summary>Nguồn Mermaid</summary>

```mermaid
flowchart TD
    Start(("Start"))
    N0["Tiếp nhận request"]
    Start --> N0
    N1["ASP.NET: route và model binding"]
    N0 --> N1
    N2["SigningKeysController.Get"]
    N1 --> N2
    N3["Trả HTTP 200"]
    N2 --> N3
    Failure["Trả lỗi theo Validation"]
    N1 -->|Lỗi| Failure
    End(("End"))
    N3 --> End
    Failure --> End
```

</details>

### Sequence Diagram

![Sequence Diagram](diagrams/SigningKeysController-Get-84e8b5d5436a-sequence.svg)

Sơ đồ biểu diễn một đường gọi chính tới thành phần xử lý/dữ liệu. Các nhánh thay thế nằm trong Response sample và Validation.

| Thành phần | Method |
| --- | --- |
| SigningKeysController | `Get` |

<details><summary>Nguồn Mermaid</summary>

```mermaid
sequenceDiagram
    autonumber
    participant P0 as Client
    participant P1 as SigningKeysController
    P0->>P1: GET Get
    P1-->>P0: HTTP 200
```

</details>
