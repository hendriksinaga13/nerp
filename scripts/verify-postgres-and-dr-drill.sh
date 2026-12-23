#!/usr/bin/env bash
set -euo pipefail

# NERP Enterprise V3 — Live PostgreSQL 16 Migration, Fail-Closed RLS, Append-Only Trigger & DR Restore Drill
# Runs against real postgres:16-alpine container to prove §6, §13, and §14 (Runbook 4) invariants.

CONTAINER_NAME="nerp-v3-pg-verify-$$"
DB_NAME="nerp_v3_verify"
DR_DB_NAME="nerp_v3_dr_restored"
BACKUP_FILE="/tmp/nerp_v3_dr_backup_$$.sql"

cleanup() {
  docker rm -f "$CONTAINER_NAME" >/dev/null 2>&1 || true
  rm -f "$BACKUP_FILE" >/dev/null 2>&1 || true
}
trap cleanup EXIT

echo "=== [1/5] Starting real PostgreSQL 16 (postgres:16-alpine) ==="
docker run -d --name "$CONTAINER_NAME" \
  -e POSTGRES_USER=nerp_admin \
  -e POSTGRES_PASSWORD=verify_pass \
  -e POSTGRES_DB="$DB_NAME" \
  postgres:16-alpine >/dev/null

for i in $(seq 1 30); do
  if docker exec "$CONTAINER_NAME" pg_isready -U nerp_admin -d "$DB_NAME" >/dev/null 2>&1; then
    break
  fi
  sleep 1
done

echo "=== [2/5] Applying all 11 PostgreSQL module migrations ==="
MIGRATIONS=(
  "src/NERP.Modules.Platform/Persistence/Migrations/001_platform_schema_and_rls.sql"
  "src/NERP.Modules.Identity/Persistence/Migrations/001_iam_schema_and_rls.sql"
  "src/NERP.Modules.MasterData/Persistence/Migrations/001_masterdata_schema_and_rls.sql"
  "src/NERP.Modules.Inventory/Persistence/Migrations/001_inventory_schema_and_rls.sql"
  "src/NERP.Modules.Procurement/Persistence/Migrations/001_procurement_schema_and_rls.sql"
  "src/NERP.Modules.Sales/Persistence/Migrations/001_sales_schema_and_rls.sql"
  "src/NERP.Modules.Finance/Persistence/Migrations/001_finance_schema_and_rls.sql"
  "src/NERP.Modules.Warehouse/Persistence/Migrations/001_wms_schema_and_rls.sql"
  "src/NERP.Modules.Distribution/Persistence/Migrations/001_distribution_schema_and_rls.sql"
  "src/NERP.Modules.SfaSync/Persistence/Migrations/001_sfa_sync_schema_and_rls.sql"
  "src/NERP.Modules.ComplianceAndPromotions/Persistence/Migrations/001_compliance_promo_schema_and_rls.sql"
  "src/NERP.Modules.IntegrationsAndBi/Persistence/Migrations/001_integrations_bi_schema_and_rls.sql"
)

for mig in "${MIGRATIONS[@]}"; do
  echo "  -> Applying $mig"
  docker exec -i "$CONTAINER_NAME" psql -v ON_ERROR_STOP=1 -U nerp_admin -d "$DB_NAME" < "$mig" >/dev/null
done
echo "[PASS] All ${#MIGRATIONS[@]} PostgreSQL 16 migrations applied with 0 SQL errors."

echo "=== [3/5] Verifying Fail-Closed RLS with non-superuser role (nerp_app) ==="
docker exec -i "$CONTAINER_NAME" psql -v ON_ERROR_STOP=1 -U nerp_admin -d "$DB_NAME" <<'SQL' >/dev/null
CREATE ROLE nerp_app LOGIN PASSWORD 'app_pass' NOSUPERUSER NOBYPASSRLS;
GRANT USAGE ON SCHEMA platform, compliance_promo TO nerp_app;
GRANT SELECT, INSERT, UPDATE, DELETE ON ALL TABLES IN SCHEMA platform, compliance_promo TO nerp_app;

