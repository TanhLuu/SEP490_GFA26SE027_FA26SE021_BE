# Backup và khôi phục PostgreSQL

Script không tạo/xóa database, không dùng clean, không reset dữ liệu. Đích restore bắt buộc là database trống đã được người dùng chỉ định, có tên `bizconnect_restore_<tên>`. Tài khoản ứng dụng và DB đang chạy không được dùng làm đích.

## Cấu hình và lịch chạy

Sao chép config.example.json ra vùng runtime ngoài Git, điền đúng host/user/danh sách DB. Đây là allowlist, không tự backup mọi DB test hoặc DB của phần mềm khác. `password_file` trỏ file libpq riêng, không đặt mật khẩu trong config. File được mount vào cron container ở `/run/secrets/backup_pgpass`; trên Linux phải bảo vệ file nguồn bằng quyền 0600/0400 đúng người đọc. Entrypoint sao chép secret mount vào `/run/bizconnect-backup/pgpass` với quyền 0600 và thư mục 0700; libpq dùng bản này vì quyền của secret mount có thể rộng hơn yêu cầu của libpq. Cấu hình runtime cũng chỉ có quyền 0600. Trên Windows đặt file và backup trong thư mục NTFS chỉ người vận hành được truy cập. Không bật shell tracing.

`deploy/backup/compose.yml` là deployment riêng dùng network PostgreSQL đã tồn tại. Khi người vận hành cho phép khởi chạy: cấu hình BACKUP_CONFIG_FILE, BACKUP_PGPASS_FILE, BACKUP_OUTPUT_DIR, BACKUP_NETWORK ngoài repo. Container cron chạy 02:00 UTC mỗi ngày theo mặc định; đổi BACKUP_CRON_SCHEDULE khi cần. Không khởi chạy container này trong bước kiểm thử khi chưa được phép.

## Chạy mặc định ở chế độ server

Ở chế độ server (`docker compose up -d` tại gốc repo), service `database-backup` trong `deploy/compose.server.yml` chạy sẵn, không cần tạo file cấu hình: khi không có secret `/run/secrets/backup_config`, entrypoint tự sinh cấu hình từ volume `demo-config` (subpath `postgres`, cùng nguồn mọi service khác đọc) — pgpass quyền 0600 và config.json quyền 0600 trong `/run/bizconnect-backup` (0700), đủ 9 database, giữ 14 ngày/tối thiểu 3 bản. Giá trị bí mật không được in ra log.

- Image: `ghcr.io/<owner>/bizconnect-backup`, build bởi workflow `.github/workflows/backup-image.yml` (chạy khi `deploy/backup/**` đổi trên main). Cập nhật VPS phải chờ workflow này xanh trước, nếu không `docker compose pull` sẽ báo thiếu image.
- Lịch mặc định `0 19 * * *` — cron trong container chạy UTC, 19:00 UTC = 02:00 giờ Việt Nam. Đổi bằng biến `BACKUP_CRON_SCHEDULE` trong `.env` ở gốc repo.
- Bản sao lưu nằm trong volume `deploy_database-backups`, mỗi database một thư mục chứa `.dump` + `.manifest.json` + `.integrity`.

Các thao tác thường dùng trên VPS (thư mục gốc repo):

```bash
# Chạy sao lưu ngay, không chờ cron
docker compose exec database-backup python3 /opt/backup/backup.py dump-all --config /run/bizconnect-backup/config.json

# Liệt kê bản sao lưu
docker compose exec database-backup find /backups -name '*.dump'

# Chép toàn bộ volume ra thư mục trên VPS (rồi chép tiếp ra ngoài VPS bằng scp/rclone)
docker run --rm -v deploy_database-backups:/backups:ro -v "$PWD/backup-export":/out alpine cp -a /backups/. /out/
```

Khôi phục thử dùng đúng quy trình ở mục "Khôi phục thử" bên dưới, chạy bên trong container: tạo DB tạm trống `bizconnect_restore_<tên>` bằng psql trong container postgres (script không tự tạo), chạy `restore` plan-only rồi `--apply`, đối chiếu dữ liệu, xong xóa DB tạm đó bằng `DROP DATABASE`.

pg_dump chạy theo từng DB với custom archive. Snapshot nhất quán trong một DB, không phải một transaction chung cho chín DB. Với quy trình cần tính nhất quán liên service, phải chốt cửa sổ dừng ghi/drain và manifest outbox/payment/object storage cùng thời điểm.

```powershell
services/ai-service/.venv/Scripts/python.exe deploy/backup/backup.py dump-all --config E:/BizConnectRuntime/backup.json
```

Giữ mặc định 14 ngày và ít nhất 3 bản verified cho mỗi DB. Chỉ prune sau khi toàn bộ lượt dump thành công. Không xóa file thủ công, schema dump, partial hoặc file không có manifest hợp lệ bằng retention. Archive có manifest và integrity sidecar nhị phân; script không in digest hoặc dữ liệu dump. Bảo vệ các file này vì dump có dữ liệu cá nhân và dữ liệu xác thực.

## Backup riêng schema hiệp hội

