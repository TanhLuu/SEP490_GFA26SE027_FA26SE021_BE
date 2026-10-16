# Kiểm chứng Claude và tạm đình chỉ hiệp hội

Ngày kiểm tra: 16/10/2026. Không commit/push, không tạo/xóa DB hoặc container.

## Các phần Claude đã làm

Đã đối chiếu source, migration history và chạy lại các kiểm tra liên quan. Các phần sau có thể giữ: lý do khóa tài khoản; đình chỉ/khôi phục doanh nghiệp; hỗ trợ Business; thông báo trạng thái doanh nghiệp; cảnh báo AA duy nhất; gộp hội viên/hồ sơ/lời mời; lời giải thích dự phòng theo quy tắc khi AI lỗi. Điều này xác nhận logic và test tự động, chưa xác nhận toàn bộ luồng chạy thực tế.

Ba điểm đã sửa:

1. Company trước đây gọi Billing để đặt/gỡ PayerHold trước khi transaction Company commit. Nay Company chỉ ghi trạng thái của mình; Billing kiểm tra trạng thái hiện tại ở Company và Platform trước khi tạo giao dịch mới. Service nguồn lỗi thì từ chối an toàn, không cho qua. Không giữ bảng khóa thanh toán trùng nguồn.
2. Web không còn báo đã gửi mật khẩu khi BE trả `emailAccepted=false`. Tài khoản chờ xác minh có thể bàn giao lại cùng email để thử gửi lại.
3. Bàn giao không tự đánh dấu email mới đã xác minh. Người nhận phải xác minh email rồi đổi mật khẩu tạm. Mã xác minh cũ đã bị vô hiệu hóa không ngăn cấp mã mới.

## Luồng mới: tạm đình chỉ, không phải đóng hiệp hội

- SA mở chi tiết hiệp hội → Tạm đình chỉ → nhập lý do. API kiểm tra version để chống thao tác trên dữ liệu cũ.
- Chỉ ACTIVE → SUSPENDED; khôi phục chỉ SUSPENDED → ACTIVE, cũng bắt buộc lý do.
- Mỗi lần chuyển lưu người thực hiện, thời điểm, lý do và lịch sử trạng thái. Thông báo AA được ghi outbox trong cùng transaction.
- AA giữ grant và quyền đăng nhập; xem thông tin/hóa đơn và gửi hỗ trợ. Nhân sự không thực hiện nghiệp vụ khi hiệp hội bị đình chỉ.
- Company chặn thao tác gói, hội viên, hồ sơ/lời mời và tiêu thụ quyền lợi; Community chặn thao tác ghi của nhân sự; IAM chặn thao tác nhân sự/vai trò. B2B tiếp tục dùng chốt kiểm tra gói và tenant hiện có.
- Business thấy cảnh báo ở danh sách/chi tiết hội viên trên Web và danh sách hội viên Mobile. Hoạt động tại hiệp hội khác vẫn được xét độc lập.
- Không thay đổi tài khoản, tư cách hội viên hoặc thời hạn gói. Khôi phục hiệp hội không tự mở khóa tài khoản hay hội viên bị AA tạm ngưng. Chức năng vẫn cần gói nền tảng còn hiệu lực.
- Billing chặn tạo thanh toán mới khi nguồn bị đình chỉ. Truy vấn, replay yêu cầu đã tạo và ghi nhận kết quả thanh toán cũ tiếp tục hoạt động; webhook không tự khôi phục tổ chức.
- Luồng đóng hiệp hội cũ giữ riêng. Không chuyển các bản ghi CLOSING/CLOSED cũ sang SUSPENDED.

API và cấu hình nội bộ: [temporary-tenant-suspension.md](../contracts/api/temporary-tenant-suspension.md).

## DB đã cập nhật

| Database | Migration | Thay đổi |
|---|---|---|
| platform_tenant_db | 20261016151829_TemporaryTenantSuspension | Thêm tenant_status_history.reason, varchar(500), nullable |
| billing_payment_db | 20261016151831_RemoveDuplicatedPayerHolds | Gỡ bảng PayerHold trùng nguồn; trước khi gỡ có 0 dòng |

