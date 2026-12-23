# Vòng đời hồ sơ doanh nghiệp

Trang này mô tả hồ sơ đăng ký từ lúc tạo đến lúc được duyệt hoặc bị hủy (phần 1 đến 3), rồi việc đổi thông tin, xác minh lại và đình chỉ doanh nghiệp đã duyệt (phần 4 đến 6). Phần 7 dành cho dev.

## 1. Các trạng thái

```mermaid
flowchart LR
    DRAFT[Bản nháp] -->|Người nộp gửi| SUBMITTED[Đã gửi]
    SUBMITTED -->|SA yêu cầu bổ sung| NEED[Cần bổ sung]
    NEED -->|Người nộp gửi lại| SUBMITTED
    SUBMITTED -->|SA duyệt| APPROVED[Đã duyệt]
    DRAFT -->|Hủy| CANCELLED[Đã hủy]
    SUBMITTED -->|Hủy| CANCELLED
    NEED -->|Hủy| CANCELLED
```

- `APPROVED` không hủy được. Muốn ngừng một doanh nghiệp đã duyệt thì dùng đình chỉ.
- `CANCELLED` là trạng thái cuối: chỉ xem lại, không sửa, không gửi lại, không duyệt.
- Mỗi tài khoản chỉ có một hồ sơ chưa hủy.
- Sau khi hủy, tài khoản và mã số thuế dùng lại được ngay. Hồ sơ cũ, giấy tờ và lịch sử vẫn còn.
- Bản nháp không tự hết hạn, và không giữ mã số thuế nên không cản ai.

### Khi nào hồ sơ giữ mã số thuế

| Trạng thái | Giữ mã số thuế |
|---|---|
| Bản nháp | Không |
| Đã gửi, Cần bổ sung, Đã duyệt | Có |
| Đã hủy | Không |

- Nhiều bản nháp có thể cùng một mã số thuế. Hồ sơ gửi trước giữ mã; người gửi sau được báo mã đã được đăng ký, bản nháp và giấy tờ của họ vẫn còn nguyên.
- Nếu mã đang bị giữ, người dùng được báo ngay khi tạo bản nháp hoặc đổi sang mã đó. Sửa thông tin khác thì vẫn lưu được.
- Đổi mã số thuế trong hồ sơ cần bổ sung: mã cũ chỉ được trả lại khi mã mới lưu thành công.
- Hồ sơ đang giữ mã bị hủy thì bản nháp đang chờ gửi được ngay.

## 2. Ai được hủy

| Người hủy | Khi nào | Lý do |
|---|---|---|
| Người nộp | Bất kỳ lúc nào trước khi được duyệt | Không cần |
| Super Admin (SA) | Đã xác minh hồ sơ giả mạo hoặc chiếm mã số thuế của doanh nghiệp khác | Bắt buộc; người nộp đọc được |

Hồ sơ thiếu hoặc sai giấy tờ vẫn theo quy tắc BR12: SA chọn "Yêu cầu bổ sung", không hủy. Hủy do giả mạo là ngoại lệ của BR12.

Khi doanh nghiệp thật báo mã số thuế đã bị đăng ký, SA tìm đúng mã số thuế ở trang Hồ sơ đăng ký chờ duyệt. Hồ sơ đang giữ mã là hồ sơ Đã gửi, Cần bổ sung hoặc Đã duyệt. Ô tìm kiếm tìm ở mọi trạng thái, kể cả bản nháp. Mã số thuế chi nhánh gõ `0123456789-001`, `0123456789001` hay `0123456789 001` đều ra cùng kết quả.

## 3. Thông báo cho người nộp

| Kết quả | Email | Trong app |
|---|---|---|
| Cần bổ sung | Có, kèm nội dung cần bổ sung | Không |
| Được duyệt | Có | Có; bấm vào để mở hồ sơ |
| SA hủy | Có, kèm lý do | Không |
| Tự hủy | Không | Không |

