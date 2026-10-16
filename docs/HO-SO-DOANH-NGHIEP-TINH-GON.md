# Hồ sơ doanh nghiệp đã tinh gọn — 16/10/2026

## Đã thay đổi

- BE, Web và Android: bỏ bảng quản lý người đại diện riêng/chức danh, năng lực doanh nghiệp, thị trường, quy mô, website và cờ liên hệ/ngành nghề chính.
- Gỡ entity, mapping, DTO, command/handler, API CRUD, menu, form, bộ lọc và dữ liệu seed tương ứng.
- Giữ tên người đại diện từ tài khoản Business trong IAM; hiển thị ở SA, AA và hồ sơ Business Web/Android.
- Giữ tên doanh nghiệp, mã số thuế, giới thiệu, ngày thành lập, logo, liên hệ/địa chỉ, ngành nghề và sản phẩm/dịch vụ. Business vẫn dùng tài khoản IAM của mình.
- B2B và Company → AI chỉ đồng bộ thông tin còn được hỗ trợ. Không bỏ quyền lợi gói hoặc khả năng Chat/Embedding của mô hình AI.
- SA xem PDF/ảnh ngay trong popup qua API có xác thực `/api/admin/business-registrations/{id}/documents/{documentId}/view`; gỡ endpoint download riêng của SA. Business vẫn tải được tài liệu của chính mình.
- Popup không có nút tải xuống, PDF ẩn thanh công cụ. Đây là hạn chế thao tác giao diện; người đã được cấp quyền xem vẫn có thể lưu nội dung bằng công cụ trình duyệt.

## DB local đã áp migration

| Service | Migration | Kết quả |
| --- | --- | --- |
| Company | `20261016053746_SimplifyCompanyProfile` | Bỏ `CompanyRepresentative`, `CompanyCapability`, `CompanyMarket`; bỏ Company.website_url/company_size, CompanyContact.is_primary, CompanyIndustry.is_primary; bỏ liên hệ WEBSITE và policy CAPABILITY |
| B2B | `20261016053926_RemoveCompanyCapabilitiesAndPrimaryIndustry` | Bỏ CompanyCapabilityProjection, CompanyIndustryProjection.IsPrimary; làm mới cache gợi ý |
| AI | `e81d4a9c6207` | Loại nội dung hồ sơ Company cũ khỏi dữ liệu đang dùng; giữ ID và lịch sử tham chiếu |

Company tăng version để đồng bộ lại. B2B dùng phiên bản hồ sơ mới, đánh dấu danh sách gợi ý cần tính lại. AI vô hiệu hóa 13 candidate cũ, 3 tài liệu hồ sơ và 2 nguồn hồ sơ Company; xóa 2 embedding tương ứng. Không tác động tài liệu hiệp hội.

Đã sửa owner bảng `ai_context_embeddings` local từ `postgres` về `ai_user`, đồng nhất với các bảng AI còn lại. Trước đó migration AI bị thiếu quyền và đã rollback hoàn toàn trước khi chạy lại thành công.

Số dữ liệu gốc giữ nguyên: 5 công ty, 5 hồ sơ đăng ký, 4 hội viên, 2 bài B2B, 1 kết nối; AI giữ 15 candidate, 50 execution và 8 document (một số hồ sơ dẫn xuất đã bị vô hiệu hóa).

Migration lịch sử được giữ nguyên để máy mới vẫn nâng cấp được. Downgrade không khôi phục nội dung đã xóa; muốn phục hồi phải dùng bản sao lưu.

## Kiểm tra

| Phần | Kết quả |
| --- | --- |
| Build Release Company, B2B, Community, Platform | Qua, mỗi solution 0 warning / 0 error |
| Company unit test | 152/152 |
| B2B unit test | 34/34 |
| AI test thuần hợp đồng và gRPC | 17/17, không tạo DB |
| Web | Typecheck và ESLint sạch; Vitest 437/437, exit code 0 |
| Android | Analyze sạch; 177/177 test |
| EF model Company/B2B | Không có thay đổi model chưa đưa vào migration |
| AI schema | Alembic check không phát hiện thao tác upgrade mới; cột embedding kiểm tra trực tiếp là vector |
| Seed | Syntax hợp lệ; chạy kiểm tra thực trên 9 DB rồi ROLLBACK thành công, 116 bảng, không gửi email hoặc gọi provider |

Đã cập nhật kiểm thử và contract. Sửa một test Web bị race bằng cách chờ request hóa đơn thay vì kiểm tra ngay khi heading vừa hiện.

Chưa chạy các suite integration tạo DB/container và chưa kiểm thử thao tác trực tiếp trên trình duyệt/điện thoại. Việc compile integration test không thay thế kiểm thử runtime.

## Nạp bản mới

Restart **Company/Membership, B2B và AI Service**, tải lại Web; chạy lại ứng dụng Android. Worker sẽ đồng bộ lại hồ sơ và tính lại gợi ý khi cấu hình dịch vụ phụ thuộc đầy đủ. Trong lúc chưa đồng bộ, danh sách gợi ý có thể tạm trống hoặc đang cập nhật.

Seed mới: `tools/development/seed_local_complete.py`. Đợt này chỉ kiểm tra rollback, không áp lại cả bộ seed.

Bản sao lưu source, dữ liệu và log kiểm tra: `E:/Project/SEP490/audit-company-profile-2026-10-16` (nằm ngoài repo). Chưa commit/push.

## Bổ sung tên người đại diện

Tên được lấy trực tiếp từ tài khoản Business trong IAM; SA, AA và Business Web/Android đều hiển thị. SA dùng API IAM mới `GET /api/admin/companies/{companyId}/owners`, chỉ đọc với quyền `iam.accounts.read` tại PLATFORM. Không lấy người nộp hồ sơ để suy ra chủ doanh nghiệp hiện tại và không tạo lại bảng người đại diện.

Kiểm tra bổ sung: IAM build sạch, unit 61/61; Web typecheck/ESLint sạch, 59/59 test liên quan; Android analyze sạch, 20/20 test hồ sơ doanh nghiệp. Truy vấn IAM local xác nhận có 4 tài khoản Business còn hiệu lực. Không thay đổi DB trong đợt bổ sung này. Chưa thử HTTP endpoint mới với phiên SA thật; cần restart IAM để nạp API mới.
