# Giả lập webhook PayOS cho Development

Công cụ tạo chữ ký HMAC theo đúng `PayOsProtocol.DataInput` của Billing. Chỉ nhận origin HTTP loopback, đúng đường dẫn webhook, không dùng proxy hệ thống và không đi theo redirect. Không in tệp fixture, khóa hay chữ ký. Không dùng cho hóa đơn thật.

1. Người vận hành chuẩn bị một invoice/payment intent **test**, cùng merchant checksum key ở môi trường dev. Nếu muốn thử settlement thành công, Billing phải dùng provider giả lập hoặc tài khoản sandbox được xác nhận. Công cụ không đổi cấu hình Billing.
2. Tạo fixture JSON ngoài Git có `testOnly: true` và `data` gồm đúng `orderCode`, `amount`, `code: "00"`, `paymentLinkId` của giao dịch test. Có thể thêm các trường webhook cần thử; toàn bộ `data` được ký. Không đặt khóa trong fixture.
3. Đặt `BIZCONNECT_ENVIRONMENT=Development` và `PAYOS_SIMULATOR_CHECKSUM_KEY` trong môi trường riêng; không nhập khóa vào dòng lệnh hoặc bật shell tracing.
4. Xem kiểm tra trước, chưa gửi:

```powershell
services/ai-service/.venv/Scripts/python.exe deploy/local-dev/webhook-simulator/simulate_payos.py --fixture E:/BizConnectRuntime/payos-test.json --confirm-order-code <mã-test> --url http://localhost:5001/billing-payment/api/billing/payos/webhook
```

Thêm `--send` để gửi một lần. Thêm `--invalid-signature` để thử chữ ký sai. Sau đó gửi lại cùng fixture để kiểm tra replay không tạo thêm transaction/receipt. Đối chiếu bằng API trạng thái thanh toán có xác thực, không chỉ HTTP webhook.

**Giới hạn quan trọng:** Billing tìm order trước khi kiểm chữ ký. Order không tồn tại có thể trả 200 ngay cả với chữ ký sai; trường hợp này không chứng minh xác thực hoặc settlement đã chạy. Với order thật, Billing còn gọi `QueryAsync` lên PayOS và đối chiếu số tiền/merchant/order; giả lập webhook đơn lẻ không thể tự ép hóa đơn thành đã thanh toán. Thử chữ ký sai phải dùng order test có thật và quan sát 401 `PAYOS_WEBHOOK_SIGNATURE_INVALID`.

Kiểm thử độc lập:

```powershell
services/ai-service/.venv/Scripts/python.exe -m unittest discover -s deploy/local-dev/webhook-simulator -p test_*.py -v
```

7 test đạt: chuẩn hóa dữ liệu, chặn đích ngoài dev, xác nhận fixture, chặn Production, HTTP local nhận chữ ký đúng/sai, chữ ký tương đương code C# Billing thật, và HTTP 200 của order không tồn tại không được tính là đạt bài thử chữ ký sai. HTTP local trong test là máy chủ kiểm thử, không phải Billing; chưa chứng minh settlement trên DB ứng dụng.
