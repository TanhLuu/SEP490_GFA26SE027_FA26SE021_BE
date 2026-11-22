# Ghép đối tác B2B cho bài muốn mua / muốn bán

Cập nhật ngày 19/11/2026 (xác minh mặt hàng trước khi xếp hạng, tính lại danh sách cũ).

## Tập bài được xét

- B2B quyết định quyền: doanh nghiệp và hội viên hoạt động trong cùng hiệp hội với bài đăng.
- Loại chính doanh nghiệp đăng bài, bên bị chặn và bên đã bị ẩn khỏi gợi ý.
- Bài cần mua chỉ so với bài bán, bài bán chỉ so với bài cần mua; bài đối ứng phải còn hiệu lực trong đúng hiệp hội.
- Không lấy hồ sơ giới thiệu chung làm bằng chứng đáp ứng nhu cầu giao dịch khi không có bài đối ứng.
- Hai danh mục con đã biết phải trùng nhau; nếu thiếu danh mục con thì đối chiếu danh mục cha đã biết.
  Bài thiếu danh mục vẫn phải qua kiểm tra sản phẩm bằng model, không tự động được chấp nhận.

## Dữ liệu và xếp hạng

`MatchingText.Profile` phiên bản `profile10` chỉ chứa tiêu đề hồ sơ doanh nghiệp: tên, ngành nghề và giới thiệu.
Bài đăng được gửi riêng qua `posts`: mã bài, BUY/SELL, phiên bản bài và toàn bộ nội dung. Mỗi bài đặt tiêu đề,
BUY/SELL, danh mục, quy cách sản phẩm và mô tả trong văn bản tìm kiếm. Giới thiệu doanh nghiệp và các trường giá,
số lượng, thời gian không đưa vào văn bản chấm điểm. Các trường giao dịch vẫn được đối chiếu riêng bên dưới.

AI chia văn bản thành các đoạn tối đa 1.500 ký tự (tối đa 6.000 byte UTF-8), giữ tất cả các đoạn và phần cuối bài.
Không còn cắt mô tả bài ở 900 ký tự, gộp tất cả bài vào 20.000 ký tự hoặc chỉ giữ 64 đơn vị đầu. Projection được
xác thực trước khi nhận body tối đa 4 MiB; payload vượt giới hạn bị báo lỗi rõ ràng, không âm thầm cắt bài.
Mỗi đoạn mang mã bài/phiên bản gốc; nội dung có chuỗi giống marker không tạo được bài giả.

`ai_match_units` lưu đoạn, `ai_match_unit_embeddings` lưu vector theo đoạn và danh tính model. Đoạn không đổi nội
dung được sao chép vector sang phiên bản projection mới. Thay đổi version bài vẫn làm mới bằng chứng và cache.

1. Tìm cụm hai âm tiết của tiêu đề bằng PostgreSQL FTS, lấy tối đa 60 đoạn theo từ khóa.
2. Nếu có model embedding và quyền sử dụng: pgvector xét mọi đoạn đối ứng hợp lệ, lấy tối đa 60 đoạn theo nghĩa,
   bổ sung đoạn khớp từ khóa. Giữ tối đa ba đoạn mỗi doanh nghiệp trước bước kiểm tra sản phẩm.
3. Điểm đoạn = `(cosine + 0,2 × điểm từ khóa / điểm từ khóa cao nhất) / 1,2`, giới hạn 0–1. Không có model
   embedding thì dùng FTS. Điểm phản ánh độ liên quan nội dung, không phải tỷ lệ đáp ứng hay xác suất thành công.
4. Với cặp BUY/SELL, model CHAT xác minh từng cặp: hàng hóa/dịch vụ bán có trực tiếp đáp ứng nhu cầu mua không.
   Cùng ngành, cùng bao bì, VAT hay yêu cầu tiếp xúc thực phẩm không đủ để ghép. Chấp nhận tên tương đương Việt/Anh;
   không ghép máy móc, phụ kiện hoặc nguyên liệu cần biến đổi thành mặt hàng khác. Bằng chứng mỗi phía tối đa
   3.000 byte UTF-8; kết luận không rõ ràng là không phù hợp. Schema bắt buộc một boolean, không sửa đầu ra lỗi
   thành kết quả hợp lệ. Mất model, lỗi hoặc hủy yêu cầu không được lưu thành danh sách READY rỗng.
