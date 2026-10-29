# Rà soát 195 ca BE Integration — 29/10/2026

**195 ca gốc → 122 kịch bản Integration + 2 ca chuyển đúng tầng FE/E2E.** Đây là kế hoạch sau rà soát, không phải số test đã chạy.

Giữ nguyên phạm vi 295 Unit đang triển khai. Không bỏ cả ca chỉ vì trùng tên với Unit: hầu hết ca gốc còn yêu cầu HTTP, lưu DB, transaction, RLS hoặc concurrency thật. Bỏ hai tập biến thể validate thuần Unit ở dòng 97 và 122; các phần kết nối/lưu dữ liệu của hai dòng vẫn giữ.

Gộp các bước cùng một workflow; các rủi ro khác nhau (hết chỗ, lỗi tạo invoice, consumer replay, đôn hàng chờ) vẫn là các kịch bản riêng. Có nhiều assertion trong một ca không đồng nghĩa đã kiểm tất cả đường lỗi.

Hai ca đổi tầng chưa được triển khai mới trong lượt này; đây không phải xóa yêu cầu nghiệp vụ. Không coi E2E đã tồn tại/chạy nếu chưa có bằng chứng.

## Phân bổ kế hoạch

| Service | Ca gốc | Sau rà soát |
|---|---:|---:|
| Platform-Tenant | 29 | 15 |
| IAM | 28 | 16 |
| Company-Membership | 35 | 23 |
| Billing-Payment | 28 | 14 |
| Community-Event | 19 | 12 |
| B2B-Networking | 22 | 16 |
| Notification | 11 | 8 |
| Insights-Audit | 8 | 7 |
| AI | 7 | 6 |
| Gateway | 8 | 5 |

## Kịch bản sau gộp

COVERED = đủ các yêu cầu đã nêu trong ca gốc; PARTIAL = mới có một phần; NOT_IMPLEMENTED = chưa triển khai. Các kiểm tra nền bổ sung không được tự động tính thành hoàn thành workflow.

