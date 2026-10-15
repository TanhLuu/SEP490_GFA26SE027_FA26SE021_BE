# Tiếp nối Claude: doanh nghiệp đã duyệt và Mobile Business

Kiểm chứng ngày 14/10/2026. Không commit/push, không tạo/xóa DB/container, không reset/truncate, không apply migration hoặc thay dữ liệu trong lượt này.

## 1. Backend và Web SA

Giữ nguyên hai API đã có của Claude:
- GET `/company-membership/api/admin/companies?status=&search=&page=1&pageSize=20`.
- GET `/company-membership/api/admin/companies/{companyId}`.

Bổ sung 10 ca unit test: non-SA bị chặn trước khi đọc store; company thiếu/chưa verified trả 404; đúng registration APPROVED mới nhất; membership giảm dần và không lẫn company; không lộ liên hệ company khác; company SUSPENDED vẫn xem được; thiếu registration/membership không làm lỗi; phân trang/bộ lọc và input sai. Fake store từ chối mọi write.

Web có menu **Doanh nghiệp → Doanh nghiệp đã duyệt**:
- `/admin/companies`: tìm tên/MST, lọc trạng thái, phân trang, ngày duyệt và số membership ACTIVE.
- `/admin/companies/:companyId`: pháp lý, liên hệ, người đại diện, ngành nghề, sản phẩm/dịch vụ, năng lực, thị trường, hiển thị, danh sách hiệp hội; link đến giấy tờ và chi tiết hiệp hội.
- Tên hiệp hội dùng API Tenant/resolver hiện có, không dùng UUID làm tên. ID vẫn giữ trong URL/request.
- Guard SUPER_ADMIN của route tree và kiểm tra quyền IAM ở Company được giữ nguyên. Không thêm quyền sửa hồ sơ cho SA.
- 6 Vitest cho điều hướng/quyền, tìm kiếm và phân trang, hồ sơ và tên hiệp hội, giấy tờ, empty và 404.

Trang tài liệu AI đã được kiểm cùng typecheck, ESLint, Prettier và Vitest. Không viết lại phần Claude đã làm; không xóa tài liệu cũ. Mặc định hiện tại: TXT/DOCX, 1 tài liệu ACTIVE/PROCESSING, 15 trang.

## 2. PostgreSQL và Gateway: phạm vi đã xác nhận

Harness local ở `.artifacts/handoff-completion/dbcheck` dùng EF/Npgsql với `default_transaction_read_only=on`. Cấu hình kết nối chỉ dùng trong process, không in credential, không DDL/ghi dữ liệu.

Đã xác nhận trên dữ liệu có sẵn:
- Có 4 company verified.
- `VerifiedCompaniesAsync` tìm tên hoa/thường và MST thành công bằng ILike trên PostgreSQL thật.
- Đếm membership ACTIVE khớp truy vấn độc lập cho từng company.
- Profile/membership chi tiết và từ chối PENDING_VERIFICATION: PASS.
- Harness dùng actor test port; đây không phải bằng chứng xác thực SA qua HTTP.

**Chưa xác nhận thành công hai API bằng phiên SA thật qua Gateway.** Company/Gateway health 200, nhưng OpenAPI của process đang chạy chưa có `/api/admin/companies`; hai GET qua Gateway trả 404. Cần restart Company để nạp source mới. Công cụ không thấy tab Web/phiên SA; không bypass IAM/MFA hay lấy token từ DB. Đã đề nghị restart và kiểm tra trang SA, chưa nhận kết quả.

Lịch sử DB đã đọc lại:
- Company: `20261014052544_MembershipBenefitsAndAssociationKnowledge`.
- AI: `c9a6e184d320`.

Các migration này đã có khi đọc lại; không phải do lượt này apply. Đã cập nhật trạng thái cũ trong tài liệu MEMBERSHIP-BENEFITS-AND-AI-KNOWLEDGE.md.

## 3. Đối chiếu Business Web/Mobile

Đối chiếu route/call path và test tự động; chưa chạy E2E mọi nghiệp vụ.

| Nhóm chức năng Web | Mobile trước lượt này | Xử lý |
|---|---|---|
| Hồ sơ doanh nghiệp gửi SA | Thiếu | Thêm danh sách của tôi, tạo, chi tiết, sửa, nộp/nộp lại, giấy tờ và lịch sử/lý do |
| Business chưa có COMPANY scope | Thiếu lối vào hồ sơ | Mở applicant workflow bằng onboardingRole từ IAM; không cấp quyền vận hành |
| Hồ sơ công ty và các nhóm thông tin | Đã có | Giữ nguyên, thêm link hồ sơ đăng ký |
| Xem hồ sơ công khai | API có, UI chưa nối | Thêm popup dùng API public, không gửi bearer hay dựng từ dữ liệu private |
| Tìm hiệp hội, xin gia nhập, theo dõi yêu cầu | Đã có | Giữ nguyên; suite pass |
| Lời mời list/accept/decline | Đã có | Giữ nguyên; test bổ sung list/decline, test accept hiện có pass |
| Gói hội viên, quota, ưu đãi | Đã có trong membership | Giữ nguyên; Mobile vào ưu đãi từ chi tiết membership |
| Thanh toán, giao dịch, biên nhận | Đã có | Giữ nguyên; không tạo giao dịch thật |
| Tin tức, khảo sát, Voting, sự kiện, QR | Đã có | Giữ nguyên |
| B2B, chat, matching, lịch hẹn, danh thiếp | Đã có | Giữ nguyên |
| AI, citations, thông báo, tài khoản/bảo mật | Đã có | Giữ nguyên, không FCM |
| Quản trị SA/AA | Không hỗ trợ | Giữ chặn trên Mobile |