- Nếu SA yêu cầu bổ sung nhiều lần, chỉ yêu cầu mới nhất được gửi. Thư của yêu cầu cũ chưa kịp gửi thì bỏ.
- Email gửi tới địa chỉ đăng nhập đã xác minh, không gửi tới email trong hồ sơ doanh nghiệp.
- Hai trường hợp không báo trong app vì tài khoản chưa được duyệt chưa vào được phần thông báo của app.

## 4. Đổi thông tin đã xác minh

Tên, mã số thuế, email, số điện thoại, địa chỉ và ngày thành lập chỉ đổi khi SA duyệt. Giới thiệu, logo, ngành nghề và mục công khai thì chủ doanh nghiệp tự sửa.

1. Chủ doanh nghiệp gửi yêu cầu. Đổi tên pháp lý, mã số thuế hoặc ngày thành lập phải kèm giấy tờ.
2. SA duyệt, từ chối hoặc yêu cầu bổ sung. Thông tin cũ vẫn dùng cho đến khi được duyệt.

Mỗi doanh nghiệp có tối đa một yêu cầu đang mở. Doanh nghiệp đang bị đình chỉ chưa gửi hay sửa được yêu cầu; yêu cầu đã gửi trước đó thì SA vẫn xử lý được.

## 5. Xác minh lại

SA mở yêu cầu chỉ chọn giấy tờ. Hạn nộp luôn là 14 ngày, còn hậu quả do loại giấy tờ quyết định. Hiệp hội theo cùng quy tắc này.

```mermaid
flowchart TD
    OPEN[Mở yêu cầu, hạn 14 ngày] --> TYPE{Loại giấy tờ?}
    TYPE -->|Bắt buộc| M[Chờ nộp]
    TYPE -->|Không bắt buộc| N[Chờ nộp]
    M -->|Nộp đủ| MS[Chờ SA duyệt]
    M -->|Quá hạn| STOP[Tạm đình chỉ, vẫn nộp được]
    STOP -->|Nộp đủ| MS
    MS -->|Chấp nhận| OK[Đạt; hoạt động lại nếu đang bị đình chỉ vì yêu cầu này]
    MS -->|Yêu cầu bổ sung| M
    MS -->|Từ chối| NEW[Tạm đình chỉ và nhận yêu cầu mới, hạn 14 ngày]
    N -->|Nộp ít nhất 1 tệp| NS[Chờ SA duyệt]
    N -->|Quá hạn| CLOSE[Tự đóng, không đình chỉ]
    NS -->|Chấp nhận| NOK[Đạt]
    NS -->|Yêu cầu bổ sung| N
    NS -->|Từ chối| NCLOSE[Đóng yêu cầu, không đình chỉ]
```

| | Giấy tờ bắt buộc | Giấy tờ không bắt buộc |
|---|---|---|
| Ai mở | Hệ thống (khi thiếu) hoặc SA | SA, hoặc doanh nghiệp tự bổ sung |
| Cần nộp | Đủ mọi loại được yêu cầu | Ít nhất 1 tệp |
| Quá 14 ngày | Tạm đình chỉ, vẫn nộp tiếp được | Tự đóng, không nộp muộn được, không đình chỉ |
| Bị từ chối | Tạm đình chỉ và nhận yêu cầu mới, hạn 14 ngày | Đóng yêu cầu, không đình chỉ |

- **Mỗi yêu cầu chỉ có một nhóm:** toàn bắt buộc hoặc toàn không bắt buộc, từ 1 đến 10 loại. Mỗi doanh nghiệp có tối đa một yêu cầu đang mở.
- **Nộp đúng hạn rồi chờ SA duyệt thì không bao giờ bị tính quá hạn nộp**, dù SA duyệt chậm.
- **Nộp giấy tờ bắt buộc từ đúng giờ hết hạn trở đi:** hồ sơ vẫn được nhận, nhưng doanh nghiệp bị tạm đình chỉ ngay lúc nộp nếu chưa bị đình chỉ. Kết quả chỉ phụ thuộc giờ nộp, không phụ thuộc lúc hệ thống chạy kiểm tra. Duyệt đạt thì hoạt động lại. Hiệp hội áp dụng giống vậy.
- **SA yêu cầu bổ sung:** hạn tính lại 14 ngày. Màn hình tick sẵn các giấy tờ đang yêu cầu; giấy tờ bắt buộc thì khóa. Bỏ tick không xóa tệp đã nộp.
- **SA rút yêu cầu:** nếu doanh nghiệp vẫn thiếu giấy tờ bắt buộc, hệ thống tạo yêu cầu mới trong khoảng 10 phút.
- Doanh nghiệp được nhắc khi còn 3 ngày. Mọi thông báo của phần này đều ở trong app, không gửi email.