5. Chỉ chọn đoạn tốt nhất của mỗi doanh nghiệp sau khi xác minh; không có cặp phù hợp thì trả danh sách rỗng.
   Cả nhánh embedding và nhánh FTS đều áp dụng bước này. Đây là capability `recommendation.product-fit`
   thuộc quyền `B2B_NETWORKING`, độc lập chatbot tài liệu. Provider chạy ngoài transaction DB, nhường slot cho chat.
6. Kết quả giữ nguyên mã đoạn thắng, mã bài và phiên bản bài. Các trường này theo kết quả qua AI, DB B2B, điều
   kiện giao dịch, lời giải thích và liên kết trên giao diện; không chọn lại bài bằng một thuật toán từ khóa khác.

Câu hỏi dài được tạo vector từ tất cả các đoạn của nó. Mỗi lượt chỉ bổ sung tối đa 93 vector bài còn thiếu.
Nếu còn thiếu, trả `AI_MATCH_INDEXING_IN_PROGRESS` (B2B: `AI_MATCHING_INDEXING_IN_PROGRESS`), worker lưu lịch thử
lại. Chỉ trả kết quả hoàn tất khi chỉ mục hợp lệ đầy đủ; không coi lượt tìm dở là kết quả rỗng. Việc tạo vector
không tính lượt hỏi hoặc phân tích; chịu tần suất theo doanh nghiệp và tải model do SA cấu hình.

## Đối chiếu điều kiện

B2B tính từ trường có cấu trúc của đúng hai bài, không lấy kết luận của model làm sự thật nghiệp vụ. Điều kiện được
đánh giá theo **góc nhìn chủ bài**: bên mua hỏi "bên bán có đủ cho nhu cầu không", bên bán hỏi "bên mua có lấy hết
lô của mình không". Số lượng và đơn giá hiển thị theo đơn vị của chủ bài, kèm số gốc của bên kia khi có quy đổi
(ví dụ "2.000 bao (= 100 tấn)").

**Quy đổi đơn vị** (`UnitConversion`): lượng của mỗi bài được quy về đơn vị chuẩn hóa: trước hết theo quy cách đóng gói
của chính bài ("1 thùng = 50 cái"), sau đó theo quy đổi chuẩn của danh mục ("1 tấn = 1000 kg", một cấp). Hai bài so được
khi cùng đơn vị hoặc về cùng đơn vị chuẩn hóa; còn lại là UNKNOWN. Không quy đổi khối lượng ↔ thể tích, không đoán quy
cách đóng gói mà bài không khai, không quy đổi đơn vị tùy vùng (chục, sào, lạng).

| Điều kiện | Đáp ứng / Không đáp ứng | Chưa đủ thông tin |
|---|---|---|
| Giá mỗi đơn vị | Sau quy đổi: giá bán ≤ / > ngân sách mỗi đơn vị (kèm % vượt) | Thiếu giá hoặc không quy đổi được |
| Hai giá tổng | Cùng số lượng sau quy đổi: giá bán ≤ / > ngân sách (kèm % vượt) | Thiếu số lượng, khác số lượng hoặc không quy đổi được |
| Ngân sách tổng, bán mỗi đơn vị | Đơn giá bán quy đổi × lượng mua ≤ / > ngân sách (kèm % vượt) | Thiếu lượng mua hoặc không quy đổi được |
| Ngân sách mỗi đơn vị, bán cả lô | Chưa kết luận | Không tự chia nhỏ lô hoặc suy đoán bán lẻ |
| Số lượng (bên mua xem) | Lượng bán ≥ lượng mua / < (kèm % đáp ứng) | Thiếu số lượng hoặc không quy đổi được |
| Số lượng (bên bán xem) | Lượng mua ≥ lượng bán / < (kèm % bán được và lượng còn dư) | Thiếu số lượng hoặc không quy đổi được |
| Đơn tối thiểu (chỉ khi bài bán có) | Lượng mua ≥ / < đơn tối thiểu | Bên mua chưa ghi số lượng hoặc không quy đổi được |
| Thời gian | Các khoảng giao hàng giao nhau / không giao nhau | Một bên chưa có mốc nào |

