# Bằng chứng kiểm tra vận hành và hiệu năng - 29/12/2026

Mọi số liệu trong thư mục này đo trên hệ thống thật (VPS 8 nhân CPU, 16 GB RAM), từ 22:36 đến 23:01 ngày 29/12/2026, giờ Việt Nam. Mục 2 và mục 5 được đo lại từ 23:49 đến 23:59 cùng ngày, sau khi sửa lỗi tìm thấy ở lần đầu; số liệu lần đầu vẫn được giữ. Riêng mục 8 đo trên laptop chạy model AI.

## Kết quả

| # | Bài kiểm tra | Kết quả | Số liệu chính |
|---|---|---|---|
| 1 | Vận hành, CI/CD | Đạt | 26 container chạy, không container lỗi; 423 lần tự cập nhật thành công; 26/26 lần "Deploy VPS" gần nhất thành công |
| 2 | Sao lưu và khôi phục | Đạt | Khôi phục 9/9 database, số bảng và số dòng khớp bản gốc, lâu nhất 14,5 giây |
| 3 | Tự khởi động lại khi treo | Đạt | Container giả lập bị treo được tự khởi động lại trong vòng 90 giây |
| 4 | Tải trang công khai (k6) | Đạt | 1.000 người dùng ảo cùng lúc, p95 25 ms, 0 lỗi |
| 5 | Tải API sau đăng nhập (k6) | Đạt sau khi sửa | 100 người dùng ảo: trung bình 118 ms, p95 284 ms, 0 lỗi. Trước khi sửa: 2.141 ms, 31% lệnh gọi lỗi |
| 6 | Giám sát bằng Grafana | Đạt | Biểu đồ ghi đúng các lượt k6 ở mục 4 và 5, cả trước và sau khi sửa |
| 7 | Chuyển phiên bản web không gián đoạn | Đạt | 3.370 lần gọi trong lúc chuyển và quay lại, 0 lỗi |
| 8 | Tốc độ token của AI | Đã đo | Model trả lời viết khoảng 50 token/giây trên GPU, 11-14 token/giây trên CPU |

## 1. Vận hành, CI/CD

- `1-van-hanh/kiem-tra-van-hanh.txt`: kết quả của `deploy/evidence.sh --live`.
- `1-van-hanh/ci-cd-be.csv`, `ci-cd-web.csv`: 60 lần chạy GitHub Actions gần nhất của mỗi repo.

Lần chạy đầu (22:36), script báo hai dòng LỖI. Cả hai đã được sửa; chạy lại lúc 23:56 thì 12/12 mục đạt (`2-sao-luu-khoi-phuc/dien-tap-bang-evidence-sh.txt`):

- "Thiếu database (10/9)": báo nhầm. Thư mục sao lưu có thêm một thư mục `manual` nên script đếm thành 10. Đủ cả 9 database, sao lưu tự động lúc 02:00 mỗi ngày.
- "Khôi phục thử thất bại": lỗi thật, xem mục 2.

## 2. Sao lưu và khôi phục

- `khoi-phuc-9-database.txt`: kết quả. `khoi-phuc.sh`: các lệnh đã chạy.
- `dien-tap-bang-evidence-sh.txt`: diễn tập lại bằng script có sẵn, sau khi sửa script.

Mỗi bản sao lưu được khôi phục vào một database tạm, so số bảng và tổng số dòng với database thật, rồi xóa database tạm. Database thật không bị thay đổi.

Ở lần đo đầu, lệnh khôi phục có sẵn trong `deploy/evidence.sh` không chạy được, vì `template1` ghi phiên bản collation 2.36 còn hệ điều hành trong container là 2.41. Script đã được sửa để tạo database tạm từ `template0`. Chạy lại lúc 23:56: khôi phục được 18 bảng của `iam_db`, cả 12 mục của script đều đạt. PostgreSQL vẫn in cảnh báo về phiên bản collation; cảnh báo này không làm khôi phục thất bại.

## 3. Tự khởi động lại khi treo

- `dien-tap-autoheal.txt`

Script tạo một container luôn báo "unhealthy". Autoheal phát hiện và khởi động lại nó lúc 22:37:07. Không dừng dịch vụ thật nào.

## 4. Tải trang công khai (k6)

- `ket-qua.txt`: kết quả của `tests/loadtests/run-all.sh full`. `*.summary.json`: số liệu gốc của từng lượt.

| Bài | Người dùng ảo | Số lệnh gọi | Lệnh gọi/giây | p95 | p99 | Lỗi |
|---|---:|---:|---:|---:|---:|---:|
| Bài viết công khai, gọi liên tục | 100 | 14.551 | 138,4 | 24 ms | 29 ms | 0% |
| Trang chủ hiệp hội và bài viết | 250 | 5.413 | 95,3 | 20 ms | 23 ms | 0% |
| Trang chủ hiệp hội và bài viết | 500 | 9.562 | 166,9 | 21 ms | 29 ms | 0% |
| Trang chủ hiệp hội và bài viết | 1.000 | 17.907 | 311,9 | 25 ms | 33 ms | 0% |

Ở các lượt 250, 500 và 1.000, mỗi người dùng ảo nghỉ 1-3 giây giữa hai lần gọi. Ngưỡng đạt: p95 dưới 1.000 ms, p99 dưới 2.500 ms, lỗi dưới 1%.

k6 chạy ngay trên VPS nên thời gian này không gồm đường truyền Internet. Các trang này công khai và có bộ nhớ đệm; kết quả không áp dụng cho API sau đăng nhập ở mục 5.

## 5. Tải API sau đăng nhập (k6)

