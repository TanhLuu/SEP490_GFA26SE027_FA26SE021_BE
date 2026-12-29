# Đo tốc độ token của AI trên GPU và CPU (29/12/2026)

## Môi trường

- Laptop chạy Ollama cho hệ thống: Intel Core i5-11400H (6 nhân), RAM 16 GB, NVIDIA RTX 3050 Laptop 4 GB, cắm điện.
- Ollama 0.32.5 trong Docker; ngữ cảnh 8.192 token; xử lý một yêu cầu mỗi lúc (cấu hình đang dùng).
- Model trả lời: `qwen2.5:3b` (Q4_K_M). Model embedding: `qwen3-embedding:0.6b` (Q8_0).
- CPU: container tạm cùng phiên bản và cùng file model, không có GPU, dùng 6 luồng.

## Cách đo

- Văn bản tiếng Việt mẫu, mỗi lượt một nội dung khác nhau để không dùng lại bộ nhớ đệm. Mỗi lượt viết 128 token, temperature 0.
- GPU 5 lần, CPU 3 lần cho mỗi độ dài; bảng ghi trung vị. Model đã nạp sẵn. Trong lúc đo không có yêu cầu nào khác.

## Kết quả model trả lời

| Độ dài đầu vào | Chỉ số | GPU | CPU | GPU nhanh gấp |
|---|---|---:|---:|---:|
| Ngắn (khoảng 150 token) | Đọc (token/giây) | 2.454 | 86 | 28,4 lần |
|  | Viết (token/giây) | 54,3 | 14,1 | 3,9 lần |
|  | Chờ chữ đầu tiên (giây) | 0,25 | 1,95 | 7,9 lần |
|  | Tổng cho 128 token (giây) | 2,6 | 11,1 | 4,3 lần |
| Vừa (khoảng 950 token) | Đọc (token/giây) | 2.095 | 55 | 37,8 lần |
|  | Viết (token/giây) | 51,9 | 13,3 | 3,9 lần |
|  | Chờ chữ đầu tiên (giây) | 0,65 | 17,37 | 26,6 lần |
|  | Tổng cho 128 token (giây) | 3,1 | 27,1 | 8,7 lần |
| Dài (khoảng 2.700 token) | Đọc (token/giây) | 2.018 | 39 | 51,6 lần |
|  | Viết (token/giây) | 48,6 | 11,2 | 4,3 lần |
|  | Chờ chữ đầu tiên (giây) | 1,58 | 68,64 | 43,4 lần |
|  | Tổng cho 128 token (giây) | 4,2 | 80,1 | 19,0 lần |

## Kết quả model embedding

GPU 3.167 token/giây, CPU 164 token/giây (19,3 lần), mỗi lượt 8 đoạn, tổng khoảng 2.100 token. Lượt GPU đầu tiên không tính vì có thời gian nạp lại model.

## Tài nguyên

- GPU: tải trung bình 91%, 44 W, VRAM cao nhất 3.286 MiB trên 4.096 MiB, 62 °C.
- CPU: dùng hết 6 luồng, RAM khoảng 4,0 GB.

## Phạm vi

- Đây là tốc độ của model, chưa gồm thời gian tìm tài liệu và kiểm tra câu trả lời của hệ thống.
- Số CPU là của laptop này, không phải của VPS.

File gốc: `raw-gpu.jsonl`, `raw-cpu.jsonl`, `gpu-samples.csv`, `cpu-samples.csv`; script: `bench.py`.
