# Dọn schema và code không dùng — 16/10/2026

## Kết quả

Đã áp 6 migration lên các DB local hiện có, bỏ **6 bảng và 4 cột riêng**. Tổng số cột bị bỏ là **64**, gồm 60 cột trong 6 bảng đã xóa.

| Database | Phần đã bỏ |
|---|---|
| `platform_tenant_db` | Bảng `tenant_feature_overrides`, `tenant_quota_overrides`; cột `tenant_subscriptions.auto_renew` |
| `ai_db` | Bảng `ai_tenant_configurations` |
| `notification_db` | Bảng `inbox_message`, `notification_schedule`; cột `delivery_attempt.provider_message_id` |
| `insights_audit_db` | Bảng `OutboxMessage` |
| `company_membership_db` | Cột `MembershipHistory.from_package_id` |
| `iam_db` | Cột `account_action_token.target_email`; giá trị purpose chưa dùng `EMAIL_CHANGE_CONFIRMATION` |

Tổng trên 9 DB, tính cả bảng lịch sử migration: **180 → 174 bảng**, **1.607 → 1.543 cột**.

Các bảng bị bỏ đều trống, ngoại trừ một lịch thông báo mẫu đã hủy có ID xác định từ seed. Bốn cột riêng không có giá trị nghiệp vụ: ba cột đều NULL, `auto_renew` đều false. Đối chiếu fingerprint trước/sau không phát hiện thay đổi dữ liệu ở các bảng/cột cần giữ.

## Code và frontend

- Bỏ entity, DbSet, mapping, enum, validation và nhánh kiểm tra tham chiếu gắn với phần đã xóa.
- Bỏ metadata override luôn trả NULL và `autoRenew` khỏi DTO Platform, OpenAPI, hợp đồng Web và dữ liệu test.
- AI tiếp tục chọn mô hình và giới hạn token từ entitlement của gói; đã bỏ nhánh cấu hình tenant cũ trong thao tác xóa provider/model.
- Seed không còn ghi lịch thông báo cũ hoặc cột `auto_renew`; bỏ các bảng đã xóa khỏi danh sách loại trừ.
- Giữ inbox/outbox đang có consumer/worker ở các service khác, bao gồm outbox Notification phục vụ thông báo.
- Android không dùng các trường bị xóa nên không cần sửa source. Đã kiểm tra analyzer và test.
- Giữ migration lịch sử và test kiểm tra các revision cũ. Các tham chiếu trong lịch sử không phải code production còn hoạt động.

Quét source đang dùng không còn tham chiếu đến phần đã bỏ. Kết luận này áp dụng cho phạm vi cleanup nêu trên, không phải cam kết toàn bộ repository không còn bất kỳ code thừa nào.

## Migration đã áp

1. Company: `20261016091556_RemoveUnusedMembershipHistoryPackage`
2. IAM: `20261016091622_RemoveUnusedEmailChangeToken`
3. Platform: `20261016091635_RemoveUnusedTenantOverridesAndAutoRenew`
4. Notification: `20261016091647_RemoveUnusedNotificationScaffolding`
5. Insights: `20261016091650_RemoveUnusedInsightsOutbox`
6. AI: `7c84d2a109ef_remove_unused_tenant_configuration`

Migration khóa các bảng liên quan trước khi kiểm tra và tự dừng nếu có dữ liệu cần xem xét. Đã chạy thử bằng rollback rồi mới áp dưới role sở hữu bảng. Máy khác có dữ liệu ở phần bị loại bỏ cần xem xét/lưu trữ dữ liệu trước; không xóa dữ liệu chỉ để vượt chốt kiểm tra.

## Kiểm tra

| Kiểm tra | Kết quả |
|---|---|
| Build Release 5 solution Company, IAM, Platform, Notification, Insights | Qua; 0 warning/error; bao gồm compile project integration |
| Unit test Company / IAM / Notification / Insights | 156 / 61 / 52 / 140 đều qua — tổng 409 |
| AI compile Python và test thuần | Qua; 93 test |
| Web TypeScript và ESLint | Qua |
| Web test liên quan trực tiếp Platform | 39/39 qua |
| Toàn bộ Web | 445/445 qua sau khi sửa popup gói hội viên; trước sửa: 441/443 |
| Android analyzer | Sạch |
| Android test | 178/178 qua khi chạy tuần tự |
| Entity/snapshot so với 9 DB | Khớp bảng, cột, nullability, kiểu/độ dài và lịch sử migration |
| EF pending-model check của 5 service đã sửa | Không có thay đổi model chưa có migration |
| AI `alembic check` | Không có thay đổi schema; công cụ vẫn cảnh báo introspection kiểu `vector` |
| Seed trên schema mới | `ROLLBACK VALIDATED`; 112 bảng trong 9 DB; không commit, gửi mail hay gọi provider |

Lần Android chạy toàn bộ song song có một test thông báo không ổn định; chạy riêng nhóm thông báo 4/4 và chạy tuần tự toàn bộ 178/178 đều qua. Không sửa source Android để che lỗi này.

Hai lỗi Web đã được khắc phục trong đợt sửa tiếp theo:

- `creates a membership package in a popup and closes it only after saving`
- `keeps an edited annual package and its server error inside the popup`

Sửa tiếp Web: ô giá hỗ trợ số dương với tối đa hai chữ số thập phân theo BE; lỗi API và nút tải lại hiển thị trong popup, giữ nguyên thông tin đã nhập. Đã bổ sung kiểm tra giá `0.01`, `500000`, `500001.25` và giữ dữ liệu khi tải lại sau lỗi. TypeScript và ESLint đều qua.

Chưa chạy integration suite tạo DB/container hoặc E2E qua trình duyệt/thiết bị. Seed qua constraint và rollback không thay thế kiểm chứng toàn bộ luồng nghiệp vụ.

## Sau cập nhật

Restart Company, IAM, Platform, Notification, Insights và AI để nạp model mới. Backend cũ còn chạy có thể truy vấn cột đã bị xóa.

Không commit/push; không tạo, reset hoặc xóa database/container.

Backup source, dữ liệu, SQL và bằng chứng kiểm tra nằm tại thư mục ngoài repository:

`E:\Project\SEP490\cleanup-unused-schema-2026-10-16`

Các file chính: `database-verification.json`, `changed-files.json`, `retired-reference-scan.json`, và thư mục `post-audit`. Bản sao lưu DB chứa dữ liệu local; không đưa vào Git hoặc chia sẻ công khai.