Claude đang triển khai tên schema `t_<tenantId>` trong DB service. Chọn chính xác tên thật đã có, không dùng wildcard hoặc suy đoán tên từ tiêu đề hiệp hội.

```powershell
services/ai-service/.venv/Scripts/python.exe deploy/backup/backup.py dump-schema --config E:/BizConnectRuntime/backup.json --database community_event_db --schema t_00000000000000000000000000000001
```

`pg_dump --schema` không tự kéo toàn bộ phụ thuộc ngoài schema, extension hoặc large objects. Trước restore phải kiểm tra dependency tới bảng chung/extension và file ngoài DB; chuẩn bị chúng bằng thủ tục đã duyệt. Script không tự tạo baseline/migration hoặc chuyển schema sang tên khác. Khi phục hồi một hiệp hội xuyên nhiều service, cần đủ archive tương ứng và manifest liên kết, không chỉ một schema.

## Khôi phục thử

1. Người dùng chỉ định DB tạm trống đã có. Nếu chưa có, yêu cầu người dùng cho phép tạo; script không tự tạo. Không chọn DB ứng dụng hoặc đổi tên application DB để lách kiểm tra.
2. Xác minh nguồn backup tin cậy; custom archive có thể chứa code SQL từ nguồn, integrity chỉ phát hiện thay đổi chứ không chứng minh nguồn an toàn. Kiểm tra phiên bản PostgreSQL/extension tương thích.
3. Dùng `restore` mặc định để kiểm tra archive, danh tính DB, số bảng/view/sequence và xuất SQL vào file riêng có bảo vệ. Không in SQL ra terminal vì có dữ liệu.

```powershell
services/ai-service/.venv/Scripts/python.exe deploy/backup/backup.py restore --config E:/BizConnectRuntime/backup.json --archive E:/Backups/community_event_db/<archive>.dump --target-database bizconnect_restore_demo --confirm-target bizconnect_restore_demo --plan-file E:/BizConnectRuntime/restore-review.sql
```

Nếu archive là schema dump, bổ sung `--schema` với đúng schema trong manifest. Người vận hành xem trước file SQL và xác nhận đích. Mọi migration chuẩn bị thêm phải gửi SQL người dùng duyệt trước áp dụng.

4. Sau khi được cho phép, chạy lại với `--apply`, bỏ `--plan-file`. Chỉ restore vào DB tạm đã xác nhận. Dùng một transaction và dừng khi lỗi, không có clean/create/disable-triggers. DB có bất kỳ bảng/view/sequence nghiệp vụ nào sẽ bị từ chối; không làm sạch để chạy lại.
5. Đối chiếu schema, counts theo bảng, khóa ngoại, chỉ mục, lịch sử migration, số tiền/trạng thái, version/quota và tệp ngoài DB cần thiết. Bản archive verified chưa đồng nghĩa restore thành công.
6. Không đổi connection string ứng dụng sang DB tạm và không tự chuyển kết quả thử vào production. Việc phục hồi production cần kế hoạch riêng, kiểm soát callback/outbox, cache invalidation và đối soát.

## Khi có lỗi

- Dump lỗi: không prune bản cũ; kiểm tra quyền đọc, disk, kết nối và xung đột DDL. Không log mật khẩu hoặc dữ liệu lỗi từ driver.
- Cron không chạy: kiểm tra tiến trình cron và thời gian UTC, quyền secret file, mount/network. Dùng log đã làm sạch và thời điểm bản verified gần nhất để theo dõi; không chỉ dựa vào container còn chạy.
- Archive hỏng: dừng restore, giữ nguyên file để điều tra, chọn bản backup khác đã verified.
- Restore lỗi: transaction rollback; kiểm tra dependency/extension. Không xóa schema hay bảng để thử lại khi chưa có chỉ định.

## Kiểm thử

Chạy `python -m unittest discover -s deploy/backup -p test_*.py -v`. Test kiểm tra restore guard, plan-only, single transaction, integrity, retention và quyền secret runtime; không chạm DB. Ghi kết quả PostgreSQL thật trong `plans/trang-thai-song-song.md` và [báo cáo G1](../../docs/do-an/KIEM-THU-VAN-HANH-G1.md).

G1 ngày 21/10: cron thật đã tạo archive cho 9 DB, sau diễn tập lịch được trả về `0 2 * * *` (09:00 giờ Việt Nam). Archive Community đã restore vào `bizconnect_restore_g1_full_20261021`: 28 bảng, số dòng từng bảng, định nghĩa cột/chỉ mục và 240 constraint khớp nguồn. PostgreSQL 18 viết lại cast mảng varchar sang text thành cast từng phần tử khi restore; so sánh constraint chỉ chuẩn hóa đúng dạng tương đương này. DB tạm được giữ, không restore lần hai vào DB đó. `bizconnect_restore_g1_tenant_20261021` còn trống, dành cho thử schema hiệp hội sau khi Claude hoàn thành cutover. Không tự tạo schema giả để thay cho diễn tập này.

Tham chiếu: [pg_dump](https://www.postgresql.org/docs/18/app-pgdump.html), [pg_restore](https://www.postgresql.org/docs/18/app-pgrestore.html), [libpq password file](https://www.postgresql.org/docs/18/libpq-pgpass.html).
