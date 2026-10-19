# Loại giấy tờ bắt buộc cho hồ sơ doanh nghiệp

Gateway prefix: /company-membership. SA quản lý; applicant chỉ đọc/sửa hồ sơ của mình. BE kiểm tra quyền qua IAM.

## Danh mục SA
- GET /api/admin/registration-document-types?search=&status=&page=1&pageSize=20 → {items,page,pageSize,total}.
- POST /api/admin/registration-document-types → {name,description?,status:"ACTIVE"|"INACTIVE",isRequired?:boolean}.
- PUT /api/admin/registration-document-types/{id} → cùng dữ liệu, thêm version bắt buộc. Bỏ isRequired nghĩa là giữ yêu cầu cũ; loại mới mặc định không bắt buộc.
- DELETE /api/admin/registration-document-types/{id} → {version}.
- Mỗi loại có {documentTypeId,code,name,description,status,isRequired,isSystemRequired,version}. Code do BE sinh. Không nhận code hoặc isSystemRequired do client gửi.
- Giấy đăng ký doanh nghiệp isSystemRequired=true: luôn ACTIVE và isRequired=true, không xóa/bỏ bắt buộc.
- Loại bổ sung: SA bật/bỏ isRequired; loại bắt buộc phải ACTIVE. Bỏ bắt buộc trước khi ngừng dùng/xóa. Loại đã có tệp tham chiếu không xóa (DOCUMENT_TYPE_IN_USE), có thể ngừng sử dụng.

## Checklist dùng chung
GET /api/business-registrations/{id} (và GET SA tương ứng) trả RegistrationView có documentChecklist khi hồ sơ chưa APPROVED:
```
{
  types: [{documentTypeId, code, name, description, status, isRequired, isSystemRequired, version}],
  missingTypes: [{code, name}],
  isComplete: boolean
}
```
Types chỉ gồm loại ACTIVE. Mỗi loại bắt buộc cần ít nhất một tài liệu đã lưu có document_type đúng code. Tệp trùng cùng loại không thay thế loại khác. isComplete chỉ true khi có danh mục bắt buộc hợp lệ và missingTypes rỗng. APPROVED trả checklist null: không vô hiệu hồ sơ đã được duyệt khi SA thay đổi yêu cầu sau đó.

Web kiểm tra checklist để khóa cả nút Tiếp tục và bước Kiểm tra và gửi; gọi lại GET hồ sơ trước khi chuyển bước. Mobile khóa Nộp hồ sơ/Gửi lại theo cùng isComplete. Upload, xóa, chỉnh sửa và reload đều làm mới hồ sơ. Nếu SA đổi yêu cầu khi màn hình cũ còn mở, BE vẫn chặn submit/approve bằng kiểm tra hiện tại; client tải lại để hiện loại thiếu.

POST submit/resubmit/approve thiếu loại → 400 REGISTRATION_DOCUMENTS_REQUIRED. Danh mục thiếu cấu hình bắt buộc → 503 DOCUMENT_TYPE_CATALOG_UNAVAILABLE. Submit/review và đổi danh mục dùng cùng transaction advisory lock để kiểm tra và chuyển trạng thái không chạy xen kẽ thay đổi cấu hình.

## File và dọn API
POST multipart /api/business-registrations/{id}/documents/upload: version, documentType (code từ checklist), file PDF/PNG/JPEG tối đa 10 MB. Loại không tồn tại/ngừng dùng → 409 DOCUMENT_TYPE_NOT_ACTIVE. Tài liệu cũ vẫn đọc đúng tên loại.

GET documents và approvedBusinessRegistration.documents trả {documentId,documentType,documentTypeName,isRequired,fileName,contentType,uploadedAt}; không chứa ObjectKey/checksum trong danh sách.

Đã bỏ GET /api/registration-document-types: các giao diện đăng ký dùng trực tiếp types và kết quả kiểm tra trong RegistrationView, tránh hai nguồn dữ liệu riêng. Đã bỏ JSON POST /api/business-registrations/{id}/documents; upload dùng multipart thật. Không áp dụng danh mục này cho AI/chat.
