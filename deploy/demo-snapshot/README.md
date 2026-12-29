# Demo snapshot hiện tại

Có hai entry point ở gốc BE, cả hai đều tự import 9 file seed SQL trước khi khởi động API:

- `compose.yml`: tải image từ GHCR, lấy snapshot từ image riêng tư `bizconnect-demo-data` (xem *Chạy trên server*).
- `compose.build.yml`: build từ source, lấy snapshot từ `deploy/demo-snapshot/bundle`.

Không cần Python/.NET SDK trên máy đích; cần Docker Engine 26+ với Compose plugin hỗ trợ `include`, `!override` và `volume.subpath`.

Không có bundle (máy mới, cần khóa mới hoặc môi trường sạch): xem [docs/cai-dat/CAI-DAT-KHONG-CO-BUNDLE.md](../../docs/cai-dat/CAI-DAT-KHONG-CO-BUNDLE.md).

## Chạy trên máy mới

Gói **`bizconnect-demo-ready.zip`** đã có cả source hiện tại, 9 seed SQL và khóa tương thích. Giải nén gói này vào một thư mục trống, mở terminal tại thư mục chứa `compose.yml`, rồi chạy `docker compose -f compose.build.yml up -d`. Compose tự build source (dùng cache khi source không đổi), tạo DB, tự import SQL, phục hồi file/khóa rồi khởi động API. Không phải chạy lệnh seed hoặc build riêng.

Trên VPS Ubuntu đã cài Docker Engine + Compose plugin:

```bash
unzip bizconnect-demo-ready.zip -d ~/bizconnect
cd ~/bizconnect
docker compose -f compose.build.yml up -d
```

Source và seed là các file của bộ triển khai, được đưa lên VPS một lần. Các lần chạy sau chỉ cần chạy lại lệnh trên tại cùng thư mục. Gói đầy đủ cũng chứa khóa và dữ liệu riêng, nên không công khai.

Seed nằm tại `deploy/demo-snapshot/bundle/databases/<database>.sql`, gồm `iam_db`, `platform_tenant_db`, `company_membership_db`, `community_event_db`, `b2b_networking_db`, `billing_payment_db`, `notification_db`, `insights_audit_db`, `ai_db`. File `.dump` đi kèm là bản backup nguồn của cùng dữ liệu; job `demo-restore` trực tiếp import các file `.sql`.

Nếu đã có đúng bản source hiện tại, có thể dùng gói dữ liệu riêng `bundle.zip`:

1. Lấy source BE, giữ đủ các file trong `deploy/demo-snapshot/`.
2. Chuyển **gói riêng `bundle.zip`** từ máy hiện tại sang máy đích và giải nén vào `deploy/demo-snapshot/`. Sau giải nén phải có `deploy/demo-snapshot/bundle/manifest.json`, các dump, asset archive và cấu hình riêng.
3. Từ gốc BE chạy:

```bash
docker compose -f compose.build.yml up -d --build
```

Trên Linux có thể giải nén bằng `unzip /path/to/bundle.zip -d deploy/demo-snapshot`. Trên PowerShell dùng `Expand-Archive -LiteralPath <đường-dẫn-bundle.zip> -DestinationPath deploy/demo-snapshot`.

Clone Git riêng **chưa đủ**: bundle chứa dữ liệu hiện tại, thông tin cấu hình và khóa mật của máy nguồn nên được Git-ignore. Không commit hoặc công khai gói này. Không cần sao chép `.env` hay user-secrets của máy nguồn riêng: cấu hình đã được xuất vào bundle và địa chỉ nội bộ đã chuyển sang tên container.

Gateway HTTP ở `http://localhost:5001`. Các port API hiện có trong Compose được giữ nguyên. Web/Mobile vẫn chạy từ repo tương ứng.

## Chạy trên server

Server chỉ cần Docker và repo BE, không cần bundle, source build hay .NET SDK:

```bash
git clone <repo-BE> && cd <repo-BE>
docker compose up -d
```

Compose tải image các service từ GHCR (`deploy/compose.server.yml`) cùng image riêng tư `bizconnect-demo-data`. Container `demo-config` chép cấu hình của từng service vào volume, `demo-restore` import snapshot, sau đó mọi service khởi động với đúng cấu hình như máy nguồn. Tag image nằm trong `deploy/server.conf`: mặc định là `latest`, bản build từ nhánh main. Muốn chạy nhánh khác thì đổi sang `branch-<nhánh>`.