Mốc thời gian chỉ có một đầu được hiểu là không giới hạn ở đầu còn lại. "Giao nhau" không có nghĩa là giao đủ hàng
trong khoảng đó. Quy cách (`specification`) hiển thị cạnh nhau, không gán MET/NOT_MET trong bảng điều kiện.
Model có đọc quy cách để lọc sản phẩm liên quan ở bước ghép; kết luận này không xác nhận chất lượng hay chứng nhận sản phẩm.
Không so địa điểm. Giá, số lượng và thời gian vẫn là thông tin tùy chọn; để trống hiển thị UNKNOWN, không coi là không đáp ứng.
Mọi thông tin này do bên đăng khai báo, cần trao đổi để xác nhận thực tế. Các kết quả MET/NOT_MET/UNKNOWN hiển
thị riêng với điểm liên quan, không gộp thành phần trăm.

Bài thắng bị sửa/đóng hoặc chủ bài không còn quyền xem: ngừng hiển thị bằng chứng cũ, xếp hàng cập nhật. Nếu dữ
liệu đổi ngay trong khi đang xếp hạng, trả `RECOMMENDATION_CHANGED` và thử lại, không lưu một danh sách rỗng giả.

## Phương án gom nguồn cung / phân phối lô hàng

`SupplyPlans` lập phương án tham khảo trên tối đa `SupplyPlanCandidates` (mặc định 10) gợi ý **liên quan nhất** còn hợp
lệ, để một bài số lượng lớn nhưng ít liên quan không được ưu tiên. Chủ bài bấm "Bỏ qua" một gợi ý thì bên đó rời danh
sách và phương án tự tính lại. Bị loại (và đếm trong ghi chú): đơn vị không quy đổi được, không ghi số lượng, thời gian
không giao nhau; với bài bán, bên mua cần ít hơn đơn tối thiểu của mình.

- **Gom nguồn cung (bài mua):** có bên một mình đủ (và đơn tối thiểu ≤ nhu cầu) thì SINGLE_PARTNER. Không thì lấy bên có
  lượng lớn nhất trước, nên số nhà cung cấp là ít nhất; hòa thì ưu tiên thời gian Đáp ứng, giá rẻ hơn, thứ hạng, mã. Bước
  cuối chọn trong các bên đủ phần còn thiếu bên buộc mua dư ít nhất theo đơn tối thiểu (có ghi chú "Mua dư …"). Đủ thì
  COMBINED, thiếu thì PARTIAL. Chi phí: đơn giá × phần phân bổ; giá trọn lô chỉ tính khi lấy trọn lô, lấy một phần thì
  không tính và ghi chú cần thỏa thuận. So ngân sách chỉ khi gom đủ và mọi phần có giá.
- **Phân phối lô hàng (bài bán):** bài báo giá trọn lô trả NOT_APPLICABLE/LOT_PRICE (không chia lô). Có bên mua lấy hết
  thì SINGLE_PARTNER. Không thì ưu tiên bên mua có ngân sách phù hợp, rồi bên cần nhiều hơn; phần còn lại nhỏ hơn đơn tối
  thiểu của mình thì dừng và ghi chú. Doanh thu ước tính = đơn giá × lượng phân bổ.
- Luôn ghi chú "Số lượng do doanh nghiệp tự khai; xác nhận lại khi trao đổi." và, khi có ước tính tiền, "chưa gồm vận
  chuyển và VAT". Các phần khác quy cách thì nhắc kiểm tra quy cách đồng nhất.
- Hệ thống chỉ đề xuất: không đặt hàng, không giữ hàng, không gửi lời mời, không lưu phương án. Ngoài phạm vi có chủ
  đích: trừ tồn kho sau giao dịch, giao nhiều đợt, VAT, vận chuyển, khoảng cách địa lý.