### Khi SA đổi danh mục giấy tờ

| SA làm gì | Hệ thống làm gì |
|---|---|
| Thêm loại bắt buộc, hoặc đổi một loại thành bắt buộc | Doanh nghiệp đang hoạt động mà thiếu thì nhận yêu cầu, hạn 14 ngày. Hồ sơ đăng ký mới hoặc đang chờ duyệt cũng phải có loại này |
| Như trên, doanh nghiệp đang có yêu cầu bắt buộc chờ nộp | Còn hạn: thêm vào yêu cầu đó; hạn còn dưới 14 ngày thì thành 14 ngày. Lời nhắn của SA giữ nguyên. Đã quá hạn: bị đình chỉ theo yêu cầu cũ trước; duyệt xong và hoạt động lại rồi mới nhận yêu cầu cho loại mới, đủ 14 ngày |
| Như trên, doanh nghiệp đang có yêu cầu không bắt buộc chờ nộp | Đóng yêu cầu đó (tệp và lịch sử vẫn xem được), mở yêu cầu bắt buộc mới. Tệp cũ không chuyển sang, cần tải lại |
| Bỏ bắt buộc một loại | Bỏ loại đó khỏi yêu cầu đang chờ nộp. Không còn loại nào thì đóng yêu cầu; doanh nghiệp bị đình chỉ vì chính yêu cầu đó thì hoạt động lại |

- Hồ sơ đang chờ duyệt không bị đổi danh sách giấy tờ.
- Mỗi bên (doanh nghiệp, hiệp hội) có tối đa 10 loại bắt buộc. Đã có nhiều hơn 10 thì vẫn dùng bình thường, chỉ không thêm được nữa.

### Doanh nghiệp tự bổ sung giấy tờ không bắt buộc

Doanh nghiệp đã xác minh nộp được giấy tờ không bắt buộc bất cứ lúc nào, không cần chờ SA yêu cầu. Khi SA thêm một loại không bắt buộc, loại đó chỉ xuất hiện trong danh sách giấy tờ: không tạo hồ sơ, không gửi thông báo hàng loạt, không ảnh hưởng hoạt động.

Chỗ mở: Mobile **Doanh nghiệp → Xác minh & thay đổi thông tin**, mục "Giấy tờ của doanh nghiệp". Hiệp hội: Web **Hiệp hội → Hồ sơ pháp lý**, bảng "Giấy tờ của hiệp hội".

```mermaid
flowchart TD
    A[Tải tệp đầu tiên] --> B[Có hồ sơ, 14 ngày để gửi]
    B -->|Quá 14 ngày| X[Tự đóng, không đình chỉ]
    B -->|Tự hủy| Y[Đã hủy]
    B -->|Thiếu giấy tờ bắt buộc| Z[Tự đóng, hệ thống mở yêu cầu bắt buộc]
    B -->|Gửi| C[Chờ SA duyệt, không bị quá hạn]
    C -->|Duyệt| D[Giấy tờ mới thành bản hiện tại]
    C -->|Yêu cầu bổ sung| B
    C -->|Từ chối| E[Đóng, được nộp lại, không đình chỉ]
    C -->|Tự hủy| Y
```

