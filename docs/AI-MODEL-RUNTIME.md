# Vận hành model AI tự host cho trợ lý hiệp hội

Cập nhật 23/10/2026. Tài liệu này mô tả cách chạy model để trợ lý trả lời nhanh và ổn định. Hệ thống chỉ dùng máy
chủ AI tự host có API kiểu OpenAI (`/v1/chat/completions`, `/v1/embeddings`), ví dụ Ollama, vLLM hoặc LM Studio; dữ
liệu không gửi ra dịch vụ bên ngoài. Model chat và model embedding được chọn trong trang quản trị AI (bảng
`ai_providers`, `ai_models`).

## 1. Hiện trạng đã đo trên máy dev

Compose chính hiện có Ollama và hai job khởi tạo. Tại thư mục gốc BE, `docker compose up -d --build`
sẽ tải `qwen2.5:3b` và `nomic-embed-text` nếu chưa có, lưu model trong volume `ollama-models`,
và đăng ký provider `ollama-local` tại `http://ollama:11434/v1` khi danh mục AI trống.
Danh mục đã có dữ liệu được giữ nguyên; chỉnh URL của provider qua quản trị AI nếu đang dùng địa chỉ host.
Model vẫn cần được gán cho gói SaaS để hiệp hội có quyền sử dụng.
Compose mặc định dùng CPU; xem [hướng dẫn Compose](../deploy/README.md) để bật GPU và xem trạng thái tải model.
Các hướng dẫn chạy Ollama riêng bên dưới áp dụng cho runtime native.

| Hạng mục | Kết quả |
|---|---|
| Ollama | 0.32.5, chạy trong container Docker `ollama` |
| Model chat / embedding | `qwen2.5:3b` (Q4_K_M) / `nomic-embed-text` |
| Phần cứng | i5-11400H, RAM 16 GB, RTX 3050 Laptop 4 GB |
| GPU trong container | **Không dùng**: container tạo không có `--gpus all`, log ghi `inference compute ... library=cpu` |
| Nạp model sau khi rảnh 5 phút | khoảng **48 giây** (`OLLAMA_KEEP_ALIVE=5m`) |
| Một câu hỏi, ngữ cảnh mới, khoảng 1.850 token, CPU | khoảng **30 giây** |
| Tìm kiếm (từ khóa + vector) | khoảng 76 ms trung vị |

Kết luận: thời gian chờ gần như hoàn toàn do model chạy bằng CPU và bị gỡ khỏi bộ nhớ khi rảnh. Tối ưu tìm kiếm
không rút ngắn được phần này.

## 2. Local: chạy Ollama bằng GPU và giữ model trong bộ nhớ

Container hiện tại không gắn volume nên model nằm trong container. Tạo lại container sẽ mất model; tải lại khoảng 2,1 GB.

```powershell
# 1. Dừng và gỡ container cũ (model trong container sẽ mất)
docker stop ollama
docker rm ollama

# 2. Tạo lại với GPU, volume giữ model, và cấu hình phục vụ
docker run -d --name ollama --gpus all -p 11434:11434 `
  -v ollama-models:/root/.ollama `
  -e OLLAMA_KEEP_ALIVE=-1 `
  -e OLLAMA_FLASH_ATTENTION=1 `
  -e OLLAMA_KV_CACHE_TYPE=q8_0 `
  -e OLLAMA_CONTEXT_LENGTH=8192 `
  -e OLLAMA_NUM_PARALLEL=2 `
  --restart unless-stopped ollama/ollama:latest

# 3. Tải lại model
docker exec ollama ollama pull qwen2.5:3b
docker exec ollama ollama pull nomic-embed-text

