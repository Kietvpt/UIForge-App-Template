#!/usr/bin/env bash
# =================================================================
# 🛠️ UIForge Demo VPS One-Time Bootstrap Script (Ubuntu 24.04 · 1 GB RAM)
# Chạy 1 lần duy nhất với quyền root trên VPS 103.186.100.152
# =================================================================
set -euo pipefail

APP_DIR="/opt/uiforge-demo"
PUBLIC_URL="${1:-http://103.186.100.152}"

echo "=== [1/5] Tạo Swap 2 GB chống tràn RAM (OOM) ==="
if [ ! -f /swapfile ]; then
  fallocate -l 2G /swapfile
  chmod 600 /swapfile
  mkswap /swapfile
  swapon /swapfile
  grep -q '/swapfile' /etc/fstab || echo '/swapfile none swap sw 0 0' >> /etc/fstab
  sysctl -w vm.swappiness=10
  grep -q 'vm.swappiness' /etc/sysctl.conf || echo 'vm.swappiness=10' >> /etc/sysctl.conf
  echo "Đã kích hoạt Swap 2 GB."
else
  echo "Swap đã tồn tại, bỏ qua."
fi

echo "=== [2/5] Cài đặt Docker Engine & Docker Compose Plugin ==="
if ! command -v docker >/dev/null 2>&1; then
  apt-get update -y
  apt-get install -y ca-certificates curl gnupg ufw openssl
  curl -fsSL https://get.docker.com | sh
  systemctl enable --now docker
else
  echo "Docker đã được cài đặt."
fi

echo "=== [3/5] Cấu hình Firewall (UFW: 22, 80, 443) ==="
ufw allow OpenSSH
ufw allow 80/tcp
ufw allow 443/tcp
ufw --force enable

echo "=== [4/5] Khởi tạo thư mục & file .env bảo mật tại ${APP_DIR} ==="
mkdir -p "${APP_DIR}"
if [ ! -f "${APP_DIR}/.env" ]; then
  PG_PASS="$(openssl rand -base64 24 | tr -dc 'A-Za-z0-9' | head -c 24)"
  JWT_SECRET="$(openssl rand -base64 48 | tr -dc 'A-Za-z0-9' | head -c 48)"
  cat > "${APP_DIR}/.env" <<EOF
PUBLIC_URL=${PUBLIC_URL}
ASPNETCORE_ENVIRONMENT=Production
DB_PROVIDER=PostgreSQL
POSTGRES_DB=uiforge_db
POSTGRES_USER=uiforge_admin
POSTGRES_PASSWORD=${PG_PASS}
JWT_KEY=${JWT_SECRET}
JWT_ISSUER=UIForge
JWT_AUDIENCE=UIForgeClient
BACKEND_IMAGE=ghcr.io/kietvpt/uiforge-app-backend:latest
FRONTEND_IMAGE=ghcr.io/kietvpt/uiforge-app-frontend:latest
EOF
  chmod 600 "${APP_DIR}/.env"
  echo "Đã tạo ${APP_DIR}/.env với mật khẩu & JWT_KEY ngẫu nhiên."
else
  echo "${APP_DIR}/.env đã tồn tại, giữ nguyên."
fi

echo "=== [5/5] Kiểm tra bộ nhớ & Docker ==="
free -h
docker --version
docker compose version
echo "✅ VPS đã sẵn sàng nhận deploy tự động từ GitHub Actions!"