Phương án tính trên danh sách đã lưu và dữ liệu bài mới nhất, không gọi AI. Khi AI không khả dụng, danh sách lưu và phương
án vẫn hiển thị kèm `refreshing`/`lastErrorCode`; bài mới chưa có danh sách thì `supplyPlan` = null.

## DB và triển khai

- AI `b6e3f0a1c254_match_units`: hai bảng đoạn và vector, backfill giới thiệu của ứng viên hiện có.
- AI `c7f4a8b2d159_match_winning_evidence`: `ai_match_units.post_version`, `ai_recommendation_results.matched_unit_id`.
- B2B `20261020042857_PersistMatchedPostEvidence`: `NeedRecommendationItem.MatchedPostId`, `MatchedPostVersion`,
  ràng buộc hai trường cùng null hoặc cùng có giá trị với version không âm.
- Đây là migration bổ sung, không xóa bảng/cột hay dữ liệu nghiệp vụ cũ. Đã áp dụng trên DB dev sau khi kiểm tra
  không có migration ngoài phạm vi đang chờ, tạo và kiểm tra bản sao lưu.
- AI và B2B phải chạy code mới cùng hợp đồng. Lần ghép tiếp theo B2B tự gửi lại projection `profile10`.
- Danh sách có revision `product1.` trong `CandidateSetVersion` (vẫn dài 64 ký tự). Worker tính lại danh sách cũ;
  GET ẩn kết quả chưa qua revision này và trả PENDING đến khi có kết quả mới. Không cần migration DB cho thay đổi này.
- `Matching:TimeoutSeconds` mặc định 180; HttpClient và timeout toàn lượt dùng chung cấu hình để tránh ngắt ở 15 giây.
- B2B `20261107093607_AddTradeSpecificationsAndUnitConversion`: `BusinessNeed.Specification`, `MinOrderQuantity`,
  `PackContentQuantity`, `PackContentUnitId` (FK); `MeasurementUnit.BaseUnitId` (FK tự tham chiếu), `FactorToBase`;
  ràng buộc CK_BusinessNeed_MinOrder, CK_BusinessNeed_Pack, CK_MeasurementUnit_Conversion; nạp danh mục đơn vị chuẩn
  (dùng lại đơn vị cùng tên/bí danh, không ghi đè quy đổi đã đặt, chạy lại không tạo trùng). Down chỉ bỏ cột/ràng buộc,
  giữ các đơn vị đã nạp. Đổi `profile7` → `profile8` làm AI tạo lại vector bài một lần ở lượt ghép kế tiếp.

## Kiểm chứng và giới hạn

`audit-matching-fix-20261020/verify_postgres.py`: chạy SQL FTS/pgvector, projection, lưu và đọc bằng chứng trên
PostgreSQL thật trong một giao dịch ngoài cùng rồi rollback toàn bộ dữ liệu giả. Provider vector xác định để
kiểm tra logic/SQL, không dùng kết quả này để tuyên bố chất lượng model.

`audit-matching-fix-20261020/evaluate_real_model.py`: chạy ranker thực, PostgreSQL/pgvector và Ollama
`nomic-embed-text` thật; không đổi trọng số theo kết quả. 46 doanh nghiệp giả lập: bộ 10 câu cũ đạt 8/10 hạng đầu,
10/10 top 3 (MRR 0,900); thêm 6 câu đạt 6/6 hạng đầu. Sáu câu bổ sung vẫn trên cùng tập doanh nghiệp, không phải
tập độc lập đủ lớn để suy rộng độ chính xác. Có truy vấn vẫn nhầm hạng đầu. Kết quả trước đây của Claude được giữ.

Các phép đo này dùng adapter vector chẩn đoán trực tiếp, không đo quota, đăng nhập, mạng Gateway, giao diện hay
lời giải thích model. Lượt đầu gồm tạo vector bài mất khoảng 2,65 giây; các lượt đã có vector trong bộ mẫu khoảng
0,10–0,23 giây. Không áp các thời gian này thành cam kết cho hiệp hội lớn hoặc toàn luồng người dùng.

Các số đo năm 2026-10 ở trên có trước bước xác minh sản phẩm. Kiểm chứng revision mới được ghi trong
`AI-PRODUCT-MATCHING-VALIDATION-20261119.md`.