# 4. Kiểm tra: phải thấy library=cuda và size_vram > 0
docker logs ollama 2>&1 | Select-String "inference compute"
curl http://localhost:11434/api/ps
```

Ý nghĩa cấu hình:
- `--gpus all`: chạy model trên GPU. Docker Desktop trên máy này đã có runtime `nvidia`.
- `OLLAMA_KEEP_ALIVE=-1`: không gỡ model khi rảnh, bỏ khoảng 48 giây nạp lại.
- `OLLAMA_FLASH_ATTENTION=1` và `OLLAMA_KV_CACHE_TYPE=q8_0`: giảm bộ nhớ ngữ cảnh để model và ngữ cảnh 8K vừa 4 GB VRAM.
- `OLLAMA_CONTEXT_LENGTH=8192`: khớp `context_window` 8192 trong `ai_models`. Mặc định của Ollama là 4096; prompt
  khoảng 2.300 token cộng lịch sử hội thoại có thể vượt 4096, khi đó Ollama cắt bớt phần đầu (chỉ dẫn hệ thống).
- `OLLAMA_NUM_PARALLEL=2`: hai người hỏi cùng lúc không phải xếp hàng hoàn toàn.

Có thể đặt `temperature` và độ dài ngữ cảnh cho model trong Modelfile của Ollama:

```text
FROM qwen2.5:3b
PARAMETER temperature 0.2
PARAMETER num_ctx 8192
```

```powershell
docker cp Modelfile ollama:/tmp/Modelfile
docker exec ollama ollama create bizconnect-qwen2.5-3b -f /tmp/Modelfile
```

Sau đó trong trang quản trị AI, đổi tên model của mục chat thành `bizconnect-qwen2.5-3b`.

### Chọn model local khác

Model "lai" có chế độ suy nghĩ (ví dụ `qwen3.5`) phải tắt suy nghĩ, nếu không model dùng hết lượt token để suy nghĩ và
không trả JSON. ai-service gửi `reasoning_effort: "none"` theo mặc định (`AI_PROVIDER_REASONING_EFFORT`); đặt `off` nếu
máy chủ model không nhận trường này.

Với 4 GB VRAM, model 7B bản Q4 (khoảng 4,7 GB) không vừa GPU và sẽ chạy một phần bằng CPU. Nếu cần hiểu tốt hơn
qwen2.5:3b, hãy thử model 3–4B mới hơn có hỗ trợ tiếng Việt và vừa VRAM. Chỉ đổi sau khi chạy lại bộ 60 câu trong
`ai-evaluation-20261020` và so sánh cả độ đúng lẫn thời gian.

Model embedding `nomic-embed-text` chủ yếu được huấn luyện cho tiếng Anh. Có thể thử model embedding đa ngôn ngữ
(ví dụ `bge-m3`). Đổi model embedding thì phải tải lại (Thay thế) toàn bộ tài liệu, vì vector cũ thuộc model cũ và
không được dùng khi tìm kiếm.

## 3. Máy chủ tự host khác

Ngoài Ollama, có thể dùng máy chủ tự host khác có API kiểu OpenAI (ví dụ vLLM, LM Studio, llama.cpp server), chạy
trên cùng máy hoặc máy GPU trong mạng nội bộ. Trong trang quản trị AI, tạo nhà cung cấp với địa chỉ `/v1` của máy
chủ đó rồi gán model chat cho gói nền tảng.

Lưu ý:
- Hạn mức theo lượt hỏi và lượt AI giải thích/tháng lấy từ gói SaaS. Embedding và matching không tính lượt; áp giới hạn tải/tần suất. Xem AI-USAGE-POLICY.md.
- Đổi máy chủ hoặc model thì đo lại bằng bộ 60 câu.

## 4. Tối ưu đã có trong code

- Cắt tài liệu hiệp hội theo Chương/Điều/Mục, mỗi đoạn mang đường dẫn "Tài liệu › Chương › Điều".
- Tìm từ khóa theo cụm hai âm tiết; tìm từ khóa và tạo vector câu hỏi chạy song song; không tạo vector khi không
  có tài liệu hợp lệ.
- Dùng lại kết nối HTTP tới máy chủ model (giữ kết nối trong pool), bỏ bắt tay TCP/TLS ở mỗi câu.
- Prompt chọn bằng `AI_ASSISTANT_PROMPT_VERSION`, mặc định `v5`. Bản `v6` thêm quy tắc giữ điều kiện đi cùng con số,
  phân biệt mốc thời gian, không biến "chưa nêu" thành "không được", hỏi lại khi mơ hồ. Đo trên 9 câu từng sai với
  qwen2.5:3b chạy CPU, v6 kém hơn v5 (Q23, Q24, Q25, Q29 sai thêm; chỉ Q28, Q51 khá hơn): prompt dài làm model 3B rối.
  Chỉ bật v6 sau khi đo lại bằng bộ câu hỏi với model tự host mạnh hơn (chạy GPU).
- Câu trả lời trực tiếp từ dữ kiện nguồn và cache câu trả lời mở đầu không gọi model.

## 5. Nhiều hiệp hội, nhiều người dùng cùng lúc

Mỗi hiệp hội dùng nhà cung cấp và model theo gói của mình. Giới hạn tải tính theo **máy chủ model** (địa chỉ
`base_url` đã chuẩn hóa, `app/providers/capacity.py`): hai nhà cung cấp khác tên nhưng cùng trỏ
`http://localhost:11434/v1` là **một** máy chủ, dùng chung số suất. Suất được giữ bằng khóa advisory PostgreSQL
nên đúng cho mọi tiến trình AI.

### 5.1 Số suất của máy chủ

