# Quy tắc nhập và lưu lý do thao tác — 18/10/2026

## Người dùng nhập
- SA: khóa/mở khóa/vô hiệu hóa/bàn giao tài khoản, buộc thu hồi phiên; đình chỉ/khôi phục doanh nghiệp hoặc hiệp hội. Giữ bắt buộc lý do và lưu người thực hiện/thời điểm.
- SA yêu cầu bổ sung hồ sơ doanh nghiệp: bắt buộc nội dung cần bổ sung; duyệt hoặc bắt đầu xét duyệt không yêu cầu lý do.
- AA: từ chối gia nhập, tạm ngưng/chấm dứt hội viên cần lý do. Khôi phục hội viên chỉ nhận version.
- Chấp nhận/từ chối/kết thúc/chặn/rút/bỏ chặn kết nối chỉ nhận `{expectedVersion}`. Đã bỏ Reason khỏi DTO và command chuyển trạng thái. Lời nhắn ban đầu khi gửi lời mời và lịch sử cũ được giữ.

## Hủy khoản mua
- Business POST `/api/companies/{companyId}/memberships/{membershipId}/package-subscriptions/{subscriptionId}/cancel`: không yêu cầu body hoặc nhận `{}`. Backend ghi `Doanh nghiệp hủy khoản mua chưa thanh toán`.
- AA POST `/api/association/tenants/{tenantId}/memberships/{membershipId}/package-subscriptions/{subscriptionId}/cancel`: không yêu cầu body hoặc nhận `{}`. Backend ghi `Hiệp hội hủy khoản mua chưa thanh toán`.
- Business POST `/api/companies/{companyId}/memberships/{membershipId}/leave`: `{version,cancelPendingPurchase?}`. Không nhận Reason trong DTO. CancelPendingPurchase chỉ được thực hiện sau xác nhận đóng khoản chưa thanh toán.
- AA POST `/api/tenants/{tenantId}/subscriptions/{subscriptionId}/cancel`: không có body; chỉ hủy yêu cầu mua chưa xác nhận thanh toán. Gói đang hiệu lực hoặc kỳ đã trả tiền trả 409 và giữ nguyên thời hạn. Backend tự ghi nguyên nhân.
- AA trước kích hoạt POST `/api/association-registrations/{registrationId}/initial-billing/cancel`: `{subscriptionId}`. Backend tự ghi nguyên nhân.
- Client chỉ gửi các trường được liệt kê trong hợp đồng. Company và Billing từ chối trường JSON không thuộc DTO (HTTP 400), vì vậy client cũ phải bỏ các trường reason đã loại bỏ. Không xóa lịch sử cũ.
- Internal Billing tiếp tục nhận reason do service sinh ra. Không bỏ kiểm tra tenant/company/version, đối chiếu PayOS hoặc chốt không hủy khi đã nhận tiền.

## Duyệt hồ sơ và hóa đơn
- SA bắt đầu xét duyệt hoặc duyệt hồ sơ doanh nghiệp: chỉ gửi `{version}`. Chỉ thao tác yêu cầu bổ sung mới nhận `reason`, được chuẩn hóa khoảng trắng trước khi lưu.
- AA duyệt hồ sơ gia nhập: chỉ gửi `{version}`; bỏ `decisionReason` khỏi request. Từ chối vẫn cần lý do.
- Phát hành hoặc hủy hóa đơn: chỉ gửi `{version}`. Billing tự ghi nguyên nhân theo thao tác và đơn vị thực hiện; không nhận ghi chú từ popup. Quyền, version, đối chiếu PayOS và chốt bảo vệ khoản đã thu được giữ nguyên.

## Giao diện và DB
- ConfirmDialog hiển thị đầy đủ mô tả; không tự tách câu theo độ dài hoặc giấu dưới nhãn Xem chi tiết tác động.
- Bỏ ô nhập không làm các cột lịch sử mất tác dụng. Các cột phục vụ luồng đang chạy được giữ. Migration RemoveSubscriptionCancellationReason bỏ tenant_subscriptions.cancellation_reason cùng thuộc tính domain/response và phần hiển thị cũ; trạng thái, lịch thanh toán và thời điểm hủy vẫn giữ nguyên. Seed hồ sơ cần bổ sung phải có lý do ở cả trạng thái hiện tại và lịch sử. Các tính năng nghi chết trong báo cáo audit tổng thể cần xử lý riêng sau khi xác minh.
- support_requests.closure_reason và ai_recommendation_results.reason_code là dữ liệu hệ thống, không phải trường popup.

## Rà sâu cột chỉ ghi — 18/10/2026
- Bỏ thêm `iam_db.session.revoke_reason`: không có nơi đọc trong nghiệp vụ/API hiện tại. Thu hồi session/refresh token và sự kiện bảo mật vẫn hoạt động; lý do quản trị vẫn ghi ở sự kiện, không cần lặp trên mỗi session.
- Bỏ `platform_tenant_db.association_registration_history.reason`: chỉ chứa câu hệ thống/luồng cũ và được trả qua API nhưng không được Web/Mobile sử dụng. Đã bỏ tham số, mapping, thuộc tính response và type Web liên quan. Vẫn giữ các mốc trạng thái, người thực hiện, thời gian.
- Tổng cộng ba cột đã bỏ trong đợt lý do/popup, gồm `tenant_subscriptions.cancellation_reason` ở lượt trước. Không suy ra một cột cần giữ chỉ vì có lệnh ghi hoặc được serialize ra JSON.
