# AI integration tests

9 ca qua FastAPI ASGITransport với lifespan thật, PostgreSQL pgvector và model HTTP giả. Cần Python 3.12, dependency của service và Docker Engine/Linux containers.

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
- Classifier dùng scikit-learn thật và registry PostgreSQL thật; không fake training.
- Redis, gRPC listener, local Ollama warmup và maintenance timer được tắt. Không đọc .env; mọi khóa chỉ là RSA tạm trong test.

## Các ca

- test_assistant_reads_selected_documents_and_returns_source_citations: đọc tài liệu chọn, loại tài liệu không chọn/tenant khác khỏi model prompt, trả citation đúng và execution/vector đã lưu.
- test_signed_tenant_cannot_be_replaced_by_the_request_body: tenant body không khớp signed tenant bị 403 trước model call.
- test_monthly_analysis_quota_exhausted_rejects_without_new_analysis_or_provider_call: đạt analyses_per_month, trả AI_ANALYSIS_LIMIT_REACHED, không tạo execution mới/gọi provider.
- test_supported_training_source_persists_real_trained_model[SYNTHETIC]: train cohort đủ dữ liệu, lưu artifacts/metrics/actor và nhãn synthetic.
- test_supported_training_source_persists_real_trained_model[OBSERVED]: CSV có provenance/date, train và lưu model observed thật.
- test_insufficient_training_data_returns_domain_error_and_writes_nothing[SYNTHETIC]: 50 rows dưới minimum, trả AI_ENGAGEMENT_INVALID_INPUT, không model.
- test_insufficient_training_data_returns_domain_error_and_writes_nothing[OBSERVED]: một row hợp lệ quá ít, cùng lỗi và không model.
- test_unsupported_training_source_is_rejected_before_any_write: source CSV bị request validation 422, không ghi.
- test_tenant_schema_switch_reads_only_its_own_documents_without_sql_filter: cùng external document id ở hai schema; SQL không tenant WHERE chỉ đọc schema hiện hành và role không bypass RLS.

## Khác biệt với đề bài

Code hiện có quota tháng cho phân tích engagement (analyses_per_month), không có quota số câu hỏi chat. Bộ test kiểm tra quota đang tồn tại. Mã lỗi domain training đầy đủ là AI_ENGAGEMENT_INVALID_INPUT; source không hợp lệ trả AI_INVALID_REQUEST trước handler. Schema isolation là isolation của storage scope; inbox của ứng dụng khác không nằm trong phạm vi này.

## Thêm ca

Đặt test hành vi cạnh test_service_flows.py, dùng ai_host. Tạo tenant bằng provisioner thật, seed entitlement/document hợp lệ, gửi HTTP bằng JWT fixture, kiểm tra response và DB. Chỉ thêm phản hồi fake tại ModelHttp cho contract LLM/embedding; không mock store, retriever, handler, validation hoặc classifier. Database/clock/keys phải thuộc fixture của ca đó.
