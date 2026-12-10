#!/usr/bin/env bash
# =============================================================================
# NERP Docker Launcher (Linux / macOS)
# Contoh:
#   ./deploy/scripts/nerp-up.sh local
#   ./deploy/scripts/nerp-up.sh lan --backup-cron --bind-mount
#   ./deploy/scripts/nerp-up.sh vps --backup-cron --secrets --migrate
#   ./deploy/scripts/nerp-up.sh down local
# =============================================================================
set -euo pipefail

ROOT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
cd "$ROOT_DIR"

ACTION="up"
MODE="${1:-local}"
if [[ "$MODE" == "down" || "$MODE" == "logs" || "$MODE" == "ps" || "$MODE" == "config" ]]; then
  ACTION="$MODE"
  shift
  MODE="${1:-local}"
fi
shift || true

USE_BACKUP_CRON=false
USE_BIND_MOUNT=false
USE_SECRETS=false
USE_MIGRATE=false
BUILD_FLAG=""

for arg in "$@"; do
  case "$arg" in
    --backup-cron) USE_BACKUP_CRON=true ;;
    --bind-mount)  USE_BIND_MOUNT=true ;;
    --secrets)     USE_SECRETS=true ;;
    --migrate)     USE_MIGRATE=true ;;
    --build)       BUILD_FLAG="--build" ;;
    *)
      echo "Opsi tidak dikenal: $arg" >&2
      exit 1
      ;;
  esac
done

FILES=()
case "$MODE" in
  local)
    FILES=(-f pwd.yml)
    ;;
  lan)
    FILES=(-f compose.yaml -f deploy/overrides/compose.noproxy.yaml)
    ;;
  vps)
    FILES=(-f compose.yaml -f deploy/overrides/compose.https.yaml)
    ;;
  *)
    echo "Mode harus salah satu dari: local | lan | vps" >&2
    exit 1
    ;;
esac

if [[ "$MODE" != "local" ]]; then
  $USE_BACKUP_CRON && FILES+=(-f deploy/overrides/compose.backup-cron.yaml)
  if $USE_BIND_MOUNT; then
    mkdir -p "${NERP_DATA_DIR:-./data}/pgdata" "${NERP_DATA_DIR:-./data}/backups"
    FILES+=(-f deploy/overrides/compose.bind-mount-data.yaml)
  fi
  $USE_SECRETS && FILES+=(-f deploy/overrides/compose.secrets.yaml)
  $USE_MIGRATE && FILES+=(-f deploy/overrides/compose.migrator.yaml)
fi

echo "[NERP] Mode=$MODE Action=$ACTION Files=${FILES[*]}"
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