Compose cũng chạy Web và Traefik. Image `bizconnect-web` do repo FE_WEB tự build lên GHCR (workflow Web Image). Traefik nhận `<domain>` và `*.<domain>`: các prefix API (`/iam`, `/billing-payment`…) vào Gateway, còn lại vào Web, nên Web gọi API cùng origin. Đặt tên miền trong `deploy/server.conf`: `BIZCONNECT_DOMAIN` (mặc định `localhost`) và cổng `BIZCONNECT_HTTP_PORT` (mặc định 80). Web nhận tên miền gốc lúc container khởi động qua `/config.js`; các link công khai trong dữ liệu demo (PayOS, email) theo `BIZCONNECT_PUBLIC_URL` và `BIZCONNECT_DOMAIN`, do `run` thay khi service khởi động. Vì vậy đổi tên miền chỉ cần sửa `server.conf` rồi `docker compose up -d`, không phải build lại image. HTTPS wildcard cần DNS-01: làm theo `deploy/traefik/traefik.vps.example.toml`.

GitHub Actions tạo mọi image:

1. **Build Images** (một workflow cho cả 10 service) tự chọn service có thay đổi: thư mục của service, các đầu vào Docker dùng chung (`building-blocks/`, `contracts/`, `Directory.Build.*`, `.dockerignore`) hoặc định nghĩa CI. Mỗi service: build, unit test, integration test (nếu có), AI chạy `ruff` và `pytest`; chỉ khi đạt mới đẩy image. Chỉ sửa Compose không build lại các image ứng dụng. Khi chạy tay, `services=changed` so sánh với `base_ref` (để trống = commit trước); có thể nhập `gateway`, danh sách `gateway,notification`, hoặc `all`; tick `no_cache` để build lại từ đầu. Cache layer Docker dùng chung giữa các runner nằm ở tag `buildcache` của từng package (VPS không bao giờ kéo tag này). Các image không được chọn giữ tag/digest cũ. Sau khi build đạt, **Deploy VPS** cho VPS chạy `deploy/deploy.sh update` ngay (cron 10 phút vẫn là dự phòng).
2. **Demo Data Image** tạo `bizconnect-demo-data` từ `bundle.zip` đính kèm release `demo-snapshot` của repo. Repo công khai nên release này **phải luôn là bản nháp (draft)**: bấm Publish là ai cũng tải được khóa và dữ liệu. Workflow vẫn chạy khi cấu hình Compose/demo-snapshot thay đổi, nhưng chỉ build nếu nội dung snapshot, script hoặc cấu hình thực sự đóng gói chưa có trên GHCR. Nội dung được đánh dấu bằng tag `inputs-<sha256>`; lần đầu cần build để tạo dấu này. Những lần sau, nội dung giống nhau được tái sử dụng và cập nhật tag mà không build. Khi xuất snapshot mới: thay asset `bundle.zip` của release, bấm **Save draft**, rồi chạy tay workflow này (hoặc push một thay đổi trong `deploy/demo-snapshot/`). Có thể build tại máy bằng `python deploy/demo-snapshot/publish_data_image.py [--push]`. Chọn `force=true` khi chạy tay, hoặc thêm `--force`, nếu cần rebuild cùng nội dung để cập nhật base image.

Image `bizconnect-demo-data` chứa dữ liệu, khóa và mật khẩu, nên package của nó **phải để private**. Vì vậy server phải `docker login ghcr.io` một lần bằng token có quyền `read:packages`; Docker lưu đăng nhập, các lần sau chỉ cần `docker compose up -d`. Các package service có thể để public.

## Nội dung snapshot

Snapshot ngày 14/12/2026 (cập nhật dữ liệu ngày 19/12/2026) chứa 9 DB (`iam`, `platform_tenant`, `company_membership`, `community_event`, `b2b_networking`, `billing_payment`, `notification`, `insights_audit`, `ai`): **3.317 bảng, 140.428 dòng**. Tổng dòng bao gồm migration, outbox, audit và dữ liệu tenant.

Đã mang theo **731 file nghiệp vụ**: Company 653, Platform 72, Community 2, B2B 4, Insights 0. Bundle cũng chứa khóa JWT/machine signing, các key ring mã hóa field/MFA/credential và key DataProtection push tương thích Linux.

Hiện máy nguồn đã thiếu **6 file được DB tham chiếu**: 1 ảnh bìa bài viết và 5 file audit export cũ (xlsx). Snapshot giữ nguyên các tham chiếu; danh sách riêng nằm trong `manifest.json` tại `assets.<service>.missing`. Không tạo file giả hoặc xóa dữ liệu để che chỗ thiếu. Những mục này trên máy mới vẫn thiếu như máy nguồn.

Tài khoản, password hash, quyền, membership, invoice, payment và nội dung có sẵn được giữ nguyên. Tài khoản mật khẩu cũ vẫn dùng mật khẩu cũ; snapshot không reset mật khẩu hoặc tạo thêm tài khoản. Redis/broker queue và model binary của Ollama không được sao chép: Redis/broker khởi tạo riêng, hai model cần thiết được pull tự động.

