#!/usr/bin/env bash
# =============================================================================
# NERP Enterprise V3 (.NET 8 + PostgreSQL 16) Docker Launcher (Linux / macOS)
# Closes BUG-P0-42: targets V3 docker-compose.prod.yml / docker-compose.cloud.yml
# (zero broken legacy compose.yaml / pwd.yml references).
#
# Examples:
#   ./deploy/scripts/nerp-up.sh prod --build
#   ./deploy/scripts/nerp-up.sh cloud --backup-cron --bind-mount
#   ./deploy/scripts/nerp-up.sh down cloud
# =============================================================================
set -euo pipefail

ROOT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
cd "$ROOT_DIR"

ACTION="up"
MODE="${1:-prod}"
if [[ "$MODE" == "down" || "$MODE" == "logs" || "$MODE" == "ps" || "$MODE" == "config" ]]; then
  ACTION="$MODE"
  shift
  MODE="${1:-prod}"
fi
shift || true

USE_BACKUP_CRON=false
USE_BIND_MOUNT=false
USE_SECRETS=false
BUILD_FLAG=""

for arg in "$@"; do
  case "$arg" in
    --backup-cron) USE_BACKUP_CRON=true ;;
    --bind-mount)  USE_BIND_MOUNT=true ;;
    --secrets)     USE_SECRETS=true ;;
    --build)       BUILD_FLAG="--build" ;;
    *)
      echo "Unknown option: $arg" >&2
      exit 1
      ;;
  esac
done

FILES=()
case "$MODE" in
  prod)
    FILES=(-f docker-compose.prod.yml)
    ;;
  cloud)
    FILES=(-f docker-compose.cloud.yml)
    ;;
  *)
    echo "Mode must be one of: prod | cloud" >&2
    exit 1
    ;;
esac

$USE_BACKUP_CRON && FILES+=(-f deploy/overrides/compose.backup-cron.yaml)
if $USE_BIND_MOUNT; then
  mkdir -p "${NERP_DATA_DIR:-./data}/pgdata" "${NERP_DATA_DIR:-./data}/wal_archive" "${NERP_DATA_DIR:-./data}/backups"
  FILES+=(-f deploy/overrides/compose.bind-mount-data.yaml)
fi
$USE_SECRETS && FILES+=(-f deploy/overrides/compose.secrets.yaml)

echo "[NERP V3] Mode=$MODE Action=$ACTION Files=${FILES[*]}"
case "$ACTION" in
  up)
    # shellcheck disable=SC2086
    docker compose "${FILES[@]}" up -d $BUILD_FLAG
    docker compose "${FILES[@]}" ps
    ;;
  down)
    docker compose "${FILES[@]}" down
    ;;
  logs)
    docker compose "${FILES[@]}" logs -f --tail=100
    ;;
  ps)
    docker compose "${FILES[@]}" ps
    ;;
  config)
    docker compose "${FILES[@]}" config
    ;;
esac
