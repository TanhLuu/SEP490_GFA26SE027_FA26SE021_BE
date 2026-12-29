# Vòng đời hiệp hội

Trang này mô tả một hiệp hội đi từ lúc Super Admin (SA) tạo đến lúc hoạt động, tạm đình chỉ, đóng và mở lại. Phần đầu dành cho người vận hành, phần sau dành cho dev.

## 1. Khởi tạo: 5 bước

| Bước trên màn hình | `onboarding.step` | Nhãn | Đang chờ ai | Việc tiếp theo |
|---|---|---|---|---|
| 1. Hồ sơ pháp lý | `AWAITING_DOCUMENTS` | Chờ nộp hồ sơ | Quản trị hiệp hội (AA) | Tải giấy tờ, bấm "Gửi hồ sơ" |
| 1. Hồ sơ pháp lý | `NEEDS_SUPPLEMENT` | Cần bổ sung hồ sơ | AA | Sửa đúng hồ sơ đang mở theo lý do rồi gửi lại |
| 1. Hồ sơ pháp lý | `DOCUMENTS_REJECTED` | Hồ sơ bị từ chối | AA | Hồ sơ cũ đã đóng; tải giấy tờ để lập hồ sơ mới |
| 2. Xét duyệt | `AWAITING_REVIEW` | Chờ duyệt hồ sơ | SA | Duyệt, yêu cầu bổ sung hoặc từ chối. Hồ sơ gửi lại cũng ở bước này |
| 3. Chọn gói | `AWAITING_PLAN` | Chờ chọn gói | AA | Chọn gói. Hóa đơn hết hạn hoặc bị hủy khi chưa trả thì quay lại bước này; hồ sơ vẫn được duyệt |
| 4. Thanh toán | `AWAITING_PAYMENT` | Chờ thanh toán | AA | Thanh toán kỳ đầu |
| 5. Kích hoạt | `ACTIVATING` | Đang kích hoạt | Hệ thống | Hệ thống đã nhận thanh toán; AA không cần thanh toán lại |
| 5. Kích hoạt | `ACTIVATION_DELAYED` | Kích hoạt chậm | Hệ thống | Hệ thống vẫn tự thử lại; SA có thể bấm "Thử kích hoạt lại" |

- Chưa duyệt hồ sơ thì không chọn được gói, kể cả khi gọi thẳng API.
- "Kích hoạt chậm" hiện sau 5 phút kể từ lúc xác nhận thanh toán. Đây chỉ là nhãn cảnh báo, không làm hệ thống ngừng thử.
- Tab "Chờ kích hoạt" của SA gồm mọi hiệp hội đang ở 5 bước này, kể cả hiệp hội đã trả tiền.
- Khi đang kích hoạt, trang chi tiết của SA và trang khởi tạo của AA tự tải lại mỗi 15 giây, nên nút "Thử kích hoạt lại" và kết quả kích hoạt tự hiện.
- Ngay sau khi trả tiền, danh sách của SA có thể còn ghi "Chờ thanh toán" trong chốc lát, tới khi Platform nhận được tin từ Billing.
- Sau khi kích hoạt, AA có thể phải đăng nhập lại và thiết lập xác thực hai lớp.
- SA hủy khởi tạo được khi hiệp hội còn `PENDING`. Hiệp hội đã hủy khởi tạo nằm trong tab "Đã đóng" với nhãn "Đã hủy khởi tạo" và không mở lại được.

## 2. Sau khi hoạt động

| Thao tác của SA | Từ → đến | Điều kiện chính |
|---|---|---|
| Tạm đình chỉ | `ACTIVE` → `SUSPENDED` | Quyền của AA được giữ nguyên. Cuộc bỏ phiếu đang mở bị hủy, không có kết quả |
| Khôi phục | `SUSPENDED` → `ACTIVE` | AA phải đang có quyền quản trị; nếu chưa, dùng "Gửi lại quyền quản trị" |
| Đóng | `SUSPENDED` → `CLOSED` | Không còn việc hoặc khoản tiền chưa xử lý (danh sách bên dưới). Quyền của AA bị thu hồi |
| Mở lại | `CLOSED` → `SUSPENDED` | Tài khoản AA đăng nhập được. Mở lại chưa cho hoạt động ngay; SA kiểm tra rồi khôi phục |

Đóng bị từ chối khi còn: sự kiện đang diễn ra hoặc chờ xác nhận đã tổ chức; sự kiện đã thu phí chưa kết thúc; phí sự kiện chưa ghi nhận hoàn phí (hiệp hội tự chuyển khoản bên ngoài); hóa đơn chờ thanh toán; tiền gói nền tảng đã nhận nhưng chưa ghi vào gói; yêu cầu mua gói nền tảng chưa thanh toán. Không hỏi được Community hoặc Billing thì cũng chưa cho đóng.

Khi bị tạm đình chỉ, AA vẫn được:

- xem dữ liệu, gửi hồ sơ pháp lý, gửi hỗ trợ và thanh toán gói nền tảng của chính hiệp hội;
- giải quyết sự kiện đã có: hủy sự kiện, điểm danh thủ công, xác nhận sự kiện đã tổ chức, ghi nhận hoàn phí (hiệp hội tự chuyển khoản bên ngoài).

