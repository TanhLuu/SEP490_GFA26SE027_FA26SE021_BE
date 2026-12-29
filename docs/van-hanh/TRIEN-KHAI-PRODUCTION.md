# Triển khai BizConnect theo hướng production: từng bước

Tài liệu đưa BizConnect lên một VPS Ubuntu theo cách vận hành thật, viết cho người **chưa từng quản trị server**. Làm **lần lượt từ Bước 1 đến Bước 39**, không bỏ bước. Xong mỗi bước, so với dòng **✅ Kết quả đúng** rồi mới làm tiếp.

Làm xong, hệ thống đạt được:
- **Đăng nhập:** chỉ vào được server bằng khóa SSH; root và mật khẩu bị tắt.
- **Mạng:** không mở cổng web nào ra Internet; người dùng đi qua Cloudflare Tunnel.
- **GitHub:** server chỉ có quyền **đọc**.
- **Backup:** tự động mỗi ngày, có bản sao ngoài server, có diễn tập khôi phục.
- **Giám sát:** web ngừng là có email báo.

> **Ký hiệu nơi làm:**
> - 🖥️ **Windows**: PowerShell trên máy bạn.
> - 🐧 **VPS**: cửa sổ đang SSH vào server.
> - 🌐 **Web**: trình duyệt (GitHub, Cloudflare).
>
> **Chữ trong `<...>`**: thay bằng giá trị của bạn, xóa cả dấu `<` `>`. Ví dụ `ssh deploy@<IP_VPS>` thành `ssh deploy@103.1.2.3`.
>
> **Dán lệnh vào cửa sổ VPS:** chuột phải hoặc `Ctrl+Shift+V`. Dán cả khối lệnh một lần được.
>
> **Ô nhập mật khẩu không hiện gì khi gõ**: đó là bình thường, cứ gõ rồi nhấn Enter.

---

## Danh sách việc

