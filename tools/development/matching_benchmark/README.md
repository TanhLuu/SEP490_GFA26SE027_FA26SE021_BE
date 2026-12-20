# Benchmark gợi ý đối tác B2B (AI matching)

Đo chất lượng gợi ý đối tác trên một bộ tình huống cố định. Bộ đo gọi đúng các hàm của ứng dụng, không dùng bản sao
viết lại, nên kết quả phản ánh code hiện tại. Chạy lại sau mỗi thay đổi về matching và trước khi demo.

## Chạy

Cần có Ollama với hai model `qwen2.5:3b` và `nomic-embed-text`, cùng một PostgreSQL bất kỳ. Script lấy chuỗi kết nối
theo thứ tự: biến `ConnectionStrings__DefaultConnection`, rồi file cấu hình local-dev mà `Start-Ai.ps1` dùng.
Bộ đo chỉ dùng PostgreSQL để tính `ts_rank_cd` trên chuỗi đưa vào, không đọc hay ghi bảng nào.

```powershell
services/ai-service/.venv/Scripts/python.exe tools/development/matching_benchmark/run.py
# so với một lần chạy trước:
services/ai-service/.venv/Scripts/python.exe tools/development/matching_benchmark/run.py --compare .local/matching-benchmark/baseline.json
```

Kết quả được ghi vào `.local/matching-benchmark/result-<thời gian>.json`. Thư mục này nằm ngoài git.

Các tham số: `--model` (mặc định `qwen2.5:3b`), `--embedding` (mặc định `nomic-embed-text`), `--url` (mặc định
`http://127.0.0.1:11434/v1`), `--output` và `--compare`.

## Đo những gì

| Bước | Code được gọi |
|---|---|
| Văn bản bài đăng gửi sang AI | `MatchingText.Post` / `MatchingText.Query` (B2B, qua `b2b/`) |
| Chuẩn hóa, chia đoạn | `normalize_match_text`, `fragments` |
| Lọc danh mục | `category_compatible`, `other_category` (cùng quy tắc với điều kiện SQL và BasicMatching) |
| Điểm từ khóa | `lexical_expression(product_label(...))` + `ts_rank_cd` của PostgreSQL |
| Điểm ngữ nghĩa | embedding thật + `query_vector` + cosine |
| Điểm tổng, cộng danh mục, ngưỡng | `combined_score`, `category_score`, `meets_minimum` |
| Quy tắc máy móc, quy tắc tiêu đề | `rule_verdict` (`equipment_mismatch`, `titles_related`) |
| Xác minh sản phẩm bằng LLM (SAME/PARTIAL/DIFFERENT) | `product_fit_request` + `ProductFitValidator` + `fitted`, qua `LangChainOpenAiTransport` như service |
| Mỗi công ty một bài, xếp hạng | `MatchingService.best` |
| Hậu kiểm, điều kiện giao dịch, kế hoạch nguồn cung | `MatchingResponseValidation.Validate`, `TradeConditions`, `SupplyPlans` (B2B) |
| Gợi ý dự phòng khi AI tắt | `BasicMatching.Rank` (B2B) |

Mỗi chủ đề được B2B hậu kiểm hai lần:

- **pipeline**: danh sách AI thực sự trả về.
- **oracle**: mọi bài đúng (Y/P) đều được chấp nhận, kèm điểm thật. Khi điểm bằng nhau, bài "kém hơn" theo mục tiêu thứ
  tự được xếp trước. Cách này cho phép đo riêng thứ tự hiển thị, không phụ thuộc vào kết quả xác minh sản phẩm.

## Bộ tình huống (`cases.py`)

Bộ đo có 3 chủ đề và 51 bài ứng viên, gồm cả bài đăng mua, bài đăng bán, hàng hóa và dịch vụ.

- **MUA giấy kraft cuộn 150gsm**, 30 bài:
  - nhóm P: sản phẩm (đồng nghĩa, tiếng Anh, không dấu, quy cách dạng khoảng, chỉ có tiêu đề, sản phẩm làm từ kraft,
    máy móc, nhồi từ khóa, chèn lệnh, sai danh mục, không danh mục);
  - nhóm Q: số lượng và đơn vị;
  - nhóm R: giá;
  - nhóm T: thời gian;
  - nhóm L: khu vực.
- **BÁN hạt nhựa PP nguyên sinh**, 12 bài: tiếng Anh, đồng nghĩa, không dấu, PP tái sinh, HDPE, khay PP, máy ép,
  không danh mục, mua hết hàng, ngân sách thấp, đơn vị kg.
- **MUA dịch vụ kế toán thuế trọn gói**, 9 bài: cách viết khác, tiếng Anh, chỉ một phần phạm vi, khóa đào tạo cùng
  danh mục, phần mềm, pháp lý, thời hạn ngắn hơn, phí vượt ngân sách.

Mỗi bài được gắn một nhãn kỳ vọng:

- **Y**: phải được gợi ý.
- **N**: không được gợi ý.
- **P**: gần khớp. Bài P chỉ được thống kê, không tính đúng hay sai.

Ngoài nhãn, mỗi bài có thể kèm trạng thái điều kiện giao dịch mong đợi. Mỗi chủ đề có các mục tiêu thứ tự, ví dụ bên đủ
hàng phải xếp trên bên thiếu hàng.

## Đọc kết quả

Kết quả được tính trên các bài nhãn Y/N:

- **đúng**: tỉ lệ bài được xử lý đúng.
- **chính xác**: trong các bài được gợi ý, bao nhiêu bài đúng.
- **tìm được**: trong các bài đúng, bao nhiêu bài được gợi ý.

Các dòng tổng hợp khác:

- **Điểm chạm trần 1,0**: số bài có điểm bị cắt ở 1,0, nên không còn phân biệt được với nhau.
- **AUC**: mức điểm tách bài đúng khỏi bài sai (1,0 là tách hoàn toàn).
- **Mục tiêu thứ tự**: đo trên danh sách oracle.

Ở cột "Kết quả AI", chữ sau `loại:` cho biết bước đã loại bài đó: `category`, `threshold`, `equipment-rule`, `category-rule`, `title-rule`, `llm` hoặc
`b2b-validation`.

## Giới hạn

- Bộ đo không đọc dữ liệu thật và không đi qua HTTP, Redis, hạn mức hay nhật ký thực thi. Vòng ứng viên là bộ cố định
  này, không phải ứng viên của cả hiệp hội.
- Ứng viên được lọc danh mục và tính điểm từ khóa bằng Python cộng một câu SQL trên chuỗi, chứ không chạy câu truy vấn
  trên bảng `match_units`. Bộ đo không mô phỏng giới hạn 60 bài mỗi nhóm và 3 bài mỗi công ty. Với bộ tình huống nhỏ này,
  các giới hạn đó không loại bài nào.
- Kết quả LLM phụ thuộc vào model và phần cứng. Nhiệt độ là 0 nên các lần chạy trên cùng máy cho kết quả ổn định, nhưng
  đổi model thì phải chạy lại để có baseline mới.
- Bộ tình huống nhỏ và do nhóm tự viết, dùng để phát hiện lỗi và so sánh trước/sau. Đây không phải số đo độ chính xác
  ngoài thực tế.
