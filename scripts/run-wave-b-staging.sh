#!/usr/bin/env bash
set -euo pipefail

# Wave B Staging / Production Server Deployment & Smoke Verification Script
# Usage: cp deploy/.env.prod.example deploy/.env.prod && edit secrets && bash scripts/run-wave-b-staging.sh

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
ROOT_DIR="$(cd "${SCRIPT_DIR}/.." && pwd)"
ENV_FILE="${1:-${ROOT_DIR}/deploy/.env.prod}"

if [[ ! -f "$ENV_FILE" ]]; then
  echo "[ERROR] Missing $ENV_FILE. Copy deploy/.env.prod.example to $ENV_FILE and set real secrets first."
  exit 1
fi

if grep -q "REPLACE_WITH_" "$ENV_FILE"; then
  echo "[ERROR] Placeholder secret detected in $ENV_FILE. Replace all REPLACE_WITH_* values before deploying."
  exit 1
fi

echo "[1/3] Starting PostgreSQL 16 (Zero-Touch 16 migrations + FORCE RLS) & NERP.Api..."
docker compose --env-file "$ENV_FILE" -f "${ROOT_DIR}/docker-compose.prod.yml" up -d --build

echo "[2/3] Waiting for NERP.Api /ready probe on http://localhost:8080/ready..."
for i in $(seq 1 30); do
  if curl -fsS http://localhost:8080/ready >/dev/null 2>&1; then
    break
  fi
  sleep 2
done

curl -fsS http://localhost:8080/ready
echo ""
echo "[3/3] Checking /api/v1/system/info..."
curl -fsS http://localhost:8080/api/v1/system/info
echo ""
echo "[PASS] Staging stack is healthy and ready for WPF Desktop UAT!"