| Giai đoạn | Bước | Nội dung |
|---|---|---|
| A. Chuẩn bị | 1 | Ghi lại thông tin cần dùng |
| B. Đăng nhập bằng khóa | 2–4 | Tạo khóa SSH, đưa lên VPS, kiểm tra |
| C. Khóa chặt VPS | 5–12 | Cập nhật, swap, user riêng, tắt root, tường lửa, chặn dò mật khẩu |
| D. Docker | 13–15 | Cài Docker, giới hạn log |
| E. GitHub chỉ đọc | 16–20 | Deploy key, token đọc image |
| F. Code và cấu hình | 21–22 | Lấy code, file `.env` |
| G. Cloudflare Tunnel | 23–27 | Tạo tunnel, chuyển tên miền sang tunnel, HTTPS |
| H. Chạy hệ thống | 28–31 | Dừng bản cũ (nếu có), khởi động, kiểm tra |
| I. Backup | 32–37 | Script backup, lịch tự động, diễn tập khôi phục, chép sang Google Drive |
| J. Giám sát | 38–39 | Cảnh báo qua email, Grafana |
| Vận hành | — | [Cập nhật phiên bản](#cập-nhật-phiên-bản-mới), [kiểm tra hằng tuần](#kiểm-tra-hằng-tuần), [xử lý sự cố](#xử-lý-sự-cố), [giới hạn còn lại](#giới-hạn-còn-lại). Theo dõi hằng ngày chi tiết: [THEO-DOI-VPS.md](THEO-DOI-VPS.md) |

---

# A. Chuẩn bị

## Bước 1. Ghi lại thông tin cần dùng

**Làm ở:** giấy hoặc file ghi chú riêng. **Không** đưa file này lên Git hay vào chat.

| Thông tin | Lấy ở đâu | Của bạn |
|---|---|---|
| `<IP_VPS>` | Email của nhà cung cấp VPS | |
| Mật khẩu root của VPS | Email của nhà cung cấp VPS (chỉ dùng ở Bước 3) | |
| `<domain>` | Tên miền đã thêm vào Cloudflare, trạng thái **Active** | ví dụ `bizsep490.xyz` |
| `<owner>` | Phần đứng trước tên repo trong link GitHub: `github.com/<owner>/SEP490_GFA26SE027_FA26SE021_BE` | |
| `<github-user>` | Tên đăng nhập GitHub của bạn | |

Kiểm tra thêm:
- VPS chạy **Ubuntu 22.04 hoặc 24.04**, tối thiểu 4 vCPU, 8 GB RAM, 40 GB ổ trống.
- Tài khoản GitHub của bạn có quyền **Admin** trên repo BE (thấy tab **Settings** trong repo).
- Trên GitHub, tab **Packages** đã có đủ image: 10 image `bizconnect-*` của service, `bizconnect-web` và `bizconnect-demo-data`. Nếu chưa có, làm theo [CAI-DAT-KHONG-CO-BUNDLE.md](../cai-dat/CAI-DAT-KHONG-CO-BUNDLE.md) trước.

> **VPS đang chạy bản demo theo cách cũ** (repo ở `/root/...`): vẫn làm từ Bước 2. Web cũ tiếp tục chạy cho tới Bước 28. Dữ liệu nằm trong Docker volume nên **không mất**.

---

# B. Đăng nhập bằng khóa SSH

Khóa SSH gồm 2 nửa:
- **khóa riêng** nằm trên máy bạn;
- **khóa công khai** đặt trên VPS.

Chỉ máy có khóa riêng mới vào được VPS. Người khác có biết mật khẩu cũng vô ích.

## Bước 2. Tạo khóa SSH

**Làm ở:** 🖥️ Windows. Mở **PowerShell** (bấm Start, gõ `PowerShell`, Enter).

```powershell
ssh-keygen -t ed25519 -C "bizconnect-admin"
```

Lệnh hỏi 3 câu:
1. `Enter file in which to save the key`: nhấn **Enter**.
2. `Enter passphrase`: đặt mật khẩu cho khóa, **ghi nhớ** vì mỗi lần vào VPS đều phải nhập. Nhấn Enter.
3. `Enter same passphrase again`: gõ lại, Enter.

Kiểm tra:

```powershell
dir $env:USERPROFILE\.ssh
```

**✅ Kết quả đúng:** danh sách có `id_ed25519` và `id_ed25519.pub`.

> Chép thư mục `C:\Users\<tên bạn>\.ssh` ra USB hoặc nơi an toàn. Mất khóa riêng thì không SSH được nữa; khi đó phải vào bằng console web của nhà cung cấp VPS.

## Bước 3. Đưa khóa công khai lên VPS

**Làm ở:** 🖥️ Windows (cùng cửa sổ PowerShell).

```powershell
type $env:USERPROFILE\.ssh\id_ed25519.pub | ssh root@<IP_VPS> "mkdir -p ~/.ssh && chmod 700 ~/.ssh && cat >> ~/.ssh/authorized_keys && chmod 600 ~/.ssh/authorized_keys"
```

- `Are you sure you want to continue connecting (yes/no)?`: gõ `yes`, Enter.
- `root@...'s password:`: nhập **mật khẩu root**. Đây là lần cuối bạn dùng mật khẩu này.

**✅ Kết quả đúng:** lệnh kết thúc, không báo lỗi.

## Bước 4. Kiểm tra đăng nhập bằng khóa

**Làm ở:** 🖥️ Windows.

```powershell
ssh root@<IP_VPS>
```

**✅ Kết quả đúng:**
- máy hỏi `Enter passphrase for key` (mật khẩu khóa ở Bước 2), **không hỏi mật khẩu root**;
- dấu nhắc đổi thành `root@...:~#`.

Bạn đang ở trong VPS. Giữ cửa sổ này cho các bước sau.

---

# C. Khóa chặt VPS

## Bước 5. Cập nhật hệ thống và đặt múi giờ

**Làm ở:** 🐧 VPS (đang là `root`).

```bash
apt update && apt upgrade -y
timedatectl set-timezone Asia/Ho_Chi_Minh
date
```

Nếu hiện màn hình tím hỏi khởi động lại dịch vụ nào, nhấn **Enter** để đồng ý.

**✅ Kết quả đúng:** lệnh `date` in giờ Việt Nam, có chữ `+07`.

## Bước 6. Tạo bộ nhớ swap 4 GB

Swap là phần ổ đĩa dùng tạm khi RAM đầy, giúp server không bị treo.

**Làm ở:** 🐧 VPS.

```bash
fallocate -l 4G /swapfile
chmod 600 /swapfile
mkswap /swapfile
swapon /swapfile
echo '/swapfile none swap sw 0 0' >> /etc/fstab
free -h
```

**✅ Kết quả đúng:** dòng `Swap:` có cột `total` là `4.0Gi`.

**❌ Nếu báo `fallocate failed: Text file busy`:** VPS đã có swap từ trước, bỏ qua bước này.

## Bước 7. Tạo tài khoản quản trị riêng tên `deploy`

Không dùng `root` hằng ngày: một lệnh gõ nhầm bằng root có thể phá cả server.

**Làm ở:** 🐧 VPS.

```bash
adduser deploy
```

- `New password` / `Retype new password`: đặt **mật khẩu cho deploy**, dùng khi chạy lệnh `sudo`. Ghi lại.
- `Full Name`, `Room Number`…: nhấn **Enter** để bỏ qua.
- `Is the information correct? [Y/n]`: gõ `Y`.

```bash
usermod -aG sudo deploy
rsync --archive --chown=deploy:deploy ~/.ssh /home/deploy
```

**✅ Kết quả đúng:** hai lệnh trên không in gì.

## Bước 8. Kiểm tra đăng nhập bằng `deploy`

**Làm ở:** 🖥️ Windows, mở **cửa sổ PowerShell mới**. **Không đóng** cửa sổ root cũ.

```powershell
ssh deploy@<IP_VPS>
```

Vào được rồi thì chạy:

```bash
sudo whoami
```

Nhập mật khẩu của `deploy` (đặt ở Bước 7).

**✅ Kết quả đúng:** in ra `root`.

**❌ Nếu báo `Permission denied (publickey)`:** quay lại cửa sổ root, chạy lại lệnh `rsync` ở Bước 7.

> **Từ đây trở đi, mọi bước 🐧 VPS đều làm trong cửa sổ `deploy`.**

## Bước 9. Tắt đăng nhập root và đăng nhập bằng mật khẩu

> ⚠️ Chỉ làm khi Bước 8 đã thành công. Giữ cả hai cửa sổ SSH đang mở trong lúc làm bước này.

**Làm ở:** 🐧 VPS (`deploy`).

```bash
sudo tee /etc/ssh/sshd_config.d/00-hardening.conf >/dev/null <<'EOF'
PermitRootLogin no
PasswordAuthentication no
KbdInteractiveAuthentication no
EOF
sudo sshd -t && sudo systemctl restart ssh
sudo sshd -T | grep -E '^(permitrootlogin|passwordauthentication)'
```

**✅ Kết quả đúng:**

```
permitrootlogin no
passwordauthentication no
```

Tên file bắt đầu bằng `00-` để được đọc trước file `50-cloud-init.conf` mà nhiều VPS tạo sẵn với nội dung ngược lại. SSH lấy giá trị nó gặp đầu tiên.

## Bước 10. Kiểm tra lại đăng nhập

**Làm ở:** 🖥️ Windows, mở thêm **một cửa sổ PowerShell mới**.

```powershell
ssh root@<IP_VPS>
```

**✅ Kết quả đúng:** bị từ chối, báo `Permission denied (publickey)`.

```powershell
ssh deploy@<IP_VPS>
```

**✅ Kết quả đúng:** vào được bình thường.

**❌ Nếu `deploy` không vào được:** dùng cửa sổ root vẫn đang mở, xóa file vừa tạo bằng `rm /etc/ssh/sshd_config.d/00-hardening.conf && systemctl restart ssh`, rồi làm lại từ Bước 8. Nếu đã lỡ đóng hết cửa sổ, vào bằng **console web** của nhà cung cấp VPS.

Kiểm tra xong thì đóng cửa sổ root cũ bằng lệnh `exit`.

## Bước 11. Bật tường lửa: chỉ mở SSH

VPS **không cần mở cổng web**, vì Cloudflare Tunnel (giai đoạn G) tự kết nối ra ngoài.

**Làm ở:** 🐧 VPS.

```bash
sudo ufw default deny incoming
sudo ufw default allow outgoing
sudo ufw allow OpenSSH
sudo ufw --force enable
sudo ufw status verbose
```

**✅ Kết quả đúng:** `Status: active`, và chỉ có dòng `22/tcp (OpenSSH) ALLOW IN`.

> Nếu VPS đang dùng Tailscale để gọi AI trên laptop, Tailscale vẫn chạy bình thường vì VPS là bên kết nối ra ngoài.

## Bước 12. Chặn dò mật khẩu và tự cài bản vá bảo mật

**Làm ở:** 🐧 VPS.

```bash
sudo apt install -y fail2ban unattended-upgrades
sudo systemctl enable --now fail2ban
echo 'unattended-upgrades unattended-upgrades/enable_auto_updates boolean true' | sudo debconf-set-selections
sudo dpkg-reconfigure -f noninteractive unattended-upgrades
sudo fail2ban-client status sshd
```

**✅ Kết quả đúng:** lệnh cuối in ra `Status for the jail: sshd`.

---

# D. Docker

## Bước 13. Cài Docker

**Làm ở:** 🐧 VPS.

```bash
curl -fsSL https://get.docker.com | sudo sh
sudo usermod -aG docker deploy
```

Nếu VPS đã có Docker từ bản demo cũ, lệnh đầu sẽ cập nhật lên bản mới, không ảnh hưởng gì.

**✅ Kết quả đúng:** dòng cuối không có chữ `ERROR`.

> Thành viên nhóm `docker` có quyền tương đương root. Chỉ thêm người quản trị tin cậy.

## Bước 14. Giới hạn dung lượng log

Không giới hạn thì log sẽ dần làm đầy ổ đĩa.

**Làm ở:** 🐧 VPS.

```bash
sudo tee /etc/docker/daemon.json >/dev/null <<'EOF'
{
  "log-driver": "json-file",
  "log-opts": { "max-size": "10m", "max-file": "3" }
}
EOF
sudo systemctl restart docker
sudo systemctl is-active docker
```

**✅ Kết quả đúng:** in ra `active`.

## Bước 15. Đăng nhập lại và kiểm tra Docker

Quyền nhóm `docker` chỉ có hiệu lực sau khi đăng nhập lại.

**Làm ở:** 🐧 VPS, rồi 🖥️ Windows.

```bash
exit
```

```powershell
ssh deploy@<IP_VPS>
```

```bash
docker version
docker compose version
```

**✅ Kết quả đúng:**
- `docker version` có cả phần `Client` và `Server`, không báo `permission denied`;
- `docker compose version` từ `v2.24` trở lên.

---

# E. GitHub chỉ đọc

Server chỉ cần **đọc**: đọc code để có file compose, đọc image để chạy. Không dùng tài khoản hay token có quyền ghi.

## Bước 16. Tạo deploy key trên VPS

Deploy key là khóa SSH chỉ được **đọc đúng một repo**.

**Làm ở:** 🐧 VPS.

```bash
ssh-keygen -t ed25519 -f ~/.ssh/github_deploy -N "" -C "bizconnect-vps"
cat >> ~/.ssh/config <<'EOF'
Host github.com
  IdentityFile ~/.ssh/github_deploy
  IdentitiesOnly yes
EOF
chmod 600 ~/.ssh/config
cat ~/.ssh/github_deploy.pub
```

**✅ Kết quả đúng:** dòng cuối in ra một dòng bắt đầu bằng `ssh-ed25519` và kết thúc bằng `bizconnect-vps`. Bôi đen **cả dòng** đó để sao chép.

## Bước 17. Thêm deploy key vào GitHub

**Làm ở:** 🌐 GitHub, mở repo BE.

1. Bấm **Settings**, ở menu trái chọn **Deploy keys**, rồi bấm **Add deploy key**.
2. **Title**: `bizconnect-vps`.
3. **Key**: dán dòng vừa sao chép.
4. **Allow write access**: **để trống, không tick**.
5. Bấm **Add key**.

**✅ Kết quả đúng:** danh sách có `bizconnect-vps`, kèm chữ **Read-only**.

## Bước 18. Kiểm tra deploy key

**Làm ở:** 🐧 VPS.

```bash
ssh -T git@github.com
```

Lần đầu máy hỏi `Are you sure you want to continue connecting`: gõ `yes`.

**✅ Kết quả đúng:** `Hi <owner>/SEP490_GFA26SE027_FA26SE021_BE! You've successfully authenticated, but GitHub does not provide shell access.`

## Bước 19. Tạo token chỉ đọc image

**Làm ở:** 🌐 GitHub.

1. Bấm ảnh đại diện (góc phải trên) → **Settings**.
2. Ở cuối menu trái: **Developer settings** → **Personal access tokens** → **Tokens (classic)** → **Generate new token** → **Generate new token (classic)**.
3. **Note**: `bizconnect-vps-ghcr`.
4. **Expiration**: `90 days`. Ghi lịch nhắc tạo token mới trước ngày hết hạn.
5. **Select scopes**: chỉ tick **`read:packages`**, không tick gì khác.
6. Bấm **Generate token** và **sao chép token ngay**. Rời trang là không xem lại được nữa.

## Bước 20. Đăng nhập GHCR trên VPS

**Làm ở:** 🐧 VPS.

```bash
docker login ghcr.io -u <github-user>
```

`Password:`: dán token vừa sao chép rồi Enter. Màn hình không hiện gì là bình thường.

**✅ Kết quả đúng:** `Login Succeeded`.

> Token không dán vào chat, không ghi vào file nào trong repo.

---

# F. Code và cấu hình

## Bước 21. Lấy code

**Làm ở:** 🐧 VPS.

```bash
cd ~
git clone git@github.com:<owner>/SEP490_GFA26SE027_FA26SE021_BE.git
cd SEP490_GFA26SE027_FA26SE021_BE
git log --oneline -1
```

**✅ Kết quả đúng:** `git log` in ra commit mới nhất của nhánh `main`.

## Bước 22. Tạo file cấu hình riêng `.env`

`.env` chứa cấu hình **riêng của server này**:
- Git bỏ qua file này nên `git pull` không ghi đè.
- Giá trị trong `.env` được ưu tiên hơn `deploy/server.conf`.

**Làm ở:** 🐧 VPS. Thay `<domain>` ở cả hai dòng:

```bash
cat > .env <<'EOF'
BIZCONNECT_DOMAIN=<domain>
BIZCONNECT_PUBLIC_URL=https://<domain>
# Traefik chỉ nghe trong máy; Cloudflare Tunnel đi vào qua 127.0.0.1
BIZCONNECT_HTTP_PORT=127.0.0.1:80
EOF
chmod 600 .env
cat .env
docker compose config | grep -B1 'target: 8080'
```

**✅ Kết quả đúng:**
- `cat .env` hiện đúng tên miền của bạn, không còn chữ `<domain>`;
- lệnh cuối in ra:

```
        host_ip: 127.0.0.1
        target: 8080
```

Dòng `127.0.0.1` rất quan trọng: **Docker mở cổng bỏ qua tường lửa ufw**. Không giới hạn về `127.0.0.1` thì cổng 80 vẫn lộ ra Internet dù Bước 11 đã chặn.

> Không sửa file nào khác của repo trên server. Mọi cấu hình riêng để trong `.env`.

---

# G. Cloudflare Tunnel

Tunnel là một container trên VPS **chủ động kết nối ra** Cloudflare. Người dùng vào `https://<domain>`, Cloudflare chuyển request qua tunnel về VPS. Không ai gọi thẳng được vào IP của VPS.

## Bước 23. Tạo tunnel và lấy token

**Làm ở:** 🌐 Cloudflare (dash.cloudflare.com).

1. Ở menu trái chọn **Zero Trust**. Lần đầu vào, Cloudflare yêu cầu đặt tên team (gõ tên bất kỳ) và chọn gói **Free**. Gói Free có thể đòi thêm thẻ thanh toán nhưng không trừ tiền.
2. Vào **Networks** → **Tunnels** → **Create a tunnel**.
3. Chọn **Cloudflared** → **Next**. Đặt tên `bizconnect` → **Save tunnel**.
4. Ở màn hình **Install and run connectors**, chọn **Docker**.
5. Cloudflare hiện một lệnh dạng `docker run cloudflare/cloudflared:latest tunnel --no-autoupdate run --token eyJh...`. **Chỉ sao chép phần token**, tức chuỗi dài bắt đầu bằng `eyJ`. **Không** chạy nguyên lệnh đó.

Giữ nguyên trang Cloudflare này, chưa bấm Next.

## Bước 24. Lưu token và chạy tunnel trên VPS

Token được cất trong một file chỉ `deploy` đọc được, để không lộ trong lịch sử lệnh.

**Làm ở:** 🐧 VPS.

```bash
mkdir -p ~/.config/cloudflared
read -rsp 'Dán token tunnel rồi Enter: ' TOKEN; echo
```

Dán token rồi Enter (không hiện gì là bình thường). Chạy tiếp:

```bash
printf 'TUNNEL_TOKEN=%s\n' "$TOKEN" > ~/.config/cloudflared/tunnel.env
unset TOKEN
chmod 600 ~/.config/cloudflared/tunnel.env
docker run -d --name cloudflared --restart unless-stopped --network host \
  --env-file ~/.config/cloudflared/tunnel.env \
  cloudflare/cloudflared:latest tunnel --no-autoupdate run
sleep 10
docker logs cloudflared 2>&1 | grep -i "registered tunnel connection"
```

**✅ Kết quả đúng:**
- trên VPS: vài dòng `Registered tunnel connection`;
- 🌐 trên trang Cloudflare: mục **Connectors** chuyển sang **Connected** hoặc **Healthy**.

**❌ Nếu không có dòng nào:** xem lỗi bằng `docker logs cloudflared`. Lỗi thường gặp nhất là dán sai token: chạy `docker rm -f cloudflared` rồi làm lại bước này.

## Bước 25. Xóa bản ghi DNS cũ trỏ thẳng vào IP

> Từ lúc xóa đến khi xong Bước 26, web sẽ tạm ngừng khoảng 2–5 phút. Làm liền hai bước.

**Làm ở:** 🌐 Cloudflare. Mở **tab mới**, chọn tên miền → **DNS** → **Records**.

Xóa (bấm **Edit** → **Delete**) các bản ghi:
- loại `A`, tên `<domain>` (hoặc `@`), đang trỏ về `<IP_VPS>`;
- loại `A`, tên `*`, đang trỏ về `<IP_VPS>`.

**✅ Kết quả đúng:** không còn bản ghi nào trỏ về `<IP_VPS>`.

## Bước 26. Trỏ tên miền vào tunnel

**Làm ở:** 🌐 Cloudflare, quay lại tab tunnel ở Bước 23 và bấm **Next**. Màn hình tiếp theo có thể mang tên *Route traffic*, *Public Hostnames* hoặc *Published application routes*.

Thêm **route thứ nhất**, cho tên miền chính:

| Ô | Nhập |
|---|---|
| Subdomain | *(để trống)* |
| Domain | `<domain>` |
| Path | *(để trống)* |
| Service Type | `HTTP` |
| URL | `localhost:80` |

Bấm **Save**. Sau đó vào tunnel `bizconnect`, chọn **Add a public hostname** (hoặc **Add route**) và thêm **route thứ hai**, cho portal riêng của từng hiệp hội:

| Ô | Nhập |
|---|---|
| Subdomain | `*` |
| Domain | `<domain>` |
| Service Type | `HTTP` |
| URL | `localhost:80` |

**❌ Nếu Cloudflare báo lỗi DNS khi lưu route `*`:**
- Lưu route mà không tạo DNS (nếu Cloudflare cho chọn), rồi sao chép **Tunnel ID** ở trang tunnel.
- Vào **DNS** → **Records** → **Add record**:
  - **Type**: `CNAME`
  - **Name**: `*`
  - **Target**: `<Tunnel ID>.cfargotunnel.com`
  - **Proxy status**: bật (đám mây màu cam)
- Bấm **Save**.

**✅ Kết quả đúng:**
- 🌐 trong **DNS → Records** có 2 bản ghi `CNAME` (tên miền chính và `*`), cả hai trỏ tới `....cfargotunnel.com`, đám mây màu cam;
- 🖥️ mở `https://<domain>` thấy trang web (bản cũ vẫn đang chạy).

## Bước 27. Thiết lập HTTPS

**Làm ở:** 🌐 Cloudflare, chọn tên miền.

1. **SSL/TLS** → **Overview** → chọn **Full**.
2. **SSL/TLS** → **Edge Certificates**:
   - bật **Always Use HTTPS**;
   - **Minimum TLS Version** chọn **TLS 1.2**.

**✅ Kết quả đúng:** gõ `http://<domain>` (không có `s`) thì trình duyệt tự chuyển sang `https://`.

---

# H. Chạy hệ thống

## Bước 28. Dừng bản demo cũ (chỉ khi VPS đang chạy bản cũ)

Server mới hoàn toàn thì **bỏ qua** bước này.

**Làm ở:** 🐧 VPS (`deploy`).

```bash
sudo bash -c 'cd /root/SEP490_GFA26SE027_FA26SE021_BE && docker compose down'
sudo crontab -l 2>/dev/null | grep -v bizconnect-update | sudo crontab -
sudo rm -f /usr/local/bin/bizconnect-update
```

> **Tuyệt đối không** thêm `-v` vào `docker compose down`, vì `-v` xóa toàn bộ dữ liệu.

**✅ Kết quả đúng:** `docker ps` chỉ còn container `cloudflared`, và `sudo crontab -l` không còn dòng `bizconnect-update`.

## Bước 29. Khởi động hệ thống

**Làm ở:** 🐧 VPS.

```bash
cd ~/SEP490_GFA26SE027_FA26SE021_BE
docker compose up -d
```

Lần đầu Docker tải khoảng 15 image và 2 model AI, mất từ vài phút đến vài chục phút tùy mạng. Server đã chạy bản cũ thì nhanh hơn nhiều vì image đã có sẵn.

**✅ Kết quả đúng:** các dòng cuối hiện `Started`, `Healthy` hoặc `Running`, không có chữ `Error`.

## Bước 30. Kiểm tra hệ thống

**Làm ở:** 🐧 VPS. Đợi 2–3 phút sau Bước 29 rồi chạy:

```bash
docker compose ps -a
```

**✅ Kết quả đúng:**
- `demo-config`, `demo-restore`, `ai-models-init`, `ai-model-catalog-init`, `traefik-routes-init`: **Exited (0)**;
- các service còn lại: **Up … (healthy)** — gồm cả 4 slot `gateway-blue/green`, `web-blue/green` (blue phục vụ, green dự phòng). Nếu còn `starting` thì đợi thêm vài phút rồi chạy lại.

```bash
curl -s -o /dev/null -w '%{http_code}\n' -H 'Host: <domain>' http://127.0.0.1/health/ready
```

**✅ Kết quả đúng:** `200`.

**Làm ở:** 🖥️ Windows.
1. Mở trình duyệt vào `https://<domain>`: trang đăng nhập phải hiện ra.
2. Kiểm tra cổng web của VPS **không** mở ra ngoài:

```powershell
Test-NetConnection <IP_VPS> -Port 80
```

**✅ Kết quả đúng:** `TcpTestSucceeded : False`.

**❌ Nếu một service không `healthy`:** xem phần [Xử lý sự cố](#xử-lý-sự-cố).

## Bước 31. Việc làm ngay sau khi chạy

1. 🌐 Vào `https://<domain>`, đăng nhập SA, **đổi mật khẩu** và kiểm tra **MFA** đã bật (Tài khoản → Bảo mật).
2. 🌐 Trong trang quản trị **PayOS**, đặt webhook `https://<domain>/billing-payment/api/billing/payos/webhook`.
3. 🌐 Repo **FE_MOBILE** → **Settings** → **Secrets and variables** → **Actions** → tab **Variables** → **New repository variable**:
   - **Name**: `API_GATEWAY_URL`
   - **Value**: `https://<domain>`

   Sau đó vào **Actions** → **Mobile CI** → **Run workflow** để build APK mới.

---

# I. Backup

Backup gồm 3 phần:
- **9 database** — container `database-backup` trong Compose **tự làm hằng ngày lúc 02:00** (giờ Việt Nam), lưu vào volume `deploy_database-backups`, giữ 14 ngày. Không phải cài gì thêm.
- **file nghiệp vụ**: logo, giấy tờ, tài liệu AI… — script ở Bước 32 lo phần này;
- **khóa**: thiếu khóa thì không giải mã được dữ liệu cá nhân trong backup — script ở Bước 32 lo phần này.

> **VPS đã làm Bước 32–34 theo bản cũ của tài liệu này** (script tự dump 9 database): làm thêm **Bước 32b** để script không dump database trùng với container.

## Bước 32. Tạo thư mục và script backup

Script này nén các volume file/khóa và chép **cả bản sao lưu database của container** ra thư mục backup, rồi đẩy lên Google Drive (khi đã làm Bước 36).

**Làm ở:** 🐧 VPS. Dán **cả khối** lệnh dưới đây một lần:

```bash
sudo mkdir -p /var/backups/bizconnect
sudo chown deploy:deploy /var/backups/bizconnect
chmod 700 /var/backups/bizconnect

sudo tee /usr/local/bin/bizconnect-backup >/dev/null <<'EOF'
#!/bin/bash
# Backup file/khóa BizConnect + chép bản dump 9 database của container database-backup; giữ 14 ngày.
set -euo pipefail
cd /home/deploy/SEP490_GFA26SE027_FA26SE021_BE
dir=/var/backups/bizconnect/$(date +%F_%H%M)
mkdir -p "$dir"
# 9 database do container database-backup tự dump lúc 02:00; chỉ chép kết quả ra đây.
docker run --rm -v deploy_database-backups:/data:ro -v "$dir:/out" alpine \
  tar -czf /out/database-backups.tar.gz -C /data .
for volume in demo-platform-files demo-company-files demo-community-files demo-b2b-files demo-insights-files demo-push-keys demo-runtime-keys demo-config; do
  docker run --rm -v "deploy_${volume}:/data:ro" -v "$dir:/out" alpine \
    tar -czf "/out/${volume}.tar.gz" -C /data .
done
chmod -R go-rwx "$dir"
# Chép ra ngoài server khi đã cấu hình rclone (Bước 36)
if command -v rclone >/dev/null && rclone listremotes | grep -qx 'gdrive:'; then
  rclone copy "$dir" "gdrive:bizconnect-backup/$(basename "$dir")"
fi
find /var/backups/bizconnect -mindepth 1 -maxdepth 1 -type d -mtime +14 -exec rm -rf {} +
echo "Backup OK: $dir"
EOF
sudo chmod +x /usr/local/bin/bizconnect-backup
ls -l /usr/local/bin/bizconnect-backup
```

**✅ Kết quả đúng:** dòng cuối có `-rwxr-xr-x` và `bizconnect-backup`.

## Bước 32b. Chỉ khi VPS đang dùng script theo bản cũ

Bản cũ của script tự chạy `pg_dump` 9 database — giờ container `database-backup` đã làm việc đó, chạy cả hai là dump trùng hai lần. Chép lại **cả khối** Bước 32 một lần nữa (lệnh `tee` ghi đè script cũ), rồi kiểm tra:

```bash
grep -c pg_dump /usr/local/bin/bizconnect-backup
```

**✅ Kết quả đúng:** in ra `0` (script mới không còn tự chạy pg_dump). Crontab ở Bước 34 giữ nguyên, không phải sửa.

## Bước 33. Kiểm tra container sao lưu database và chạy thử script

**Làm ở:** 🐧 VPS. Trước tiên xem container sao lưu database có chạy không:

```bash
cd ~/SEP490_GFA26SE027_FA26SE021_BE
docker compose ps database-backup
```

**✅ Kết quả đúng:** trạng thái `Up ... (healthy)`.

Chạy sao lưu database ngay một lần (không chờ 02:00) và xem kết quả:

```bash
docker compose exec database-backup python3 /opt/backup/backup.py dump-all --config /run/bizconnect-backup/config.json
docker compose exec database-backup find /backups -name '*.dump'
```

**✅ Kết quả đúng:** dòng thông báo backup thành công và danh sách có **9 file** `.dump` (mỗi database một thư mục).

Rồi chạy thử script backup file/khóa:

```bash
bizconnect-backup
ls -lh /var/backups/bizconnect/*/
```

**✅ Kết quả đúng:**
- dòng `Backup OK: /var/backups/bizconnect/...`;
- danh sách có `database-backups.tar.gz` và **8 file** `demo-*.tar.gz`, file nào cũng lớn hơn 0.

> Backup chứa dữ liệu cá nhân và khóa giải mã, nên phải bảo vệ như mật khẩu. Thư mục đã được đặt quyền chỉ `deploy` đọc được.

## Bước 34. Cho backup chạy tự động lúc 2 giờ sáng

**Làm ở:** 🐧 VPS.

```bash
( crontab -l 2>/dev/null; echo '0 2 * * * /usr/local/bin/bizconnect-backup >> /home/deploy/backup.log 2>&1' ) | crontab -
crontab -l
```

**✅ Kết quả đúng:** có dòng `0 2 * * * /usr/local/bin/bizconnect-backup ...`.

## Bước 35. Diễn tập khôi phục

Backup chưa từng khôi phục thử thì chưa chắc dùng được. Các lệnh dưới:
1. tạo một database **tạm** tên `bizconnect_restore_check`;
2. khôi phục bản `iam_db` mới nhất vào đó;
3. đếm số bảng;
4. xóa database tạm.

Database đang chạy không bị đụng tới. **Lặp lại bước này mỗi tháng một lần.**

**Làm ở:** 🐧 VPS. Chạy lần lượt từng lệnh:

```bash
cd ~/SEP490_GFA26SE027_FA26SE021_BE
docker compose exec postgres bash /run/demo-config/run sh -c 'createdb -U "$POSTGRES_USER" bizconnect_restore_check'
latest=$(docker compose exec database-backup sh -c "ls -t /backups/iam_db/*.dump | head -1" | tr -d '\r')
docker compose exec database-backup python3 /opt/backup/backup.py restore --config /run/bizconnect-backup/config.json --archive "$latest" --target-database bizconnect_restore_check --confirm-target bizconnect_restore_check --apply
docker compose exec postgres bash /run/demo-config/run sh -c 'psql -U "$POSTGRES_USER" -d bizconnect_restore_check -Atc "select count(*) from pg_stat_user_tables"'
docker compose exec postgres bash /run/demo-config/run sh -c 'dropdb -U "$POSTGRES_USER" bizconnect_restore_check'
```

**✅ Kết quả đúng:** lệnh restore in `Đã restore vào đúng DB tạm được chỉ định.`, lệnh đếm in một số lớn hơn 0, không có chữ `error`.

> Script restore chỉ chấp nhận database tạm trống tên `bizconnect_restore_...`; nó không bao giờ ghi vào database đang chạy. Chi tiết xem [deploy/backup/RUNBOOK.md](../../deploy/backup/RUNBOOK.md).

## Bước 36. Kết nối Google Drive để chép backup ra ngoài

Backup chỉ nằm trên VPS thì mất VPS là mất luôn backup.

**Làm ở:** 🐧 VPS.

```bash
sudo apt install -y rclone
rclone config
```

Trả lời lần lượt:

| rclone hỏi | Bạn nhập |
|---|---|
| `n/s/q>` | `n` |
| `name>` | `gdrive` |
| `Storage>` | `drive` |
| `client_id>` | Enter |
| `client_secret>` | Enter |
| `scope>` | `3` (rclone chỉ thấy các file do chính nó tạo) |
| `service_account_file>` | Enter |
| `Edit advanced config? y/n>` | `n` |
| `Use web browser to automatically authenticate rclone with remote? y/n>` | `n` |

rclone in ra một dòng dạng `rclone authorize "drive" "eyJ..."`. **Sao chép cả dòng.**

**Làm ở:** 🖥️ Windows.
1. Tải rclone bản Windows tại https://rclone.org/downloads/ và giải nén.
2. Mở thư mục vừa giải nén. Bấm vào thanh địa chỉ, gõ `powershell`, Enter.
3. Trong cửa sổ PowerShell vừa mở, gõ `.\` rồi dán dòng vừa sao chép, ví dụ `.\rclone authorize "drive" "eyJ..."`, Enter.
4. Trình duyệt mở lên: đăng nhập tài khoản Google dùng để chứa backup, bấm **Allow**.
5. PowerShell in ra một đoạn nằm giữa `Paste the following into your remote machine --->` và `<---End paste`. Sao chép đoạn đó.

**Làm ở:** 🐧 VPS. Dán đoạn đó vào ô `config_token>`, rồi trả lời tiếp:

| rclone hỏi | Bạn nhập |
|---|---|
| `Configure this as a Shared Drive (Team Drive)? y/n>` | `n` |
| `Keep this "gdrive" remote? y/e/d>` | `y` |
| `e/n/d/r/c/s/q>` | `q` |

**✅ Kết quả đúng:** `rclone listremotes` in ra `gdrive:`.

## Bước 37. Kiểm tra chép backup lên Google Drive

Script ở Bước 32 tự chép lên Google Drive khi thấy cấu hình `gdrive`, nên không phải sửa gì.

**Làm ở:** 🐧 VPS.

```bash
rclone mkdir gdrive:bizconnect-backup
bizconnect-backup
rclone ls gdrive:bizconnect-backup | head
```

**✅ Kết quả đúng:**
- `rclone ls` liệt kê các file `.dump` và `.tar.gz`;
- 🌐 trên Google Drive có thư mục `bizconnect-backup`.

> Google Drive cá nhân đủ cho đồ án. Hệ thống thật nên dùng kho lưu trữ riêng (S3, Backblaze B2…) và mã hóa backup trước khi gửi đi (rclone `crypt`).

---

# J. Giám sát

## Bước 38. Nhận email khi web ngừng hoạt động

**Làm ở:** 🌐 https://uptimerobot.com, đăng ký tài khoản miễn phí.

1. Bấm **New monitor** (hoặc **Add New Monitor**).
2. **Monitor Type**: `HTTP(s)`.
3. **URL**: `https://<domain>/health/ready`.
4. **Monitoring Interval**: `5 minutes`.
5. Chọn email nhận cảnh báo → **Create Monitor**.

**✅ Kết quả đúng:** monitor hiện **Up**, màu xanh. Khi web hoặc API ngừng, bạn nhận email trong vòng vài phút.

## Bước 39. Xem biểu đồ Grafana (tùy chọn)

Grafana chỉ nghe bên trong VPS. Muốn xem thì mở một đường hầm SSH từ máy bạn.

**Làm ở:** 🐧 VPS, lấy mật khẩu (tên đăng nhập là `admin`):

```bash
cd ~/SEP490_GFA26SE027_FA26SE021_BE
docker compose exec grafana cat /var/lib/grafana/.secrets/admin-password; echo
```

**Làm ở:** 🖥️ Windows, mở cửa sổ PowerShell mới:

```powershell
ssh -L 3000:127.0.0.1:3000 deploy@<IP_VPS>
```

Giữ cửa sổ này mở, rồi mở trình duyệt vào http://localhost:3000 và đăng nhập `admin` cùng mật khẩu vừa lấy.

**✅ Kết quả đúng:** vào được Grafana và thấy các dashboard.

---

# Vận hành hằng ngày

## Cập nhật phiên bản mới

Production **không tự động cập nhật**. Chỉ cập nhật khi:
- bản mới đã được merge lên `main`;
- tab **Actions** của cả repo BE và FE_WEB đều xanh — gồm cả workflow **Backup Image** nếu lần merge đó có sửa `deploy/backup/`; chưa xanh mà `docker compose pull` sẽ báo thiếu image `bizconnect-backup`.

**Làm ở:** 🐧 VPS.

```bash
cd ~/SEP490_GFA26SE027_FA26SE021_BE
bizconnect-backup                        # 1. backup trước khi cập nhật
git pull --ff-only origin main           # lấy script mới trước lần chạy đầu tiên
./deploy/deploy.sh update                # 2. cập nhật toàn bộ (blue-green cho gateway + web)
docker compose ps -a                     # 3. kiểm tra các service healthy
curl -s -o /dev/null -w '%{http_code}\n' -H 'Host: <domain>' http://127.0.0.1/health/ready   # 200
```

`deploy.sh update` tự làm: `git pull` → ghim digest thực tế của hai slot đang chạy trước khi tải image → cập nhật backend (tạo lại, có thể gián đoạn) → với **gateway** và **web**: bật bản mới ở slot đang nghỉ, chờ healthy, chuyển traffic, **giữ bản cũ chạy** làm đường quay lại. Slot đang phục vụ không bị tạo lại trong bước cập nhật backend. Blue-green không bảo đảm API hoạt động liên tục khi các backend hoặc database đang khởi động lại.

Lệnh quản lý slot:

```bash
./deploy/deploy.sh status                # slot đang phục vụ + image ghim của từng slot
./deploy/deploy.sh rollback gateway      # quay về bản gateway trước đó (tức thì)
./deploy/deploy.sh rollback web          # quay về bản web trước đó (tức thì)
```

Xong thì mở web, thử đăng nhập và vài chức năng chính. Nếu bản mới lỗi, tạm gỡ dòng cron cập nhật bằng `crontab -e`, rollback bằng lệnh trên rồi xem log theo bảng dưới; nếu không tạm dừng cron, lần chạy sau sẽ cập nhật lại bản mới. Rollback chỉ đổi gateway/web, không hoàn tác backend hay migration dữ liệu. Khi phải khôi phục dữ liệu từ backup thì làm theo [deploy/backup/RUNBOOK.md](../../deploy/backup/RUNBOOK.md).

> **Lần cập nhật đầu tiên sau khi repo có blue-green**: cấu trúc container thay đổi (gateway/web tách thành gateway-blue/green, web-blue/green) nên có thể gián đoạn. Sao lưu trước, giữ nguyên `.env`, project Compose và các volume hiện có; không chạy `down -v`. Lần đầu hai slot có thể cùng một phiên bản, nên chưa có bản cũ riêng để rollback.

**VPS đang dùng cron `bizconnect-update` cũ** (bản demo): đổi sang script mới, làm từng lệnh:

```bash
crontab -e                                              # 1. chỉ gỡ dòng gọi bizconnect-update cũ
cd ~/SEP490_GFA26SE027_FA26SE021_BE                       # 2. đúng repo đang chạy, không clone sang project khác
git pull --ff-only origin main                          # 3. lấy deploy.sh
./deploy/deploy.sh update                               # 4. cập nhật và kiểm tra thủ công trước
./deploy/deploy.sh status
crontab -e                                              # 5. thêm đúng một dòng cập nhật, nếu muốn tự động
# Ví dụ cho user deploy; thay đường dẫn theo `pwd` trên VPS:
# */10 * * * * /home/deploy/SEP490_GFA26SE027_FA26SE021_BE/deploy/deploy.sh update >> /home/deploy/bizconnect-update.log 2>&1
crontab -l                                              # kiểm tra cron của đúng user; cron root: sudo crontab -l
```

## Kiểm tra hằng tuần

**Làm ở:** 🐧 VPS.

```bash
df -h /                           # ổ đĩa: cột Use% nên dưới 80%
free -h                           # RAM và swap
docker system df                  # dung lượng image và volume
tail -5 ~/backup.log              # backup gần nhất phải có "Backup OK"
sudo fail2ban-client status sshd  # số IP đã bị chặn vì dò mật khẩu
```

Mỗi tháng: làm lại **Bước 35** (diễn tập khôi phục). Mỗi 90 ngày: tạo token mới theo **Bước 19–20**.

## Xử lý sự cố

| Hiện tượng | Kiểm tra | Cách xử lý |
|---|---|---|
| Trang báo lỗi Cloudflare **1033** hoặc **502** | `docker ps --filter name=cloudflared`, `docker logs --tail 50 cloudflared` | `docker restart cloudflared`. Nếu token sai thì làm lại Bước 23–24 |
| Trang báo **404 page not found** | `cat .env`: tên miền khác tên miền đang truy cập | Sửa `.env`, chạy `docker compose up -d` |
| Một service không `healthy` | `docker compose logs --tail 100 <tên-service>` | Sửa theo lỗi trong log, rồi `docker compose restart <tên-service>` |
| `docker compose pull` báo `denied` hoặc `unauthorized` | Token GHCR hết hạn | Làm lại Bước 19–20 |
| `git pull` báo `Permission denied (publickey)` | Deploy key bị xóa trên GitHub | Làm lại Bước 17 |
| `git pull` báo có thay đổi cục bộ | `git status` | `git restore <file>`, chuyển cấu hình riêng sang `.env` |
| Ổ đĩa đầy | `docker system df`, `du -sh /var/backups/bizconnect` | `docker image prune -a -f`; giảm số ngày giữ (`-mtime +14`) trong script backup |
| AI trả lời rất chậm hoặc không trả lời | `docker stats --no-stream`: container `ollama` ăn nhiều CPU | Dùng máy có GPU (xem giới hạn số 6 bên dưới) |
| Không SSH vào được | Đang dùng đúng khóa ở Bước 2? IP có bị fail2ban chặn? | Vào bằng **console web** của nhà cung cấp VPS, chạy `sudo fail2ban-client unban <IP của bạn>` |

Xem log trực tiếp của một service (Ctrl+C để thoát):

```bash
docker compose logs -f --tail 100 gateway
```

## Giới hạn còn lại

Các bước trên đưa phần **hạ tầng** (server, mạng, quyền truy cập, backup, cập nhật, giám sát) về cách làm production. Còn **6 điểm** nằm ở cách đóng gói hệ thống. Muốn dùng cho dữ liệu thật thì phải xử lý chúng, và phần lớn cần sửa code:

| # | Giới hạn | Vì sao chưa đạt | Hướng xử lý |
|---|---|---|---|
| 1 | Bí mật nằm trong image `bizconnect-demo-data` | Ai có quyền đọc package là đọc được toàn bộ khóa | Đưa cấu hình ra file trên server (`/etc/bizconnect`, quyền 600) hoặc secret manager (Vault, Infisical, Doppler); image chỉ còn code |
| 2 | Production dùng chung bộ khóa với máy phát triển | Khóa được sinh trên máy dev rồi xuất sang server | Sinh bộ khóa mới riêng cho production (xem [CAI-DAT-KHONG-CO-BUNDLE.md](../cai-dat/CAI-DAT-KHONG-CO-BUNDLE.md)), và sinh ngay trên server |
| 3 | Service chạy cấu hình môi trường `Development` | Bundle được xuất từ cấu hình phát triển | Chuẩn bị cấu hình `Production` cho từng service và kiểm thử lại |
| 4 | Dữ liệu khởi tạo từ snapshot demo, gồm tài khoản demo dùng chung mật khẩu | Snapshot phục vụ demo | Production bắt đầu từ database trống: chỉ migration và tạo SA |
| 5 | Chưa quay lại được phiên bản cũ theo tag | Image BE và Web dùng chung biến `BIZCONNECT_IMAGE_TAG`, nhưng tag `sha-<commit>` của hai repo khác nhau | Tách biến tag cho Web, gắn số phiên bản phát hành chung cho mỗi lần release |
| 6 | Chỉ một server, AI chạy bằng CPU | Server hỏng là hệ thống ngừng; AI chậm (khoảng 2 token/giây) | Thêm server dự phòng hoặc PostgreSQL được quản lý; dùng máy có GPU cho Ollama, hoặc trỏ Địa chỉ API của nhà cung cấp AI sang máy GPU |

Với đồ án, các giới hạn này chấp nhận được và nên được nêu rõ trong báo cáo là phạm vi của bản demo.