Nhân sự của hiệp hội không có các ngoại lệ về sự kiện này. Doanh nghiệp không thanh toán cho hiệp hội trong thời gian đình chỉ. Thời hạn gói vẫn tính và không được cộng bù.

### Tự bổ sung giấy tờ không bắt buộc

Hiệp hội đang hoạt động và đã được duyệt hồ sơ pháp lý tự nộp được giấy tờ không bắt buộc ở **Hiệp hội → Hồ sơ pháp lý**, bảng "Giấy tờ của hiệp hội". Chỉ AA thao tác được. Quy tắc giống doanh nghiệp: hồ sơ có từ tệp đầu tiên, 14 ngày để gửi, không bao giờ dẫn đến đình chỉ. Sơ đồ và bảng tình huống: [vòng đời hồ sơ doanh nghiệp, phần 5](VONG-DOI-HO-SO-DOANH-NGHIEP.md#5-xác-minh-lại).

## 3. Sơ đồ cho dev

```mermaid
flowchart TD
    A["SA tạo hiệp hội<br/>Platform: PENDING<br/>IAM: tài khoản AA"] --> B["AA nộp hồ sơ pháp lý<br/>Platform"]
    B --> C{"SA duyệt hồ sơ"}
    C -->|"Cần bổ sung: cùng hồ sơ"| B
    C -->|"Từ chối: hồ sơ mới"| B
    C -->|Duyệt| D["AA chọn gói<br/>Platform tạo kỳ gói, Billing tạo hóa đơn"]
    D -->|Hóa đơn hết hạn hoặc bị hủy| D
    D --> E["AA thanh toán<br/>Billing xác minh với PayOS"]
    E -->|platform-subscription payment verified| F["Platform: PROVISIONING"]
    F --> G["PlatformIntegrationWorker<br/>tạo vùng dữ liệu ở Company, Community, AI, Notification"]
    G -->|"Lỗi: thử lại sau 30 giây"| G
    G --> H["Platform: ACTIVE"]
    H -->|outbox| I["IAM cấp quyền AA<br/>Notification báo AA"]
    A -.->|SA hủy khởi tạo khi còn PENDING| Z["CLOSED<br/>đã hủy khởi tạo, không mở lại"]
    H -->|Tạm đình chỉ| S["SUSPENDED"]
    S -->|Khôi phục| H
    S -->|"Đóng: hỏi Community và Billing trước"| X["CLOSED<br/>IAM thu hồi quyền AA"]
    X -->|"Mở lại: IAM cấp lại quyền AA"| S
```

### Đọc code từ đâu

Đường dẫn tính từ `services/platform-tenant-service/src/`.

| Việc | Nơi xử lý |
|---|---|
| Tính bước khởi tạo | `BizConnect.PlatformTenant.Application/Features/Tenants/OnboardingProgress.cs`; đọc dữ liệu ở `BizConnect.PlatformTenant.Infrastructure/Persistence/Stores/OnboardingQueries.cs` |
| Kích hoạt và thử lại | `BizConnect.PlatformTenant.Application/Features/TenantProvisioning/` (`RecoverProvisioningCommandHandler`, `ProvisioningRetries`, `TenantProvisioningActions`) |
| Đình chỉ, đóng, mở lại | `BizConnect.PlatformTenant.Application/Features/TenantOperations/` (`TenantClosingCheck` giữ danh sách điều kiện đóng) |
| Quy tắc chuyển trạng thái | `BizConnect.PlatformTenant.Domain/Rules/TenantRules.cs` |
| Màn hình Web | `src/features/platform/model/onboarding.ts` và `src/features/platform/components/OnboardingProgressPanel.tsx` trong repo Web |

### Quy tắc cần giữ

- Bước khởi tạo chỉ để hiển thị. Nó được tính khi đọc, không lưu trong DB và không cấp quyền; mỗi lệnh ghi tự kiểm tra điều kiện của mình. Web không tự suy ra bước từ các trường khác.
- Một hiệp hội kích hoạt lỗi không được chặn hiệp hội khác. Mỗi lượt, worker làm tối đa 20 hiệp hội: hiệp hội chưa lỗi đi trước, hiệp hội vừa lỗi nghỉ 30 giây rồi thử lại. Danh sách lỗi chỉ nằm trong bộ nhớ; khởi động lại service thì thử lại ngay.
- SA bấm "Thử kích hoạt lại" không phải chờ 30 giây. SA và worker cùng chạy thì hiệp hội vẫn chỉ kích hoạt một lần nhờ khóa dòng tenant.
- Đóng hiệp hội kiểm tra Community và Billing trước khi khóa, rồi kiểm tra lại phần của Platform bên trong khóa.

## 4. Tài liệu liên quan

- [API vòng đời của SA](../api-design/platform-tenant-service/AdminTenantOperationsController.md)
- [Hồ sơ pháp lý hiệp hội](../../contracts/api/association-legal-verification.md)
- [Tạm đình chỉ và kiểm tra thanh toán](../../contracts/api/temporary-tenant-suspension.md)
- [Bỏ phiếu và sự kiện](../../contracts/api/voting-event-lifecycle.md)