| Tình huống | Kết quả |
|---|---|
| Tệp đầu tiên tải lỗi | Không có hồ sơ nào được tạo |
| Thêm, thay hoặc xóa tệp sau đó | Hạn 14 ngày không đổi |
| Bản mới đang chờ duyệt, bị từ chối, bị hủy hoặc quá hạn | Bản đã duyệt trước đó vẫn có hiệu lực |
| Đang thiếu giấy tờ bắt buộc, chưa xác minh hoặc bị đình chỉ | Không bắt đầu và không gửi được; màn hình nêu lý do |
| Đang có yêu cầu xác minh lại khác chưa xong | Không mở hồ sơ thứ hai |
| Đang soạn thì hệ thống cần giấy tờ bắt buộc | Hồ sơ đang soạn tự đóng, tệp và lịch sử còn; yêu cầu bắt buộc mở thay |
| Đã gửi, đang chờ SA thì hệ thống cần giấy tờ bắt buộc | SA quyết định hồ sơ này trước, sau đó yêu cầu bắt buộc mới mở |
| SA muốn yêu cầu giấy tờ không bắt buộc trong lúc doanh nghiệp đang tự bổ sung | SA được báo đang có hồ sơ mở; hồ sơ không bị tự đóng |

- Chỉ người tự mở hồ sơ mới hủy được. Yêu cầu do SA hoặc hệ thống mở, hoặc không rõ nguồn, thì doanh nghiệp không hủy được. SA cũng không hủy hồ sơ tự bổ sung; SA duyệt, yêu cầu bổ sung hoặc từ chối.
- Duyệt hồ sơ tự bổ sung không đổi ngày xác minh pháp lý và không mở lại tài khoản đang bị đình chỉ.
- Yêu cầu đổi thông tin (phần 4) là luồng riêng, có thể mở song song.

### SA thấy trước hậu quả của mỗi thao tác

Hộp thoại Duyệt, Yêu cầu bổ sung, Từ chối và Rút/Hủy yêu cầu nói rõ: sau thao tác này bên nộp có hoạt động bình thường không, và phải làm gì tiếp. Backend tính nội dung này từ danh mục hiện tại và lý do đình chỉ; Web chỉ hiển thị. Nếu tình hình đổi trong lúc SA đang đọc, Backend chưa làm gì; SA đọc nội dung mới rồi xác nhận lại.

### SA duyệt trong 7 ngày

- Hồ sơ chờ SA hiện hạn duyệt và thời gian còn lại: "Hạn duyệt: 30/12/2026 09:30 · còn 4 ngày", tính từ lần nộp gần nhất. Còn từ 2 ngày trở xuống thì hiện màu cảnh báo; quá 7 ngày thì hiện đỏ "… · quá hạn 2 ngày".
- Áp dụng cho mọi hàng chờ của SA: hồ sơ đăng ký, đổi thông tin và xác minh lại của doanh nghiệp; hồ sơ pháp lý và yêu cầu đổi thông tin của hiệp hội.
- Hồ sơ chờ lâu nhất đứng đầu; SA lọc được riêng hồ sơ quá hạn duyệt. Trang chủ SA hiện số hồ sơ quá hạn của từng hàng chờ.
- Đây chỉ là lời nhắc cho SA. Hệ thống không tự duyệt, không tự từ chối, và doanh nghiệp không thấy lời nhắc này.

## 6. Đình chỉ và khôi phục

| Vì sao bị đình chỉ | Hoạt động lại khi nào |
|---|---|
| Quá hạn hoặc bị từ chối giấy tờ bắt buộc | Tự động khi chính yêu cầu đó được duyệt, được SA rút, hoặc giấy tờ không còn bắt buộc; SA cũng khôi phục được bằng tay |
| SA tự đình chỉ | Chỉ khi SA bấm "Khôi phục doanh nghiệp"; duyệt giấy tờ không mở lại |

- Bị đình chỉ, doanh nghiệp vẫn đăng nhập, xem hồ sơ, hội viên, hóa đơn và nộp giấy tờ xác minh lại. Các hoạt động khác bị chặn.
- Khi SA khôi phục bằng tay, yêu cầu đã quá hạn được thêm 14 ngày. Gói đã thanh toán trong lúc đình chỉ được kích hoạt.

## 7. Dành cho dev

Quy tắc chi tiết của phần 5: `contracts/api/required-document-enforcement.md`. Các mục dưới đây là của hồ sơ đăng ký.

