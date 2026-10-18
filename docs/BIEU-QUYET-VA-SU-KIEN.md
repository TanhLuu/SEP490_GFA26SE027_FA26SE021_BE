# Cập nhật biểu quyết và sự kiện — 16/10/2026

## Biểu quyết

- Bỏ chọn gói hội viên khi mở phiên. BE chốt mọi doanh nghiệp đang hoạt động có hội viên ACTIVE, chưa hết hạn trong hiệp hội.
- Thêm tỷ lệ tham gia tối thiểu, mặc định 50%; chỉ sửa khi nháp. Số phiếu yêu cầu làm tròn lên. Quy tắc chọn phương án được tính riêng; chưa đủ tỷ lệ tham gia thì không công nhận kết quả.
- AA xem danh sách doanh nghiệp đã/chưa bỏ phiếu, có phân trang và bộ lọc. Không hiển thị lựa chọn hoặc thời điểm bỏ phiếu của từng doanh nghiệp.
- Business Web/Mobile xem được cả phiên đang mở và lịch sử, cùng kết quả đã công bố. Đọc lịch sử không cần tiếp tục mua tính năng VOTING; thao tác bỏ phiếu vẫn kiểm tra gói và thời gian.
- Worker đóng phiên hết giờ và gửi thông báo mở phiên/công bố kết quả qua Notification hiện có.
- Phiếu kín vẫn không liên kết trực tiếp với membership/account/company. Phiên cũ không bị áp ngưỡng 50% hồi tố.

## Sự kiện

- Sức chứa tính theo người: mỗi tài khoản đăng ký một người, một chỗ. Chờ thanh toán chiếm chỗ; danh sách chờ không chiếm chỗ.
- Giữ chỗ tối đa 15 phút, không vượt hạn đăng ký hoặc giờ bắt đầu. Web/Mobile hiển thị thời hạn và tự tải lại khi còn chờ thanh toán/chờ chỗ.
- Đôn danh sách chờ theo thứ tự đăng ký khi có chỗ. Cho đăng ký lại sau hủy bằng ID mới; giữ nguyên lịch sử cũ.
- Hết hạn giữ chỗ hoặc hủy phải kiểm tra Billing/PayOS và đóng liên kết thanh toán trước khi trả chỗ. Lỗi mạng hoặc kết quả chưa rõ thì giữ chỗ, không kết luận chưa thanh toán.
- Tạo checkout và hủy dùng chung khóa hóa đơn để tránh tạo liên kết thanh toán sau khi hóa đơn đã hủy. Checkout sự kiện gửi thời điểm hết hạn sang PayOS.
- Chặn tự hủy nếu đã nhận bất kỳ khoản tiền nào, kể cả một phần. Ngoại lệ xử lý qua hỗ trợ; không thêm lại chức năng hoàn tiền.
- Hủy sự kiện kiểm tra cả hóa đơn của đăng ký cũ. Sau khi hủy thành công, hủy các đăng ký còn hiệu lực và gửi thông báo. Không hủy riêng hóa đơn sự kiện từ màn hóa đơn.
- Worker đóng đăng ký khi hết hạn/bắt đầu sự kiện. Đóng đăng ký khác kết thúc sự kiện; không hoàn tất sự kiện khi vẫn còn đăng ký chờ thanh toán chưa xử lý.
- AA xem tên doanh nghiệp, người đăng ký, trạng thái và điểm danh. Hội viên quét QR sự kiện bằng camera Mobile. Web Business hướng dẫn quét và hiển thị kết quả; không phát QR cá nhân. Nhân sự có quyền vẫn có thể hỗ trợ điểm danh thủ công và đồng bộ ngoại tuyến.
- Bỏ phạm vi sự kiện TARGETED và trạng thái đăng ký REJECTED. Kết quả REJECTED của thao tác đồng bộ điểm danh ngoại tuyến là khái niệm khác và được giữ.

## BE, Web/Mobile và seed

