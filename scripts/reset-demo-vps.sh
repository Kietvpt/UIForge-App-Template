#!/usr/bin/env bash
# ==============================================================================
# UIForge Demo VPS — Clean Database & App Reset Script (SSL-Safe)
# ==============================================================================
# Resets PostgreSQL data (and optional uploads) + pulls latest GHCR images
# WITHOUT deleting caddy_data / caddy_config (protects Let's Encrypt SSL certs!).
#
# Usage (on VPS inside /opt/uiforge-demo):
#   bash scripts/reset-demo-vps.sh                  # Interactive DB reset (uses already-deployed GHCR images)
#   bash scripts/reset-demo-vps.sh -y               # Non-interactive DB reset (fast, no GHCR auth needed)
#   bash scripts/reset-demo-vps.sh -y --backup      # Backup DB (.sql.gz) before wiping
#   bash scripts/reset-demo-vps.sh -y --pull        # Also pull latest GHCR images (requires docker login ghcr.io)
#   bash scripts/reset-demo-vps.sh -y --keep-uploads
# ==============================================================================

set -euo pipefail

COMPOSE_FILE="${COMPOSE_FILE:-docker-compose.prod.yml}"
AUTO_YES=false
PULL_IMAGES=false
KEEP_UPLOADS=false
DO_BACKUP=false

for arg in "$@"; do
  case "$arg" in
    -y|--yes) AUTO_YES=true ;;
    --pull) PULL_IMAGES=true ;;
    --no-pull) PULL_IMAGES=false ;;
    --keep-uploads) KEEP_UPLOADS=true ;;
    --backup) DO_BACKUP=true ;;
    -h|--help)
      sed -n '2,15p' "$0"
      exit 0
      ;;
    *)
      echo "Unknown option: $arg (use --help)"
      exit 1
      ;;
  esac
done

if [[ ! -f "$COMPOSE_FILE" ]]; then
  echo "[ERROR] $COMPOSE_FILE not found in $(pwd). Please cd into your deployment directory (e.g. /opt/uiforge-demo)."
  exit 1
fi

# Load .env if present
if [[ -f ".env" ]]; then
  set -a
  # shellcheck disable=SC1091
  source ".env"
  set +a
fi

POSTGRES_DB="${POSTGRES_DB:-uiforge_db}"
POSTGRES_USER="${POSTGRES_USER:-uiforge_admin}"

# Detect compose project name (defaults to current folder name, lowercased)
PROJECT_NAME="${COMPOSE_PROJECT_NAME:-$(basename "$(pwd)" | tr '[:upper:]' '[:lower:]' | sed 's/[^a-z0-9_-]//g')}"
PG_VOLUME="${PROJECT_NAME}_postgres_data"
UPLOADS_VOLUME="${PROJECT_NAME}_backend_uploads"

echo "=================================================================="
echo " UIForge Demo VPS Reset (SSL-Safe)"
echo "=================================================================="
echo " Directory      : $(pwd)"
echo " Compose File   : $COMPOSE_FILE"
echo " Project Name   : $PROJECT_NAME"
echo " Reset DB Vol   : $PG_VOLUME"
echo " Reset Uploads  : $([[ "$KEEP_UPLOADS" == "true" ]] && echo "NO (kept)" || echo "YES ($UPLOADS_VOLUME)")"
echo " Pull GHCR      : $PULL_IMAGES"
echo " Backup First   : $DO_BACKUP"
echo " SSL Certs      : PRESERVED (caddy_data & caddy_config untouched)"
echo "=================================================================="

if [[ "$AUTO_YES" != "true" ]]; then
  read -r -p "Are you sure you want to WIPE ALL DEMO DATA and rebuild fresh? [y/N]: " confirm
  if [[ ! "$confirm" =~ ^[Yy]$ ]]; then
    echo "Cancelled."
    exit 0
  fi
fi

# 1. Optional pre-wipe PostgreSQL backup
if [[ "$DO_BACKUP" == "true" ]]; then
  if docker ps --format '{{.Names}}' | grep -qx "uiforge-postgres"; then
    mkdir -p backups
    BACKUP_FILE="backups/uiforge_backup_$(date +%Y%m%d_%H%M%S).sql.gz"
    echo "[1/5] Backing up database to $BACKUP_FILE ..."
    docker exec uiforge-postgres pg_dump -U "$POSTGRES_USER" -d "$POSTGRES_DB" | gzip > "$BACKUP_FILE"
    echo "      Backup saved: $BACKUP_FILE"
  else
    echo "[1/5] Skipping backup: uiforge-postgres is not running."
  fi
else
  echo "[1/5] Backup skipped (pass --backup to save a dump first)."
fi

# 2. Stop & remove app + postgres containers (keep caddy intact or restart cleanly later)
echo "[2/5] Stopping backend, frontend & postgres containers..."
docker compose -f "$COMPOSE_FILE" rm -sf backend frontend postgres || true

# 3. Remove ONLY database (& optional uploads) volumes — NEVER touch caddy_data!
echo "[3/5] Removing data volume(s)..."
if docker volume inspect "$PG_VOLUME" >/dev/null 2>&1; then
  docker volume rm "$PG_VOLUME"
  echo "      Removed $PG_VOLUME"
else
  # Fallback: find any volume ending with _postgres_data created by this compose file
  FOUND_PG="$(docker volume ls -q | grep -E '_postgres_data$' | head -n 1 || true)"
  if [[ -n "$FOUND_PG" ]]; then
    docker volume rm "$FOUND_PG"
    echo "      Removed $FOUND_PG"
  else
    echo "      No existing postgres_data volume found (already clean)."
  fi
fi

if [[ "$KEEP_UPLOADS" != "true" ]]; then
  if docker volume inspect "$UPLOADS_VOLUME" >/dev/null 2>&1; then
    docker volume rm "$UPLOADS_VOLUME"
    echo "      Removed $UPLOADS_VOLUME"
  fi
fi

# 4. Pull latest pre-built images from GHCR
if [[ "$PULL_IMAGES" == "true" ]]; then
  echo "[4/5] Pulling latest GHCR images (backend & frontend)..."
  docker compose -f "$COMPOSE_FILE" pull backend frontend
else
  echo "[4/5] Skipping image pull (--no-pull)."
fi

# 5. Start fresh stack & wait for PostgreSQL health
echo "[5/5] Starting fresh UIForge stack..."
docker compose -f "$COMPOSE_FILE" up -d

echo "Waiting for uiforge-postgres to become healthy..."
for i in $(seq 1 30); do
  STATUS="$(docker inspect -f '{{.State.Health.Status}}' uiforge-postgres 2>/dev/null || echo "starting")"
  if [[ "$STATUS" == "healthy" ]]; then
    echo "      uiforge-postgres is healthy!"
    break
  fi
  sleep 2
done

echo ""
echo "=== Container Status ==="
docker compose -f "$COMPOSE_FILE" ps
echo ""
echo "=== Recent Backend Logs (Auto-Schema Bootstrap) ==="
sleep 3
docker logs --tail 25 uiforge-backend || true
echo ""
echo "[DONE] UIForge Demo has been reset cleanly! SSL certificates were preserved."
