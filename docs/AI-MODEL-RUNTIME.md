# Vận hành model AI tự host cho trợ lý hiệp hội

Cập nhật 23/10/2026. Tài liệu này mô tả cách chạy model để trợ lý trả lời nhanh và ổn định. Hệ thống chỉ dùng máy
chủ AI tự host có API kiểu OpenAI (`/v1/chat/completions`, `/v1/embeddings`), ví dụ Ollama, vLLM hoặc LM Studio; dữ
liệu không gửi ra dịch vụ bên ngoài. Model chat và model embedding được chọn trong trang quản trị AI (bảng
`ai_providers`, `ai_models`).

## 1. Hiện trạng đã đo trên máy dev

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
