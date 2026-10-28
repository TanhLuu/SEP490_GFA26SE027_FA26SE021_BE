# Bàn giao Claude: rút gọn thanh toán gói Business — 28/10/2026

Ghi chú xuất bản: tài liệu dưới đây ghi nhận kết quả tại thời điểm hoàn thành trước bước Git. Sau đó người dùng đã yêu cầu commit/push cả BE, Web và Mobile lên `feature/capstone-completion`; các câu “không commit/push” bên dưới mô tả giai đoạn triển khai ban đầu.

## Kết quả và phạm vi

Đã sửa Web/Mobile, cài bản Android cuối lên Samsung A71 và kiểm tra luồng gia hạn đến PayOS rồi hủy. Đợt rút gọn giao diện này **không sửa BE, không đổi API hoặc schema DB, không thêm migration**. Không commit/push. Không thêm test vào repository; các kiểm tra mô phỏng nằm ngoài repo trong `outputs/checkout-ux-fix-20261028/`.

Các thay đổi Business–AA tương đương AA–SA, `operation`, `replaced_at` và hạn thanh toán mới 24 giờ là **đợt triển khai trước**, đã được duyệt SQL. Tham chiếu BE `docs/membership-package-changes.md` và `outputs/membership-parity-20261028/README.md`; không ghi chúng thành migration mới của đợt UX này.

## Trước và sau

| Tình huống | Trước | Hiện tại |
|---|---|---|
| Gia hạn từ màn gói trên A71 | Gia hạn → xác nhận → thanh toán gói → thanh toán khoản phí → mở cổng thanh toán: 5 lần bấm | Gia hạn → **Xác nhận và thanh toán** → tự mở PayOS: **2 lần bấm**, không tính mở màn gói từ Trang chủ |
| Hóa đơn đang chờ | Mở thêm màn trung gian rồi mới tạo/mở checkout | Nút Thanh toán nối tiếp các bước kiểm tra và mở PayOS |
| Quay lại từ PayOS | Nhiều nút kỹ thuật và thông tin lặp | Một nút chính Tiếp tục thanh toán; tự cập nhật trạng thái trên Mobile, Web dùng cơ chế tự cập nhật hiện có |
| Hủy yêu cầu | Màn gói cha có thể còn hiển thị Pending cho đến khi rời màn và mở lại | Tải lại dữ liệu khi quay về, tạo lại panel theo dữ liệu hội viên mới; đã xác minh không còn khoản chờ |
| Xem trước gia hạn | Liệt kê quyền lợi cũ/mới trùng nhau | Hiện giá kỳ trước và giá gia hạn nếu đổi; chỉ liệt kê quyền lợi thay đổi, ghi rõ khi giữ nguyên |
| Giá và cấu hình gói | Mô tả tự do có thể chứa giá demo khác giá cấu trúc; phiên bản mới bị gọi “Gói hiện tại” | Bỏ mô tả tự do khỏi thẻ quyết định mua/thanh toán; dùng giá cấu trúc và số tiền hóa đơn; Mobile ghi “Phiên bản mới” |

Mua/đổi gói vẫn cần chọn gói và xác nhận điều kiện trước khi tự mở PayOS. Không viết mọi tình huống đều chỉ 2 lần bấm. Gia hạn nối tiếp kỳ đang dùng, đổi gói ngay và áp dụng kỳ trả trước là ba nghiệp vụ riêng; không gộp điều kiện của chúng.

## Luồng chính cần phản ánh trong báo cáo

1. Business mở gói, chọn mua/gia hạn/đổi; hệ thống tải cấu hình đang bán hoặc xem trước gia hạn.
2. Hiện gói, chu kỳ, số tiền dự kiến sau ưu đãi, thời gian dự kiến và điều kiện áp dụng. Đổi ngay phải chấp nhận mất thời gian còn lại, không hoàn tiền/quy đổi.
3. Business bấm **Xác nhận và thanh toán**. Frontend gửi thao tác nghiệp vụ tương ứng tới Company, giữ mã yêu cầu để phục hồi khi mất phản hồi.
4. Khi Company trả subscription và hóa đơn đã tạo, frontend kiểm tra lại đúng hội viên, subscription và hóa đơn đang chờ; lấy số tiền từ Billing.
5. Nếu số tiền khớp phần vừa xác nhận, frontend tạo hoặc phục hồi payment intent với mã đã lưu trước POST, kiểm tra URL và tự mở PayOS.
6. Kết quả thanh toán do Billing/PayOS xác minh. Frontend quay về chỉ tải lại/đối soát, không coi redirect hoặc việc đóng trang là đã thanh toán.
7. Company cập nhật kỳ gói sau bằng chứng thanh toán hợp lệ theo logic BE đã triển khai trước.