## Các điều chỉnh chỉ áp dụng cho bản phục hồi

- Sau mỗi lần khôi phục, `repair_legacy_data.sh` bổ sung dữ liệu còn thiếu của bộ seed cũ: hồ sơ đăng ký đã duyệt cho doanh nghiệp b1–b20 và hồ sơ pháp lý đã duyệt cho Hiệp hội Doanh nghiệp Quận Tân Bình. Script không tạo trùng, lỗi của nó không chặn service khởi động. Chi tiết: [tools/development/demo_seed/README.md](../../tools/development/demo_seed/README.md).

- SMTP giữ nguyên trạng thái của máy nguồn; trong snapshot hiện tại là `ACTIVE`, credential được phục hồi đầy đủ để gửi email khi service chạy. FCM vẫn tắt. Dữ liệu email, device token và credential ciphertext vẫn được giữ.
- URL DB/service/storage chuyển sang container và named volume. Issuer, key ID và khóa mã hóa giữ tương thích với dữ liệu. Kết nối .NET nội bộ dùng HTTPS/HTTP2 với CA riêng; Gateway public vẫn HTTP.
- AI provider localhost chuyển sang `ollama:11434`; identity của embedding được đổi tương ứng, giữ nguyên vector.
- Integration retention tắt để không tự xóa lịch sử demo. Broker mới được provision tài khoản riêng tương thích cấu hình service; quyền broker rộng chỉ dành cho demo Development.

DB dev nguồn không bị thay đổi. Snapshot thể hiện dữ liệu tại thời điểm xuất, không đồng bộ các chỉnh sửa phát sinh sau đó.

## Chạy lại và bảo vệ dữ liệu

`demo-restore` kiểm tra SHA-256 của toàn bộ bundle trước khi ghi dữ liệu. PostgreSQL phải healthy sau khi init role/DB xong. Mỗi DB phục hồi trong một transaction, gồm chuyển ownership và ghi marker; FORCE RLS/policy/index/constraint được giữ. API và AI catalog initializer đợi restore thành công.

Khi chạy `docker compose up` lần sau, DB/asset volume có marker của cùng snapshot sẽ được giữ nguyên, kể cả dữ liệu mới do bạn sửa. Snapshot khác, DB đã có dữ liệu nhưng chưa có marker, volume file có dữ liệu lạ hoặc archive hỏng sẽ bị từ chối. Nếu lỗi giữa chừng, DB lỗi rollback; chạy lại cùng bundle sẽ tiếp tục các DB chưa hoàn tất. Không dùng `down -v` nếu muốn giữ dữ liệu đang sử dụng.

Để xem tiến trình:

```bash
docker compose ps -a
docker compose logs demo-restore
```

Thiếu bundle làm Compose/restore báo lỗi; hệ thống không tự coi DB trống là demo hoàn tất. Deploy sử dụng DB bên ngoài tiếp tục chạy trực tiếp các file `deploy/docker-compose.yml` và `deploy/docker-compose.external.yml`; entry point demo ở gốc chỉ dành cho managed DB mới.

## Xuất lại và kiểm chứng

Trên máy Windows nguồn, dừng API/writer trước, dùng Python 3.12 có `cryptography`:

```powershell
python deploy/demo-snapshot/export.py --container postgres-pgvector --output deploy/demo-snapshot/exports/new-bundle
```

Exporter chỉ đọc DB, user-secrets và file. Nó từ chối thư mục output đã tồn tại; không ghi đè bundle đang dùng. Có thể dùng `--allow-missing-assets` nếu muốn giữ nguyên các tham chiếu file đã thiếu, với danh sách rõ ràng trong manifest. Gói mới nằm cạnh thư mục output, tên `<output>.zip`; giải nén/copy thư mục bên trong thành `bundle` trên máy đích trước lần khởi tạo đầu tiên.

`verify.py` cần thêm `pglast`; chạy với source API vẫn dừng:

```powershell
python deploy/demo-snapshot/verify.py --source-container postgres-pgvector --cleanup
```

Kiểm chứng dùng PostgreSQL/named volume của project `bizconnect-demo-check-*`, port ngẫu nhiên. So sánh nội dung mọi dòng, schema, owner và FORCE RLS; kiểm tra checksum asset, chạy lại giữ dữ liệu, từ chối DB/volume có sẵn, corruption, snapshot khác, rollback và retry. `verify_crypto.py` kiểm tra giải mã từ cấu hình bundle và DataProtection trên Linux. `smoke.py` build source vào image riêng rồi khởi động bản copy; nó dùng Ollama đang chạy qua một network attachment tạm. Evidence và log nằm trong `results/`, được ignore cùng bundle.
