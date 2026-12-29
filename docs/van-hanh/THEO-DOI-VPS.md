# Theo dõi BizConnect trên VPS — hướng dẫn cho người mới

Tài liệu này giúp bạn trả lời các câu hỏi:
- Hệ thống có đang chạy bình thường không? Có bao nhiêu container?
- Container nào vừa bị **tự khởi động lại** (autoheal)?
- Web/gateway đang chạy **slot nào** (blue hay green)? Lần chuyển gần nhất là lúc nào?
- **Sao lưu database** chạy lúc nào, có bao nhiêu bản, có thành công không? Chép ra máy mình thế nào?
- **Tự cập nhật** (cron 10 phút) có chạy không?

Mọi lệnh đều **chỉ xem**, không làm hỏng gì, trừ khi tài liệu ghi rõ ⚠️.

> **Ký hiệu:** 🐧 = gõ trong cửa sổ SSH của VPS. 🖥️ = gõ trong PowerShell trên máy Windows của bạn.
> Dòng bắt đầu bằng `#` là chú thích, không cần gõ (gõ cũng không sao).

---

## Mục lục

0. [Chuẩn bị mỗi lần SSH vào](#0-chuẩn-bị-mỗi-lần-ssh-vào)
1. [Kiểm tra nhanh mỗi ngày (1 phút)](#1-kiểm-tra-nhanh-mỗi-ngày-1-phút)
2. [Danh sách container và trạng thái đúng](#2-danh-sách-container-và-trạng-thái-đúng)
3. [Xem log, RAM/CPU của container](#3-xem-log-ramcpu-của-container)
4. [Tự khởi động lại container bị treo (autoheal)](#4-tự-khởi-động-lại-container-bị-treo-autoheal)
5. [Blue-green: slot nào đang phục vụ](#5-blue-green-slot-nào-đang-phục-vụ)
6. [Sao lưu database](#6-sao-lưu-database)
7. [Tự cập nhật mỗi 10 phút (cron)](#7-tự-cập-nhật-mỗi-10-phút-cron)
8. [Việc cần làm một lần sau khi lên bản blue-green](#8-việc-cần-làm-một-lần-sau-khi-lên-bản-blue-green)
9. [Gặp sự cố thì làm gì](#9-gặp-sự-cố-thì-làm-gì)
10. [Bảng lệnh tóm tắt](#10-bảng-lệnh-tóm-tắt)

---

## 0. Chuẩn bị mỗi lần SSH vào

🐧 Mỗi lần mở cửa sổ SSH mới, chạy 2 lệnh này trước:

```bash
cd ~/SEP490_GFA26SE027_FA26SE021_BE
DOMAIN=$(grep -h '^BIZCONNECT_DOMAIN=' .env deploy/server.conf 2>/dev/null | head -1 | cut -d= -f2); echo "Tên miền: $DOMAIN"
```

- Lệnh 1 đi vào thư mục repo. **Mọi lệnh `docker compose` phải chạy trong thư mục này**, nếu không sẽ báo `no configuration file provided`.
- Lệnh 2 lưu tên miền vào biến `$DOMAIN` để các lệnh sau dùng. Nó in ra ví dụ `Tên miền: bizsep490.xyz`.

> Repo nằm ở `/home/deploy/...` (nếu cài theo TRIEN-KHAI-PRODUCTION.md) hoặc `/root/...` (nếu cài theo CAI-DAT-KHONG-CO-BUNDLE.md). Dấu `~` tự chọn đúng thư mục nhà của user đang đăng nhập.

---

## 1. Kiểm tra nhanh mỗi ngày (1 phút)

🐧 Dán cả khối:

```bash
echo "== Container đang chạy (đúng: 25) =="; docker compose ps --status running -q | wc -l
echo "== Container KHÔNG khỏe (đúng: không in gì) =="; docker compose ps -a | grep -Ei 'unhealthy|restarting|exited \([1-9]'
echo "== Slot blue-green =="; bash deploy/deploy.sh status | head -2
echo "== Web trả lời (đúng: 200) =="; curl -s -o /dev/null -w '%{http_code}\n' -H "Host: $DOMAIN" http://127.0.0.1/health/ready
echo "== Bản sao lưu mới nhất =="; docker compose exec -T database-backup sh -c 'f=$(ls -t /backups/iam_db/*.dump 2>/dev/null | head -1); echo "${f:-chưa có bản nào}"'
echo "== Ổ đĩa (Use% nên dưới 80%) =="; df -h / | tail -1
```

**✅ Bình thường khi:**
- số container đang chạy là **25** (là 27 nếu chưa làm [mục 8](#8-việc-cần-làm-một-lần-sau-khi-lên-bản-blue-green));
- dòng "KHÔNG khỏe" **không in gì**;
- slot in ra `gateway=blue` / `web=blue` (hoặc `green`, cả hai đều đúng);
- web trả `200`;
- có một file `.dump` với ngày gần nhất;
- `Use%` dưới 80%.

Có dòng nào khác thường thì xem [mục 9](#9-gặp-sự-cố-thì-làm-gì).

> Nếu dòng slot in `another deploy run holds /tmp/bizconnect-deploy.lock`: cron đang cập nhật đúng lúc đó. Đợi 1–2 phút rồi chạy lại.

---

## 2. Danh sách container và trạng thái đúng

🐧 Xem tất cả, kể cả container đã chạy xong:

```bash
docker compose ps -a
```

Cột quan trọng nhất là **STATUS**:

| STATUS | Ý nghĩa | Có cần lo? |
|---|---|---|
| `Up 3 hours (healthy)` | Đang chạy, tự kiểm tra sức khỏe đạt | Không |
| `Up 3 hours` (không có chữ healthy) | Đang chạy, container này không có kiểm tra sức khỏe | Không — xem bảng dưới |
| `Up 20 seconds (health: starting)` | Vừa khởi động, đang chờ kiểm tra | Đợi 1–2 phút |
| `Up 3 hours (unhealthy)` | Đang chạy nhưng bị treo/lỗi | Autoheal sẽ tự khởi động lại trong ~30 giây; nếu kéo dài xem [mục 9](#9-gặp-sự-cố-thì-làm-gì) |
| `Exited (0)` | Đã chạy xong **thành công** | Không — chỉ đúng với 5 job bên dưới |
| `Exited (1)` hoặc số khác 0 | Chạy **lỗi** | Có — xem log ([mục 3](#3-xem-log-ramcpu-của-container)) |
| `Restarting` | Đang khởi động lại liên tục | Có — xem log |

### 25 container phải luôn chạy

| Nhóm | Container | Ghi chú |
|---|---|---|
| Cổng vào | `traefik` | Nhận mọi request từ Internet (cổng 80), chuyển tới slot đang hoạt động |
| Blue-green (4) | `gateway-blue`, `gateway-green`, `web-blue`, `web-green` | Một màu phục vụ khách, màu kia dự phòng — xem [mục 5](#5-blue-green-slot-nào-đang-phục-vụ) |
| Dịch vụ nghiệp vụ (9) | `iam-service`, `platform-tenant-service`, `company-membership-service`, `community-event-service`, `b2b-networking-service`, `billing-payment-service`, `notification-service`, `insights-audit-service`, `ai-service` | |
| Phụ trợ AI | `ai-demo-tls`, `ollama` | `ai-demo-tls` không có chữ healthy — bình thường |
| Dữ liệu | `postgres`, `rabbitmq`, `redis-cache`, `redis-control` | |
| Tải APK | `apk` | Không có chữ healthy — bình thường |
| Giám sát | `prometheus`, `grafana` | `grafana` không có chữ healthy — bình thường |
| Tự phục hồi | `autoheal` | [Mục 4](#4-tự-khởi-động-lại-container-bị-treo-autoheal) |
| Sao lưu | `database-backup` | [Mục 6](#6-sao-lưu-database) |

### 5 job chạy một lần, đúng là `Exited (0)`

`demo-config`, `demo-restore`, `ai-models-init`, `ai-model-catalog-init`, `traefik-routes-init`. Chúng chạy lại mỗi lần `docker compose up -d` (nên "Exited 4 minutes ago" là bình thường) rồi tự dừng.

### Container cũ cần gỡ: `gateway`, `web`

Nếu danh sách còn `deploy-gateway-1` và `deploy-web-1` (không có chữ blue/green) thì đó là bản **trước** khi có blue-green. Chúng không còn nhận khách nhưng vẫn chiếm RAM. Gỡ theo [mục 8](#8-việc-cần-làm-một-lần-sau-khi-lên-bản-blue-green). Sau khi gỡ, số container đang chạy là **25**.

---

## 3. Xem log, RAM/CPU của container

🐧 Xem 100 dòng log cuối của một container (thay `gateway-blue` bằng tên trong bảng mục 2):

```bash
docker compose logs --tail 100 gateway-blue
```

Xem log trực tiếp, chữ chạy liên tục (nhấn `Ctrl+C` để thoát, container **không** bị dừng):

```bash
docker compose logs -f --tail 50 iam-service
```

Chỉ xem log trong 1 giờ qua:

```bash
docker compose logs --since 1h billing-payment-service
```

RAM/CPU từng container (chụp 1 lần):

```bash
docker stats --no-stream
free -h          # RAM tổng của VPS: cột "available" là còn trống
```

Cách đọc `docker stats`: cột **MEM USAGE** là RAM đang dùng. Mỗi service .NET thường 200–350 MiB; `gateway-*` khoảng 45–150 MiB; `web-*` chỉ ~5 MiB. Cột **CPU %** có thể vọt lên vài chục % trong giây lát (ví dụ `rabbitmq`) — chỉ đáng lo khi **liên tục** gần 100%.

> Giờ trong log của Docker là **UTC** (chậm hơn giờ Việt Nam 7 tiếng). Ví dụ `19:00Z` = 02:00 sáng hôm sau giờ VN.

---

## 4. Tự khởi động lại container bị treo (autoheal)

**Nó làm gì:** cứ 30 giây, container `autoheal` xem có container nào báo `unhealthy` không. Có thì nó khởi động lại container đó. Docker tự bật lại container **chết** (tiến trình thoát); autoheal lo thêm trường hợp container **treo** (vẫn chạy nhưng không trả lời).

🐧 Autoheal có đang chạy không:

```bash
docker compose ps autoheal
```

**✅ Đúng:** `Up ... (healthy)`.

🐧 Autoheal đã khởi động lại container nào, lúc nào:

```bash
docker compose logs autoheal | grep -i restarting
```

- **Không in gì** = chưa container nào bị treo. Đây là trạng thái tốt nhất.
- Có dòng dạng `24-11-2026 16:04:48 Container /deploy-iam-service-1 (...) found to be unhealthy - Restarting container now` = lúc 16:04:48 (giờ UTC), `iam-service` bị treo và đã được khởi động lại.

🐧 Đếm số lần autoheal đã khởi động lại từng container:

```bash
docker compose logs autoheal | grep -o 'Container /[^ ]*' | sort | uniq -c | sort -rn
```

Ví dụ `3 Container /deploy-iam-service-1` = `iam-service` đã bị treo và được khởi động lại 3 lần. Số tăng dần qua các ngày = có vấn đề lặp lại, xem log của container đó ([mục 3](#3-xem-log-ramcpu-của-container)).

🐧 Đếm số lần container **tự chết** rồi được Docker bật lại (con số này **không** tính các lần autoheal khởi động lại):

```bash
docker ps --format '{{.Names}}' | while read n; do echo "$(docker inspect -f '{{.RestartCount}}' "$n") $n"; done | sort -rn | head
```

Toàn `0` là tốt.

> Log của autoheal mất khi container `autoheal` bị tạo lại (ví dụ sau khi cập nhật phiên bản). Muốn giữ bằng chứng thì chép kết quả ra file: `docker compose logs autoheal > ~/autoheal-$(date +%F).log`.

> **Lưu ý:** nếu `postgres` gặp sự cố, mọi service sẽ báo unhealthy cùng lúc và autoheal khởi động lại chúng liên tục cho đến khi database lên lại. Đây là hành vi đã biết — xử lý `postgres` trước ([mục 9](#9-gặp-sự-cố-thì-làm-gì)).

---

## 5. Blue-green: slot nào đang phục vụ

**Ý tưởng:** gateway và web mỗi thứ có 2 bản chạy song song: **blue** và **green**. Chỉ một bản nhận khách, bản kia dự phòng. Khi có phiên bản mới, script bật bản mới ở slot dự phòng, chờ nó khỏe rồi mới chuyển khách sang, nên khách không thấy gián đoạn. Bản cũ **vẫn chạy**, nên quay lại chỉ mất khoảng 1 giây.

### 5.1 Xem slot hiện tại

🐧

```bash
bash deploy/deploy.sh status
```

Ví dụ kết quả và cách đọc:

```
gateway=blue          ← gateway đang phục vụ khách bằng slot BLUE
web=blue              ← web đang phục vụ khách bằng slot BLUE
GATEWAY_BLUE_IMAGE=ghcr.io/tanhluu/bizconnect-gateway@sha256:b405...   ← phiên bản ở slot blue
GATEWAY_GREEN_IMAGE=ghcr.io/tanhluu/bizconnect-gateway@sha256:b405...  ← phiên bản ở slot green
WEB_BLUE_IMAGE=ghcr.io/tanhluu/bizconnect-web@sha256:e1c3...
WEB_GREEN_IMAGE=ghcr.io/tanhluu/bizconnect-web@sha256:e1c3...
```

- Chuỗi `sha256:...` là "dấu vân tay" của một phiên bản. **Blue và green cùng dấu vân tay** nghĩa là hai slot đang chạy cùng một phiên bản. Sau lần cài đầu tiên thì đúng là như vậy, và lúc này chưa có bản cũ để quay lại.
- Sau lần cập nhật đầu tiên có bản mới, hai dấu vân tay sẽ **khác nhau**: slot đang phục vụ chạy bản mới, slot kia giữ bản trước đó để quay lại khi cần.

> Nên gõ `bash deploy/deploy.sh ...` thay vì `./deploy/deploy.sh ...`: cách này chạy được cả khi file chưa có quyền thực thi.

### 5.2 Kiểm tra như người dùng thật

🐧 Mỗi phản hồi có kèm "nhãn" cho biết slot nào trả lời:

```bash
curl -sI -H "Host: $DOMAIN" http://127.0.0.1/health/ready | grep -i x-bizconnect
curl -sI -H "Host: $DOMAIN" http://127.0.0.1/ | grep -i x-bizconnect
```

**✅ Đúng:** `X-BizConnect-Gateway-Slot: blue` và `X-BizConnect-Web-Slot: blue` (hoặc `green`), khớp với `deploy.sh status`.

> `$DOMAIN` chỉ có giá trị sau khi chạy [mục 0](#0-chuẩn-bị-mỗi-lần-ssh-vào). Đừng gõ nguyên chữ `<domain>`: bash hiểu dấu `<` là "đọc từ file", nên báo lỗi `domain: No such file or directory`.

🖥️ Từ máy Windows, đi qua Cloudflare như người dùng thật (thay `bizsep490.xyz` bằng tên miền của bạn):

```powershell
curl.exe -sI https://bizsep490.xyz/health/ready | Select-String bizconnect
```

### 5.3 Xem lịch sử các lần chuyển slot

Script cập nhật ghi nhật ký vào file log của cron ([mục 7](#7-tự-cập-nhật-mỗi-10-phút-cron)). 🐧 Tìm file log:

```bash
LOG=$(crontab -l 2>/dev/null | grep 'deploy.sh update' | grep -o '>> *[^ ]*' | sed 's/>> *//' | head -1); echo "File log: ${LOG:-CHƯA BẬT TỰ CẬP NHẬT}"
```

Nếu in `CHƯA BẬT TỰ CẬP NHẬT` thì chưa có lịch sử nào. Bật theo [mục 7](#7-tự-cập-nhật-mỗi-10-phút-cron).

Có file log thì xem 20 sự kiện gần nhất:

```bash
grep -E 'switching|now serving|rollback|never became|ERROR' "$LOG" | tail -20
```

Cách đọc (giờ ở đầu dòng là UTC):

| Dòng log | Nghĩa |
|---|---|
| `gateway: updating idle slot green` | Có bản mới, đang bật nó ở slot dự phòng |
| `gateway: switching traffic blue -> green` | Bản mới đã khỏe, đang chuyển khách sang |
| `gateway: now serving from green (previous slot blue kept running for rollback)` | **Chuyển xong**, bản cũ vẫn chạy ở blue |
| `gateway: active slot blue already runs the newest image; nothing to do` | Không có bản mới, không làm gì (gặp nhiều nhất) |
| `gateway: idle slot never became healthy; traffic stays on blue` | Bản mới hỏng nên **không chuyển**; khách vẫn dùng bản cũ |
| `ERROR: ...` | Lần cập nhật thất bại; bản đang phục vụ không bị đụng tới |

### 5.4 Quay về bản trước (rollback)

Dùng khi bản mới vừa lên bị lỗi, ví dụ không đăng nhập được. Chỉ có tác dụng khi hai slot **khác dấu vân tay** (xem 5.1); nếu giống nhau thì chưa có bản cũ để quay về.

⚠️ **Bước 1 — tạm tắt tự cập nhật.** Nếu không, 10 phút sau cron sẽ đưa bản lỗi lên lại:

```bash
crontab -l > ~/crontab.backup                          # lưu lại để bật lại sau
crontab -l | grep -v 'deploy.sh update' | crontab -    # bỏ dòng tự cập nhật
crontab -l                                             # kiểm tra: không còn dòng deploy.sh update
```

**Bước 2 — quay lại**, chọn đúng thành phần bị lỗi:

```bash
bash deploy/deploy.sh rollback gateway      # lỗi API, đăng nhập, dữ liệu không tải
bash deploy/deploy.sh rollback web          # lỗi giao diện web
bash deploy/deploy.sh status                # kiểm tra slot đã đổi
```

**✅ Đúng:** in ra `rollback complete, serving from ...` và `status` hiện slot vừa đổi.

**Bước 3 — bật lại tự cập nhật** khi bản sửa lỗi đã được merge vào `main`:

```bash
crontab ~/crontab.backup
crontab -l                                  # có lại dòng deploy.sh update
```

> Rollback chỉ đổi gateway và web. Nó **không** hoàn tác các service backend, cũng không hoàn tác dữ liệu đã thay đổi trong database.

---

## 6. Sao lưu database

**Nó làm gì:** container `database-backup` tự sao lưu đủ **9 database** mỗi ngày lúc **02:00 sáng giờ Việt Nam**. Mỗi database ra một file `.dump`. Bản sao lưu được giữ **14 ngày** (luôn giữ tối thiểu 3 bản), lưu trong volume Docker `deploy_database-backups`.

### 6.1 Lịch chạy

🐧

```bash
docker compose exec database-backup cat /etc/cron.d/bizconnect-backup
```

Dòng cuối bắt đầu bằng `0 19 * * *`, đọc là "phút 0, giờ 19, mọi ngày". Đồng hồ trong container theo **UTC**, nên 19:00 UTC = **02:00 sáng hôm sau giờ Việt Nam**.

### 6.2 Các bản sao lưu đang có

🐧 Đếm tổng số file (mỗi lần sao lưu thành công thêm **9 file**):

```bash
docker compose exec database-backup find /backups -name '*.dump' | wc -l
```

🐧 Liệt kê bản sao lưu của một database, mới nhất ở trên:

```bash
docker compose exec database-backup ls -lht /backups/iam_db/
```

Mỗi lần sao lưu tạo 3 file đi cùng nhau:

| File | Là gì |
|---|---|
| `20261125T190003Z-1a2b3c4d.dump` | Dữ liệu database (file cần để khôi phục) |
| `...manifest.json` | Thông tin bản sao lưu: database nào, lúc nào, dung lượng |
| `...integrity` | Mã kiểm tra, để phát hiện file bị hỏng hoặc bị sửa |

**Đọc giờ trong tên file:** `20261125T190003Z` = năm **2026**, tháng **11**, ngày **25**, lúc **19:00:03** UTC (chữ `Z` nghĩa là UTC) = **02:00:03 sáng ngày 26/11** giờ Việt Nam.

🐧 Tóm tắt nhanh: bản mới nhất của **cả 9 database**:

```bash
docker compose exec database-backup sh -c 'for d in /backups/*/; do printf "%-24s %s\n" "$(basename $d)" "$(ls -t $d*.dump 2>/dev/null | head -1 | xargs -r basename)"; done'
```

**✅ Đúng:** 9 dòng (`ai_db`, `b2b_networking_db`, `billing_payment_db`, `community_event_db`, `company_membership_db`, `iam_db`, `insights_audit_db`, `notification_db`, `platform_tenant_db`), mỗi dòng có tên file cùng ngày.

> Nếu lệnh báo `No such file or directory` hoặc đếm ra `0` thì **chưa có bản sao lưu nào**. Container mới cài phải đợi đến 02:00 sáng, hoặc bạn chạy ngay theo 6.4.

### 6.3 Lần sao lưu tự động có thành công không

🐧

```bash
docker compose logs --timestamps database-backup | tail -20
```

| Dòng log | Nghĩa |
|---|---|
| `Đã backup và kiểm tra archive cho toàn bộ DB được cấu hình; chưa thử restore.` | **Thành công**, cả 9 database |
| `Không hoàn tất backup/restore. Không tạo/xóa DB; ...` | **Thất bại**. Các bản cũ được giữ nguyên, không bị xóa |
| `Another backup run holds the lock.` | Đang có một lần sao lưu khác chạy; không phải lỗi |

Lần chạy tay (6.4) chỉ in kết quả ra màn hình của bạn, **không** ghi vào log này. Log chỉ có các lần cron chạy lúc 02:00.

### 6.4 Sao lưu ngay, không chờ 02:00

🐧 Nên chạy trước khi cập nhật lớn hoặc trước buổi demo:

```bash
docker compose exec database-backup python3 /opt/backup/backup.py dump-all --config /run/bizconnect-backup/config.json
```

**✅ Đúng:** in ra `Đã backup và kiểm tra archive cho toàn bộ DB được cấu hình; chưa thử restore.` Mất khoảng vài giây đến vài phút tùy dữ liệu. Câu "chưa thử restore" là bình thường: file đã được kiểm tra đọc được, còn việc khôi phục thử làm theo 6.6.

### 6.5 Chép bản sao lưu ra khỏi VPS

Bản sao lưu đang nằm **cùng ổ đĩa** với database. Mất VPS là mất luôn cả bản sao lưu, nên thỉnh thoảng hãy chép ra ngoài.

🐧 **Bước 1 — gom vào một file nén trên VPS:**

```bash
mkdir -p ~/backup-export && chmod 700 ~/backup-export
docker run --rm -v deploy_database-backups:/data:ro -v ~/backup-export:/out alpine \
  tar -czf /out/database-backups-$(date +%F).tar.gz -C /data .
ls -lh ~/backup-export/
```

**✅ Đúng:** có file `database-backups-<ngày>.tar.gz`, dung lượng lớn hơn 0.

🖥️ **Bước 2 — tải về máy Windows.** Mở PowerShell **trên máy bạn** (không phải trong SSH). Thay `root@<IP_VPS>` bằng đúng user và IP bạn dùng để SSH, và thay ngày cho khớp tên file:

```powershell
mkdir $HOME\BizConnectBackups -Force
scp root@<IP_VPS>:~/backup-export/database-backups-2026-11-26.tar.gz $HOME\BizConnectBackups\
dir $HOME\BizConnectBackups
```

🐧 **Bước 3 — xóa file nén tạm trên VPS** (bản trong volume vẫn còn nguyên):

```bash
rm -f ~/backup-export/database-backups-*.tar.gz
```

> File sao lưu chứa **dữ liệu cá nhân** của người dùng. Không gửi qua chat, không để ở thư mục chia sẻ công khai. Nếu đã cài rclone và Google Drive theo Bước 32–37 của [TRIEN-KHAI-PRODUCTION.md](TRIEN-KHAI-PRODUCTION.md), script `bizconnect-backup` tự làm việc này mỗi ngày.

### 6.6 Khôi phục thử (nên làm mỗi tháng một lần)

Một bản sao lưu chưa từng được khôi phục thử thì chưa chắc dùng được. Các lệnh dưới khôi phục bản `iam_db` mới nhất vào một database **tạm** tên `bizconnect_restore_check`, đếm số bảng, rồi xóa database tạm. **Database đang chạy không bị đụng tới.** Script khôi phục chỉ chấp nhận database tạm trống có tên bắt đầu bằng `bizconnect_restore_`.

🐧 Chạy **lần lượt từng lệnh**, xem kết quả rồi mới chạy lệnh tiếp:

```bash
# 1. Tạo database tạm (trống)
docker compose exec postgres bash /run/demo-config/run sh -c 'createdb -U "$POSTGRES_USER" -T template0 bizconnect_restore_check'

# 2. Chọn bản sao lưu iam_db mới nhất
latest=$(docker compose exec -T database-backup sh -c 'ls -t /backups/iam_db/*.dump | head -1'); echo "$latest"

# 3. Khôi phục vào database tạm
docker compose exec database-backup python3 /opt/backup/backup.py restore --config /run/bizconnect-backup/config.json --archive "$latest" --target-database bizconnect_restore_check --confirm-target bizconnect_restore_check --apply

# 4. Đếm số bảng đã khôi phục
docker compose exec postgres bash /run/demo-config/run sh -c 'psql -U "$POSTGRES_USER" -d bizconnect_restore_check -Atc "select count(*) from pg_stat_user_tables"'

# 5. Xóa database tạm
docker compose exec postgres bash /run/demo-config/run sh -c 'dropdb -U "$POSTGRES_USER" bizconnect_restore_check'
```

**✅ Đúng:**
- lệnh 2 in một đường dẫn dạng `/backups/iam_db/2026...dump`;
- lệnh 3 in `Đã restore vào đúng DB tạm được chỉ định.`;
- lệnh 4 in một **số lớn hơn 0** (số bảng);
- lệnh 5 không báo lỗi.

**❌ Nếu lệnh 1 báo `already exists`:** lần thử trước chưa xóa xong. Chạy lệnh 5 trước rồi làm lại từ lệnh 1.

**❌ Nếu lệnh 3 báo `Không hoàn tất`:** database tạm không trống, hoặc tên gõ sai. Chạy lệnh 5 rồi làm lại từ lệnh 1.

> Khôi phục dữ liệu **thật** vào database đang chạy là việc khác, nguy hiểm hơn nhiều: cần dừng các service và có kế hoạch riêng. Xem [deploy/backup/RUNBOOK.md](../../deploy/backup/RUNBOOK.md), và nhờ người hiểu hệ thống làm cùng.

---

## 7. Tự cập nhật mỗi 10 phút (cron)

**Nó làm gì:** cứ 10 phút, VPS chạy `deploy/deploy.sh update`. Script lấy code mới từ GitHub, tải image mới, cập nhật các service backend, rồi chuyển gateway/web sang bản mới theo kiểu blue-green ([mục 5](#5-blue-green-slot-nào-đang-phục-vụ)). Không có gì mới thì nó không làm gì.

### 7.1 Tự cập nhật đã bật chưa

🐧

```bash
crontab -l
```

| Kết quả | Nghĩa |
|---|---|
| Có dòng chứa `deploy.sh update` | **Đã bật** bản mới |
| Có dòng chứa `bizconnect-update` | Đang dùng **bản cũ** (tắt-bật, gây gián đoạn). Làm [mục 8](#8-việc-cần-làm-một-lần-sau-khi-lên-bản-blue-green) |
| `no crontab for root` hoặc không có dòng nào ở trên | **Chưa bật**. VPS chỉ cập nhật khi bạn chạy tay |

> Cron là riêng cho từng user. Đang đăng nhập `root` thì `crontab -l` chỉ thấy cron của root. Cron của user `deploy` xem bằng `sudo crontab -l -u deploy`.

### 7.2 Bật tự cập nhật

Chỉ làm **sau khi** đã chạy tay thành công một lần (7.4). 🐧 Lệnh tự điền đúng đường dẫn repo của bạn:

```bash
cd ~/SEP490_GFA26SE027_FA26SE021_BE
( crontab -l 2>/dev/null | grep -v 'deploy.sh update'; echo "*/10 * * * * $PWD/deploy/deploy.sh update >> $HOME/bizconnect-update.log 2>&1" ) | crontab -
chmod +x deploy/deploy.sh
crontab -l
```

**✅ Đúng:** `crontab -l` có đúng **một** dòng `*/10 * * * * .../deploy/deploy.sh update >> .../bizconnect-update.log 2>&1`.

### 7.3 Xem cron có chạy không

🐧 Đợi tối đa 10 phút sau khi bật, rồi (lệnh đầu đọc đường dẫn file log từ chính dòng cron, vì mỗi tài liệu cài đặt đặt file log ở chỗ khác nhau):

```bash
LOG=$(crontab -l 2>/dev/null | grep 'deploy.sh update' | grep -o '>> *[^ ]*' | sed 's/>> *//' | head -1); echo "File log: ${LOG:-CHƯA BẬT TỰ CẬP NHẬT}"
tail -30 "$LOG"
```

**✅ Đúng:** mỗi lần chạy có các dòng `git pull`, `pulling images`, `updating backend services`, `... nothing to do` (hoặc `now serving from ...` nếu có bản mới), và kết thúc bằng `update complete`.

| Thấy gì | Nghĩa |
|---|---|
| `No such file or directory` | Cron chưa chạy lần nào. Đợi thêm hoặc kiểm tra 7.1 |
| `another deploy run holds /tmp/bizconnect-deploy.lock` | Lần trước chưa xong; lần này tự bỏ qua. Bình thường nếu thỉnh thoảng mới có |
| `ERROR: git pull failed` | Có file trong repo bị sửa tay trên VPS. Xem [mục 9](#9-gặp-sự-cố-thì-làm-gì) |
| `WARN: some images could not be pulled` | Không tải được image (mạng, hoặc token GHCR hết hạn). Hệ thống vẫn chạy bản cũ |
| `WARN: image pull exceeded 600s and was stopped` | Tải image bị treo quá 10 phút nên script tự dừng bước tải, chạy tiếp với bản đang có. Lần cron sau tự thử lại. Lặp lại nhiều lần thì xem [mục 9](#9-gặp-sự-cố-thì-làm-gì) |

### 7.4 Chạy cập nhật bằng tay

🐧 Khi muốn lên bản mới ngay, không chờ cron:

```bash
bash deploy/deploy.sh update
```

Lệnh in ra từng bước. Kết thúc bằng `update complete` là thành công.

---

## 8. Việc cần làm một lần sau khi lên bản blue-green

Làm **một lần duy nhất** trên VPS vừa chuyển từ bản cũ sang bản có blue-green.

### 8.1 Gỡ 2 container cũ `gateway` và `web`

Bản cũ có `deploy-gateway-1` và `deploy-web-1`. Bản mới thay chúng bằng 4 slot blue/green. Lệnh `docker compose up -d --remove-orphans` **không** tự gỡ chúng, vì chúng vẫn được khai báo trong cấu hình (dưới chế độ tắt). Chúng không còn nhận khách nào nhưng vẫn chiếm khoảng 150 MB RAM.

🐧 **Bước 1 — xác nhận khách đang vào slot mới, không vào container cũ:**

```bash
bash deploy/deploy.sh status | head -2
curl -sI -H "Host: $DOMAIN" http://127.0.0.1/health/ready | grep -i x-bizconnect
```

**✅ Phải thấy** `gateway=blue`/`web=blue` (hoặc green) và dòng `X-BizConnect-Gateway-Slot: ...`. **Chỉ làm bước 2 khi thấy đúng như vậy.**

⚠️ **Bước 2 — dừng và gỡ đúng 2 container cũ:**

```bash
docker stop deploy-gateway-1 deploy-web-1
docker rm deploy-gateway-1 deploy-web-1
```

🐧 **Bước 3 — kiểm tra web vẫn chạy:**

```bash
curl -s -o /dev/null -w '%{http_code}\n' -H "Host: $DOMAIN" http://127.0.0.1/health/ready
curl -s -o /dev/null -w '%{http_code}\n' -H "Host: $DOMAIN" http://127.0.0.1/
docker compose ps --status running -q | wc -l
```

**✅ Đúng:** hai lần `200`, và số container đang chạy là **25**.

> Lệnh này chỉ gỡ **container**, không đụng tới dữ liệu. Gateway và web không lưu dữ liệu nên không mất gì. **Tuyệt đối không** dùng `docker compose down -v` hay `docker volume rm`: hai lệnh đó xóa database và bản sao lưu.

### 8.2 Đổi cron cũ sang script mới

🐧 Xem cron hiện tại:

```bash
crontab -l
```

- **Không có** dòng `bizconnect-update` → bỏ qua phần này, sang 7.2 nếu muốn bật tự cập nhật.
- **Có** dòng `bizconnect-update` → làm tiếp:

```bash
crontab -l > ~/crontab.before-bluegreen              # 1. lưu bản cũ phòng khi cần
crontab -l | grep -v bizconnect-update | crontab -   # 2. bỏ dòng cũ
rm -f /usr/local/bin/bizconnect-update               # 3. xóa script cũ (nếu báo Permission denied: thêm sudo ở đầu)
crontab -l                                           # 4. kiểm tra: không còn bizconnect-update
```

Sau đó chạy tay một lần theo [7.4](#74-chạy-cập-nhật-bằng-tay), thấy `update complete` rồi mới bật cron mới theo [7.2](#72-bật-tự-cập-nhật).

> Script cũ `bizconnect-update` chạy `docker compose up -d` trần. Nhờ phiên bản của từng slot đã được ghim, lệnh đó **không** làm hỏng slot đang phục vụ, nhưng các service backend vẫn bị tắt-bật mỗi khi có bản mới. Vì vậy nên đổi hẳn sang script mới.

---

## 9. Gặp sự cố thì làm gì

Nguyên tắc chung: **đọc log trước, sửa sau**. Không xóa volume, không chạy `down -v`.

| Hiện tượng | Kiểm tra | Cách xử lý |
|---|---|---|
| Một container `unhealthy` quá 5 phút | `docker compose logs --tail 100 <tên>` | Autoheal đã thử khởi động lại. Đọc dòng `error`/`fail` trong log. Thử tay: `docker compose restart <tên>` |
| **Nhiều** container cùng `unhealthy` | `docker compose ps postgres` | Thường do `postgres`. Xem `docker compose logs --tail 100 postgres`; kiểm tra ổ đĩa `df -h /` |
| Một container `Exited (1)` hoặc `Restarting` liên tục | `docker compose logs --tail 100 <tên>` | Sửa theo lỗi trong log, rồi `docker compose up -d <tên>` |
| Web báo lỗi 502/504, `curl` không ra `200` | `docker compose ps traefik gateway-blue gateway-green web-blue web-green` | Slot đang phục vụ lỗi mà slot kia khỏe (và khác phiên bản): rollback theo [5.4](#54-quay-về-bản-trước-rollback) |
| `deploy.sh status` báo `cannot read active ... slot` | `docker compose ps traefik-routes-init` | Chạy `docker compose up -d traefik-routes-init traefik` để tạo lại file định tuyến (giữ nguyên slot đã chọn) |
| Log cập nhật báo `idle slot never became healthy` | `docker compose logs --tail 100 gateway-green` (slot dự phòng) | Bản mới hỏng; khách **vẫn dùng bản cũ**. Báo nhóm phát triển sửa code |
| Log cập nhật báo `ERROR: git pull failed` | `git status` | Có file bị sửa tay trên VPS. Cấu hình riêng chỉ được để trong `.env`. Trả file về bản gốc: `git restore <tên file>` |
| `docker compose pull` báo `denied` / `unauthorized` | `docker login ghcr.io` | Token GHCR hết hạn: tạo token mới theo Bước 19–20 của [TRIEN-KHAI-PRODUCTION.md](TRIEN-KHAI-PRODUCTION.md) |
| Tải image đứng im rất lâu (ví dụ `grafana/grafana` ở dòng `Pulling` hàng chục phút) | Nhìn số giây sau chữ `Pulling` có tăng mãi không | Kết nối tới Docker Hub bị đứng. Script tự dừng sau 10 phút. Khi chạy tay có thể nhấn `Ctrl+C` (an toàn, chưa container nào bị đụng), đợi 15–30 phút rồi chạy lại. Không cần khởi động lại Docker |
| Không có bản sao lưu mới | [6.2](#62-các-bản-sao-lưu-đang-có), [6.3](#63-lần-sao-lưu-tự-động-có-thành-công-không) | Container `database-backup` có `healthy` không? Chạy tay theo 6.4 và đọc thông báo |
| Ổ đĩa đầy (`Use%` trên 85%) | `docker system df`, `df -h /` | `docker image prune -f` (xóa image không dùng; an toàn). **Không** xóa volume |
| RAM gần hết (`free -h`: available dưới 300 MB) | `docker stats --no-stream` | Tìm container ăn RAM bất thường, `docker compose restart <tên>` |

### Giới hạn số lượt gọi

Mỗi địa chỉ mạng được đếm riêng, nên một người gọi quá nhiều không làm người khác bị chặn. Khi bị chặn, API trả `429`, mã `RATE_LIMITED` và header `Retry-After` (số giây cần chờ).

| Nơi giới hạn | Áp dụng cho | Mức mặc định | Cấu hình |
|---|---|---|---|
| Gateway | Mọi API, trừ webhook PayOS | 600 lượt / 10 giây | `RateLimiting:PermitLimit`, `RateLimiting:WindowSeconds` |
| IAM | Đăng nhập | 60 lượt / phút | `AuthenticationRateLimit:LoginPermitLimit` |
| IAM | Làm mới phiên (F5) | 300 lượt / phút | `AuthenticationRateLimit:RefreshPermitLimit` |
| IAM | Mã xác thực 2 lớp | 10 lượt / phút | `MfaRateLimit:PermitLimit` |
| IAM | Đăng ký, xác minh email, quên mật khẩu | 20 lượt / phút | `AuthRateLimit:PermitLimit` |

- Gateway biết địa chỉ thật của người dùng từ Cloudflare (`CF-Connecting-IP`), và chỉ tin header này khi kết nối đến từ dải địa chỉ của Cloudflare (`Cloudflare:Networks`, theo <https://www.cloudflare.com/ips/>) hoặc từ Cloudflare Tunnel trên chính VPS (`BIZCONNECT_HTTP_PORT=127.0.0.1:80`).
- Không nhận ra được người gọi thì Gateway **không** giới hạn, để không chặn nhầm tất cả mọi người.
- Kiểm tra nhanh: mở **Tài khoản → Phiên & thiết bị** trên web, địa chỉ IP phải là địa chỉ mạng của bạn, không phải `172.x.x.x`.

### Khi nào cần báo nhóm phát triển

- Bản mới liên tục không khỏe (`idle slot never became healthy` lặp lại nhiều lần);
- một service `Restarting` liên tục, log có lỗi trong code (ví dụ `Unhandled exception`);
- sao lưu thất bại 2 đêm liền;
- khôi phục thử ([6.6](#66-khôi-phục-thử-nên-làm-mỗi-tháng-một-lần)) thất bại.

Gửi kèm: lệnh đã chạy, 50 dòng log liên quan, và kết quả `docker compose ps -a`. **Không** gửi nội dung file `.env`, `server.conf`, token hay mật khẩu.

---

## 10. Bảng lệnh tóm tắt

Chạy trong `~/SEP490_GFA26SE027_FA26SE021_BE` (xem [mục 0](#0-chuẩn-bị-mỗi-lần-ssh-vào)).

| Việc | Lệnh |
|---|---|
| Kiểm tra nhanh mỗi ngày | Khối lệnh ở [mục 1](#1-kiểm-tra-nhanh-mỗi-ngày-1-phút) |
| Danh sách container | `docker compose ps -a` |
| Đếm container đang chạy (đúng: 25) | `docker compose ps --status running -q \| wc -l` |
| Log một container | `docker compose logs --tail 100 <tên>` |
| RAM/CPU | `docker stats --no-stream` |
| Autoheal đã khởi động lại những gì | `docker compose logs autoheal \| grep -i restarting` |
| Slot blue-green đang phục vụ | `bash deploy/deploy.sh status` |
| Lịch sử chuyển slot | Hai lệnh ở [5.3](#53-xem-lịch-sử-các-lần-chuyển-slot) (tìm file log rồi lọc) |
| Quay về bản trước | Tắt cron, rồi `bash deploy/deploy.sh rollback gateway` (hoặc `web`) — xem [5.4](#54-quay-về-bản-trước-rollback) |
| Cập nhật ngay | `bash deploy/deploy.sh update` |
| Lịch sao lưu | `docker compose exec database-backup cat /etc/cron.d/bizconnect-backup` |
| Danh sách bản sao lưu | `docker compose exec database-backup ls -lht /backups/iam_db/` |
| Kết quả sao lưu tự động | `docker compose logs --timestamps database-backup \| tail -20` |
| Sao lưu ngay | `docker compose exec database-backup python3 /opt/backup/backup.py dump-all --config /run/bizconnect-backup/config.json` |
| Cron đang bật | `crontab -l` |
| Chạy toàn bộ bài k6 (bản nhỏ) | `bash tests/loadtests/run-all.sh <tên-miền-con>` — xem [tests/loadtests/README.md](../../tests/loadtests/README.md) |

**Lịch nên làm:**
- **Mỗi ngày:** [mục 1](#1-kiểm-tra-nhanh-mỗi-ngày-1-phút).
- **Mỗi tuần:** chép bản sao lưu ra ngoài ([6.5](#65-chép-bản-sao-lưu-ra-khỏi-vps)); xem autoheal đã khởi động lại gì ([mục 4](#4-tự-khởi-động-lại-container-bị-treo-autoheal)).
- **Mỗi tháng:** khôi phục thử ([6.6](#66-khôi-phục-thử-nên-làm-mỗi-tháng-một-lần)).

Tài liệu liên quan: [TRIEN-KHAI-PRODUCTION.md](TRIEN-KHAI-PRODUCTION.md) (cài đặt từ đầu), [deploy/backup/RUNBOOK.md](../../deploy/backup/RUNBOOK.md) (sao lưu và khôi phục chi tiết), [deploy/traefik/README.md](../../deploy/traefik/README.md) (blue-green chi tiết).