- Community: domain, DTO, repository, command/query, controller, worker và thông báo cho hai luồng.
- Company: bỏ bộ lọc gói của voting eligibility; thêm tra tên người tham gia bằng API nội bộ có xác thực và ràng buộc tenant. Không trả email trong danh sách.
- Billing: thêm hủy hóa đơn sự kiện chưa thu tiền qua API nội bộ; kiểm tra/đóng liên kết PayOS và ngăn hủy hóa đơn riêng lẻ.
- Notification: thêm ba topic cho mở biểu quyết, công bố kết quả và cập nhật đăng ký sự kiện.
- Web: form biểu quyết, kết quả/quorum, danh sách tham gia; danh sách đăng ký/điểm danh; diễn đạt sức chứa, giữ chỗ, đăng ký lại và hủy; liên kết thông báo.
- Mobile: kết quả/quorum và lịch sử biểu quyết; giữ chỗ, đăng ký lại, cập nhật trạng thái, hướng dẫn hỗ trợ và liên kết thông báo.
- `tools/development/seed_local_complete.py` đã bổ sung ngưỡng 50% cho bộ seed mới; kiểm tra cú pháp đạt. Không chạy lại toàn bộ seed, không ghi đè dữ liệu hiện có.
- Contract chi tiết: `contracts/api/voting-event-lifecycle.md`, có bản sao trong `contracts/openapi/` của Web và Mobile.

## Database đã áp dụng

Migration `20261016014302_HardenVotingAndEventLifecycle` đã áp trên `community_event_db` sau khi sao lưu:

1. Thêm `voting_sessions.minimum_turnout_percent`, nullable để bảo toàn quy tắc phiên cũ.
2. Thêm `event_registrations.hold_expires_at`.
3. Đổi unique index `(event_id, account_id)` thành chỉ áp dụng `status <> 'CANCELLED'`.
4. Thu hẹp hai CHECK constraint về phạm vi sự kiện và trạng thái đăng ký; thêm CHECK ngưỡng biểu quyết.

Không thêm/xóa bảng. Migration có chốt dừng nếu còn dữ liệu trạng thái cũ cần xem xét; downgrade không tự xóa lịch sử đăng ký lại để khôi phục unique index cũ.

Sau migration vẫn có 4 sự kiện, 4 đăng ký, 2 phiếu bầu, 2 lượt điểm danh. Hai phiên cũ giữ ngưỡng NULL. Không reset/truncate dữ liệu, không tạo/xóa database/container.

Bản sao lưu local: `.artifacts/community-lifecycle-backup/community-before-lifecycle.dump`.

## Kiểm tra đã chạy

| Phần | Kết quả |
| --- | --- |
| Build Release Community, Company, Billing, Notification | Đạt, 0 lỗi và 0 cảnh báo |
| Community unit test | 92/92 |
| Company unit test | 123/123 |
| Billing unit test | 107/107 |
| Notification unit test | 50/50 |
| Web TypeScript và ESLint | Đạt |
| Web Vitest | 434/434, 55 file test |
| Mobile analyze | Không có vấn đề |
| Mobile Flutter test | 175/175 |
| Seed Python | Cú pháp hợp lệ |
| EF model so với migration mới nhất | Không còn thay đổi model chưa migration |
| PostgreSQL local, chỉ đọc | Bộ lọc đã/chưa bỏ phiếu, số phiếu, DTO đăng ký, truy vấn chọn sự kiện của worker và migration/model đều đạt |

Kiểm thử mới bao gồm ngưỡng làm tròn, không đủ quorum, phiên cũ, khóa cấu hình, giữ chỗ, đôn danh sách chờ, hết giờ đăng ký, khoản thu một phần, tiền đến trong lúc hủy, lỗi truy vấn provider, hết hạn checkout, ràng buộc tenant và protocol hủy PayOS có xác minh chữ ký.

Đã bổ sung kiểm thử PostgreSQL về hủy đồng thời, đôn danh sách chờ đúng một lần và giữ lịch sử đăng ký lại. **Chỉ build các integration project, chưa chạy các integration suite tạo database riêng.** Các test hủy/thu tiền dùng provider giả, không tạo giao dịch PayOS thật. Chưa xác nhận end-to-end trên trình duyệt/thiết bị với provider thật và thông báo FCM thật cho hai luồng mới.

Web test có thông báo jsdom không hỗ trợ điều hướng sang document khác; không có test thất bại trong lần chạy cuối.

## Nạp bản mới

Chạy lại **Community, Company, Billing và Notification** để nạp code. Web cần nạp bundle mới; Mobile cần build/chạy lại. Các process đang chạy bằng Visual Studio chưa được tự dừng/restart trong lần cập nhật này. Không commit/push.
