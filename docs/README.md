# Mục lục tài liệu Backend

Người mới nên đọc theo thứ tự: [cài đặt lần đầu](cai-dat/CAU-HINH-BACKEND-LAN-DAU.md), [seed dữ liệu demo](cai-dat/CHAY-SEED-DEMO.md), rồi tài liệu nghiệp vụ của phần mình làm.

## Cài đặt (`cai-dat`)

| Tài liệu | Nội dung |
|---|---|
| [Cài đặt Backend lần đầu](cai-dat/CAU-HINH-BACKEND-LAN-DAU.md) | Dựng toàn bộ Backend trên máy Windows mới |
| [Cài khi không có bundle dữ liệu](cai-dat/CAI-DAT-KHONG-CO-BUNDLE.md) | Tự tạo bộ khóa và dữ liệu khi chưa có image demo riêng |
| [Chạy 9 service và Gateway](cai-dat/CHAY-BACKEND-CONSOLE-SWAGGER.md) | Chạy bằng PowerShell, mở Swagger |
| [Tự khởi tạo database](cai-dat/DATABASE-STARTUP.md) | Quyền, migration và thứ tự khởi động |
| [Seed dữ liệu nền](cai-dat/SYSTEM-SEEDS.md) | Danh mục có sẵn của từng service |
| [Seed dữ liệu demo](cai-dat/CHAY-SEED-DEMO.md) | Tạo hiệp hội, doanh nghiệp mẫu |
| [Tạo Super Admin](cai-dat/SUPER-ADMIN-BOOTSTRAP.md) | Tài khoản quản trị đầu tiên và MFA |

## Vận hành (`van-hanh`)

| Tài liệu | Nội dung |
|---|---|
| [Triển khai production](van-hanh/TRIEN-KHAI-PRODUCTION.md) | Đưa hệ thống lên VPS từng bước |
| [Theo dõi VPS](van-hanh/THEO-DOI-VPS.md) | Kiểm tra hằng ngày, sao lưu, khôi phục, xử lý sự cố |
| [CI/CD](van-hanh/CI-CD.md) | Các workflow build, test và triển khai |
| [Redis](van-hanh/REDIS-OPERATIONS.md) | Cache, khóa và giới hạn tần suất |
| [Thông báo đẩy Firebase](van-hanh/CAU-HINH-FCM.md) | Cấu hình trên máy dev, Docker và VPS |
| [Webhook PayOS trên máy local](van-hanh/PAYOS-WEBHOOK-LOCAL.md) | Nhận webhook khi chạy local |
| [Đồng bộ thanh toán PayOS](van-hanh/DONG-BO-THANH-TOAN-PAYOS.md) | Cách hệ thống xác nhận kết quả thanh toán |
| [Giới hạn và định hướng](van-hanh/GIOI-HAN-VA-DINH-HUONG.md) | Phạm vi hiện tại và hướng phát triển |

## Nghiệp vụ (`nghiep-vu`)

| Tài liệu | Nội dung |
|---|---|
| [Vòng đời hiệp hội](nghiep-vu/VONG-DOI-HIEP-HOI.md) | Khởi tạo, đình chỉ, đóng, mở lại |
| [Vòng đời hồ sơ doanh nghiệp](nghiep-vu/VONG-DOI-HO-SO-DOANH-NGHIEP.md) | Đăng ký, duyệt, đổi thông tin, xác minh lại |
| [Hồ sơ doanh nghiệp đã tinh gọn](nghiep-vu/HO-SO-DOANH-NGHIEP-TINH-GON.md) | Những phần đã bỏ khỏi hồ sơ |
| [Vòng đời hội viên](nghiep-vu/VONG-DOI-HOI-VIEN.md) | Rời, tạm ngưng, khôi phục, gia nhập lại |
| [Hội viên và ngành nghề](nghiep-vu/HOI-VIEN-VA-NGANH-NGHE.md) | Danh mục ngành nghề |
| [Hạn mức gói và tài liệu trợ lý AI](nghiep-vu/MEMBERSHIP-BENEFITS-AND-AI-KNOWLEDGE.md) | Quyền lợi theo gói hội viên |
| [Đổi gói hội viên](nghiep-vu/membership-package-changes.md) | API mua, gia hạn và đổi gói |
| [Vòng đời cộng đồng](nghiep-vu/VONG-DOI-CONG-DONG.md) | Tin tức, thông báo, khảo sát, biểu quyết, sự kiện |
| [Tin tức hiệp hội](nghiep-vu/TIN-TUC-HOAN-THIEN.md) | Hướng dẫn sử dụng |
| [B2B giữa doanh nghiệp](nghiep-vu/B2B-BUSINESS-POSTS.md) | Bài muốn mua, muốn bán |
| [Ghép đối tác B2B](nghiep-vu/GHEP-DOI-TAC-B2B.md) | Cách xếp hạng gợi ý đối tác |
| [Khoản thu và hủy hóa đơn](nghiep-vu/THU-HIEP-HOI-VA-HUY-HOA-DON.md) | Phần tài chính của Super Admin và hiệp hội |

## AI (`ai`)

| Tài liệu | Nội dung |
|---|---|
| [Vận hành AI dùng chung](ai/AI-MODEL-RUNTIME.md) | Model, cấu hình, bảo mật |
| [Chính sách và hạn mức](ai/AI-USAGE-POLICY.md) | Lượt hỏi theo gói và chu kỳ |
| [Chatbot tài liệu hiệp hội](ai/AI-CONVERSATION-PIPELINE.md) | Các bước từ câu hỏi đến câu trả lời |
| [Độ chính xác hỏi đáp](ai/AI-ANSWER-ACCURACY.md) | Cách chọn bằng chứng |
| [AI giải thích kết quả](ai/AI-EXPLANATION-ASYNC.md) | Xử lý nền và thời gian phản hồi |
| [Huấn luyện phân loại hội viên](ai/MEMBER-RENEWAL-TRAINING.md) | Dữ liệu, cách huấn luyện và kết quả |

## Tra cứu

- [API Design](api-design/README.md): từng API của chín service, kèm sơ đồ.
- [Bằng chứng vận hành và đo tải 29/12/2026](evidence/2026-12-29/README.md).
