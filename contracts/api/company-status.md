# Trạng thái doanh nghiệp

Gateway prefix: `/company-membership`. Company chỉ có `PENDING_VERIFICATION` (chờ duyệt),
`ACTIVE` (hoạt động) và `SUSPENDED` (đình chỉ).

SA duyệt hồ sơ để chuyển sang ACTIVE; `POST /api/admin/companies/{id}/suspend` và `/restore`
chuyển ACTIVE ↔ SUSPENDED, vẫn yêu cầu lý do và version. Khóa tài khoản IAM và trạng thái hội viên độc lập.
Danh sách doanh nghiệp đã duyệt chỉ lọc ACTIVE/SUSPENDED; trạng thái cũ `DEACTIVATED` và giá trị số 3 trả 400.
Snapshot B2B và các client kiểm tra hoạt động không chấp nhận trạng thái doanh nghiệp đã bỏ.

Migration `RemoveDeactivatedCompanyStatus` thu hẹp `CK_Company_status` trên `public.Company`;
Company là dữ liệu dùng chung, không có bản riêng trong schema hiệp hội. Migration không chuyển trạng thái,
không xóa hồ sơ hay lịch sử. Nếu DB còn bản ghi DEACTIVATED, nâng cấp thất bại và rollback để xử lý rõ ràng
trước khi thử lại; không tự coi doanh nghiệp đó là ACTIVE. Down chỉ mở lại constraint cũ.