- `truoc-khi-sua/` và `sau-khi-sua/`: `ket-qua.txt` là kết quả từng lượt, `*.summary.json` là số liệu gốc.
- `truoc-khi-sua/nguyen-nhan.txt`: số liệu tìm nguyên nhân. `sau-khi-sua/giao-dich-database.txt`: thời gian và số giao dịch database của từng API, trước và sau.
- `04-member-api.js`: kịch bản k6, dùng chung cho cả hai lần đo.

Người dùng ảo đăng nhập bằng 5 tài khoản hội viên demo và gọi ngẫu nhiên 11 API chỉ đọc: tài khoản, thông báo, số thông báo chưa đọc, sự kiện, bảng tin, danh bạ B2B, bài mua bán, lịch hẹn, hiệp hội của tôi, quyền lợi, hóa đơn. Mỗi người nghỉ 1-3 giây giữa hai lần gọi. Chuẩn trong đơn đăng ký: thời gian đáp trung bình dưới 500 ms.

Lần đo đầu (22:42-22:59) không đạt từ 50 người trở lên. Sau khi sửa, đo lại lúc 23:50-23:57 với cùng kịch bản và cùng máy chủ:

| Người dùng ảo | Trung bình trước | Trung bình sau | p95 trước | p95 sau | Lỗi trước | Lỗi sau | Kết quả sau khi sửa |
|---:|---:|---:|---:|---:|---:|---:|---|
| 10 | 312 ms | 86 ms | 715 ms | 168 ms | 0% | 0% | Đạt |
| 20 | 322 ms | 79 ms | 802 ms | 160 ms | 0% | 0% | Đạt |
| 50 | 889 ms | 86 ms | 2.292 ms | 178 ms | 0% | 0% | Đạt |
| 100 | 2.141 ms | 118 ms | 7.033 ms | 284 ms | 31% | 0% | Đạt |

Sau khi sửa, cả 11 API đều có trung bình dưới 250 ms ở mọi mức. Mức 100 người gọi 2.512 lần, không lỗi. 100 người là mức cao nhất đã đo cho API sau đăng nhập.

Nguyên nhân của lần đo đầu:

- Dữ liệu mỗi hiệp hội nằm trong một schema riêng, hiện có 58 schema. Các API gom dữ liệu của một hội viên phải đọc lần lượt cả 58 schema, dù hội viên đó chỉ thuộc vài hiệp hội.
- Khi nhiều người gọi cùng lúc, các truy vấn này giữ kết nối lâu. PostgreSQL chỉ cho 100 kết nối nên từ chối 354 lần. `company-membership-service` trả lỗi 500, các dịch vụ phụ thuộc trả lỗi 503.

Cách sửa:

- Thêm hai bảng ghi doanh nghiệp nào, tài khoản nào có dữ liệu ở hiệp hội nào. Trigger trong từng schema tự cập nhật hai bảng này. API chỉ mở đúng các schema cần đọc.
- Danh bạ B2B chỉ tải lại doanh nghiệp của hiệp hội đang xem, không tải toàn bộ hệ thống.
- Trong lần đo sau, PostgreSQL không từ chối kết nối nào.

## 6. Giám sát bằng Grafana

- `k6-trang-cong-khai-1000-nguoi-dung.png`: các lượt ở mục 4. 47.433 lệnh gọi, 0 lỗi.
- `k6-api-dang-nhap-50-va-100-nguoi-dung-truoc-khi-sua.png`: hai lượt không đạt ở mục 5. 2.234 lệnh gọi, 408 lỗi.
- `k6-api-dang-nhap-50-va-100-nguoi-dung-sau-khi-sua.png`: cùng hai mức sau khi sửa. 3.802 lệnh gọi, 0 lỗi.
- `thoi-gian-dap-va-ti-le-loi-tung-dich-vu.png`: p95 và tỷ lệ lỗi 5xx của từng dịch vụ, từ 22:41 đến 23:00, trước khi sửa. Mỗi điểm tính trên 5 phút trước đó nên đường biểu diễn giảm chậm hơn thực tế.

## 7. Chuyển phiên bản web không gián đoạn

- `nhat-ky-chuyen-slot.txt`: nhật ký và tổng kết. `goi-lien-tuc-tu-*.csv`: từng lần gọi. `probe.py`: chương trình đo.

| Nơi đo | Số lần gọi web | Số lần gọi API | Lỗi | p95 web |
|---|---:|---:|---:|---:|
| Laptop, qua Internet | 942 | 644 | 0 | 277 ms |
| VPS | 1.057 | 727 | 0 | 229 ms |

Web chuyển green → blue (quay về bản trước), rồi blue → green (lên lại bản mới nhất). Bài này chỉ chuyển web. Gateway không chuyển trong lúc đo; lịch sử chuyển gateway nằm trong `1-van-hanh/kiem-tra-van-hanh.txt`, mục 4.

## 8. Tốc độ token của AI

- `8-toc-do-ai/BAO-CAO.md`: bảng kết quả và cách đo.

| Đầu vào khoảng 950 token | GPU (RTX 3050 Laptop) | CPU (i5-11400H) |
|---|---:|---:|
| Viết câu trả lời | 51,9 token/giây | 13,3 token/giây |
| Chờ chữ đầu tiên | 0,65 giây | 17,37 giây |

## Phạm vi

- Không gọi trợ lý AI trong các bài tải, vì model AI chạy trên một laptop và chỉ xử lý một yêu cầu mỗi lúc.
- Tên máy chủ, địa chỉ IP và tài khoản dùng để đo đã được bỏ khỏi các file.
