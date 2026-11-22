# Refactor feature layout — AI service

Nhánh `refactor/cqrs-codex`, base `7ad85739`. Gộp các module nghiệp vụ trong `app/services` và `app/application/features` vào `app/features`; bỏ hai gốc cũ và thư mục schemas phẳng. Không sửa model SQLAlchemy, Alembic migration hoặc API contract.

## Cấu trúc (hai cấp)

```text
app/
  api/routes/
  features/{admin_configuration, advisory, assistant, engagement, entitlement, execution, integration, knowledge, matching}
  core/{cache, security, configuration and shared errors}
  db/
  providers/
  documents/
  models/
  migrations/
  migrations_association/
```

Từng feature có `service.py`, `schemas.py` và helper/commands/handlers khi thực sự dùng. Không tạo sẵn thư mục rỗng. Các feature nhỏ chỉ giữ module cần dùng; `integration` chứa wire schemas chung. Cache/khóa DB/readiness/provider và lỗi chung được chuyển về lớp kỹ thuật tương ứng. Các route gọi entry point feature, không quay lại module cũ.

## Kiểm thử

| Kiểm tra | Kết quả |
| --- | --- |
| Toàn bộ test ngoài DB | 110/110 |
| Report5 nằm trong 110 ca | 57/57, giữ nguyên decorator và metadata |
| PostgreSQL integration | 3/3 trong lượt integration toàn repository 49/49 |
| OpenAPI | 31 path, JSON schema trước/sau có SHA256 giống nhau |
| Models và migrations | So với base, không đổi |
| Import app.services / app.application / app.schemas | Không còn trong source hoặc test Python |

Dùng Python 3.12 trong venv hiện có, không tạo môi trường hay cài dependency vào ứng dụng. Lệnh thực tế:

```powershell
& <existing-ai-venv>/Scripts/python.exe -m pytest tests --ignore=tests/integration -q --basetemp <fresh-workspace-temp> -o cache_dir=<workspace-cache> --junitxml=<artifact>
powershell.exe -NoProfile -ExecutionPolicy Bypass -File tests/run-tests.ps1 -Suite Integration -Python <existing-ai-venv>/Scripts/python.exe -ResultsDirectory <artifact>
```

Test readiness ban đầu bị từ chối ghi Temp mặc định; chuyển basetemp/cache vào workspace và chạy lại đạt 110/110. Chỉ đổi import/module patch targets trong `test_report5_units.py`; không đổi `@unit_case`, input hoặc assertion. Không chạy Ollama thật hay khởi động ứng dụng để làm kết quả xanh.

Artifact: `E:/Project/SEP490/outputs/cqrs-refactor-20261102/ai-unit-final.xml`, `final-verified/integration/ai-integration.xml`, `ai-openapi-before.json`, `ai-openapi-final.json`, `ai-module-map.json`, `invariants.json`. Probe OpenAPI chỉ dựng schema, không dùng để chứng minh authentication; test readiness/authentication chạy riêng trong suite.

Commit xem `git log -- services/ai-service`; không merge/push, không sửa file chung hoặc DB ứng dụng.
