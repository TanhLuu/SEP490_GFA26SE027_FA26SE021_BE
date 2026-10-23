# Bộ test tối giản dùng cho Report 5

> **Điều chỉnh phạm vi ngày 23/10/2026:** người dùng yêu cầu tối giản trực tiếp test BE rồi phản ánh đầy đủ những ca còn giữ vào ba mẫu. Vì vậy **36 ca dưới đây chỉ là bộ smoke v1**, không phải toàn bộ BE sau tối giản. Các báo cáo đã điền từ v1 chưa đáp ứng phạm vi mới. Xem [bản rà soát ba mẫu và đơn đồ án](../../../plans/report5-tc-scope-20261023.md) cùng `scope-v2.json`: khung thiết kế 202 ca / 24 nhóm (120 UT, 63 IT, 19 ST), **chưa sửa/xóa bộ test nguồn và chưa chạy bộ v2**. Không lấy 28 Passed của v1 gán sang v2. Số lượng cuối cùng phải đối chiếu source và runtime, không phải quota cố định.

Theo phạm vi người dùng chốt, **ba mẫu Report 5 chỉ lấy test Backend**. Bộ đại diện có **36 ca**, dùng lại test đang có; không đưa test giao diện Web/mobile vào báo cáo:

| File báo cáo | Danh sách | Cách chạy | Số ca |
|---|---|---|---:|
| `Report5_Unit Test.xls` | UT-01 đến UT-20 | Tự động | 20 |
| `Report5_Test Report.xlsx` | IT-01 đến IT-08 | Tự động | 8 |
| `Report5_Test Report.xlsx` | ST-01 đến ST-08 | Thực hiện trên môi trường thật | 8 |
| `Report5_Test Documentation.docx` | Phạm vi, chiến lược, môi trường, kế hoạch, kết quả của các nhóm trên | Tổng hợp từ kết quả thực tế | Không cộng thêm ca |

**Không xem 36 ca là số lượng do trường quy định hay tuyên bố bao phủ mọi yêu cầu.** Trước khi nộp, đối chiếu danh sách với phạm vi Backend và mã yêu cầu chính thức của nhóm. Các yêu cầu có rủi ro khác nhau có thể cần thêm ca riêng.

## Một lệnh chạy

Từ repo BE trên Windows:

```powershell
.\tests\report5\Run-Report5.ps1
```

Nếu máy hạn chế chạy PowerShell script:

```powershell
services/ai-service/.venv/Scripts/python.exe tests/report5/run.py
```

Xem riêng hoặc chạy từng phần:

```powershell
.\tests\report5\Run-Report5.ps1 -List
.\tests\report5\Run-Report5.ps1 -Suite unit
.\tests\report5\Run-Report5.ps1 -Suite other
```

Mỗi lượt có thư mục mới trong `.artifacts/report5/`; không ghi đè bằng chứng cũ. Mở [kết quả gần nhất](../../.artifacts/report5/LATEST.md), rồi dùng:

- `Unit-Test.csv`: điều kiện/dữ liệu, hàm, kết quả mong đợi, loại N/A/B, kết quả và vị trí test để điền `.xls`.
- `Functions.csv`: danh sách hàm chính, mã sheet ngắn và các ca tương ứng để điền sheet Functions của mẫu Unit. Các phép kiểm tra bổ sung của cùng fixture vẫn có thể gọi hàm liên quan được ghi ở cột Hàm/đối tượng.
- `Test-Report.csv`: mô tả, bước thực hiện, tiền điều kiện, kết quả mong đợi và kết quả chạy để điền `.xlsx`.
- `Test-Documentation.md`: nội dung ngắn để viết năm phần của Word. Điền nhân sự, phiên bản môi trường và lịch kiểm thử thực tế.
- `results.json`: kết quả có cấu trúc, ánh xạ từng mã đến nguồn và bằng chứng.

`catalog.py` là nơi khai báo duy nhất. Mỗi selector nguồn chỉ xuất hiện một lần. Tên ca/điều kiện bằng tiếng Việt; tên selector giữ nguyên để chạy được test gốc. Không phải tìm từng test trong hàng trăm file.

## Phạm vi và kết quả cần hiểu đúng

