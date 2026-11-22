# Danh mục giấy tờ hồ sơ doanh nghiệp

Gateway prefix: /company-membership. SA quản lý danh mục; applicant chỉ đọc/sửa hồ sơ của mình. BE xác minh quyền qua IAM.

- GET /api/admin/registration-document-types?search=&status=&page=1&pageSize=20 trả {items,page,pageSize,total}.
- POST /api/admin/registration-document-types nhận {name,description?,status:"ACTIVE"|"INACTIVE",isRequired?:boolean}.
- PUT /api/admin/registration-document-types/{id} nhận cùng dữ liệu và version. Bỏ isRequired khỏi request nghĩa là giữ giá trị hiện có; loại mới mặc định không bắt buộc.
- DELETE /api/admin/registration-document-types/{id} nhận {version}. Bỏ bắt buộc trước khi xóa; loại có tài liệu tham chiếu không xóa được (DOCUMENT_TYPE_IN_USE), có thể ngừng sử dụng.
- Mỗi loại trả {documentTypeId,code,name,description,status,isRequired,version}. Code được BE sinh và giữ ổn định.
- SA bật/tắt bắt buộc cho mọi loại, kể cả Giấy chứng nhận đăng ký doanh nghiệp. Loại bắt buộc phải ACTIVE; muốn ngừng sử dụng phải bỏ bắt buộc trước hoặc trong cùng request.

## Kiểm tra hồ sơ
GET /api/business-registrations/{id} và GET SA tương ứng trả documentChecklist cho hồ sơ chưa APPROVED:
```
{ types: [{documentTypeId,code,name,description,status,isRequired,version}],
  missingTypes: [{code,name}], isComplete: boolean }
```
Types gồm các loại ACTIVE. Mỗi loại có isRequired=true cần một tệp đã lưu đúng code; mỗi loại chỉ được tải một file trong hồ sơ đăng ký. isComplete=true khi missingTypes rỗng, kể cả khi SA không chọn loại nào bắt buộc hoặc danh mục đang trống.

Web/Mobile dùng cùng isComplete để cho tiếp tục/nộp/nộp lại; Web đọc lại hồ sơ trước khi sang bước kiểm tra. BE submit/resubmit/approve kiểm tra cấu hình hiện tại và dữ liệu tệp; thiếu loại trả 400 REGISTRATION_DOCUMENTS_REQUIRED. Thay đổi danh mục và chuyển trạng thái dùng chung transaction advisory lock. Hồ sơ APPROVED không bị yêu cầu nộp lại khi danh mục đổi; checklist trả null.

POST multipart /api/business-registrations/{id}/documents/upload nhận version, documentType từ checklist, file PDF/PNG/JPEG tối đa 10 MB. Loại không tồn tại/ngừng dùng trả 409 DOCUMENT_TYPE_NOT_ACTIVE. Tài liệu cũ vẫn đọc đúng tên loại; danh sách không chứa ObjectKey/checksum.

Nếu loại đã có file, BE trả 409 DOCUMENT_TYPE_ALREADY_UPLOADED. Kiểm tra được thực hiện cả trước lưu file và trong transaction serialized khi thêm metadata, giữ optimistic version để hai lần tải đồng thời không tạo thêm file cùng loại. Web/Mobile chỉ cho chọn loại chưa có file. Muốn thay file, xóa file cũ bằng thao tác hiện có rồi tải file mới. Giấy tờ nhiều trang nên gộp thành một PDF.

Đối với hồ sơ xác minh lại/thay đổi của doanh nghiệp đã xác minh: mỗi loại chỉ có một file mới trong từng lần nộp. Tài liệu đã nộp trước đó được giữ trong lịch sử và không bị xóa; khi SA yêu cầu bổ sung, chủ doanh nghiệp có thể nộp một file mới cho cùng loại trong lần bổ sung. uploadableDocuments loại trừ các loại đã có file mới trong lần hiện tại.

Thay đổi này không đổi schema, không cần migration. Các file trùng từ trước không tự bị chọn/xóa; người gửi có thể dùng Xóa tệp ở hồ sơ còn cho phép sửa để giữ đúng file mong muốn.

GET documents và approvedBusinessRegistration.documents trả {documentId,documentType,documentTypeName,isRequired,fileName,contentType,uploadedAt}.
Danh mục chỉ lấy từ RegistrationView; không có GET /api/registration-document-types hoặc JSON POST /documents cũ. Không áp dụng danh mục này cho AI/chat.
