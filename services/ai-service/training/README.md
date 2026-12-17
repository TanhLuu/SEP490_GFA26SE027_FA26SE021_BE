# Fine-tune model riêng cho từng chức năng AI

Mỗi chức năng AI có thể dùng một model chat riêng, fine-tune từ cùng model gốc `Qwen2.5-3B-Instruct`
(giống `qwen2.5:3b` của Ollama). Phần nhận dạng hiệp hội/doanh nghiệp và tài liệu vẫn lấy từ dữ liệu thời gian
thực (RAG); fine-tune chỉ dạy **cách trả lời đúng định dạng và đúng quy tắc**, không nạp dữ liệu của hiệp hội.

| Chức năng | Phạm vi trong code | Biến chọn model riêng | Thư mục dữ liệu |
|---|---|---|---|
| AI Flag (đánh giá hội viên) | `ADVANCED_ANALYTICS`, prompt `member.assessment` | `AI_FLAG_CHAT_MODEL_CODE` | `training/flag` |
| Trợ lý hỏi đáp hiệp hội | `AI_ACCESS`, prompt `assistant.*` | `AI_ASSISTANT_CHAT_MODEL_CODE` | (chưa làm) |
| Matching đối tác B2B | `B2B_NETWORKING`, prompt `recommendation.*` | `AI_MATCHING_CHAT_MODEL_CODE` | (chưa làm) |

Để trống biến thì chức năng đó dùng model chat chung đã chọn trong màn Cấu hình AI. Embedding luôn dùng chung.

AI Flag còn có bộ phân loại học máy tự huấn luyện (`renewal_model`: logistic regression / random forest) quyết định
NEEDS_ATTENTION / NORMAL / INSUFFICIENT_DATA. Model chat chỉ viết nhận xét và gợi ý dựa trên kết quả đó.

## Quy trình (AI Flag)

1. **Sinh dữ liệu** (dữ liệu giả lập, không dùng dữ liệu thật của hiệp hội). Mỗi mẫu dùng đúng hàm ghép prompt
   của production và đáp án phải qua `MemberAssessmentOutputValidator`:
   ```
   cd services/ai-service
   python -m training.flag.flag_dataset --out <DATA>/flag --train 1600 --eval 200
   ```
2. **Đo model gốc** (Ollama đang chạy `qwen2.5:3b`):
   ```
   python -m training.flag.evaluate --data <DATA>/flag/eval.jsonl --model qwen2.5:3b --out <DATA>/flag/base.json
   ```
3. **Train QLoRA** trong môi trường riêng có GPU (torch CUDA, transformers, peft, bitsandbytes, accelerate):
   ```
   python training/train_lora.py --data <DATA>/flag/train.jsonl --eval <DATA>/flag/eval.jsonl --out <DATA>/flag/run
   ```
   Kết quả: `run/adapter` (LoRA) và `run/merged` (trọng số đầy đủ FP16).
   - Lưu checkpoint mỗi 25 bước; chạy lại với `--resume` để train tiếp. Chỉ gộp lại adapter: `--merge-only`.
   - Trên RTX 3070 Ti 8 GB: khoảng 22 giây/bước, đỉnh VRAM khoảng 4,4 GB, 200 bước khoảng 75 phút (cộng 4 lần eval, mỗi lần 3 phút).
   - Model chỉ tính logits cho phần câu trả lời (`logits_to_keep`): logits đầy đủ cho prompt khoảng 1.600 token
     tốn khoảng 1 GB mỗi mẫu, làm tràn thẻ 8 GB và từng làm sập driver trên Windows. Loss vẫn y hệt.
   - Script chặn Windows tự ngủ khi rảnh và giới hạn PyTorch ở 85% VRAM. Vẫn phải để nắp máy mở và cắm sạc.
4. **Xuất GGUF và nạp vào Ollama.** Ollama không tự nén sang q4_K_M khi nạp GGUF, nên nén trước bằng
   `llama-quantize.exe` có sẵn trong Ollama (`%LOCALAPPDATA%\Programs\Ollama\lib\ollama`):
   ```
   python convert_hf_to_gguf.py <DATA>/flag/run/merged --outtype f16 --outfile bizconnect-flag-3b-f16.gguf
   llama-quantize.exe bizconnect-flag-3b-f16.gguf bizconnect-flag-3b-q4_K_M.gguf Q4_K_M   # cùng kiểu nén với qwen2.5:3b
   ollama create bizconnect-flag-3b -f Modelfile   # Modelfile: FROM ./bizconnect-flag-3b-q4_K_M.gguf + TEMPLATE/SYSTEM của qwen2.5:3b
   ```
5. **Đo lại** bằng bước 2 với `--model bizconnect-flag-3b`; chỉ dùng khi tốt hơn model gốc.
6. **Đăng ký và bật**: thêm model `bizconnect-flag-3b` trong màn Cấu hình AI (cùng provider Ollama), rồi đặt
   `AI_FLAG_CHAT_MODEL_CODE=<mã model>` cho ai-service. Đổi về model chung: để trống biến này.