Đã sao lưu cả hai DB trước khi áp dụng. Số dòng dữ liệu nghiệp vụ trước/sau không thay đổi; hóa đơn, giao dịch, lịch sử gói giữ nguyên. EF không còn model changes ở hai service này. Seed hiện tại không sử dụng PayerHold và không cần bổ sung trường bắt buộc vì reason cho phép null.

Bản sao lưu và danh sách file của đợt sửa nằm ngoài Git: `E:/Project/SEP490/temporary-suspension-2026-10-16/`. Không chia sẻ các file dump vì chứa dữ liệu local.

## Kết quả kiểm tra

| Kiểm tra | Kết quả |
|---|---|
| IAM unit | 65/65 |
| IAM AccountStateContractTests, không DB | 7/7 |
| Company unit | 167/167 |
| Billing unit | 93/93 |
| Community unit | 92/92 |
| B2B unit | 34/34 |
| Notification unit | 62/62 |
| Platform: CompanySupportTests, SupportWorkflowDomainTests, TemporaryTenantSuspensionTests, ActivityAuthenticationTests, không DB | 28/28 |
| Web toàn bộ | 456/456 |
| Web TypeScript và ESLint | Sạch |
| Web build | Thành công; còn cảnh báo kích thước chunk >500 kB |
| Mobile | Analyze sạch, 183/183 test |
| Build Release | IAM, Platform, Company, Community, Billing, B2B, Notification thành công |
| Git diff --check trên các file của đợt này | Cả 3 repo sạch |
| Runtime sau restart | 7 service: health/readiness 200; 12 kiểm tra HTTP nội bộ đúng kỳ vọng |

Các test mới kiểm tra: lý do/chuyển trạng thái, giữ quyền đọc và grant IAM, chặn handler ghi, chặn replay tiêu thụ quyền lợi nhưng cho phép giải phóng giữ chỗ, kiểm tra thanh toán theo nguồn hiện tại, JWT nội bộ đúng issuer/audience/scope/resource và từ chối token sai. Test Server chỉ chạy HTTP xác thực, không đăng ký DbContext/worker.

## Việc cần làm để nạp vào môi trường đang chạy

Bootstrap đã được chạy để bổ sung khóa và trust nội bộ mới; giữ nguyên khóa/cấu hình nhạy cảm hiện có. Trên máy teammate, chạy từ gốc BE:

```powershell
./deploy/local-dev/Configure-LocalDevelopment.ps1
```

Đã thay đúng 7 process hiện có bằng bản Release mới: IAM, Platform, Company, Billing, Community, B2B và Notification, giữ cổng HTTPS 5100–5700 và HTTP 5101–5701 như cũ. Các service đang chạy nền; health và readiness đều trả 200.

Đã gọi API đọc nội bộ trên DB local bằng chữ ký RS256 thật từ cấu hình local: Billing → Company, Billing → Platform, IAM → Platform và Community → Platform đều trả 200 với đúng resource. Thiếu xác thực/sai resource bị từ chối 401/403. Không tắt kiểm tra TLS.

Nếu muốn chạy/debug lại bằng Visual Studio, dừng các bản chạy nền của đợt này trước:

```powershell
& 'E:/Project/SEP490/temporary-suspension-2026-10-16/runtime/Stop-VerifiedServices.ps1'
```

Sau đó chạy bằng Visual Studio như bình thường. Script chỉ dừng PID được ghi nhận nếu đường dẫn executable còn khớp; không dừng các service khác.

Chưa chạy integration suite cần tạo DB riêng, E2E qua gateway, gửi email/FCM thật hoặc thanh toán thật. Chưa đo lại độ trễ AI hay tải đồng thời; không có kết luận đạt SLA 500 ms. Đợt này không sửa model hoặc cấu hình Ollama.