| Mã mới | Service | Dòng gốc | Kịch bản | Trạng thái đối chiếu |
|---|---|---|---|---|
| RP-PT-01 | Platform-Tenant | 1,2,3 | Cổng hiệp hội công khai: nội dung công bố, host sai và dữ liệu riêng | NOT_IMPLEMENTED |
| RP-PT-02 | Platform-Tenant | 21,22 | Sức khỏe hệ thống: đọc nguồn thật và chặn actor không phải SA | NOT_IMPLEMENTED |
| RP-PT-03 | Platform-Tenant | 38,39 | Tạo hiệp hội: tranh subdomain chuẩn hóa và quyền SA | NOT_IMPLEMENTED |
| RP-PT-04 | Platform-Tenant | 142,143 | Provisioning: IAM lỗi và gửi lại bước đã xử lý | NOT_IMPLEMENTED |
| RP-PT-05 | Platform-Tenant | 40,41,42 | Gói SaaS: phát hành phiên bản, giữ snapshot mua và quyền quản trị | NOT_IMPLEMENTED |
| RP-PT-06 | Platform-Tenant | 43,144 | Vòng đời hiệp hội: authority và cách ly dữ liệu tenant | NOT_IMPLEMENTED |
| RP-PT-07 | Platform-Tenant | 44,190 | Thông tin hiệp hội: đề xuất chưa duyệt và chống ghi đè phiên bản cũ | NOT_IMPLEMENTED |
| RP-PT-08 | Platform-Tenant | 45,46 | Cấu hình tính năng và kiểm lại quyền sau khi tắt | NOT_IMPLEMENTED |
| RP-PT-09 | Platform-Tenant | 47 | Gia hạn SaaS: phát hiện thay đổi phiên bản sau preview | NOT_IMPLEMENTED |
| RP-PT-10 | Platform-Tenant | 119,120 | Thống kê sử dụng AI phân biệt thành công, lỗi và từ chối hạn mức | NOT_IMPLEMENTED |
| RP-PT-11 | Platform-Tenant | 121,122 | Policy AI: lưu phiên bản và chống cập nhật cũ | NOT_IMPLEMENTED |
| RP-PT-12 | Platform-Tenant | 123 | Quản trị provider/model và khả năng gắn vào gói | NOT_IMPLEMENTED |
| RP-PT-13 | Platform-Tenant | 124,125,127 | Hỗ trợ: đúng người nhận, actor và quan hệ hiệp hội | NOT_IMPLEMENTED |
| RP-PT-14 | Platform-Tenant | 126 | Hỗ trợ: không đọc ticket/ảnh của người khác qua ID | NOT_IMPLEMENTED |
| RP-PT-15 | Platform-Tenant | 194 | Ticket đóng: chặn trả lời/tải ảnh trái luồng, mở lại đúng quy tắc | PARTIAL |
| RP-IAM-01 | IAM | 7 | Đăng ký: client không tự cấp role/chủ challenge | NOT_IMPLEMENTED |
| RP-IAM-02 | IAM | 8,9 | Xác minh email: tiêu thụ challenge đúng chủ đúng một lần | NOT_IMPLEMENTED |
| RP-IAM-03 | IAM | 10,11,12 | Đăng nhập/MFA: phiên chỉ được cấp sau các bước xác minh | PARTIAL |
| RP-IAM-04 | IAM | 13,14,15 | Khôi phục mật khẩu: đổi mật khẩu, token một lần và thu hồi phiên | NOT_IMPLEMENTED |
| RP-IAM-05 | IAM | 16,17 | Hồ sơ cá nhân: đọc/sửa chính chủ và chặn thay account | NOT_IMPLEMENTED |
| RP-IAM-06 | IAM | 18,19 | Mật khẩu/MFA cá nhân: thay đổi bảo mật đúng chủ | NOT_IMPLEMENTED |
| RP-IAM-07 | IAM | 20 | Xem/thu hồi phiên người khác bị từ chối | NOT_IMPLEMENTED |
| RP-IAM-08 | IAM | 23,24 | SA quản trị trạng thái tài khoản; Business/AA bị chặn | NOT_IMPLEMENTED |
| RP-IAM-09 | IAM | 25,26 | Danh mục quyền/vai trò chỉ được đọc theo authority quản trị | NOT_IMPLEMENTED |
| RP-IAM-10 | IAM | 27,28 | Bàn giao đại diện/quản trị và kiểm authority | NOT_IMPLEMENTED |
| RP-IAM-11 | IAM | 48,49 | AA quản lý NS trong đúng hiệp hội | NOT_IMPLEMENTED |
| RP-IAM-12 | IAM | 50,51 | Vai trò CUSTOM không vượt quyền SYSTEM hoặc tenant | NOT_IMPLEMENTED |
| RP-IAM-13 | IAM | 138 | Hai refresh đồng thời cùng token | COVERED |
| RP-IAM-14 | IAM | 139 | JWT sai chữ ký/issuer/audience không qua middleware | PARTIAL |
| RP-IAM-15 | IAM | 140 | JWT còn hạn mất quyền sau thu hồi phiên | COVERED |
| RP-IAM-16 | IAM | 141 | Access context không hợp thức hóa grant sai scope hoặc tài khoản đình chỉ | NOT_IMPLEMENTED |
| RP-COMPANY-01 | Company-Membership | 4,5,6,56 | Thiết lập công khai rồi đọc hồ sơ từ bên ngoài | NOT_IMPLEMENTED |
| RP-COMPANY-02 | Company-Membership | 29,30 | Danh mục ngành nghề: CRUD và trùng mã sau chuẩn hóa | PARTIAL |
| RP-COMPANY-03 | Company-Membership | 31 | Danh mục chứng từ và yêu cầu hồ sơ | NOT_IMPLEMENTED |
| RP-COMPANY-04 | Company-Membership | 52 | MST chuẩn hóa không tạo doanh nghiệp trùng | NOT_IMPLEMENTED |
| RP-COMPANY-05 | Company-Membership | 53 | Tệp sai nội dung không thành chứng từ hợp lệ | NOT_IMPLEMENTED |
| RP-COMPANY-06 | Company-Membership | 54 | Bổ sung và nộp lại hồ sơ theo yêu cầu | NOT_IMPLEMENTED |
| RP-COMPANY-07 | Company-Membership | 55 | Quyền xét duyệt đăng ký doanh nghiệp thuộc SA | NOT_IMPLEMENTED |
| RP-COMPANY-08 | Company-Membership | 57 | Quản trị doanh nghiệp đã duyệt và chuyển trạng thái | NOT_IMPLEMENTED |
| RP-COMPANY-09 | Company-Membership | 58,59 | Tra cứu quan hệ gia nhập bằng đúng Company authority | NOT_IMPLEMENTED |
| RP-COMPANY-10 | Company-Membership | 60 | Duyệt lại đơn gia nhập không cấp hai tư cách | NOT_IMPLEMENTED |
| RP-COMPANY-11 | Company-Membership | 61,62 | Danh sách/hồ sơ hội viên và tệp chỉ trong quan hệ được phép | NOT_IMPLEMENTED |
| RP-COMPANY-12 | Company-Membership | 63 | Tạm ngưng/chấm dứt/khôi phục hội viên có lịch sử | NOT_IMPLEMENTED |
| RP-COMPANY-13 | Company-Membership | 64 | Phiên bản gói hội viên giữ giá và bốn hạn mức | NOT_IMPLEMENTED |
| RP-COMPANY-14 | Company-Membership | 65,66 | Ưu đãi gói: lưu và áp đúng kỳ/đúng hiệp hội | NOT_IMPLEMENTED |
| RP-COMPANY-15 | Company-Membership | 67,68 | Rời và xin gia nhập lại không tạo quan hệ/đơn đang mở trùng | NOT_IMPLEMENTED |
| RP-COMPANY-16 | Company-Membership | 69,129 | Quyền lợi đúng tenant và tranh hạn mức cuối | NOT_IMPLEMENTED |
| RP-COMPANY-17 | Company-Membership | 70 | Mua gói hội viên yêu cầu Company authority | NOT_IMPLEMENTED |
| RP-COMPANY-18 | Company-Membership | 110 | Trợ lý không truy xuất tài liệu/tài khoản ngoài tenant | NOT_IMPLEMENTED |
| RP-COMPANY-19 | Company-Membership | 111,112 | Tài liệu trợ lý: quyền, lỗi xử lý và trạng thái ACTIVE | NOT_IMPLEMENTED |
| RP-COMPANY-20 | Company-Membership | 128 | Hai quyết định cùng phiên bản yêu cầu thay đổi | NOT_IMPLEMENTED |
| RP-COMPANY-21 | Company-Membership | 145,146,149 | Consumer InvoicePaid: replay, sai đối tượng và thứ tự cũ | COVERED |
| RP-COMPANY-22 | Company-Membership | 147 | Tạo khoản mua rồi Billing lỗi: khôi phục theo cùng khóa | NOT_IMPLEMENTED |
| RP-COMPANY-23 | Company-Membership | 148 | Thanh toán tranh hủy khoản mua | NOT_IMPLEMENTED |
| RP-BILL-01 | Billing-Payment | 71,72 | Merchant hiệp hội: lưu khác với bật nhận tiền | NOT_IMPLEMENTED |
| RP-BILL-02 | Billing-Payment | 73,74,75 | Merchant nền tảng: lưu khóa, che secret và authority SA | PARTIAL |
| RP-BILL-03 | Billing-Payment | 76,77,171 | Checkout: payer/số tiền từ hóa đơn và kiểm hạn thanh toán | NOT_IMPLEMENTED |
| RP-BILL-04 | Billing-Payment | 78 | Provider timeout khi đối soát không đổi PAID | COVERED |
| RP-BILL-05 | Billing-Payment | 79,80 | Khoản thu hiệp hội phân biệt payer/payee | NOT_IMPLEMENTED |
| RP-BILL-06 | Billing-Payment | 81,82 | Hủy khoản chưa thu; không hủy PAID hoặc lách đăng ký sự kiện | NOT_IMPLEMENTED |
| RP-BILL-07 | Billing-Payment | 83,84,85 | Hồ sơ tài chính hợp nhất không nhân bản invoice | NOT_IMPLEMENTED |
| RP-BILL-08 | Billing-Payment | 116,117,118 | Tổng thu và drilldown khớp các hóa đơn cấu thành | NOT_IMPLEMENTED |
| RP-BILL-09 | Billing-Payment | 163,164 | Webhook sai xác minh/đơn/số tiền không ghi nhận thu | COVERED |
| RP-BILL-10 | Billing-Payment | 165,166 | Webhook replay tranh provider refresh chỉ quyết toán một lần | COVERED |
| RP-BILL-11 | Billing-Payment | 167 | Lỗi outbox sau cập nhật tiền rollback toàn bộ | COVERED |
| RP-BILL-12 | Billing-Payment | 168 | Một provider transaction không được phân bổ hai invoice | COVERED |
| RP-BILL-13 | Billing-Payment | 170 | Checkout chưa rõ kết quả phải đối soát khóa trước retry | NOT_IMPLEMENTED |
| RP-BILL-14 | Billing-Payment | 172 | Biên nhận dùng chung giữa các workspace được phép | NOT_IMPLEMENTED |
| RP-COMM-01 | Community-Event | 86,87 | Vòng đời bài tin và chống ghi đè đồng thời | PARTIAL |
| RP-COMM-02 | Community-Event | 88,89 | Lịch sử/thống kê đọc tin theo tenant | NOT_IMPLEMENTED |
| RP-COMM-03 | Community-Event | 90,91,92 | Bài/tệp công khai và MEMBERS_ONLY theo authority | NOT_IMPLEMENTED |
| RP-COMM-04 | Community-Event | 93,94 | Khảo sát ẩn danh và nộp lại không thêm participation | NOT_IMPLEMENTED |
| RP-COMM-05 | Community-Event | 95,153 | Bỏ phiếu đồng thời, ballot tách định danh participation | COVERED |
| RP-COMM-06 | Community-Event | 96,97 | Điểm danh QR và offline/manual không ghi lặp | NOT_IMPLEMENTED |
| RP-COMM-07 | Community-Event | 98 | Nhiều đăng ký tranh chỗ cuối | NOT_IMPLEMENTED |
| RP-COMM-08 | Community-Event | 99 | Hủy đăng ký đã thu tiền không tự hoàn tiền/xóa giao dịch | NOT_IMPLEMENTED |
| RP-COMM-09 | Community-Event | 150 | InvoicePaid replay chỉ xác nhận một đăng ký | NOT_IMPLEMENTED |
| RP-COMM-10 | Community-Event | 151 | Billing lỗi khi đang giữ chỗ có trạng thái đối soát | NOT_IMPLEMENTED |
| RP-COMM-11 | Community-Event | 152 | Hủy và đôn hàng chờ đồng thời | NOT_IMPLEMENTED |
| RP-COMM-12 | Community-Event | 154 | Danh sách cử tri chốt không đổi theo cập nhật hội viên | NOT_IMPLEMENTED |
| RP-B2B-01 | B2B-Networking | 32,33 | Đơn vị đo: SA CRUD và chặn Business/AA | NOT_IMPLEMENTED |
| RP-B2B-02 | B2B-Networking | 100,101 | Lịch sử tương tác chỉ của doanh nghiệp hiện tại | NOT_IMPLEMENTED |
| RP-B2B-03 | B2B-Networking | 102 | Mở gợi ý AI phải kiểm lại quyền ứng viên | NOT_IMPLEMENTED |
| RP-B2B-04 | B2B-Networking | 103,104 | Tìm doanh nghiệp/bài theo hiệp hội và quyền hiện tại | NOT_IMPLEMENTED |
| RP-B2B-05 | B2B-Networking | 105 | Lời mời song song cùng cặp và quyền rút lời mời | PARTIAL |
| RP-B2B-06 | B2B-Networking | 106,107 | Quét QR danh thiếp cố định và Company authority | NOT_IMPLEMENTED |
| RP-B2B-07 | B2B-Networking | 108,159 | Chat/tệp riêng chỉ cho bên tham gia có authority | NOT_IMPLEMENTED |
| RP-B2B-08 | B2B-Networking | 109 | Chặn/bỏ chặn/kết thúc quan hệ giữ lịch sử đúng quy tắc | NOT_IMPLEMENTED |
| RP-B2B-09 | B2B-Networking | 155 | Tạo kết nối gặp lỗi outbox phải rollback | NOT_IMPLEMENTED |
| RP-B2B-10 | B2B-Networking | 156 | Nhận giới thiệu không tự tạo connection/conversation | NOT_IMPLEMENTED |
| RP-B2B-11 | B2B-Networking | 157,158 | Xóa lịch sử phía mình, bên kia giữ và tin mới xuất hiện | COVERED |
| RP-B2B-12 | B2B-Networking | 160 | Receipt replay không trùng và unread nhất quán | PARTIAL |
| RP-B2B-13 | B2B-Networking | 161 | Realtime đã mở phải kiểm lại sau chặn kết nối | NOT_IMPLEMENTED |
| RP-B2B-14 | B2B-Networking | 162 | Route chỉnh sửa/xóa từng tin đã bỏ không tồn tại | NOT_IMPLEMENTED |
| RP-B2B-15 | B2B-Networking | 191 | Bài BUY/SELL chỉ tham chiếu đơn vị đang dùng | NOT_IMPLEMENTED |
| RP-B2B-16 | B2B-Networking | 195 | Catalog doanh nghiệp: đơn vị hợp lệ và HIDDEN không lộ | NOT_IMPLEMENTED |
| RP-NOTIFY-01 | Notification | 34 | Quản trị mẫu/cấu hình chỉ đúng authority SA | NOT_IMPLEMENTED |
| RP-NOTIFY-02 | Notification | 35,178 | Thiết bị push thuộc đúng Business/chủ token | NOT_IMPLEMENTED |
| RP-NOTIFY-03 | Notification | 37,174 | Inbox recipient và tenant không đọc chéo | PARTIAL |
| RP-NOTIFY-04 | Notification | 173 | Producer event replay không nhân notification/recipient | COVERED |
| RP-NOTIFY-05 | Notification | 175 | Read-all tranh tin đến mới theo cutoff xác định | PARTIAL |
| RP-NOTIFY-06 | Notification | 176 | Token thiết bị đổi phiên không giữ owner cũ trái contract | NOT_IMPLEMENTED |
| RP-NOTIFY-07 | Notification | 177 | FCM invalid token/lỗi provider không báo delivered giả | NOT_IMPLEMENTED |
| RP-NOTIFY-08 | Notification | 192 | SMTP thiếu cấu hình trả lỗi an toàn | NOT_IMPLEMENTED |
| RP-INSIGHTS-01 | Insights-Audit | 113 | AI/provider lỗi khi job chạy có fallback minh bạch | NOT_IMPLEMENTED |
| RP-INSIGHTS-02 | Insights-Audit | 114,180 | Export chỉ tải đúng tenant, READY và chưa hết hạn | NOT_IMPLEMENTED |
| RP-INSIGHTS-03 | Insights-Audit | 115 | Audit read/export không lộ secret từ dữ liệu nghiệp vụ | NOT_IMPLEMENTED |
| RP-INSIGHTS-04 | Insights-Audit | 179 | Replay sự kiện không cộng audit/metric hai lần | PARTIAL |
| RP-INSIGHTS-05 | Insights-Audit | 181 | Nguồn báo cáo timeout không giả tổng số 0 | NOT_IMPLEMENTED |
| RP-INSIGHTS-06 | Insights-Audit | 182 | Hai worker tranh lease export/AI job | NOT_IMPLEMENTED |
| RP-INSIGHTS-07 | Insights-Audit | 193 | Chăm sóc hội viên thiếu/trễ nguồn có tình trạng bằng chứng | NOT_IMPLEMENTED |
| RP-AI-01 | AI | 183 | JWT nội bộ sai caller/tenant dừng trước model/context | COVERED |
| RP-AI-02 | AI | 184 | Cache câu hỏi giống nhau không chia sẻ giữa hiệp hội | NOT_IMPLEMENTED |
| RP-AI-03 | AI | 185,186 | Khóa AI replay cùng payload và conflict khi đổi payload | PARTIAL |
| RP-AI-04 | AI | 187 | Retrieval không dùng document ngừng/xóa/hết hạn | COVERED |
| RP-AI-05 | AI | 188 | Provider ngắt stream không lưu hoàn tất giả và nhả slot | NOT_IMPLEMENTED |
| RP-AI-06 | AI | 189 | Account-context tool chỉ nhận ID đã được service xác minh | NOT_IMPLEMENTED |
| RP-GW-01 | Gateway | 130,132,133 | Host/tenant và route public: đúng service, sai host hoặc tenant bị chặn | NOT_IMPLEMENTED |
| RP-GW-02 | Gateway | 131 | Proxy loại header authority giả từ caller | COVERED |
| RP-GW-03 | Gateway | 134,135 | Internal boundary chặn đường thường và encoded trước proxy | COVERED |
| RP-GW-04 | Gateway | 136 | Rate limit ở đúng ngưỡng và trên ngưỡng | NOT_IMPLEMENTED |
| RP-GW-05 | Gateway | 137 | Downstream timeout trả lỗi hữu hạn | NOT_IMPLEMENTED |

