# Đọc nhiều tài liệu — kiểm chứng 18/11/2026

Đã triển khai BE → Company/Gateway → Mobile và Web. Chatbot vẫn chỉ có nguồn tài liệu
hiệp hội ACTIVE được cấp quyền. Không thêm business tools, không reset DB/quota/lịch sử,
không tự thay phiên bản tài liệu và không thay lựa chọn model/chính sách SA đã lưu.

## Hành vi mới

- Planner chọn nhiều tài liệu hoặc ALL; câu hỏi tiếp nối vẫn phải truy hồi lại nguồn hiện hành.
- Đọc theo lô nguyên văn, tổng hợp JSON qua LangChain, nguồn gắn riêng với từng đoạn trả lời.
- Context từ 6000 lên trần 12000 ký tự/lô, còn bị chặn bởi cửa sổ model và chỗ dành cho đầu ra.
  Kho lưu tối đa 200000 ký tự/tệp không trở thành một prompt 200000 ký tự.
- Trần triển khai 40 chunk/8 lô, tối đa hai phần nguồn/lô, 16 trích dẫn; tra cứu thường tối đa
  3 lô, giải thích/tóm tắt mục tối đa 4, so sánh/tóm tắt toàn tài liệu tối đa 8. Timeout AI 180 giây.
- `readCoverage` và thông báo partial cho biết giới hạn thực tế. Không cam kết đọc hết mọi file.
- Quyền/phiên bản/hash được kiểm tra lại từng lô và trước giao dịch ghi đáp án. Company kiểm tra
  tài liệu ACTIVE/phiên bản cùng owner/company/membership lần cuối trước khi trả nội dung.
- Chỉ công bố nội dung ở kết quả cuối; progress không chứa nháp. Retry giữ khóa yêu cầu;
  một câu hỏi thành công trừ một lượt Company, không nhân theo số lần đọc.
- Mobile ưu tiên: tiến độ tìm/đọc/tổng hợp, nguồn riêng từng đoạn qua bottom sheet, coverage,
  thời gian chờ phù hợp. Web và cấu hình chỉ xem của SA đã đồng bộ, gồm DTO proxy Platform.
- Gỡ helper đọc một tài liệu/tóm tắt cũ và retrieval trùng lặp. DOCX mới giữ hàng bảng cùng
  nhãn cột; file đã index cần tải phiên bản mới để áp dụng parser mới, không sửa chunk cũ ngầm.

## Kiểm thử

| Phần | Kết quả |
|---|---|
| AI unit/component | 202 đạt; thêm kiểm tra quote nguyên văn, nguồn theo đoạn, ngân sách, thu hồi/version, hủy, planner lỗi/cắt JSON, LangChain schema và bảng DOCX |
| Company unit | 247 đạt; gồm kiểm tra progress và không phát delta trước xác minh quyền cuối |
| Platform unit | 280 đạt; gồm giữ các giới hạn mới qua typed proxy và bỏ field social cũ |
| Mobile | analyzer `No issues found`; toàn bộ 258 kiểm thử đạt, có test màn 360×720 cho progress/nguồn theo đoạn |
| Web | build, typecheck test, lint các file sửa đạt; 20 kiểm thử AI/SA/kiến trúc đạt |
| Runtime | 11 health endpoint trả 200 sau cập nhật |

Full Web suite từng có lỗi có sẵn ở `associationSidebar.test.tsx` về nhãn hiệp hội tạm đình chỉ;
lần này chỉ chạy nhóm liên quan và kiến trúc, không tuyên bố toàn bộ Web suite đã sạch.
Build Android còn cảnh báo plugin Kotlin/Firebase có sẵn; không đổi dependency hoặc pubspec.lock.
Build/test .NET có cảnh báo EF1002 có sẵn ở Tenancy, không phát sinh từ luồng chat mới.

## Kiểm tra model và API thật

Dùng một tài khoản demo và cuộc trò chuyện riêng, không gửi tin nhắn vào cuộc trò chuyện trên máy người dùng.
Model đang cấu hình là qwen2.5:3b; không tải hoặc tự đổi sang model khác.

| Thử qua Gateway | Kết quả |
|---|---|
| Hỏi tên đề tài | done sau 23,1 giây; tên trùng đoạn nguyên văn; 1 citation có supports |
| Tóm tắt các tài liệu | done sau 98,4 giây; 3 citations; đây là tổng hợp phần được đọc, chưa đánh giá ngữ nghĩa độc lập |
| Độ phủ cả hai lượt | phạm vi 4 tài liệu, đọc 6/50 chunk ứng viên bằng 3 lô; partial=true |
| Hạn mức | mỗi lượt thành công trừ đúng 1; replay cùng clientRequestId trả 200 và không trừ thêm |
| Trước khi sửa schema/budget | từng gặp planner cắt JSON và synthesis không hợp lệ; yêu cầu lỗi được trả lượt; đã xử lý planner fallback, schema LangChain và thử lại hai lượt trên |

Planner fallback có thể quay về ANSWER thay vì hiểu đúng thao tác tóm tắt; khi đó chỉ đọc phần
nguồn theo giới hạn tra cứu và vẫn báo partial. Hai lượt smoke không chứng minh mọi câu hỏi tiếp nối,
so sánh, xung đột hoặc liên kết tên/email đều chính xác. Quote có thật và nguồn đúng danh tính
không đồng nghĩa mọi diễn giải của model đều được nguồn chứng minh. Model 3B vẫn có thể trả lời sai;
cần bộ đánh giá độc lập rộng hơn trước khi cam kết chất lượng ngữ nghĩa.

## Thiết bị

APK debug đã build với Gateway USB `http://127.0.0.1:5001`, kiểm tra cùng chứng thư ký,
cài đè `adb install -r` trên Xiaomi 21061119AG, thiết lập reverse cổng 5001 và mở ứng dụng.
Ứng dụng đang có tiến trình chạy; giữ dữ liệu ứng dụng. Không đăng nhập thay người dùng hoặc
gửi thử trong cuộc trò chuyện thật trên điện thoại. Giao diện mới được kiểm tra bằng widget tests;
smoke chat thật chạy qua Gateway trên cuộc trò chuyện demo riêng.

Không stage, commit hoặc push trong đợt triển khai này.
