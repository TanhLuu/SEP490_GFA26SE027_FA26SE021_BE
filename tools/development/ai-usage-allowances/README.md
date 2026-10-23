# SQL chuyển AI sang lượt — ĐÃ ÁP DỤNG 23/10/2026

Nguồn đã cập nhật ở BE, Web và Mobile. Người dùng đã duyệt SQL và chính sách; đã sao lưu/xác minh, áp migration và restart đúng cổng. Không commit/push, không tạo/xóa DB/container và không reset dữ liệu.

## Kết quả triển khai

- Platform ở `20261023130000_ReplaceAiTokenQuotasWithUsageAllowances`; AI public ở `c5a9d3e7f021`; cả bốn schema READY và registry ở `c6b0d4e8f122`.
- Chính sách DB revision **8** đã có hiệu lực. Cả 10 service trả readiness HTTP 200.
- Archive Platform/AI đã xác minh trước khi áp. Số hội thoại, tin nhắn, kết quả phân tích và execution trước/sau migration khớp tuyệt đối. Không còn các bảng số liệu cũ hoặc ba cột số liệu execution đã yêu cầu xóa.
- Sau migration, người dùng chỉ định **0 cho cả hai hạn mức** trên hai gói đang dùng: **Vip1** và **Gói phát triển Hiệp hội - Mẫu**. Đã điền đúng bốn giá trị còn thiếu bằng 0; không suy từ quota cũ, không đổi giá, kỳ hạn hay quyền lợi khác. Đây là cấu hình vận hành theo chỉ định sau duyệt, không phải mặc định của migration.
- Chat mới và lời giải thích AI mới đang tắt trên hai gói đó. Matching không tiêu lượt vẫn chạy, chịu giới hạn tần suất và tải model. Tính điểm quy tắc/ML giữ nguyên.
- Đã sửa cấu hình local thiếu trust B2B–AI: đăng ký khóa công khai B2B hiện có, không xoay khóa hay cấp quyền quản trị. Bootstrap đã bổ sung B2B để lần cấu hình sau không làm mất trust này.
- **10/10 kiểm tra API thật đạt**; hồi quy AI sau dọn fixture cũ **162/162**. Chi tiết trong [VALIDATION.md](VALIDATION.md).

Evidence trong `.artifacts/ai-usage-change/deployment/`; archive giữ tại `deployment-backups/` cùng cấp. SQL Up/Down dưới đây giữ nguyên nội dung đã duyệt để đối chiếu.

## SQL đã được người dùng duyệt và áp dụng

| Thành phần | Migration / tệp SQL | Thay đổi |
|---|---|---|
| Platform | `20261023130000_ReplaceAiTokenQuotasWithUsageAllowances` — [Up](PLATFORM-UPGRADE.sql), [Down](PLATFORM-DOWNGRADE.sql) | Xóa bảng snapshot; xóa hai quota token và các dòng cấu hình gói tương ứng; thêm định nghĩa hai quota lượt. Không gán số lượt vào phiên bản gói đã có. |
| AI public | `c5a9d3e7f021`, sau head đã có `a9d3e5b7c214` — [Up](AI-PUBLIC-UPGRADE.sql), [Down](AI-PUBLIC-DOWNGRADE.sql) | Xóa bảng reset và bản sao bảng số liệu cũ; đổi `ai_token_policy` thành `ai_usage_limits`; xóa các cột số liệu execution. Vô hiệu projection cũ cho tới khi Platform đồng bộ quyền mới. |
| Bốn schema AI READY | `c6b0d4e8f122`, sau `b2f4c7e1a903` — [Up](AI-ASSOCIATION-UPGRADE.sql), [Down](AI-ASSOCIATION-DOWNGRADE.sql) | Xóa hai bảng số liệu và ba cột của execution cùng các constraint. Áp riêng từng schema; provisioner cập nhật version table và registry. |
| Chính sách AI | [Khởi tạo revision mới](AI-POLICY-INITIALIZE.sql) | Tạo revision 8 từ trạng thái hiện đã kiểm tra là revision 7. Không ghi đè lịch sử. Nếu SA đổi chính sách trước khi chạy, SQL dừng để xuất lại. |

Các schema được kiểm tra chỉ đọc: `t_0ea7a5f038bf498e85b27df466cbea8b`, `t_3e8cee3b8ca94c5f8d708b1458e823bc`, `t_4e397744db2c488da270ad33e23740b2`, `t_b40289785aa95815b9eab247f4d583f3`. Chi tiết trạng thái không chứa bí mật ở [ai-before.json](ai-before.json).

Down khôi phục **cấu trúc**, không tái tạo số liệu/quota đã xóa. Muốn khôi phục dữ liệu cần bản sao lưu đã xác minh. Các cuộc trò chuyện và kết quả phân tích được giữ.

## Chính sách khởi tạo đã duyệt cùng SQL

- Câu hỏi 2.000 ký tự; tài liệu 6.000 ký tự; lịch sử 3.000 ký tự.
- Đầu ra chat 384, tóm tắt 768, matching 512, phân tích 512; bước xã giao 96, lập kế hoạch 256, hỏi rõ 128.
- Dùng lại câu trả lời chung 604.800 giây; tối đa một lần chuyển model khi lỗi khả dụng.
- Tính gợi ý tối đa 10 lần/doanh nghiệp/phút; tối đa 2 lời gọi model đồng thời toàn AI.

Đây là giá trị seed để duyệt, được lưu thành revision DB; không phải fallback trong code hoặc môi trường. SA sửa được trong trang Chính sách AI. Model CHAT đang bật đã được kiểm tra chỉ đọc: đầu ra tối đa 1.024 và ngữ cảnh 8.192.

## Điều kiện triển khai

1. Người dùng duyệt đầy đủ SQL Up ở trên. Kiểm tra lại head/version trước khi áp.
2. Sao lưu Platform và AI, kiểm tra archive đọc được trước khi thay cấu trúc.
3. Áp migration Platform, AI public và từng schema READY; chạy SQL khởi tạo revision.
4. SA cấu hình **hai mức lượt mới** cho gói SaaS áp dụng. Gói cũ thiếu mức mới sẽ không được cấp AI; không tự suy ra lượt từ quota token cũ. Gói/phiên bản đã bán không bị tự gán số lượt. Cần chuyển sang cấu hình SaaS có hiệu lực theo luồng gói hiện tại trước khi sử dụng lại AI.
5. Khởi động lại Platform, AI, Company, B2B và Insights đúng cổng bằng script local-dev; đồng bộ entitlement sau khi các service sẵn sàng.
6. Kiểm tra sức khỏe 10 service, head của cả bốn schema, rồi kiểm tra thao tác thật theo mục I của yêu cầu. Không dùng fixture reset schema trên DB ứng dụng.

Runtime ngoài Git và các service đã nạp: AI 25 trang; Company `MembershipBenefits:TimeZone=Asia/Ho_Chi_Minh`. Các mức chính sách cũ trong môi trường đã gỡ.

Xem [kiểm chứng](VALIDATION.md) và [hợp đồng theo lượt](../../../contracts/api/ai-usage-policy.md).

`tests/report5/scope-v2.json` là bản lịch sử: không sửa, chưa phản ánh nghiệp vụ mới.