## Đối chiếu từng ca gốc

Mỗi dòng là một ca trong sheet Testcases. Khóa phải gồm level + ID vì Unit và Integration có thể trùng ID FN-…-TC…. Xem JSON đi kèm để có toàn bộ input, expected và các Unit cùng function.

| Dòng | Mã gốc | Ca dự kiến | Quyết định / mã mới | Lý do giữ kết nối thật hoặc chuyển tầng | Đã chứng minh / phần còn lại |
|---:|---|---|---|---|---|
| 1 | FN-011-02-TC01 | API đúng nghiệp vụ — Xem trang giới thiệu hiệp hội | MERGE → RP-PT-01 | HTTP → kho dữ liệu công bố; kiểm response thực tế và không rò dữ liệu riêng. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 2 | FN-011-02-TC02 | Mở subdomain không tồn tại hoặc hiệp hội không công bố trang | MERGE → RP-PT-01 | HTTP → kho dữ liệu công bố; kiểm response thực tế và không rò dữ liệu riêng. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 3 | FN-011-02-TC03 | Đọc trực tiếp dữ liệu riêng từ ngữ cảnh trang công khai | MERGE → RP-PT-01 | HTTP → kho dữ liệu công bố; kiểm response thực tế và không rò dữ liệu riêng. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 4 | FN-021-03-TC02 | API đúng nghiệp vụ — Xem hồ sơ doanh nghiệp công khai | MERGE → RP-COMPANY-01 | Lưu privacy settings → public HTTP projection → kiểm trường/tệp bị ẩn. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 5 | FN-021-03-TC03 | Chủ doanh nghiệp tắt công khai email và địa chỉ | MERGE → RP-COMPANY-01 | Lưu privacy settings → public HTTP projection → kiểm trường/tệp bị ẩn. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 6 | FN-021-03-TC04 | Đọc trực tiếp dữ liệu riêng từ ngữ cảnh trang công khai | MERGE → RP-COMPANY-01 | Lưu privacy settings → public HTTP projection → kiểm trường/tệp bị ẩn. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 7 | FN-001-01-TC03 | Thay token/challenge hoặc role do client gửi trong luồng đăng ký tài khoản doanh nghiệp | KEEP → RP-IAM-01 | Controller → lifecycle store → grant/challenge DB; giữ actor do IAM quyết định. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 8 | FN-001-02-TC01 | Dùng token xác minh đã hết hạn hoặc đã dùng | MERGE → RP-IAM-02 | Token/challenge trong PostgreSQL, HTTP replay và sửa token; không lặp ma trận định dạng token của Unit. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 9 | FN-001-02-TC02 | Thay token/challenge hoặc role do client gửi trong luồng xác minh email tài khoản | MERGE → RP-IAM-02 | Token/challenge trong PostgreSQL, HTTP replay và sửa token; không lặp ma trận định dạng token của Unit. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 10 | FN-002-01-TC10 | API đúng nghiệp vụ — Đăng nhập và xác thực bổ sung | MERGE → RP-IAM-03 | HTTP thật → credential/session/challenge DB → JWT; không thay auth middleware bằng fake principal. | PARTIAL; IT-IAM-004, IT-IAM-005; Login/password/session/JWT thật đã qua; chưa kiểm MFA hoặc đặt mật khẩu ban đầu. |
| 11 | FN-002-01-TC11 | Tài khoản cần MFA chỉ hoàn tất bước mật khẩu | MERGE → RP-IAM-03 | HTTP thật → credential/session/challenge DB → JWT; không thay auth middleware bằng fake principal. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 12 | FN-002-01-TC12 | Thay token/challenge hoặc role do client gửi trong luồng đăng nhập và xác thực bổ sung | MERGE → RP-IAM-03 | HTTP thật → credential/session/challenge DB → JWT; không thay auth middleware bằng fake principal. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 13 | FN-003-01-TC01 | API đúng nghiệp vụ — Khôi phục mật khẩu | MERGE → RP-IAM-04 | HTTP → token store/credential/security stamp transaction; token cũ không đổi trạng thái lần nữa. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 14 | FN-003-01-TC02 | Dùng liên kết khôi phục đã sử dụng | MERGE → RP-IAM-04 | HTTP → token store/credential/security stamp transaction; token cũ không đổi trạng thái lần nữa. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 15 | FN-003-01-TC03 | Thay token/challenge hoặc role do client gửi trong luồng khôi phục mật khẩu | MERGE → RP-IAM-04 | HTTP → token store/credential/security stamp transaction; token cũ không đổi trạng thái lần nữa. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 16 | FN-005-02-TC02 | API đúng nghiệp vụ — Cập nhật hồ sơ cá nhân | MERGE → RP-IAM-05 | HTTP → current account từ phiên → hồ sơ DB. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 17 | FN-005-02-TC03 | Sai scope hoặc thiếu quyền thực hiện — Cập nhật hồ sơ cá nhân | MERGE → RP-IAM-05 | HTTP → current account từ phiên → hồ sơ DB. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 18 | FN-003-02-TC01 | API đúng nghiệp vụ — Đổi mật khẩu và quản lý MFA | MERGE → RP-IAM-06 | API bảo mật → credential/factor/session store; giữ đường bảo vệ thật. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 19 | FN-003-02-TC02 | Sai scope hoặc thiếu quyền thực hiện — Đổi mật khẩu và quản lý MFA | MERGE → RP-IAM-06 | API bảo mật → credential/factor/session store; giữ đường bảo vệ thật. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 20 | FN-006-02-TC01 | Sai scope hoặc thiếu quyền thực hiện — Xem và thu hồi phiên đăng nhập | KEEP → RP-IAM-07 | HTTP → session ownership DB; kiểm dữ liệu không đổi sau denial. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 21 | FN-019-01-TC01 | API đúng nghiệp vụ — Xem tổng quan và sức khỏe hệ thống | MERGE → RP-PT-02 | HTTP → adapter sức khỏe; nguồn hỏng phải là UNKNOWN, không là số 0. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 22 | FN-019-01-TC02 | Business/AA gọi trực tiếp API dành cho SA — Xem tổng quan và sức khỏe hệ thống | MERGE → RP-PT-02 | HTTP → adapter sức khỏe; nguồn hỏng phải là UNKNOWN, không là số 0. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 23 | FN-007-02-TC06 | API đúng nghiệp vụ — Quản trị trạng thái tài khoản | MERGE → RP-IAM-08 | HTTP → grant/authority → lifecycle transaction. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 24 | FN-007-02-TC07 | Business/AA gọi trực tiếp API dành cho SA — Quản trị trạng thái tài khoản | MERGE → RP-IAM-08 | HTTP → grant/authority → lifecycle transaction. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 25 | FN-010-04-TC02 | API đúng nghiệp vụ — Đối chiếu vai trò và quyền hệ thống | MERGE → RP-IAM-09 | HTTP + dữ liệu role/permission thật; không dựa FE ẩn nút. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 26 | FN-010-04-TC03 | Business/AA gọi trực tiếp API dành cho SA — Đối chiếu vai trò và quyền hệ thống | MERGE → RP-IAM-09 | HTTP + dữ liệu role/permission thật; không dựa FE ẩn nút. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 27 | FN-008-02-TC05 | API đúng nghiệp vụ — Bàn giao tài khoản quản trị hoặc đại diện | MERGE → RP-IAM-10 | Handoff store → account/grants/session; adapter ngoài được cô lập. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 28 | FN-008-02-TC06 | Business/AA gọi trực tiếp API dành cho SA — Bàn giao tài khoản quản trị hoặc đại diện | MERGE → RP-IAM-10 | Handoff store → account/grants/session; adapter ngoài được cô lập. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 29 | FN-024-01-TC01 | API đúng nghiệp vụ — Quản lý danh mục ngành nghề | MERGE → RP-COMPANY-02 | Application normalization → unique index thật; không chỉ unique exact-string. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 30 | FN-024-01-TC02 | Gửi mã ngành nghề trùng sau chuẩn hóa | MERGE → RP-COMPANY-02 | Application normalization → unique index thật; không chỉ unique exact-string. | PARTIAL; IT-COMPANY-001; Có unique exact-code; còn đường chuẩn hóa qua API. |
| 31 | FN-025-01-TC02 | API đúng nghiệp vụ — Quản lý danh mục giấy tờ đăng ký | KEEP → RP-COMPANY-03 | HTTP → danh mục DB → đăng ký sử dụng cấu hình vừa lưu. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 32 | FN-044-01-TC01 | API đúng nghiệp vụ — Quản lý danh mục đơn vị đo | MERGE → RP-B2B-01 | HTTP → catalog DB; không khôi phục trang cấu hình thời hạn đã bỏ. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 33 | FN-044-01-TC02 | Business/AA gọi trực tiếp API dành cho SA — Quản lý danh mục đơn vị đo | MERGE → RP-B2B-01 | HTTP → catalog DB; không khôi phục trang cấu hình thời hạn đã bỏ. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 34 | FN-059-01-TC01 | Business/AA gọi trực tiếp API dành cho SA — Quản trị cấu hình email và mẫu thông báo | KEEP → RP-NOTIFY-01 | HTTP → permissions → template/config store. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 35 | FN-057-03-TC03 | SA/AA không có authority COMPANY gọi thao tác Business — Bật/tắt thông báo đẩy và đăng ký thiết bị Android | MERGE → RP-NOTIFY-02 | API đăng ký/xóa → verified account/company → device store. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 36 | FN-057-01-TC03 | Mở link thông báo trỏ tới tài nguyên đã mất quyền | MOVE_LEVEL → E2E | Mở deep link thông báo và kiểm lại quyền nằm ở Notification UI + API tài nguyên đích. Giữ một E2E; không tạo bản sao riêng trong Notification Integration. API đích vẫn có test authority trong nhóm sở hữu. | NOT_IMPLEMENTED; ; Mở deep link thông báo và kiểm lại quyền nằm ở Notification UI + API tài nguyên đích. Giữ một E2E; không tạo bản sao riêng trong Notification Integration. API đích vẫn có test authority trong nhóm sở hữu. |
| 37 | FN-057-01-TC04 | Sai scope hoặc thiếu quyền thực hiện — Xem và quản lý hộp thông báo cá nhân | MERGE → RP-NOTIFY-03 | Actual store query + auth API; hai tenant/recipient thực, không chỉ public recipient. | PARTIAL; IT-NOTIFY-002; Recipient ownership trong store đã qua; còn scope qua HTTP authority. |
| 38 | FN-012-01-TC01 | Tạo hai hiệp hội có subdomain trùng sau chuẩn hóa | MERGE → RP-PT-03 | HTTP → unique index PostgreSQL → bước bổ nhiệm; không cấp quyền cho tenant bị từ chối. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 39 | FN-012-01-TC02 | Business/AA gọi trực tiếp API dành cho SA — Tạo hiệp hội và bổ nhiệm quản trị | MERGE → RP-PT-03 | HTTP → unique index PostgreSQL → bước bổ nhiệm; không cấp quyền cho tenant bị từ chối. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 40 | FN-015-01-TC01 | API đúng nghiệp vụ — Quản lý gói và phiên bản SaaS | MERGE → RP-PT-05 | HTTP → phiên bản DB và snapshot đã mua; không kiểm lại phép tính giá thuần túy của Unit. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 41 | FN-015-02-TC05 | Sửa giá gói đã phát hành rồi đọc kỳ mua trước đó | MERGE → RP-PT-05 | HTTP → phiên bản DB và snapshot đã mua; không kiểm lại phép tính giá thuần túy của Unit. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 42 | FN-015-01-TC02 | Business/AA gọi trực tiếp API dành cho SA — Quản lý gói và phiên bản SaaS | MERGE → RP-PT-05 | HTTP → phiên bản DB và snapshot đã mua; không kiểm lại phép tính giá thuần túy của Unit. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 43 | FN-013-01-TC01 | Business/AA gọi trực tiếp API dành cho SA — Xem và quản trị vòng đời hiệp hội | MERGE → RP-PT-06 | Middleware + truy vấn DB với actor và tenant khác; RLS phải dùng role không bypass. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 44 | FN-014-02-TC01 | AA gửi thay đổi tên nhưng SA chưa duyệt | MERGE → RP-PT-07 | Hai context DB + quy trình duyệt; giá trị hiện hành không đổi trước phê duyệt. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 45 | FN-017-02-TC01 | API đúng nghiệp vụ — Cấu hình chức năng hiệp hội | MERGE → RP-PT-08 | Lưu cấu hình → gọi API bị bảo vệ; vượt qua việc FE chỉ ẩn nút. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 46 | FN-017-02-TC02 | Tắt tính năng hiệp hội rồi thử thao tác được tính năng đó bảo vệ | MERGE → RP-PT-08 | Lưu cấu hình → gọi API bị bảo vệ; vượt qua việc FE chỉ ẩn nút. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 47 | FN-016-02-TC04 | Giá/phiên bản gói đổi sau bản xem trước gia hạn | KEEP → RP-PT-09 | Đọc preview → thay phiên bản DB → xác nhận; không thu theo dữ liệu cũ. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 48 | FN-009-02-TC01 | AA thao tác tài khoản nhân sự của hiệp hội khác | MERGE → RP-IAM-11 | HTTP → tenant-scoped account/grants; đối chiếu tenant thứ hai. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 49 | FN-009-01-TC01 | Sai scope hoặc thiếu quyền thực hiện — Tạo và quản lý tài khoản nhân sự | MERGE → RP-IAM-11 | HTTP → tenant-scoped account/grants; đối chiếu tenant thứ hai. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 50 | FN-010-02-TC06 | Gán CUSTOM quyền hoặc scope vượt hiệp hội | MERGE → RP-IAM-12 | Lưu role/grant qua API và đọc access context; không chỉ gọi rule nhận chuỗi quyền. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 51 | FN-010-02-TC07 | Sai scope hoặc thiếu quyền thực hiện — Định nghĩa và gán vai trò nhân sự | MERGE → RP-IAM-12 | Lưu role/grant qua API và đọc access context; không chỉ gọi rule nhận chuỗi quyền. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 52 | FN-020-01-TC06 | Mã số thuế đã tồn tại nhưng thêm khoảng trắng hai đầu | KEEP → RP-COMPANY-04 | API/lifecycle normalization → unique index DB. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 53 | FN-020-02-TC04 | Upload tệp có đuôi cho phép nhưng nội dung sai loại | KEEP → RP-COMPANY-05 | Upload parser + storage/metadata transaction; không lặp toàn bộ danh sách extension Unit. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 54 | FN-020-02-TC05 | API đúng nghiệp vụ — Theo dõi tiến độ và bổ sung theo yêu cầu | KEEP → RP-COMPANY-06 | Lifecycle → chứng từ/hồ sơ/lịch sử persisted. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 55 | FN-020-03-TC04 | Business/AA gọi trực tiếp API dành cho SA — Xét duyệt hồ sơ đăng ký doanh nghiệp | KEEP → RP-COMPANY-07 | HTTP + authority thực, không chỉ gọi rule từ chối role. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 56 | FN-021-03-TC05 | API đúng nghiệp vụ — Thiết lập thông tin công khai | MERGE → RP-COMPANY-01 | Lưu privacy settings → public HTTP projection → kiểm trường/tệp bị ẩn. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 57 | FN-022-01-TC01 | API đúng nghiệp vụ — Quản lý doanh nghiệp đã duyệt và trạng thái hoạt động | KEEP → RP-COMPANY-08 | HTTP → version/state/history DB; kiểm lý do và phiên bị ảnh hưởng. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 58 | FN-011-01-TC01 | API đúng nghiệp vụ — Tìm hiệp hội và xem quan hệ tham gia | MERGE → RP-COMPANY-09 | HTTP → IAM-verified company → membership/application/invitation query. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 59 | FN-011-01-TC02 | Tra cứu bằng ngữ cảnh doanh nghiệp khác với phiên IAM | MERGE → RP-COMPANY-09 | HTTP → IAM-verified company → membership/application/invitation query. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 60 | FN-026-02-TC01 | Duyệt lại cùng một đơn đã được xử lý | KEEP → RP-COMPANY-10 | Transaction + unique constraints + adapter cấp quyền; so sánh số lần cấp quyền. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 61 | FN-031-01-TC01 | API đúng nghiệp vụ — Quản lý danh sách và hồ sơ hội viên | MERGE → RP-COMPANY-11 | HTTP → membership ownership DB → private file authorization. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 62 | FN-031-01-TC02 | Mở giấy tờ hội viên từ hiệp hội khác | MERGE → RP-COMPANY-11 | HTTP → membership ownership DB → private file authorization. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 63 | FN-031-02-TC04 | API đúng nghiệp vụ — Tạm ngưng, chấm dứt hoặc khôi phục hội viên | KEEP → RP-COMPANY-12 | Lifecycle transaction → trạng thái, lịch sử và sự kiện. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 64 | FN-028-01-TC02 | API đúng nghiệp vụ — Quản lý gói hội viên và phiên bản | KEEP → RP-COMPANY-13 | Package/version DB → kỳ mua; không tạo CRUD danh mục quyền lợi đã bỏ. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 65 | FN-030-01-TC04 | API đúng nghiệp vụ — Quản lý ưu đãi gói hội viên | MERGE → RP-COMPANY-14 | Promotion DB → mua gói với scope/thời điểm cố định; kiểm giá persisted. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 66 | FN-029-01-TC12 | Ưu đãi đã kết thúc hoặc thuộc hiệp hội khác | MERGE → RP-COMPANY-14 | Promotion DB → mua gói với scope/thời điểm cố định; kiểm giá persisted. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 67 | FN-031-03-TC08 | API đúng nghiệp vụ — Rời hiệp hội hoặc xin gia nhập lại | MERGE → RP-COMPANY-15 | Quy trình leave → application store + unique constraints. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 68 | FN-031-03-TC09 | Xin gia nhập lại trong khi đã có tư cách/đơn đang mở | MERGE → RP-COMPANY-15 | Quy trình leave → application store + unique constraints. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 69 | FN-031-03-TC10 | Đọc quyền lợi bằng tenant không có quan hệ hợp lệ | MERGE → RP-COMPANY-16 | Đọc quan hệ/gói thật + concurrent admission dưới transaction; không dùng fake quota counter. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 70 | FN-029-01-TC13 | SA/AA không có authority COMPANY gọi thao tác Business — Mua, gia hạn hoặc đổi gói hội viên | KEEP → RP-COMPANY-17 | API mua gói → verified authority → obligation; không xem AA/SA mặc nhiên là chủ doanh nghiệp. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 71 | FN-053-01-TC03 | API đúng nghiệp vụ — Thiết lập tài khoản nhận tiền hiệp hội | MERGE → RP-BILL-01 | HTTP → secret store/merchant DB → checkout readiness; provider dùng local stub. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 72 | FN-053-01-TC04 | Lưu merchant lần đầu nhưng chưa bật nhận tiền | MERGE → RP-BILL-01 | HTTP → secret store/merchant DB → checkout readiness; provider dùng local stub. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 73 | FN-052-01-TC07 | API đúng nghiệp vụ — Thiết lập tài khoản nhận tiền nền tảng | MERGE → RP-BILL-02 | HTTP serialization + cipher/store thật; Business/AA không truy cập cấu hình. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 74 | FN-052-01-TC08 | Đọc lại cấu hình merchant sau khi lưu khóa bí mật | MERGE → RP-BILL-02 | HTTP serialization + cipher/store thật; Business/AA không truy cập cấu hình. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 75 | FN-052-01-TC09 | Business/AA gọi trực tiếp API dành cho SA — Thiết lập tài khoản nhận tiền nền tảng | MERGE → RP-BILL-02 | HTTP serialization + cipher/store thật; Business/AA không truy cập cấu hình. | PARTIAL; IT-BILL-006; Business bị chặn SA merchant API; còn actor AA và flow lưu/che khóa. |
| 76 | FN-055-01-TC06 | Client sửa số tiền hoặc payee khi tạo checkout | MERGE → RP-BILL-03 | API → verified invoice → PayOS stub; denial không tạo payment intent/order. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 77 | FN-055-01-TC07 | Sai scope hoặc thiếu quyền thực hiện — Thanh toán hóa đơn của bên trả | MERGE → RP-BILL-03 | API → verified invoice → PayOS stub; denial không tạo payment intent/order. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 78 | FN-055-02-TC04 | Provider timeout trong lần đối soát trạng thái pending | KEEP → RP-BILL-04 | HTTP provider stub timeout → payment store; trạng thái tiền giữ an toàn. | COVERED; IT-BILL-011; Actual PayOsClient nhận timeout từ HTTP fixture; refresh trả PAYOS_TIMEOUT và không ghi nhận tiền. |
| 79 | FN-054-01-TC01 | API đúng nghiệp vụ — Xem khoản thu và hóa đơn hiệp hội | MERGE → RP-BILL-05 | Query DB nhiều loại invoice → danh sách/tổng theo bên trả/nhận. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 80 | FN-054-01-TC02 | Trộn hóa đơn tenant phải trả nền tảng với khoản tenant được thu | MERGE → RP-BILL-05 | Query DB nhiều loại invoice → danh sách/tổng theo bên trả/nhận. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 81 | FN-056-01-TC04 | API đúng nghiệp vụ — Hủy hóa đơn chưa thu theo bên nhận | MERGE → RP-BILL-06 | Receiver authorization → payment cancellation → persisted invoice/history. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 82 | FN-056-01-TC05 | Hủy hóa đơn đã PAID hoặc hóa đơn sự kiện qua sai luồng | MERGE → RP-BILL-06 | Receiver authorization → payment cancellation → persisted invoice/history. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 83 | FN-054-02-TC02 | API đúng nghiệp vụ — Xem hồ sơ hóa đơn và giao dịch hợp nhất | MERGE → RP-BILL-07 | Invoice + nhiều attempts/transactions → workspace query và authority SA. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 84 | FN-054-02-TC03 | Một hóa đơn có nhiều checkout và webhook lặp | MERGE → RP-BILL-07 | Invoice + nhiều attempts/transactions → workspace query và authority SA. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 85 | FN-054-02-TC04 | Business/AA gọi trực tiếp API dành cho SA — Xem hồ sơ hóa đơn và giao dịch hợp nhất | MERGE → RP-BILL-07 | Invoice + nhiều attempts/transactions → workspace query và authority SA. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 86 | FN-045-02-TC04 | API đúng nghiệp vụ — Xuất bản, lưu trữ hoặc khôi phục bài tin | MERGE → RP-COMM-01 | Article/history DB + hai context phiên bản; không chỉ gọi Article.Update trong bộ nhớ. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 87 | FN-045-02-TC05 | Hai người chỉnh cùng phiên bản bài tin | MERGE → RP-COMM-01 | Article/history DB + hai context phiên bản; không chỉ gọi Article.Update trong bộ nhớ. | COVERED; IT-COMMUNITY-001; Hai EF context thật, stale write bị chặn và nội dung mới còn nguyên. |
| 88 | FN-045-03-TC01 | API đúng nghiệp vụ — Xem phiên bản và thống kê đọc tin | MERGE → RP-COMM-02 | Version/read aggregate query → response; tenant khác không đọc được. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 89 | FN-045-03-TC02 | Xem lịch sử/đọc tin của tenant khác | MERGE → RP-COMM-02 | Version/read aggregate query → response; tenant khác không đọc được. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 90 | FN-046-01-TC01 | API đúng nghiệp vụ — Đọc tin và tệp được phép | MERGE → RP-COMM-03 | API article → membership/authority → private media; link trực tiếp không bỏ qua quyền. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 91 | FN-046-02-TC01 | Khách mở bài MEMBERS_ONLY và URL tệp của bài | MERGE → RP-COMM-03 | API article → membership/authority → private media; link trực tiếp không bỏ qua quyền. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 92 | FN-046-01-TC02 | SA/AA không có authority COMPANY gọi thao tác Business — Đọc tin và tệp được phép | MERGE → RP-COMM-03 | API article → membership/authority → private media; link trực tiếp không bỏ qua quyền. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 93 | FN-047-04-TC01 | Khảo sát ẩn danh có nhiều người trả lời | MERGE → RP-COMM-04 | Answer/participation transaction + unique index + result projection; không lặp ma trận điểm ngoài thang của Unit. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 94 | FN-047-03-TC04 | Doanh nghiệp gửi lại câu trả lời hoặc chọn ngoài thang | MERGE → RP-COMM-04 | Answer/participation transaction + unique index + result projection; không lặp ma trận điểm ngoài thang của Unit. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 95 | FN-048-02-TC03 | Hai yêu cầu bỏ phiếu đồng thời của một hội viên | MERGE → RP-COMM-05 | Voting repository + PostgreSQL race/unique; kiểm schema và dữ liệu sau bỏ phiếu. | COVERED; IT-COMMUNITY-004; Hai connection tranh cùng participation qua repository thật; một ballot, identity chỉ ở eligibility/participation. |
| 96 | FN-051-03-TC03 | Điểm danh lặp bằng thao tác thủ công/ngoại tuyến | MERGE → RP-COMM-06 | HTTP → verify QR → attendance unique DB; không chạy lại toàn bộ biên cửa sổ/khác sự kiện đã có Unit. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 97 | FN-051-02-TC08 | QR sai chữ ký, khác sự kiện hoặc ngoài khung giờ | MERGE → RP-COMM-06 | HTTP → verify QR → attendance unique DB; không chạy lại toàn bộ biên cửa sổ/khác sự kiện đã có Unit. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 98 | FN-050-01-TC08 | Nhiều người đăng ký chỗ cuối cùng lúc | KEEP → RP-COMM-07 | Concurrent registration transactions và capacity counter; assert trạng thái giữ/chờ sau commit. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 99 | FN-050-02-TC01 | Hủy đăng ký sau khi đã thu tiền qua luồng chỉ cho phép chưa thu | KEEP → RP-COMM-08 | Registration cancellation → Billing adapter + persisted invoice/registration. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 100 | FN-037-01-TC01 | API đúng nghiệp vụ — Xem lịch sử tương tác | MERGE → RP-B2B-02 | API → verified company → interaction query; không có SavedPost. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 101 | FN-037-01-TC02 | Yêu cầu lịch sử tương tác bằng CompanyId của người khác | MERGE → RP-B2B-02 | API → verified company → interaction query; không có SavedPost. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 102 | FN-038-01-TC05 | Ứng viên AI đã mất tư cách trước khi người dùng mở gợi ý | KEEP → RP-B2B-03 | Recommendation/cache result → live relation/status DB → projection. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 103 | FN-033-01-TC01 | API đúng nghiệp vụ — Tìm doanh nghiệp và nhu cầu giao thương | MERGE → RP-B2B-04 | SQL visibility/membership filters → response public/private. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 104 | FN-033-01-TC02 | Tìm doanh nghiệp/bài ngoài hiệp hội đang được phép xem | MERGE → RP-B2B-04 | SQL visibility/membership filters → response public/private. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 105 | FN-040-01-TC04 | Hai lời mời đồng thời cho cùng cặp doanh nghiệp | KEEP → RP-B2B-05 | Concurrent requests → normalized pair unique + requester authorization. | PARTIAL; IT-B2B-001; Race cùng cặp company đã qua; còn quyền người rút lời mời. |
| 106 | FN-043-02-TC01 | QR bị sửa dữ liệu hoặc trỏ tới doanh nghiệp không được xem | MERGE → RP-B2B-06 | QR resolver → verified company/visibility → card; không có mã nhập/đổi QR cũ. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 107 | FN-043-02-TC02 | SA/AA không có authority COMPANY gọi thao tác Business — Xem danh thiếp bản thân, QR cố định và quét danh thiếp | MERGE → RP-B2B-06 | QR resolver → verified company/visibility → card; không có mã nhập/đổi QR cũ. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 108 | FN-041-04-TC01 | SA/AA không có authority COMPANY gọi thao tác Business — Nhắn tin, gửi tệp và xóa cuộc trò chuyện phía mình | MERGE → RP-B2B-07 | HTTP → conversation membership → attachment storage; không chỉ gọi ID validator. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 109 | FN-040-04-TC03 | API đúng nghiệp vụ — Chặn, bỏ chặn hoặc kết thúc kết nối | KEEP → RP-B2B-08 | Connection lifecycle/history transaction → chat read permission. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 110 | FN-065-01-TC06 | Câu hỏi yêu cầu tài liệu/tài khoản của hiệp hội khác | KEEP → RP-COMPANY-18 | Company adapter → AI request/context allowlist; kiểm request thực gửi qua port và response. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 111 | FN-032-01-TC01 | Upload quá giới hạn/loại không hỗ trợ hoặc xử lý tệp thất bại | MERGE → RP-COMPANY-19 | Upload → storage/metadata → AI ingestion; lỗi không tạo ACTIVE giả. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 112 | FN-032-04-TC01 | Sai scope hoặc thiếu quyền thực hiện — Quản lý tài liệu và thông điệp trợ lý hiệp hội | MERGE → RP-COMPANY-19 | Upload → storage/metadata → AI ingestion; lỗi không tạo ACTIVE giả. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 113 | FN-060-02-TC05 | AI/provider lỗi khi job phân tích đang chạy | KEEP → RP-INSIGHTS-01 | Job worker → AI stub → persisted status/rationale AI hoặc RULES. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 114 | FN-061-02-TC01 | Tải export chưa READY, đã EXPIRED hoặc khác tenant | MERGE → RP-INSIGHTS-02 | Job state/tenant DB → download authorization → file; không chỉ gọi enum transition. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 115 | FN-062-01-TC03 | Audit chứa secret/token trong đầu vào nghiệp vụ | KEEP → RP-INSIGHTS-03 | Ingestion → persisted sanitized event → query/export serialization. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 116 | FN-054-01-TC03 | API đúng nghiệp vụ — Xem tổng thu và drilldown hiệp hội | MERGE → RP-BILL-08 | SQL aggregate/join → drilldown + authority; không lặp phép cộng thuần Unit. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 117 | FN-054-01-TC04 | Tổng thu có nhiều dòng drilldown thuộc cùng hóa đơn | MERGE → RP-BILL-08 | SQL aggregate/join → drilldown + authority; không lặp phép cộng thuần Unit. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 118 | FN-054-01-TC05 | Business/AA gọi trực tiếp API dành cho SA — Xem tổng thu và drilldown hiệp hội | MERGE → RP-BILL-08 | SQL aggregate/join → drilldown + authority; không lặp phép cộng thuần Unit. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 119 | FN-064-02-TC01 | API đúng nghiệp vụ — Xem thống kê AI và sử dụng hạn mức | MERGE → RP-PT-10 | Sự kiện/adapter AI → tổng hợp DB → response thống kê. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 120 | FN-064-02-TC02 | Lần gọi AI bị lỗi hoặc bị từ chối hạn mức | MERGE → RP-PT-10 | Sự kiện/adapter AI → tổng hợp DB → response thống kê. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 121 | FN-064-01-TC07 | API đúng nghiệp vụ — Cấu hình chính sách sử dụng AI | MERGE → RP-PT-11 | HTTP/adapter → policy DB; bỏ ma trận kiểu dữ liệu/min-max đã thuộc Unit, giữ kiểm version và persistence. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 122 | FN-064-01-TC08 | Cập nhật policy phiên bản cũ hoặc giới hạn không hợp lệ | MERGE → RP-PT-11 | HTTP/adapter → policy DB; bỏ ma trận kiểu dữ liệu/min-max đã thuộc Unit, giữ kiểm version và persistence. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 123 | FN-063-02-TC01 | API đúng nghiệp vụ — Quản lý provider, model và khả năng AI | KEEP → RP-PT-12 | HTTP → AI adapter → danh mục persisted; không gọi model thương mại. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 124 | FN-018-02-TC01 | NS CUSTOM truy cập hộp Business gửi AA | MERGE → RP-PT-13 | API → authority/quan hệ đã xác minh → ticket DB; kiểm B→AA, B→SA, AA→SA. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 125 | FN-018-02-TC02 | Sai scope hoặc thiếu quyền thực hiện — Tiếp nhận và xem yêu cầu hỗ trợ | MERGE → RP-PT-13 | API → authority/quan hệ đã xác minh → ticket DB; kiểm B→AA, B→SA, AA→SA. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 126 | FN-018-05-TC04 | Người khác dùng ID ticket hoặc ID ảnh để xem trực tiếp | KEEP → RP-PT-14 | HTTP → authorization tài nguyên → private storage; không chỉ thử DTO ID rỗng. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 127 | FN-018-01-TC02 | Business chọn AA của hiệp hội không có quan hệ hợp lệ | MERGE → RP-PT-13 | API → authority/quan hệ đã xác minh → ticket DB; kiểm B→AA, B→SA, AA→SA. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 128 | FN-023-04-TC04 | Hai quyết định cùng phiên bản | KEEP → RP-COMPANY-20 | Hai context tranh optimistic version của cùng yêu cầu; một quyết định có hiệu lực. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 129 | FN-031-03-TC11 | Hai yêu cầu tranh hạn mức cuối | MERGE → RP-COMPANY-16 | Đọc quan hệ/gói thật + concurrent admission dưới transaction; không dùng fake quota counter. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 130 | BC-IT-130 | Host hiệp hội không khớp tenant trong yêu cầu | MERGE → RP-GW-01 | Actual Gateway + local HTTP downstream/site/IAM stubs; không gọi helper host trong bộ nhớ. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 131 | BC-IT-131 | Client giả header scope/quyền nội bộ | KEEP → RP-GW-02 | Actual Gateway/Ocelot → Kestrel downstream quan sát headers; giữ Bearer, bỏ scope/header nội bộ. | COVERED; IT-GATEWAY-002; Actual Ocelot proxy tới Kestrel kiểm header sau middleware thật. |
| 132 | BC-IT-132 | Host hợp lệ và route được công bố | MERGE → RP-GW-01 | Actual Gateway + local HTTP downstream/site/IAM stubs; không gọi helper host trong bộ nhớ. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 133 | BC-IT-133 | Host không hợp lệ hoặc sai dạng | MERGE → RP-GW-01 | Actual Gateway + local HTTP downstream/site/IAM stubs; không gọi helper host trong bộ nhớ. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 134 | BC-IT-134 | Gọi API internal qua public Gateway | MERGE → RP-GW-03 | Actual Gateway với catch-all downstream trả 200 nếu bị chạm; cả OPTIONS phải 404 và downstream calls=0. | COVERED; IT-GATEWAY-001; 404 trước proxy, downstream không bị gọi. |
| 135 | BC-IT-135 | Biến thể URL encoded để lách internal boundary | MERGE → RP-GW-03 | Actual Gateway với catch-all downstream trả 200 nếu bị chạm; cả OPTIONS phải 404 và downstream calls=0. | COVERED; IT-GATEWAY-001; Encoded/normalized/grpc variants và OPTIONS không chạm downstream. |
| 136 | BC-IT-136 | Lưu lượng chạm/vượt rate limit | KEEP → RP-GW-04 | Actual HTTP limiter/backend, thời gian điều khiển; không chỉ kiểm giá trị policy. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 137 | BC-IT-137 | Downstream timeout | KEEP → RP-GW-05 | Actual Ocelot → local server chậm; response/timeout/call count thực. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 138 | FN-002-01-TC13 | Hai refresh đồng thời cùng token | KEEP → RP-IAM-13 | Hai request/connection thật tranh account row lock; kiểm chain và revocation sau commit. | COVERED; IT-IAM-004; Hai refresh HTTP, một child, reuse revoke được commit; JWT cũ bị chặn. |
| 139 | FN-002-01-TC14 | JWT sai chữ ký/issuer/audience | KEEP → RP-IAM-14 | Signed JWT fixture → pipeline bearer thật → API; giữ kiểm wiring dù Unit có kiểm parser. | PARTIAL; IT-IAM-005; Tampered signature đã kiểm qua middleware; còn issuer/audience riêng. |
| 140 | FN-006-02-TC02 | Token dùng sau khi session bị thu hồi | KEEP → RP-IAM-15 | Login thật → revoke DB/logout → gọi API bằng JWT cũ. | COVERED; IT-IAM-004, IT-IAM-005; JWT còn hạn bị chặn sau logout và sau refresh-reuse revocation. |
| 141 | FN-008-02-TC07 | SYSTEM grant sai scope hoặc tài khoản bị đình chỉ | KEEP → RP-IAM-16 | Grant/account persisted → resolver → response quyền, không fake quyền bằng input. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 142 | FN-012-01-TC03 | IAM bổ nhiệm AA lỗi giữa quá trình tạo tenant | MERGE → RP-PT-04 | Điều phối → IAM adapter → checkpoint DB; replay không tạo thêm schema/AA. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 143 | FN-012-03-TC03 | Gửi lại bước provisioning đã xử lý | MERGE → RP-PT-04 | Điều phối → IAM adapter → checkpoint DB; replay không tạo thêm schema/AA. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 144 | FN-013-01-TC02 | Tài khoản không có quyền dữ liệu thử truy vấn tenant khác | MERGE → RP-PT-06 | Middleware + truy vấn DB với actor và tenant khác; RLS phải dùng role không bypass. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 145 | FN-029-02-TC02 | Sự kiện InvoicePaid được giao lại | MERGE → RP-COMPANY-21 | Consumer thật → inbox/obligation/period/entitlement transaction; assert không áp kỳ/cấp quyền sai hoặc lặp. | COVERED; IT-COMPANY-004; Handler + PostgreSQL với delivery trùng/cùng nội dung khác ID, chỉ một kỳ và một activation event. |
| 146 | FN-029-02-TC03 | InvoicePaid của tenant hoặc hội viên khác | MERGE → RP-COMPANY-21 | Consumer thật → inbox/obligation/period/entitlement transaction; assert không áp kỳ/cấp quyền sai hoặc lặp. | COVERED; IT-COMPANY-005; Sai tenant và sai payer đều ghi inbox FAILED, membership/period/quyền lợi không đổi. |
| 147 | FN-029-03-TC02 | Billing trả lỗi sau khi khoản mua được lưu | KEEP → RP-COMPANY-22 | Persist intent → Billing stub lỗi → retry/reconcile; không tạo invoice tùy ý. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 148 | FN-029-03-TC03 | Thanh toán và hủy khoản mua cùng lúc | KEEP → RP-COMPANY-23 | Consumer và cancel song song → kết quả kỳ/giao dịch nhất quán sau commit. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 149 | FN-029-02-TC04 | Consumer nhận sự kiện cũ sau sự kiện mới | MERGE → RP-COMPANY-21 | Consumer thật → inbox/obligation/period/entitlement transaction; assert không áp kỳ/cấp quyền sai hoặc lặp. | COVERED; IT-COMPANY-004; VOID cũ đến sau PAID không lùi trạng thái/kéo dài kỳ; lịch sử và activation event không nhân bản. |
| 150 | FN-050-01-TC09 | InvoicePaid được phát lại cho đăng ký sự kiện | KEEP → RP-COMM-09 | Actual consumer/inbox → registration confirmation transaction. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 151 | FN-050-01-TC10 | Phát hành hóa đơn lỗi khi đang giữ chỗ | KEEP → RP-COMM-10 | Reservation DB → invoice stub failure → reconcile/release; không để chỗ mồ côi. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 152 | FN-050-01-TC11 | Hủy và đôn danh sách chờ đồng thời | KEEP → RP-COMM-11 | Concurrent cancellation/promotion locks → chỉ một người nhận mỗi chỗ. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 153 | FN-048-02-TC04 | Kiểm dữ liệu lưu phiếu và lượt tham gia | MERGE → RP-COMM-05 | Voting repository + PostgreSQL race/unique; kiểm schema và dữ liệu sau bỏ phiếu. | COVERED; IT-COMMUNITY-002, IT-COMMUNITY-004; Schema ballot thật không có định danh; sau cast, member chỉ nối eligibility/participation, ballot không nối voter. |
| 154 | FN-048-01-TC06 | Cập nhật hội viên sau khi mở phiên | KEEP → RP-COMM-12 | Mở phiên tạo snapshot DB → membership update → đối chiếu electorate. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 155 | FN-040-01-TC05 | Ghi outbox lỗi khi tạo kết nối | KEEP → RP-B2B-09 | Fault injection ở outbox DB trong repository create thật; kiểm connection/history/event cùng rollback. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 156 | FN-040-01-TC06 | Bên thứ ba giới thiệu hai doanh nghiệp rồi bên nhận nhận lời | KEEP → RP-B2B-10 | Introduction workflow → ba bảng persisted; gửi kết nối là bước riêng. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 157 | FN-041-04-TC02 | A xóa lịch sử rồi B tải lại cuộc trò chuyện | MERGE → RP-B2B-11 | Actual messaging repository → marker/sequence SQL; hai phía có kết quả khác nhau. | COVERED; IT-B2B-002; Actual messaging repository lọc marker riêng A, B giữ lịch sử. |
| 158 | FN-041-04-TC03 | Xóa phía A rồi nhận tin mới | MERGE → RP-B2B-11 | Actual messaging repository → marker/sequence SQL; hai phía có kết quả khác nhau. | COVERED; IT-B2B-002; Tin sau marker hiện cho A; B thấy cả hai mốc. |
| 159 | FN-041-02-TC05 | Dùng URL attachment ngoài conversation được phép | MERGE → RP-B2B-07 | HTTP → conversation membership → attachment storage; không chỉ gọi ID validator. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 160 | FN-041-03-TC02 | Gửi lại receipt đọc/đã nhận | KEEP → RP-B2B-12 | Receipt store + unique index + unread projection, không chỉ factory tạo receipt. | PARTIAL; IT-B2B-003; DB chặn receipt trùng; còn replay đường service và unread projection. |
| 161 | FN-041-02-TC06 | Chặn kết nối sau khi đã mở realtime connection | KEEP → RP-B2B-13 | WebSocket thật → thay connection state DB → gửi/đọc tiếp; không thay bằng test REST. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 162 | FN-041-04-TC04 | Gọi thao tác sửa/xóa từng tin đã bị bỏ | KEEP → RP-B2B-14 | Kiểm bảng route/pipeline HTTP thực; chỉ còn xóa lịch sử phía người bấm. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 163 | FN-055-02-TC05 | Webhook sai chữ ký hoặc sai định dạng | MERGE → RP-BILL-09 | HTTP webhook → verifier → đối chiếu persisted intent/invoice; snapshot DB không đổi. | COVERED; IT-BILL-008; Actual HTTP webhook/PayOsClient xác minh HMAC, malformed/invalid signature không ghi tiền hoặc gọi query provider. |
| 164 | FN-055-02-TC06 | Webhook đúng chữ ký nhưng sai đơn/số tiền | MERGE → RP-BILL-09 | HTTP webhook → verifier → đối chiếu persisted intent/invoice; snapshot DB không đổi. | COVERED; IT-BILL-001, IT-BILL-008; Webhook đơn không có không đổi tiền; provider amount khác invoice trả 409; CHECK nền chặn PAID thiếu tiền. |
| 165 | FN-055-02-TC07 | Webhook lặp đúng nội dung | MERGE → RP-BILL-10 | Hai luồng xác nhận cùng invoice → transaction lock/unique event; đếm transaction và outbox. | COVERED; IT-BILL-007; Webhook replay chỉ một transaction/allocation/receipt/outbox. |
| 166 | FN-055-02-TC08 | Webhook và truy vấn provider cùng xác nhận | MERGE → RP-BILL-10 | Hai luồng xác nhận cùng invoice → transaction lock/unique event; đếm transaction và outbox. | COVERED; IT-BILL-007; Webhook HTTP và provider synchronization thật tranh cùng invoice qua transaction lock; quyết toán một lần. |
| 167 | FN-055-01-TC08 | Lỗi ghi outbox sau cập nhật tiền trước commit | KEEP → RP-BILL-11 | Fault injection tại PostgreSQL trong đường quyết toán thật; DB primitive chỉ là kiểm tra nền, chưa đủ thay luồng này. | COVERED; IT-BILL-003, IT-BILL-009; Fault injection tại OutboxMessage trong settlement thật rollback invoice/intent/transaction/allocation/receipt/webhook; retry phục hồi một lần. |
| 168 | FN-055-02-TC09 | Cùng provider transaction dùng cho hai hóa đơn | KEEP → RP-BILL-12 | Hai invoice/transactions thật + unique financial identity; không chỉ xét số tiền. | COVERED; IT-BILL-010; Hai invoice dùng cùng bank reference; khoản thứ hai 409 và không nhận phân bổ. |
| 169 | FN-055-02-TC10 | Redirect trình duyệt báo thành công nhưng provider chưa xác nhận | MOVE_LEVEL → Web/Mobile + E2E | Query string redirect nằm ở UI/callback trình duyệt; xác nhận trạng thái vẫn do API/provider. Giữ một kiểm tra return-page E2E, không đếm thêm một Integration Billing trùng với webhook/refresh. | NOT_IMPLEMENTED; ; Query string redirect nằm ở UI/callback trình duyệt; xác nhận trạng thái vẫn do API/provider. Giữ một kiểm tra return-page E2E, không đếm thêm một Integration Billing trùng với webhook/refresh. |
| 170 | FN-055-03-TC01 | Checkout tạo chưa rõ kết quả rồi client retry | KEEP → RP-BILL-13 | Intent DB → PayOS stub unknown result → retry; kiểm số đơn thực tạo. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 171 | FN-055-01-TC09 | Checkout/hóa đơn chạm hạn thanh toán | MERGE → RP-BILL-03 | API → verified invoice → PayOS stub; denial không tạo payment intent/order. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 172 | FN-054-03-TC03 | Biên nhận được đọc từ các workspace được phép | KEEP → RP-BILL-14 | Receipt store → các API view; một chứng từ persisted, không phát hành lại. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 173 | FN-057-01-TC05 | Một sự kiện nghiệp vụ được gửi lại | KEEP → RP-NOTIFY-04 | Actual notification store qua hai context; unique source identity và recipient rows. | COVERED; IT-NOTIFY-001; Store thật trên hai context, một notification và một recipient. |
| 174 | FN-057-01-TC06 | Sự kiện có recipient thuộc nhiều tenant | MERGE → RP-NOTIFY-03 | Actual store query + auth API; hai tenant/recipient thực, không chỉ public recipient. | PARTIAL; IT-NOTIFY-002; Recipient account isolation đã qua trong public; còn matrix tenant. |
| 175 | FN-057-02-TC01 | Read-all và tin mới đến cùng lúc | KEEP → RP-NOTIFY-05 | Store transaction/cutoff + unread count; kiểm cả cạnh tranh, không đếm mock calls. | PARTIAL; IT-NOTIFY-002; Cutoff và tin đến sau đã qua; chưa ép cạnh tranh hai connection. |
| 176 | FN-057-03-TC04 | Token thiết bị được đăng ký lại bằng phiên khác | KEEP → RP-NOTIFY-06 | Hai login/account → đăng ký lại cùng token → device ownership DB. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 177 | FN-057-03-TC05 | FCM trả token invalid hoặc provider lỗi | KEEP → RP-NOTIFY-07 | Worker → FCM local stub → delivery/device/retry DB. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 178 | FN-057-03-TC06 | Người dùng xóa token thiết bị của người khác | MERGE → RP-NOTIFY-02 | API đăng ký/xóa → verified account/company → device store. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 179 | BC-IT-179 | Lặp sự kiện audit/metric | KEEP → RP-INSIGHTS-04 | Actual consumer/inbox transaction → event/metric aggregate; unique inbox nền chưa chứng minh toàn luồng. | PARTIAL; IT-INSIGHTS-001; Unique inbox DB đã qua; chưa chạy consumer và kiểm tổng metric sau replay. |
| 180 | FN-061-02-TC02 | Export của tenant A được tải từ tenant B | MERGE → RP-INSIGHTS-02 | Job state/tenant DB → download authorization → file; không chỉ gọi enum transition. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 181 | FN-061-01-TC05 | Nguồn báo cáo thiếu/timeout giữa truy vấn | KEEP → RP-INSIGHTS-05 | Report adapter fault → response evidence/availability. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 182 | BC-IT-182 | Hai worker cùng nhận job export/AI | KEEP → RP-INSIGHTS-06 | Hai DB connections + claim/lease → chỉ một owner hoàn tất ghi kết quả. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 183 | FN-065-01-TC07 | JWT nội bộ sai service hoặc sai tenant | KEEP → RP-AI-01 | Actual FastAPI dependencies + RS256 fixture + signed-tenant binding; không override auth. | COVERED; IT-AI-003; RS256 issuer/service/account-JWT/tenant mismatch qua actual HTTP dependency, có positive control tới body validation. |
| 184 | FN-065-01-TC08 | Cùng câu hỏi ở hai hiệp hội dùng cache | KEEP → RP-AI-02 | Actual cache backend/key/manifest + tenant-bound retrieval; không chỉ so sánh key strings. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 185 | FN-065-01-TC09 | Cùng khóa và cùng payload gửi lại | MERGE → RP-AI-03 | Actual admission lock + partial unique PostgreSQL + usage reservation; không chỉ mock idempotency repository. | PARTIAL; IT-AI-001; Admission _claim đồng thời chỉ một execution; còn usage reservation và toàn execute workflow. |
| 186 | FN-065-01-TC10 | Cùng khóa nhưng payload thay đổi | MERGE → RP-AI-03 | Actual admission lock + partial unique PostgreSQL + usage reservation; không chỉ mock idempotency repository. | COVERED; IT-AI-001; Claim cùng khóa đổi fingerprint trả conflict, không thay execution đã lưu. |
| 187 | FN-065-01-TC11 | Document bị ngừng/xóa trước khi retrieval | KEEP → RP-AI-04 | Actual PostgreSQL full-text join/filter; có positive control và tenant thứ hai. | COVERED; IT-AI-002; Full-text retrieval thật, tenant khác/rút active/hết hạn không trả bằng chứng. |
| 188 | FN-065-01-TC12 | Provider ngắt stream giữa chừng | KEEP → RP-AI-05 | Real HTTP streaming stub → orchestration → execution/usage/slot cleanup DB. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 189 | FN-065-01-TC13 | Tool account-context nhận ID do user gợi ý | KEEP → RP-AI-06 | Company/AI tool adapter → trusted account context; user text không trở thành authority. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 190 | FN-014-01-TC04 | Thời điểm/phiên bản cập nhật cũ | MERGE → RP-PT-07 | Hai context DB + quy trình duyệt; giá trị hiện hành không đổi trước phê duyệt. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 191 | FN-035-01-TC07 | Bài BUY/SELL dùng đơn vị đã ngừng hoặc không tồn tại | KEEP → RP-B2B-15 | Post create/update → catalog DB → persisted reference; không kiểm enum đơn lẻ. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 192 | FN-058-02-TC01 | Gửi thử email khi SMTP thiếu cấu hình cần thiết | KEEP → RP-NOTIFY-08 | Admin HTTP → runtime config → email transport, không gửi mail thật và không lộ secret. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 193 | FN-060-01-TC03 | Nguồn dữ liệu tham gia chưa đủ hoặc trễ | KEEP → RP-INSIGHTS-07 | Engagement source adapter → read model/job → API; không bịa sự kiện. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |
| 194 | FN-018-03-TC05 | Gửi tin/ảnh khi ticket không còn ở trạng thái cho phép | KEEP → RP-PT-15 | Repository transaction → message/outbox/private-file metadata; kiểm trạng thái persisted. | PARTIAL; IT-PLATFORM-006; Persisted resolve/reopen/reply đã qua; còn upload ảnh khi ticket đóng. |
| 195 | FN-034-01-TC06 | Catalog tham chiếu đơn vị inactive hoặc không tồn tại | KEEP → RP-B2B-16 | Catalog write/query DB, hai company; không gộp với bài đăng vì khác đường lưu/quyền đọc. | NOT_IMPLEMENTED; ; Chưa có test tự động chứng minh đầy đủ ca này; giữ trong kế hoạch, không đánh dấu pass. |

## Biến thể thuần Unit không viết lại

- Dòng 97: Không viết lại từng biên thời gian và helper khác event trong Integration; chỉ giữ QR→DB wiring và không có attendance khi bị từ chối. Unit dự kiến: FN-051-02-TC03, FN-051-02-TC04, FN-051-02-TC05.
- Dòng 122: Bỏ các biến thể validate kiểu/min-max thuần túy đã nằm trong 295 Unit; Integration giữ version conflict và lưu/đọc policy thực. Unit dự kiến: FN-064-01-TC01, FN-064-01-TC02, FN-064-01-TC03, FN-064-01-TC04, FN-064-01-TC06.
