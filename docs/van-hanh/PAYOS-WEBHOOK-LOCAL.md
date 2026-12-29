# Kiểm tra webhook PayOS khi chạy local

## Webhook dùng để làm gì

Khi người dùng trả tiền xong, PayOS gọi webhook để báo cho Billing. Nhờ vậy hóa đơn vẫn được cập nhật kể cả khi người dùng đóng tab trước khi PayOS chuyển về trang kết quả.

Webhook không làm giả được. Billing:

1. kiểm tra chữ ký HMAC bằng Checksum Key của đúng tài khoản PayOS (sai chữ ký thì trả 401);
2. gọi lại API PayOS để lấy trạng thái thật. Chỉ khi PayOS trả `PAID` và đúng số tiền thì hóa đơn mới chuyển sang đã trả.

Không có webhook thì thanh toán vẫn chạy: trang kết quả và nút "Kiểm tra lại thanh toán" cũng hỏi trực tiếp PayOS.

## Chuẩn bị

- Gateway đang chạy ở `http://localhost:5001`; Billing đang chạy.
- Kênh PAYOS đã được SA bật; tài khoản PayOS (Client ID, API Key, Checksum Key) đã lưu ở trang "Kênh thanh toán" (SA) hoặc "Cấu hình nhận tiền" (AA).
- Đã cài cloudflared: `winget install --id Cloudflare.cloudflared`.

## Các bước

### 1. Mở tunnel tới gateway

PayOS chỉ gọi được địa chỉ HTTPS công khai, không gọi được `localhost`.

```powershell
& "C:\Program Files (x86)\cloudflared\cloudflared.exe" tunnel --url http://localhost:5001
```

Lệnh in ra một link dạng `https://abc-xyz.trycloudflare.com`. Giữ cửa sổ này mở suốt lúc test.

### 2. Webhook URL

```
https://abc-xyz.trycloudflare.com/billing-payment/api/billing/payos/webhook
```

### 3. Đăng ký với PayOS (chọn một cách)

**Thủ công:** vào my.payos.vn, chọn kênh thanh toán ứng với Client ID đã lưu, dán link vào ô **Webhook URL** rồi lưu. PayOS gửi thử một webhook; Billing trả 200 nên bước xác nhận sẽ qua.

**Tự động:**

```powershell
cd services/billing-payment-service/src/BizConnect.BillingPayment.API
dotnet user-secrets set "PayOS:WebhookUrl" "https://abc-xyz.trycloudflare.com/billing-payment/api/billing/payos/webhook"
```

Khởi động lại Billing, rồi vào tài khoản nhận tiền trên Web, chọn **Chỉnh sửa tài khoản → Lưu cấu hình tài khoản** (giữ trống các ô khóa nếu không thay khóa). Thẻ báo "Đã đăng ký webhook với PayOS" là thành công.

Nếu mỗi hiệp hội có tài khoản PayOS riêng, từng tài khoản phải đăng ký **cùng một URL** này.

### 4. Kiểm tra

1. Tạo một thanh toán nhỏ, quét QR và chuyển khoản.
2. **Đóng tab ngay**, đừng chờ PayOS chuyển về trang kết quả.
3. Đạt khi:
   - hóa đơn tự chuyển sang **Đã thanh toán**;
   - console Billing in:
     ```
     PayOS webhook received for order <orderCode>
     PayOS webhook for order <orderCode> accepted
     ```

## Lưu ý

- **Link đổi mỗi lần chạy lại cloudflared.** Khi đó phải đăng ký lại link mới với PayOS, và cập nhật `PayOS:WebhookUrl` nếu dùng cách tự động.
- **Tunnel mở toàn bộ gateway ra internet.** Test xong hãy tắt cửa sổ cloudflared và xóa cấu hình:
  ```powershell
  dotnet user-secrets remove "PayOS:WebhookUrl"
  ```
- **Muốn link cố định:** dùng Cloudflare Tunnel có tên (cần tài khoản và domain) hoặc domain tĩnh của ngrok.
- **Production:** đặt `PayOS:WebhookUrl = https://<domain-gateway>/billing-payment/api/billing/payos/webhook` trong cấu hình môi trường, không cần tunnel.