### Luồng hồ sơ Mobile

Dùng cùng contract với Web:
- GET `api/business-registrations/mine`: self-only, không chọn accountId.
- POST `api/business-registrations`; GET/PUT `api/business-registrations/{id}`.
- POST `.../{id}/submit` hoặc `.../{id}/resubmit` đúng trạng thái.
- GET `.../{id}/documents` và `.../{id}/history`.
- POST `.../{id}/documents/upload`: multipart file, documentType, version. Không giả upload qua endpoint metadata-only `/documents`.
- GET `.../{id}/documents/{documentId}/download`: tải và lưu qua file picker hiện có.

MST bắt buộc, tối đa 50 ký tự theo DTO; không tự kiểm tra MST hay bắt định dạng số. Sửa gửi cả registration version và companyVersion. DRAFT/NEED_MORE_INFO/REJECTED mới chỉnh sửa được; các trạng thái còn lại chỉ đọc. Giữ nội dung form khi lỗi; không tự replay write khi mất mạng/401. Tạo hồ sơ chưa rõ kết quả sẽ chặn tạo lặp, yêu cầu kiểm tra danh sách.

PDF/PNG/JPEG, mặc định 10MB theo contract; có thể siết bằng `REGISTRATION_DOCUMENT_MAX_BYTES` khi build Mobile, Backend vẫn quyết định cuối. Kiểm dung lượng trước khi đọc file vào bộ nhớ. Không thêm dependency.

Xác minh email từ tài khoản đang đăng nhập được mở đúng route; sau thành công tải lại profile từ IAM trước khi tiếp tục. IAM COMPANY authority vẫn là điều kiện vào khu vực vận hành. Chấp nhận lời mời chỉ tạo yêu cầu gia nhập DRAFT, không tự kích hoạt membership.

## 4. File thêm/sửa

BE:
- `services/company-membership-service/tests/BizConnect.CompanyMembership.UnitTests/AdminCompanyTests.cs` — mới.
- `docs/MEMBERSHIP-BENEFITS-AND-AI-KNOWLEDGE.md` — sửa chính sách tài liệu và trạng thái migration đã cũ.
- `docs/SA-COMPANIES-AND-MOBILE-BUSINESS.md` — báo cáo này.

Web (relative repo Web):
- `src/features/company/pages/AdminCompaniesPage.tsx` — mới.
- `src/features/company/routes.tsx`.
- `src/layouts/SuperAdminLayout/SuperAdminLayout.tsx`.
- `tests/features/adminCompanies.test.tsx` — mới.

Mobile (relative repo Mobile):
- `lib/features/company/data/business_registration_repository.dart` — mới.
- `lib/features/company/presentation/bloc/business_registration_cubit.dart` — mới.
- `lib/features/company/presentation/pages/business_registration_pages.dart` — mới.
- `test/features/company/business_registration_test.dart` — mới.
- `lib/app/app.dart`.
- `lib/app/router/app_router.dart`.
- `lib/core/auth/auth_models.dart`.
- `lib/features/company/presentation/company_routes.dart`.
- `lib/features/company/presentation/bloc/company_cubit.dart`.
- `lib/features/company/presentation/pages/company_page.dart`.
- `lib/features/auth/presentation/pages/verify_email_page.dart`.

Giữ CRLF cho các file source đã sửa.

## 5. Kiểm tra cuối

| Lệnh | Kết quả |
|---|---|
| `dotnet test services/company-membership-service/tests/BizConnect.CompanyMembership.UnitTests -c Release --no-restore` | 69/69 PASS |
| `dotnet build services/company-membership-service/BizConnect.CompanyMembership.sln -c Release --no-restore` | 0 errors, 0 warnings; integration chỉ compile |
| Web `npx.cmd tsc -b --noEmit` | PASS |
| Web `npx.cmd eslint src tests` | PASS |
| Web Prettier check, gồm KnowledgeDocumentsPage/test | PASS; dùng `--end-of-line auto` ở lượt cuối để giữ CRLF |
| Web `npx.cmd vitest run` | 44 file, 314/314 PASS |
| Mobile `dart format` file sửa | Đã chạy |
| Mobile `flutter analyze --no-pub` | No issues found |
| Mobile `flutter test --no-pub` | 150/150 PASS |
| PostgreSQL EF read-only | ILike/count/detail/invalid status PASS |

Không còn test lỗi trong các lượt kiểm cuối; test xác minh email đang đăng nhập và tải lại profile IAM cũng PASS. Vitest có thông báo jsdom `Not implemented: navigation to another Document`; suite vẫn pass.

Chưa chạy: integration suite tạo DB/container; test DB AI; upload/download native trên Android thật; API SA với phiên thật sau restart; E2E chat/payment/AI. Không build Web/APK trong lượt này. Không sửa schema, migration, seed, dữ liệu thật.