- Hủy: `POST /api/business-registrations/{id}/cancel` với `{version}`; `POST /api/admin/business-registrations/{id}/cancel` với `{version, reason}`.
- Hủy và duyệt dùng chung một khóa và kiểm tra `version`, nên chỉ một thao tác thành công; bên còn lại nhận 409.
- `Company.status` vẫn là `PENDING_VERIFICATION` sau khi hủy. Cột `registration_cancelled_at` cho biết hồ sơ đã hủy.
- Cột `Company.tax_id_reserved` cho biết doanh nghiệp có đang giữ mã số thuế không; chỉ mục duy nhất trên mã số thuế chỉ tính các dòng `true`. Khi gửi, hệ thống kiểm tra lại mã trong cùng transaction; hai người gửi cùng lúc thì chỉ mục này quyết định, bên thua nhận 409 `COMPANY_TAX_ID_IN_USE`.
- Kết quả xét duyệt ghi vào `OutboxMessage` (`company.registration_decided.v1`) cùng transaction, nên gửi thư lỗi không làm mất kết quả. Tối đa 10 lần thử, mỗi lần gửi nhiều nhất một thư mới. Sau đó dòng này ở `FAILED` để người vận hành kiểm tra.
- Chỉ khi máy chủ thư nhận thư (`SMTP_ACCEPTED`) mới tính là đã gửi. Các kết quả khác:

| Notification trả về | Company xử lý |
|---|---|
| Không có phản hồi, hoặc `EMAIL_DELIVERY_IN_PROGRESS` | Hỏi lại bằng mã yêu cầu cũ, nên không gửi hai lần |
| `EMAIL_DELIVERY_OUTCOME_UNKNOWN`: sau 5 phút vẫn chưa có kết quả, do Notification dừng giữa chừng | Gửi lại bằng mã mới |
| Lỗi tạm thời: không kết nối được, hết giờ, máy chủ thư trả 4xx (`SMTP_PROVIDER_ERROR`) | Gửi lại bằng mã mới |
| `SMTP_MESSAGE_REJECTED`: máy chủ thư từ chối hẳn (5xx), ví dụ địa chỉ không tồn tại | Dừng, để `FAILED` với đúng mã này |

- Nếu máy chủ thư đã nhận thư nhưng Notification dừng hoặc mất kết nối trước khi ghi kết quả, hệ thống không biết thư đã đi. Nó gửi lại, nên người nộp có thể nhận trùng một thư.
- Notification chờ máy chủ thư 30 giây, Company chờ Notification 45 giây cho email này. Mỗi tiến trình giữ một việc 120 giây; nếu thời gian còn lại không đủ cho một lần gửi thì để lần sau.
- Email của hồ sơ này luôn gọi HTTP trực tiếp sang Notification, kể cả khi bật RabbitMQ, vì cần biết kết quả gửi.

| Service | Migration | Nội dung |
|---|---|---|
| Company-Membership | `20261222112943_ReleaseCancelledRegistrations` | Thêm trạng thái, cột `registration_cancelled_at`, đổi hai chỉ mục duy nhất. Không sửa dữ liệu cũ |
| Company-Membership | `20261222130243_ReserveTaxIdOnSubmission` | Thêm cột `tax_id_reserved`; các bản nháp cũ thôi giữ mã số thuế, dữ liệu khác không đổi |
| Notification | `20261222112858_AllowBusinessRegistrationTopic` | Cho phép chủ đề thông báo mới ở schema chung |
| Notification | `20261222112908_AllowBusinessRegistrationTopic` | Như trên, cho schema của từng hiệp hội |

Migration tự chạy khi service khởi động; ba mẫu email được thêm cùng lúc. Lùi migration của Company-Membership sẽ dừng lại, không mất dữ liệu, nếu đã có hồ sơ bị hủy hoặc có hai hồ sơ chưa hủy trùng mã số thuế.

Khởi động lại **IAM, Notification và Company-Membership**, theo thứ tự đó, rồi tải lại Web và ứng dụng.
