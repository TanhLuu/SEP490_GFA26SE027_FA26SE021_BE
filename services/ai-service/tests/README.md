# AI service unit tests

Unit test cho `app/features` và các module kỹ thuật dùng chung của AI service. Mọi phụ thuộc bên ngoài là fake trong bộ nhớ: không dùng PostgreSQL, Redis, mạng hay Ollama/model server thật.

## Cấu trúc

Mỗi handler trong `app/features/<feature>/handlers.py` có **đúng một** file test, tách theo command/query như bên .NET:

```
app/features/matching/handlers.py            -> class RecommendCommandHandler
tests/features/matching/commands/test_recommend.py -> class TestRecommendCommandHandler
```

| Thư mục | Chứa gì |
|---|---|
| `common/` | Fake và dữ liệu dùng chung, không chứa test (`fakes.py`, `engagement.py`, `data.py`) |
| `features/<feature>/commands/`, `queries/` | `test_<use_case>.py` của đúng một handler |
| `features/<feature>/test_<module>.py` | Quy tắc/logic của một module trong feature (ví dụ `test_product_relevance.py`, `test_output_validation.py`) |
| `providers/`, `core/cache/` | Module kỹ thuật ngoài `features` (giới hạn tải model, Redis cache, địa chỉ provider) |

Không có test cho route API, gRPC, migration và `documents/doc_reader` (Node): thuộc integration test.

## Quy ước

- **File:** `test_<use_case>.py`, snake_case, bỏ đuôi `CommandHandler`/`QueryHandler`.
- **Class:** `Test<Handler>`, ví dụ `TestRecommendCommandHandler`; mỗi hàm `test_<hành_vi>` là một câu ngắn: `test_unknown_provider_is_not_found`.
- Import handler qua module (`from app.features.admin_configuration import handlers`, rồi `handlers.TestConnectionCommandHandler`) để pytest không nhầm class tên `Test...` của ứng dụng là test.
- **Không** ghi tên tài liệu báo cáo, mã chức năng (FN-…), UTCID trong code test.
- Mỗi handler tối thiểu: 1 ca thành công + các ca lỗi chính + ca biên khi có giới hạn.
- Lỗi kiểm tra bằng mã lỗi (`ErrorCode`, `BoundaryError.code`) và kèm kiểm tra không có ghi dữ liệu khi cần.
- Thời gian cố định lấy từ `tests.common.data.NOW`.
- `@pytest.mark.parametrize` khi chỉ đổi giá trị đầu vào.

## Fake dùng chung

| Tên | Dùng khi |
|---|---|
| `FakeSession`, `database(session)` | Service dùng `database.sessions`; `scalar()` trả lần lượt các giá trị truyền vào, ghi lại `added`/`deleted` |
| `no_database()` | Persistence chưa cấu hình |
| `provider_row`, `model_body`, `usage` | Dữ liệu AI provider/model/chính sách sử dụng hợp lệ |
| fixture `stub_service` | Handler chỉ chuyển tiếp: thay service/factory mà handler import bằng stub ghi lại lời gọi |
| `FakeRegistry`, `model_row` | Thay `renewal_registry` cho các handler quản lý mô hình phân loại hội viên |

## Chạy

```powershell
cd services/ai-service
.venv/Scripts/python.exe -m pytest
```

Cấu hình pytest nằm trong `pyproject.toml` (`[tool.pytest.ini_options]`). Môi trường cần `pytest` và `pytest-asyncio`.
