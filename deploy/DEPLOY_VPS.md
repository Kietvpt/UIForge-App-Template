# Hướng Dẫn Deploy UIForge Demo lên VPS (`103.186.100.152`)

Kiến trúc triển khai tối ưu cho VPS **1 vCPU · 1 GB RAM · 20 GB Disk (Ubuntu 24.04)**:
- **GitHub Actions** build Docker images (`backend` + `frontend`) trên runner 7 GB RAM → đẩy lên **GHCR**.
- **VPS** chỉ kéo image về chạy (`postgres:16-alpine` 192m + `backend` 320m + `frontend/nginx` 64m) — tổng RAM thực ~500 MB + 2 GB Swap dự phòng.
- `nginx.conf` phục vụ SPA tại `/` và reverse proxy `/api/` + `/hubs/` (SignalR WebSocket) về `backend:5048` trên cùng cổng 80 (không lỗi CORS).

---

## Bước 1: Chuẩn bị VPS (chạy 1 lần duy nhất)

SSH vào VPS và chạy script khởi tạo (tạo 2 GB Swap, cài Docker, mở Firewall, tạo `/opt/uiforge-demo/.env`):

```bash
ssh root@103.186.100.152
```

Sau khi vào VPS, đổi mật khẩu root trước (`passwd`), tạo cặp SSH Key cho GitHub Actions, rồi chạy:

```bash
# Tạo SSH key dùng riêng cho GitHub Actions deploy
ssh-keygen -t ed25519 -C "github-actions-deploy" -f ~/.ssh/github_deploy -N ""
cat ~/.ssh/github_deploy.pub >> ~/.ssh/authorized_keys
chmod 600 ~/.ssh/authorized_keys

# In Private Key ra để copy dán vào GitHub Secret `VPS_SSH_KEY`
cat ~/.ssh/github_deploy
```

Tải và chạy `deploy/setup-vps.sh` (hoặc copy nội dung file này chạy trên VPS):

```bash
curl -fsSL https://raw.githubusercontent.com/Kietvpt/UIForge-App-Template/main/deploy/setup-vps.sh | bash -s -- http://103.186.100.152
```

---

## Bước 2: Khai báo GitHub Secrets trên repo `Kietvpt/UIForge-App-Template`

Vào **Settings → Secrets and variables → Actions → New repository secret** và thêm 3 biến:

| Secret Name | Giá trị |
| :--- | :--- |
| `VPS_HOST` | `103.186.100.152` |
| `VPS_USER` | `root` |
| `VPS_SSH_KEY` | Toàn bộ nội dung Private Key `~/.ssh/github_deploy` ở Bước 1 |
| `GHCR_TOKEN` *(tùy chọn)* | Personal Access Token (`read:packages`) nếu để GHCR package ở chế độ Private |

---

## Bước 3: Push code để Deploy tự động

Mỗi khi push lên nhánh `main` (hoặc chạy thủ công **Actions → Build & Deploy UIForge Demo to VPS → Run workflow**):
1. GitHub Actions build & push 2 image mới nhất lên `ghcr.io/kietvpt/`.
2. VPS tự động `pull` image mới, khởi động lại container và `UIForgeSchemaBootstrapper` tự tạo bảng + seed dữ liệu mẫu vào PostgreSQL.
3. Truy cập bản Demo tại: **`http://103.186.100.152`** (tài khoản Dev mặc định: `admin` / `admin123`).
