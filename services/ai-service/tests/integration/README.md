# AI integration tests

Các ca qua FastAPI ASGITransport với lifespan thật, PostgreSQL pgvector và model HTTP giả. Cần Python 3.12, dependency của service và Docker Engine/Linux containers. Các ca thuộc đăng nhập và sáu luồng chính mang nhãn luồng; danh sách và cách chạy: [Integration test theo luồng](../../../../tests/flows/README.md).

## Chạy

Từ services/ai-service, cài dependency test một lần:

```powershell
uv pip install --python .venv/Scripts/python.exe -r tests/integration/requirements.txt
.venv/Scripts/python.exe -m pytest -m integration
```

Hoặc dùng uv tự chuẩn bị dependency cho lần chạy:

```powershell
uv run --with pytest --with pytest-asyncio --with testcontainers python -m pytest -m integration
```

Chạy riêng thư mục và lưu bằng chứng:

```powershell
.venv/Scripts/python.exe -m pytest tests/integration -m integration --junitxml=ai-integration.xml
```

Marker integration được đăng ký trong conftest của bộ này. Các test hiện có giữ nguyên. Dùng -m 'not integration' để loại bộ integration khi chỉ chạy unit.

## Thật và giả

- Một PostgreSQL Testcontainers pgvector/pgvector:pg18 cho session; database mới/role NOSUPERUSER NOBYPASSRLS cho từng ca, được drop sau ca. Port động, không dùng Compose/database dev. Ryuk được pin bằng OCI digest để các Docker API dùng cùng image.
- Startup Alembic migrations, TenantSchemaProvisioner, PostgreSQL full-text/vector retrieval, entitlement, model selector, execution, validation và lưu model/kết quả đều thật.
- FastAPI chạy qua AsyncClient/ASGITransport trong lifespan_context. ServiceJwtVerifier và middleware kiểm tra JWT RS256 thật từ RSA test; không override authentication/dependencies/handlers.
- Chỉ HTTP model server được thay bằng MockTransport: embedding trả vector cố định; chat trả JSON theo contract và ghi nhận request. OpenAiCompatibleTransport thật vẫn parse/validate provider response.
- Classifier dùng đúng file mô hình đi kèm service (`renewal_model.json`), không giả lập.
- Redis, gRPC listener, local Ollama warmup và maintenance timer được tắt. Không đọc .env; mọi khóa chỉ là RSA tạm trong test.

## Các ca

- test_assistant_reads_selected_documents_and_returns_source_citations: đọc tài liệu chọn, loại tài liệu không chọn/tenant khác khỏi model prompt, trả citation đúng và execution/vector đã lưu.
- test_signed_tenant_cannot_be_replaced_by_the_request_body: tenant body không khớp signed tenant bị 403 trước model call.
- test_monthly_analysis_quota_exhausted_rejects_without_new_analysis_or_provider_call: đạt analyses_per_month, trả AI_ANALYSIS_LIMIT_REACHED, không tạo execution mới/gọi provider.
- test_tenant_schema_switch_reads_only_its_own_documents_without_sql_filter: cùng external document id ở hai schema; SQL không tenant WHERE chỉ đọc schema hiện hành và role không bypass RLS.

## Khác biệt với đề bài

Code hiện có quota tháng cho phân tích engagement (analyses_per_month), không có quota số câu hỏi chat. Bộ test kiểm tra quota đang tồn tại. Schema isolation là isolation của storage scope; inbox của ứng dụng khác không nằm trong phạm vi này.

## Thêm ca

Đặt test hành vi cạnh test_service_flows.py, dùng ai_host. Tạo tenant bằng provisioner thật, seed entitlement/document hợp lệ, gửi HTTP bằng JWT fixture, kiểm tra response và DB. Chỉ thêm phản hồi fake tại ModelHttp cho contract LLM/embedding; không mock store, retriever, handler, validation hoặc classifier. Database/clock/keys phải thuộc fixture của ca đó.
