# Kiểm thử BizConnect

Test tự động của dự án chỉ gồm các test phục vụ **66 ca Report 5**; xem [report5/README.md](report5/README.md).

| Thư mục | Nội dung |
|---|---|
| `report5/` | Danh sách 66 ca (`catalog.py`) và runner xuất kết quả cho Report 5 |
| `load/` | Kịch bản k6 cho TC-NFR-01 (p95 API B2B) và kết quả đo |
| `shared/` | Tệp dùng chung cho test tích hợp Platform và Community |

Test xUnit nằm trong `services/{company-membership,b2b-networking,community-event,platform-tenant,billing-payment}-service/tests`. IAM, Notification, Insights, Gateway, AI, Web và Mobile không còn test tự động; CI của chúng chỉ kiểm tra build, lint và typecheck.
