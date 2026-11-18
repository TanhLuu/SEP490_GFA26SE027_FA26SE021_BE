# Chọn tài liệu và giới hạn lưu 5 tài liệu

Đã triển khai BE, Mobile ưu tiên và Web. Mobile mặc định tất cả tài liệu được phép đọc;
bảng chọn có tìm tên, checkbox từng tài liệu, Chọn tất cả/Bỏ chọn tất cả, Hủy/Áp dụng.
Phải chọn ít nhất một file để áp dụng. Bản nháp lựa chọn không tác động câu hỏi cho đến
khi áp dụng. Đổi bộ tài liệu kết thúc cuộc trò chuyện cũ; giữ nội dung đang nhập và tạo
hội thoại mới khi gửi tiếp. Retry chưa rõ kết quả khóa thay đổi lựa chọn.

Giới hạn lưu Company `AssociationKnowledge:MaxDocumentsPerTenant=5`, tính mọi trạng thái.
Runtime cũng đặt override 5 để không bị cấu hình dev cũ ghi đè. Giữ nguyên tài liệu đã có;
đủ/vượt 5 chặn upload thêm, thay phiên bản không chiếm thêm chỗ, purge giải phóng chỗ.

## Phạm vi và quyền

- GET `/company-membership/api/companies/{company}/tenants/{tenant}/ai/documents` chỉ trả
  documentId/title/sourceVersion của tài liệu ACTIVE, sau kiểm tra owner/company/membership.
- `documentIds=null` hoặc thiếu là tất cả nguồn được phép hiện tại. Danh sách explicit
  phải gồm 1–5 GUID khác nhau, đang ACTIVE và đúng tenant. Sai bị chặn trước giữ hạn mức;
  kiểm tra lại trước gọi AI. Không bỏ ID sai rồi mở rộng thành tất cả.
- AI tiếp tục kiểm tra allowlist. Lựa chọn chỉ thu hẹp; planner ALL không vượt phạm vi đã chọn.
  Lựa chọn đã chuẩn hóa được ràng buộc với idempotency. Citation ngoài bộ đã chọn bị từ chối.
- API cũ thiếu documentIds vẫn giữ hành vi tất cả. Dữ liệu tài liệu và hội thoại không cần migration.
- Hai file mới có cùng tiêu đề vẫn phân biệt bằng ID; UI hiển thị phiên bản từ metadata.

## Kiểm chứng

| Phần | Kết quả |
|---|---|
| AI | 208 kiểm thử đạt; có thu hẹp allowlist, danh sách rỗng/sai/6 ID, duplicate và conflict đổi lựa chọn |
| Company | 252 kiểm thử đạt; metadata an toàn, owner/membership, ID ngoại tenant/inactive, không trừ lượt khi sai, upload bị chặn ở 5 hoặc 6 tài liệu cũ |
| Mobile | analyzer No issues found; toàn bộ 266 kiểm thử đạt; chọn/Hủy/Áp dụng, giữ bản nháp, scope khi retry, tài liệu bị gỡ, lỗi catalog/deactivate, 320px/2x/keyboard |
| Web | 23 kiểm thử chat/SA/kiến trúc đạt; lint phần sửa sạch; Vite bundle đạt |
| Runtime | 11 health endpoint trả 200 sau cập nhật BE |

`npm run build` và test typecheck Web còn bị chặn bởi hai lỗi TS2339 tại
`src/features/community/pages/EventAdminPages.tsx:242` và `:245`: `EventDto` không có
`location`. Đây là phần sự kiện đang có thay đổi ngoài task; giữ nguyên và không tuyên bố
full build TypeScript đã đạt. Vite dev vẫn chạy; nhóm kiểm thử chat đã đạt.

Smoke Gateway dùng một tài khoản/cuộc trò chuyện demo riêng: catalog trả 4 tài liệu và chỉ
ba field metadata; [] trả 400, GUID không được cấp quyền trả 409, cả hai giữ nguyên lượt.
Yêu cầu chọn một tài liệu trả 200, mọi citation thuộc đúng ID đó; trừ một lượt. Replay cùng
payload không trừ thêm; đổi ID bằng cùng clientRequestId trả 409. Coverage xác nhận chỉ đọc
một tài liệu. Lượt này mất 46,6 giây. Đây là kiểm tra phạm vi, contract và hạn mức, không
phải kiểm định độ đúng ngữ nghĩa: model vẫn có thể tạo lời đáp thiếu nội dung; lần smoke
đã có một lời dẫn tên đề tài chưa đầy đủ. Việc chọn nguồn không thay thế đánh giá chất lượng model.

APK debug đã build với Gateway USB và bộ chọn mới. Cài đè bằng cùng khóa ký, giữ dữ liệu;
receipt cài đặt ở `.tmp/document-mobile-install/receipt.json` trong workspace. Không gửi tin
nhắn thử vào cuộc trò chuyện thực của người dùng. Giới hạn backend vẫn là ranh giới quyền đọc.

Chưa stage/commit/push trong đợt thay đổi này.