Nhánh thay thế cần giữ: hóa đơn chưa được cấp thì thử lại trên cùng yêu cầu; mất phản hồi thì giữ mã cũ; giá khác phần vừa xem thì dừng tự mở và yêu cầu xem/xác nhận lại số tiền; nguồn thay đổi thì tải lại; đã nhận tiền thì không mở thêm lần chuyển tiền; intent đã kết thúc và chưa nhận tiền có thể tạo lại khi người dùng tiếp tục; hủy khoản chưa trả phải được BE và PayOS xác nhận đóng. Gói đang dùng và hạn đã trả tiền giữ nguyên khi hủy.

## Chốt kiểm tra trong code

- Mobile tự mở chỉ qua `MembershipCheckoutRequest` truyền nội bộ sau thao tác xác nhận/thanh toán; mở đường dẫn thông thường hoặc lịch sử không tự tạo payment intent.
- Web gọi `membershipCheckout` từ thao tác xác nhận/thanh toán, không tự tạo thanh toán khi chỉ đọc trang.
- Kiểm tra chính xác subscription–invoice và invoice `ISSUED`; dừng nếu đã ghi nhận tiền. Kiểm tra lại giá so với dự kiến; hóa đơn là nguồn số tiền cuối cùng.
- Lưu mã yêu cầu payment trước POST; mất phản hồi dùng lại đúng mã. Không tự đổi mã khi kết quả chưa rõ.
- Chỉ mở HTTPS với hostname `payos.vn` hoặc tên miền con, không có username/password trong URL.
- Lịch sử giao dịch/biên nhận vẫn còn. Mobile tải chi tiết khi mở phần mở rộng, không chặn việc vào PayOS bằng các request lịch sử.
- Sửa đọc `warnings` vắng mặt thành danh sách rỗng, tránh lỗi giao diện với kết quả hủy/áp dụng không có trường này.

## Tệp cần Claude rà soát

Đường dẫn dưới đây tính từ repo tương ứng. Working tree còn chứa thay đổi đợt trước; không quy mọi diff với HEAD thành thay đổi của riêng đợt này.

**Web:**

- `src/features/payment/model/membershipCheckout.ts` — điều phối kiểm tra nguồn/giá và checkout.
- `src/features/payment/model/invoiceCheckout.ts` — giữ mã cũ, return path theo hội viên; cho phép phục hồi intent đã đóng với số tiền nhận bằng 0 khi luồng hội viên yêu cầu.
- `src/features/payment/pages/PaymentPage.tsx` — một nút tạo/phục hồi rồi mở PayOS, khóa bấm lặp, gom thông tin đối soát.
- `src/features/membership/components/MembershipPackagePanel.tsx` — xác nhận xong nối checkout, xử lý lỗi khi hóa đơn đã tạo.
- `src/features/membership/components/PendingPackagePurchase.tsx` — thanh toán trực tiếp khoản chờ và thử cấp hóa đơn trên nguồn có sẵn.
- `src/features/membership/components/MembershipRenewalDialog.tsx` — xem trước gọn, so sánh phần thay đổi.
- `src/features/membership/model/packagePrice.ts` — tính số tiền dự kiến theo ưu đãi; không thay quyền định giá của BE.

**Mobile:**

- `lib/features/payment/presentation/membership_checkout_request.dart`, `payment_routes.dart` — truyền tham chiếu nội bộ cho thao tác vừa được xác nhận.
- `lib/features/payment/presentation/bloc/payment_cubit.dart` — tải hóa đơn trước intent, kiểm tra nguồn/giá, giữ idempotency, hủy/đối soát và tải lịch sử khi cần.
- `lib/features/payment/presentation/pages/payment_page.dart`, `membership_payment_view.dart` — tách màn thanh toán gọn, nút chính cố định, tự mở PayOS một lần và cập nhật khi trở lại.
- `lib/features/membership/presentation/pages/membership_package_panel.dart`, `membership_package_review.dart`, `package_promotion.dart` — xác nhận rồi thanh toán, xem trước ngắn, số tiền sau ưu đãi và nhãn hành động.
- `lib/features/membership/presentation/pages/member_detail_page.dart` — tải mới panel khi quay về, tránh trạng thái cũ.
- `lib/features/membership/presentation/workflow_messages.dart` — thông báo khi nguồn/link không còn hợp lệ.