- Unit dùng quy tắc thật với fixture/mocks đã kiểm soát. Một Fact có thể kiểm tra một bộ giá trị cùng quy tắc; không cộng mỗi assertion thành một test riêng.
- Chỉ chạy `dotnet test` và `pytest`; đã bỏ lựa chọn Web/mobile và phần chạy/đọc kết quả Vitest/Flutter khỏi công cụ Report 5.
- Tám ca tích hợp BE kiểm tra IAM, Company, Billing, Community, B2B, Platform và Notification. Ghi rõ SQLite, PostgreSQL, mediator, IAM và PayOS được kiểm soát trong từng ca; không dùng chúng để kết luận toàn bộ RLS hoặc nhà cung cấp thật đã đạt.
- IT-02/IT-03 dùng fixture tạo/dọn container PostgreSQL và DB test riêng đã được người dùng cho phép. Cần Docker đang chạy và image `pgvector/pgvector:pg18`; không chạm DB ứng dụng. Các ca còn lại dùng test host/fixture được kiểm soát, không cần cài Web hoặc Flutter.
- ST-01 đến ST-08 bao gồm luồng thật, cô lập tenant, model AI thật, hiệu năng, backup/restore, broker, Redis và chuyển phiên bản. Chưa có bằng chứng thì giữ **Chưa chạy**. Runner không tự bật/tắt container hoặc tác động dữ liệu ứng dụng cho các ca này.
- Mã thoát 0 nghĩa là các ca tự động được chọn đã đạt. Nó không biến ca thủ công thành Đạt. Lượt `unit` hay `other` chỉ ghi kết quả của phần được chạy; phần còn lại giữ Chưa chạy.
- Thiếu kết quả, sai selector, trùng kết quả, Skip hoặc runner lỗi đều không được tính Đạt. Không dùng kết quả cũ để bù cho lượt lỗi.
- Log thô được lưu riêng để chẩn đoán, không đưa vào báo cáo. Dùng bảng kết quả đã lọc; không sao chép credential, chữ ký, token hoặc dữ liệu cá nhân vào hồ sơ báo cáo.

## Những gì đã rút gọn

Chọn đại diện theo quy tắc thay vì chép mọi biến thể validation. Chỉ mô tả hành vi BE và hạ tầng trong Excel; không đưa kiểm tra layout, widget, BLoC hoặc component giao diện vào các mẫu này. Không chọn các kiểm tra chi tiết triển khai, migration hoặc hợp đồng lặp lại làm ca báo cáo riêng.

Bộ hồi quy tiếp tục bảo vệ chương trình. Đợt [rà soát nguồn test ngày 22/10](../TEST-SIMPLIFICATION.md) đã gộp các bảng dữ liệu cùng quy tắc và hợp nhất kiểm tra loại tệp bị lặp; giữ các giá trị thử. Web/mobile chỉ cần kiểm tra gọn các luồng chính và lỗi ảnh hưởng trực tiếp người dùng khi có thay đổi; không mở rộng số test để điền báo cáo BE. Không xóa kiểm tra độc lập có ích hoặc đổi CI mặc định chỉ để giảm số lượng.

## Lưu ý với ba mẫu gốc

- Excel Test Report có ô `#REF!`, công thức vòng 2/3 đang đọc cột vòng 1 và công thức có thể đếm cả dòng tiêu đề nhóm: sửa khi điền mẫu.
- 15 cột ca của mẫu Unit và 3 vòng của Test Report là bố cục mẫu, không phải số ca/vòng bắt buộc. Chỉ ghi vòng thực sự chạy.
- `Test coverage` của mẫu là tỷ lệ ca đã thực hiện, không phải code coverage. Không giữ số liệu minh họa hoặc điền Passed khi chưa chạy.
- Giá trị mẫu `100 test cases/KLOC` cần đối chiếu hướng dẫn môn học; không coi nó là yêu cầu đã được xác nhận.
- Hai CSV là dữ liệu để điền mẫu, không thay thế ba tài liệu cuối cùng. Chưa chỉnh sửa các file gốc trong Downloads.

## Kiểm tra công cụ chạy

```powershell
services/ai-service/.venv/Scripts/python.exe -m unittest discover -s tests/report5 -p test_runner.py -v
```

Các test công cụ này kiểm tra chống báo Đạt nhầm và xuất dữ liệu; không cộng vào số ca nghiệp vụ Report 5.

## Ba báo cáo đã điền theo mẫu

**Lịch sử v1:** ba file dưới đây phản ánh 36 ca smoke, chưa phải bản đầy đủ sau tối giản source theo yêu cầu mới. Giữ lại làm bằng chứng, không dùng để kết luận đã hoàn tất v2.

Bản ngày 23/10/2026 nằm trong [outputs/report5-20261023](../../../outputs/report5-20261023), giữ đúng ba định dạng `.docx`, `.xls`, `.xlsx`; các mẫu gốc trong Downloads không thay đổi.

- Word trình bày phạm vi BE, chiến lược, môi trường, kế hoạch và phân tích kết quả.
- Unit Test có 20 ca, ánh xạ vào 16 sheet hàm UF01–UF16.
- Test Report có 8 ca tích hợp và 8 ca hệ thống; vòng 2/3 để trống vì chưa chạy.

Bằng chứng chạy lại: `.artifacts/report5/report5-20261023-template-alignment/results.json` — **28 Passed, 0 Failed, 8 Pending**. Tám ca hệ thống vẫn phải thực hiện và ghi bằng chứng trước khi kết luận nghiệm thu; không dùng kết quả unit/integration để tự đánh dấu chúng đạt. Theo yêu cầu người dùng, tên người phụ trách, mã nhóm và thông tin phê duyệt được để trống để bổ sung sau; nội dung nhiệm vụ theo vai trò vẫn có trong Word.

Các công thức thống kê, mã ca và kết quả được đối chiếu giữa hai workbook và Word. Bỏ số liệu/biểu đồ minh họa sai, sửa tham chiếu lỗi và định dạng kế thừa từ dòng mẫu. Hạn mức test/KLOC và LOC để N/A khi chưa có phép đo được xác nhận; không đưa số đo giả vào báo cáo.
