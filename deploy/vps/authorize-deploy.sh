#!/bin/bash
# One-time setup on each VPS for the GitHub workflow "Deploy VPS".
#
#   bash deploy/vps/authorize-deploy.sh [public-ip-or-hostname] [ssh-port]
#
# Creates a dedicated SSH key whose only permission on this server is to run
# deploy/vps/remote-deploy.sh (OpenSSH forced command with "restrict": no shell, no port
# forwarding, no PTY). Prints the GitHub settings to copy, then deletes the private key from
# the server. Running it again replaces the previous key (the old one stops working).
set -euo pipefail

REPO_DIR=$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)
REMOTE=$REPO_DIR/deploy/vps/remote-deploy.sh
COMMENT=bizconnect-github-deploy
HOST=${1:-$(hostname -I 2>/dev/null | awk '{print $1}')}
PORT=${2:-22}
USER_NAME=$(id -un)
HOST_KEY=/etc/ssh/ssh_host_ed25519_key.pub

die() { echo "ERROR: $*" >&2; exit 1; }
[ -n "$HOST" ] || die "cannot detect the server address; pass it: bash deploy/vps/authorize-deploy.sh <public-ip>"
[[ $HOST =~ ^[A-Za-z0-9.-]+$ ]] || die "invalid server address: $HOST"
[[ $PORT =~ ^[0-9]+$ ]] || die "invalid SSH port: $PORT"
[[ $REMOTE != *[[:space:]\"]* ]] || die "repository path must not contain spaces or quotes"
[ -r "$HOST_KEY" ] || die "missing $HOST_KEY (OpenSSH server host key)"
command -v ssh-keygen >/dev/null || die "ssh-keygen not found (install openssh-client)"
command -v flock >/dev/null || die "flock not found (install util-linux)"
docker compose version >/dev/null 2>&1 || die "this user cannot run 'docker compose'"

if [ "$(id -u)" -eq 0 ] && command -v sshd >/dev/null; then
    settings=$(sshd -T 2>/dev/null || true)
    if grep -qi '^permitrootlogin no$' <<< "$settings"; then
        die "root cannot log in over SSH here; run this script as the user that manages Docker"
    fi
    if grep -qi '^pubkeyauthentication no$' <<< "$settings"; then
        die "SSH key login is disabled (PubkeyAuthentication no)"
    fi
fi

work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT
ssh-keygen -q -t ed25519 -N '' -C "$COMMENT" -f "$work/key"

mkdir -p "$HOME/.ssh"; chmod 700 "$HOME/.ssh"
keys=$HOME/.ssh/authorized_keys
touch "$keys"; chmod 600 "$keys"
tmp=$(mktemp "$keys.XXXXXX")
grep -v " $COMMENT\$" "$keys" > "$tmp" || true
printf 'restrict,command="/bin/bash %s" %s\n' "$REMOTE" "$(cat "$work/key.pub")" >> "$tmp"
chmod 600 "$tmp"; mv "$tmp" "$keys"

if [ "$PORT" = 22 ]; then known_host=$HOST; else known_host="[$HOST]:$PORT"; fi

cat <<EOF

==============================================================================
 Đã cấp quyền. Khóa này chỉ chạy được deploy/vps/remote-deploy.sh trên server
 (update / restart / apk / status), không mở được shell.
 Vào GitHub > repo (BE, và Web/Mobile nếu muốn tự triển khai) > Settings >
 Secrets and variables > Actions và tạo:
==============================================================================

[1] Tab "Secrets" > New repository secret
    Name:  VPS_DEPLOY_SSH_KEY
    Value: chép NGUYÊN khối dưới đây, gồm cả 2 dòng BEGIN và END

$(cat "$work/key")

[2] Tab "Secrets" > New repository secret (bỏ qua nếu đã có từ bước FCM)
    Name:  VPS_SSH_KNOWN_HOSTS
    Value:
$known_host $(cut -d' ' -f1,2 "$HOST_KEY")

[3] Tab "Variables" > New repository variable (bỏ qua nếu đã có từ bước FCM)
    Name:  VPS_SSH_TARGET
    Value: $USER_NAME@$HOST
EOF
if [ "$PORT" != 22 ]; then
cat <<EOF

[4] Tab "Variables" > New repository variable
    Name:  VPS_SSH_PORT
    Value: $PORT
EOF
fi
cat <<'EOF'

Xong thì: Actions > "Deploy VPS" > Run workflow.
Khóa riêng đã bị xóa khỏi server. Chép xong, chạy lệnh "clear" để xóa màn hình.
EOF