## Kết quả xác minh và giới hạn

| Kiểm tra | Kết quả |
|---|---|
| Web ESLint, TypeScript và production build | Đạt. Build còn cảnh báo chunk >500 kB; không phải lỗi biên dịch |
| Mobile `flutter analyze`, Android debug arm64 | Đạt, analyze không có vấn đề; APK cuối đã cài A71 |
| Kiểm tra hành vi Web với transport mô phỏng ngoài repo | **12/12 đạt**, gồm sai giá/nguồn, đã nhận tiền, mất phản hồi dùng lại mã, URL giả, intent đóng và hóa đơn đã thanh toán trong lúc mở |
| Gia hạn trên A71 thật | 2 thao tác từ màn gói tự mở `pay.payos.vn`, đúng **999.999 VND**, hạn mới đúng 24 giờ |
| Hủy khoản thử trên A71 + đọc DB | Subscription **VOID**, Invoice **VOID**, PaymentIntent/PayOS **CANCELLED**, số tiền nhận **0**, hội viên **ACTIVE**, hạn **28/10/2027** giữ nguyên |
| Trở về màn gói sau hủy | Hết khoản chờ, không cần thoát về Trang chủ hoặc bấm tải lại |
| Readiness | 9 service + Gateway + Web đều HTTP 200 trong `health-after.json` |

Bằng chứng: `outputs/checkout-ux-fix-20261028/` chứa `web-behavior-checks.log`, `web-build.log`, `mobile-build.log`, `database-before.json`, `database-after-open.json`, `database-after-cancel.json`, `health-after.json` và ảnh 01–06. `03-payos-opened-automatically.png` chứa QR thanh toán thử đã hủy; cần che thông tin nếu đưa vào báo cáo công khai.

Không có chuyển tiền thật, không xác minh thành công nhận tiền/webhook end-to-end trong đợt UX này. Kiểm tra Web qua static/build và mô phỏng; chưa thao tác Web trong trình duyệt vì phiên công cụ không có trình duyệt khả dụng. Mua mới/đổi ngay và biên nhận sau thanh toán không được thử bằng giao dịch tiền thật. Không tuyên bố các ca đó đã đạt E2E.

Lưu ý dữ liệu: mô tả demo cũ chứa “1.200.000” vẫn còn trong DB; đợt này không sửa dữ liệu danh mục. Các thẻ quyết định thanh toán dùng giá có cấu trúc, tránh mô tả tự do mâu thuẫn. Giá “kỳ trước” trong preview là giá cấu hình cũ, không nhất thiết bằng số đã trả sau ưu đãi.

## Cập nhật báo cáo cho đúng

- **Report 3 / phân tích nghiệp vụ:** sửa main flow mua/gia hạn/đổi gói theo luồng trên; các thao tác tạo hóa đơn và mở checkout do hệ thống nối tiếp. Không tạo thêm UC/feature chỉ vì bớt hoặc gộp nút; đối chiếu ID đang có trong tài liệu, không tự thay tổng 66 nhóm/105 UC.
- **Report 4:** sequence vẫn thể hiện các lời gọi Company → Billing → PayOS và các kiểm tra/nhánh lỗi, dù người dùng chỉ xác nhận một lần. Payment success phải đi qua xác minh Billing rồi cập nhật Company, không nối từ redirect thẳng tới kích hoạt. Đợt UX không có thay đổi database design. Nếu báo cáo chưa có đợt nghiệp vụ trước, đối chiếu `operation`, `replaced_at`, các endpoint và SQL đã duyệt từ tài liệu BE riêng.
- **Report 5:** mô tả ca gia hạn mở PayOS rồi hủy là kiểm tra thực tế không chuyển tiền; tách 12 kiểm tra mô phỏng khỏi ca thực tế. Không ghi “đã thanh toán thành công” hay “Web E2E đạt”. Giữ số testcase báo cáo theo phạm vi hiện hành, không lấy số assertion mô phỏng làm số testcase nghiệp vụ bắt buộc.
- Cập nhật ảnh minh họa bằng màn mới, không dùng ảnh cũ có 3 nút thanh toán kỹ thuật hoặc Pending sau hủy. Đọc lại code/bằng chứng trước khi chỉnh nội dung, giữ các phần báo cáo không liên quan.
