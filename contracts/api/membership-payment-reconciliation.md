# Đối soát thanh toán gói hội viên

- `POST /api/companies/{companyId}/memberships/{membershipId}/package-subscriptions/{subscriptionId}/reconcile` yêu cầu quyền chủ doanh nghiệp, kiểm tra hội viên thuộc doanh nghiệp đó. Không nhận trạng thái thanh toán từ trình duyệt.
- Company truy vấn Billing bằng danh tính service, đối chiếu hóa đơn, hiệp hội, doanh nghiệp trả tiền, nghĩa vụ mua gói và hạn thanh toán.
- Hóa đơn `PAID`: kích hoạt kỳ gói, cập nhật hội viên, ghi `PACKAGE_PAID` và sự kiện kích hoạt. Nếu doanh nghiệp hoặc hội viên bị đình chỉ, giữ kỳ chờ và ghi nhận hoãn kích hoạt. Hóa đơn `VOID`: đóng kỳ mua và ghi lịch sử hủy. Trạng thái khác giữ nguyên.
- Trả về `PackageSubscriptionView` gồm `subscription` và `packageVersion` mới nhất. Gọi lại hoặc nhận sự kiện RabbitMQ muộn không cộng thêm kỳ gói.
- Worker Company đối soát các kỳ `PENDING` có hóa đơn mỗi 30 giây, theo lô 50 và luân phiên qua các lô. Mỗi kỳ có scope riêng; lỗi phụ thuộc được thử lại trong lượt sau. Cơ chế này phục hồi khi thông điệp Billing chậm hoặc broker chưa được bật.
- Web gọi đối soát khi thấy hóa đơn `PAID` hoặc `VOID` nhưng kỳ gói còn `PENDING`. Việc xem lịch sử tách khỏi khoản đang thanh toán: `/business/payments/membership/{membershipId}/history`, dùng danh sách kỳ gói của chính doanh nghiệp và các API Billing trong phạm vi IAM `COMPANY`.

Không thay đổi schema. Không dùng redirect PayOS làm bằng chứng thanh toán. Giữ nguyên hóa đơn và giao dịch lịch sử.