- `modelMaxConcurrency` (chính sách AI của SA, 1–16) là số yêu cầu chạy cùng lúc trên một máy chủ model. Đặt bằng
  khả năng thật: Ollama GPU 4 GB đang chạy `OLLAMA_NUM_PARALLEL=2` → đặt 2; cloud hoặc vLLM thì cao hơn.

### 5.2 Phần của từng hiệp hội (theo gói)

Ba giới hạn tùy chọn trong tính năng `AI_ACCESS` của gói (nhóm "Tài nguyên AI của hiệp hội"). SA đặt khi tạo
phiên bản gói; platform-tenant gửi kèm quyền AI (bỏ trống thì không gửi, snapshot giữ như cũ):

| Mã | Ý nghĩa | Phạm vi | Bỏ trống |
|---|---|---|---|
| `AI_CONCURRENT_REQUESTS` | Số yêu cầu của hiệp hội chạy cùng lúc trên một máy chủ | 1–16 | `AI_MODEL_ASSOCIATION_DEFAULT_CONCURRENCY` (2) |
| `AI_RESERVED_SLOTS` | Suất chỉ dành cho hiệp hội, không phải chờ hiệp hội khác | 0–16 | 0 (dùng chung) |
| `AI_PRIORITY_WEIGHT` | Phần lượt trên suất chung khi nhiều hiệp hội cùng chờ | 1–10 | 1 |

Quy tắc:

- Số chạy cùng lúc không bao giờ nhỏ hơn số suất giữ riêng.
- Suất giữ riêng luôn chừa **ít nhất 1 suất chung**. Tổng suất giữ riêng vượt mức thì phân theo trọng số cao trước;
  phần vượt không được giữ và được ghi log `over_reserved` (không có mã hiệp hội). Máy chủ chỉ có 1 suất thì không
  giữ riêng cho ai.
- Danh sách suất giữ riêng đọc lại từ `ai_entitlement_projections` mỗi 30 giây.

### 5.3 Xếp hàng công bằng

- Mỗi hiệp hội có hàng chờ riêng trên mỗi máy chủ. Khi một suất trống: chat trước việc nền (phân tích hội viên,
  lập chỉ mục, gợi ý đối tác); sau đó hiệp hội có tỷ lệ `đang chạy / trọng số` thấp nhất; cuối cùng theo thứ tự đến.
  Hiệp hội A phân tích 5 và B phân tích 4 trên cùng model thì hai bên chạy xen kẽ, không bên nào chặn bên kia.
- Hàng chờ có giới hạn: tối đa `AI_MODEL_QUEUE_MAX_WAITING` (500) yêu cầu chờ trên một máy chủ và
  `AI_MODEL_QUEUE_MAX_WAITING_PER_ASSOCIATION` (50) cho một hiệp hội; vượt thì trả `AI_BUSY` ngay.
- Thời gian chờ tối đa: `AI_MODEL_QUEUE_WAIT_SECONDS` (chat, 30 giây) và `AI_MODEL_BACKGROUND_WAIT_SECONDS`
  (việc nền, 60 giây). Thời gian chờ không tính vào `AI_PROVIDER_TIMEOUT_SECONDS`.
- Chỉ số: `bizconnect_model_queue_wait` (giây chờ) và `bizconnect_model_queue_rejected` (lý do
  `server_queue_full`, `association_queue_full`, `wait_timeout`). Không gắn nhãn hiệp hội, tài khoản hay URL.

### 5.4 Job "Gợi ý chăm sóc hội viên" (insights-audit)

- Mỗi tài khoản AA xếp tối đa 20 job; mỗi hiệp hội chạy tối đa 2 job cùng lúc. Worker lấy job của hiệp hội đang chạy
  ít job nhất, rồi job cũ nhất, nên lô của một hiệp hội không chiếm hết luồng của các hiệp hội khác.
- Job gặp `AI_BUSY` được hoãn 5 giây rồi chạy lại, không tốn lượt thử; quá 15 phút trong hàng mới kết thúc với
  `AI_BUSY`.

### 5.5 Khi có 10–30 hiệp hội

Một GPU 4 GB chỉ chạy 2 yêu cầu cùng lúc; tầng xếp hàng chia công bằng nhưng không tạo thêm năng lực. Tăng năng lực:
nâng `OLLAMA_NUM_PARALLEL` (đo VRAM trước), thêm GPU/máy chủ model và khai báo thành nhà cung cấp riêng cho nhóm gói
cao (máy chủ khác `base_url` có suất riêng), dùng vLLM hoặc model cloud dự phòng (`maxFailovers`). Gói cao dùng
`AI_RESERVED_SLOTS`/`AI_PRIORITY_WEIGHT` để không phải chờ gói thấp.
