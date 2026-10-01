# IAM local port alignment

Kiểm chứng ngày 01-10-2026. Chỉ cập nhật configuration/tài liệu; không đổi business logic, test suite, public routes hoặc database schema.

| Context | Cấu hình thực tế |
| --- | --- |
| Visual Studio / CLI profile | `BizConnect.IAM.API`, Development, `launchUrl=swagger` |
| Direct IAM HTTPS | `https://localhost:58513` |
| Direct Swagger | `https://localhost:58513/swagger/index.html` |
| HTTP local IAM | `http://localhost:58514` |
| Gateway local | Bind bằng `--urls http://localhost:5000`; FE base `http://localhost:5000/iam` |
| Ocelot local IAM | `/iam/{everything}` → `/{everything}`, scheme `http`, host `localhost`, port `58514` |
| Docker internal IAM | `iam-service:8080`, Dockerfile `ASPNETCORE_HTTP_PORTS=8080` |
| Docker host IAM | Compose giữ `5100:8080` |
| Docker Gateway | Host `5000:8080`; Compose override IAM downstream `iam-service:8080` |

`appsettings.json` không bind listener; HTTPS redirection vẫn opt-in. `Program.cs` bật Swagger trong Development và không đổi. `appsettings.Development.json` dùng JWT issuer `https://localhost:58513`; issuer là định danh token, không phải listener. Không có issuer override trong user-secrets của máy kiểm chứng. Token local với issuer cũ cần login lại. Standard ASP.NET Core development certificate đã valid/trusted; các kiểm tra HTTPS giữ certificate validation. Không export/commit certificate.

## Phân loại toàn bộ references cũ đến 5100

Line numbers dưới đây là vị trí trước khi alignment, dùng để đối chiếu audit ban đầu. A = tài liệu direct local cũ; B = Docker published port; C = Ocelot local target; F = định danh issuer cấu hình local. Không tìm thấy category D (test) hoặc E (historical report/comment) trong source được Git quản lý.

| File / vị trí cũ | Category | Quyết định / lý do |
| --- | --- | --- |
| Root `README.md:63`, IAM table | B | Giữ 5100; đổi tên cột thành Docker published port để phân biệt VS |
| Root `README.md:129`, range 5100–5107 | B | Giữ; ghi rõ Docker publish |
| Root `README.md:157`, direct run | A | Bỏ URL override 5100; dùng profile cố định HTTPS 58513 và HTTP 58514 |
| IAM `README.md:25`, direct run | A | Dùng profile thay URL override 5100 |
| IAM `README.md:69`, user-secrets issuer example | F | Đổi sang HTTPS 58513 cho identity local nhất quán |
| IAM `README.md:75`, direct run với project variable | A | Dùng profile thay URL override 5100 |
| IAM `README.md:349`, environment issuer example | F | Đổi sang HTTPS 58513; issuer không mở port |
| Swagger guide `:26`, direct run | A | Dùng profile thay URL override 5100 |
| Swagger guide `:33`, Swagger URL | A | Đổi sang HTTPS 58513 với `/swagger/index.html` |
| Swagger guide `:66`, direct base URL | A | Đổi sang HTTPS 58513; giữ Gateway base làm context riêng |
| FE guide `:13`, direct base URL | A | Đổi sang HTTPS 58513 cho backend debug; FE vẫn dùng Gateway |
| `appsettings.Development.json:6`, issuer | F | Đổi sang HTTPS 58513; validator/business logic không đổi |
| `gateway/src/BizConnect.Gateway/ocelot.json:11` | C | Đổi sang HTTP 58514 vì profile IAM không listen 5100; không phụ thuộc HTTPS certificate trust |
| `deploy/docker-compose.yml:71` | B | Giữ `5100:8080`; host publish độc lập với VS |

Final search: references 5100 còn lại trong root/IAM README, Swagger guide, FE guide và Compose đều mô tả Docker host publish hoặc audit lịch sử trong bảng này. Không còn direct Development run/Swagger example hoặc Ocelot local target dùng 5100. Các references mới trong tài liệu giải thích Docker đều cố ý giữ. Dockerfile và hai Compose files không thay đổi.

## Kết quả xác minh

- API khởi động thật bằng `--no-build --launch-profile BizConnect.IAM.API`; console listen HTTPS 58513 và HTTP 58514, environment Development.
- HTTP 200: HTTPS `/swagger/index.html`, `/swagger/v1/swagger.json`, `/health`, `/health/ready`, `/api/system/info`; HTTP 58514 `/health`.
- Gateway chạy thật trên 5000; `/health`, `/iam/health`, `/iam/api/system/info` trả 200 qua Ocelot HTTP 58514. Các service khác không cần khởi động để test route IAM.
- `dotnet restore BizConnect.IAM.sln`, `dotnet build BizConnect.IAM.sln --no-restore`: thành công, 0 errors / 0 warnings. Gateway restore/build cũng thành công, 0 errors / 0 warnings.
- `dotnet test BizConnect.IAM.sln --no-build`: 32/32 passed (8 Unit + 24 Integration), 0 failed, 0 skipped; dùng iam_user connection đã cấu hình ngoài Git.
- Readonly database check: `iam_db`, `iam_user`, `superuser=False`, 17 business tables. Không áp migration. Ba file migration/snapshot có hash trước/sau giống nhau. EF `has-pending-model-changes`: không có thay đổi model.
- Tài liệu cập nhật: root README, IAM README, Swagger testing guide, FE integration guide và báo cáo này.
- Evidence local (Git ignored): `.artifacts/iam-port-alignment/http-results.json`, `.artifacts/iam-port-alignment/migrations-before.json`, `.artifacts/test-results/port-alignment/*.trx`.

IAM LOCAL PORT ALIGNMENT: COMPLETE