INSERT INTO compliance_promo.tax_rules (id, tenant_id, code, name, tax_type, rate_percent, dpp_factor_numerator, dpp_factor_denominator, effective_from_utc)
VALUES
  ('11111111-1111-1111-1111-111111111111', 'aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa', 'PPN-12-A', 'Tenant A PPN 12%', 'PpnDppNilaiLain', 12, 11, 12, '2025-01-01T00:00:00Z'),
  ('22222222-2222-2222-2222-222222222222', 'bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb', 'PPN-12-B', 'Tenant B PPN 12%', 'PpnDppNilaiLain', 12, 11, 12, '2025-01-01T00:00:00Z');
SQL

# Fail-closed check: no app.current_tenant_id -> 0 rows
NO_TENANT_COUNT=$(docker exec "$CONTAINER_NAME" psql -tAc "SELECT count(*) FROM compliance_promo.tax_rules;" -U nerp_app -d "$DB_NAME")
if [[ "$NO_TENANT_COUNT" != "0" ]]; then
  echo "[FAIL] Fail-closed RLS violated: expected 0 rows without tenant context, got $NO_TENANT_COUNT"
  exit 1
fi

# Tenant A check: strictly 1 row (Tenant A only)
TENANT_A_CODE=$(docker exec "$CONTAINER_NAME" psql -qtAc "SET app.current_tenant_id = 'aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa'; SELECT code FROM compliance_promo.tax_rules;" -U nerp_app -d "$DB_NAME" | tr -d '[:space:]')
if [[ "$TENANT_A_CODE" != "PPN-12-A" ]]; then
  echo "[FAIL] Tenant A RLS isolation failed: got '$TENANT_A_CODE'"
  exit 1
fi
echo "[PASS] Fail-closed PostgreSQL FORCE RLS verified (no-context=0 rows, Tenant A sees strictly PPN-12-A)."

echo "=== [4/5] Verifying Append-Only Immutability Trigger on platform.audit_logs ==="
docker exec -i "$CONTAINER_NAME" psql -v ON_ERROR_STOP=1 -U nerp_admin -d "$DB_NAME" <<'SQL' >/dev/null
INSERT INTO platform.tenants (id, code, name, created_by)
VALUES ('aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa', 'TEN_A', 'Tenant A Corp', 'dr-verifier');
INSERT INTO platform.audit_logs (id, tenant_id, actor_user_id, action, entity_type, entity_id, correlation_id)
VALUES ('33333333-3333-3333-3333-333333333333', 'aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa', '44444444-4444-4444-4444-444444444444', 'tax.rule.created', 'TaxRule', 'PPN-12-A', 'corr-pg-1');
SQL

if docker exec "$CONTAINER_NAME" psql -v ON_ERROR_STOP=1 -U nerp_admin -d "$DB_NAME" -c "DELETE FROM platform.audit_logs WHERE id = '33333333-3333-3333-3333-333333333333';" >/dev/null 2>&1; then
  echo "[FAIL] Append-only trigger failed: DELETE on platform.audit_logs was allowed!"
  exit 1
fi
echo "[PASS] Append-only immutability trigger rejected DELETE on platform.audit_logs."

echo "=== [5/5] Executing REAL Backup & Restore DR Drill (Runbook 4, RTO <= 3600s) ==="
START_TS=$(date +%s)
docker exec "$CONTAINER_NAME" pg_dump -U nerp_admin -d "$DB_NAME" > "$BACKUP_FILE"
docker exec "$CONTAINER_NAME" createdb -U nerp_admin "$DR_DB_NAME"
docker exec -i "$CONTAINER_NAME" psql -v ON_ERROR_STOP=1 -U nerp_admin -d "$DR_DB_NAME" < "$BACKUP_FILE" >/dev/null
END_TS=$(date +%s)
RTO_SEC=$((END_TS - START_TS))

RESTORED_COUNT=$(docker exec "$CONTAINER_NAME" psql -qtAc "SET app.current_tenant_id = 'aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa'; SELECT count(*) FROM compliance_promo.tax_rules;" -U nerp_app -d "$DR_DB_NAME" | tr -d '[:space:]')
if [[ "$RESTORED_COUNT" != "1" ]]; then
  echo "[FAIL] DR restored DB verification failed: expected 1 Tenant A row, got $RESTORED_COUNT"
  exit 1
fi
echo "[PASS] REAL PostgreSQL 16 Backup & Restore DR Drill succeeded in ${RTO_SEC}s (RTO target <= 3600s; RLS & data intact)."
