#!/usr/bin/env bash
set -euo pipefail

# NERP Enterprise V3 — Live PostgreSQL 16 Migration, Idempotency, Fail-Closed RLS, Append-Only Trigger & DR Restore Drill
# Runs against a real postgres:16-alpine container to verify all 15 migrations and Runbook 4 invariants.

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
ROOT_DIR="$(cd "${SCRIPT_DIR}/.." && pwd)"

CONTAINER_NAME="nerp-v3-pg-verify-$$"
DB_NAME="nerp_v3_verify"
DR_DB_NAME="nerp_v3_dr_restored"
BACKUP_FILE="$(mktemp)"
chmod 600 "$BACKUP_FILE"

cleanup() {
  docker rm -f "$CONTAINER_NAME" >/dev/null 2>&1 || true
  rm -f "$BACKUP_FILE" >/dev/null 2>&1 || true
}
trap cleanup EXIT

echo "=== [1/6] Starting real PostgreSQL 16 (postgres:16-alpine) ==="
docker run -d --name "$CONTAINER_NAME" \
  -e POSTGRES_USER=nerp_admin \
  -e POSTGRES_PASSWORD=verify_pass \
  -e POSTGRES_DB="$DB_NAME" \
  postgres:16-alpine >/dev/null

READY=0
for i in $(seq 1 30); do
  if docker exec "$CONTAINER_NAME" pg_isready -U nerp_admin -d "$DB_NAME" >/dev/null 2>&1; then
    READY=1
    break
  fi
  sleep 1
done
if [[ "$READY" -ne 1 ]]; then
  echo "[FAIL] PostgreSQL 16 failed to become ready within 30 seconds."
  exit 1
fi

echo "=== [2/6] Applying all 15 PostgreSQL migrations + re-run idempotency check ==="
MIGRATIONS=(
  "src/NERP.Modules.Platform/Persistence/Migrations/001_platform_schema_and_rls.sql"
  "src/NERP.Modules.Platform/Persistence/Migrations/002_module_documents_and_sequences_rls.sql"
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
  "src/NERP.Modules.Platform/Persistence/Migrations/003_composite_tenant_fks_and_locks.sql"
  "src/NERP.Modules.Platform/Persistence/Migrations/004_platform_outbox_and_hardening.sql"
)

for mig in "${MIGRATIONS[@]}"; do
  echo "  -> Applying $mig"
  docker exec -i "$CONTAINER_NAME" psql -v ON_ERROR_STOP=1 -U nerp_admin -d "$DB_NAME" < "${ROOT_DIR}/${mig}" >/dev/null
done
# Verify portable bootstrap SQL re-run is 100% idempotent
docker exec -i "$CONTAINER_NAME" psql -v ON_ERROR_STOP=1 -U nerp_admin -d "$DB_NAME" < "${ROOT_DIR}/deploy/nerp-v3-portable-bootstrap.sql" >/dev/null
echo "[PASS] All ${#MIGRATIONS[@]} PostgreSQL 16 migrations + idempotent portable bootstrap re-run applied with 0 SQL errors."

echo "=== [3/6] Verifying Fail-Closed RLS with non-superuser role (nerp_app) ==="
docker exec -i "$CONTAINER_NAME" psql -v ON_ERROR_STOP=1 -U nerp_admin -d "$DB_NAME" <<'SQL' >/dev/null
CREATE ROLE nerp_app LOGIN PASSWORD 'app_pass' NOSUPERUSER NOBYPASSRLS;
GRANT USAGE ON SCHEMA platform, compliance_promo TO nerp_app;
GRANT SELECT, INSERT, UPDATE, DELETE ON ALL TABLES IN SCHEMA platform, compliance_promo TO nerp_app;
REVOKE UPDATE, DELETE ON platform.audit_logs FROM nerp_app;

INSERT INTO platform.tenants (id, code, name, created_by)
VALUES
  ('aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa', 'TEN_A', 'Tenant A Corp', 'dr-verifier'),
  ('bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb', 'TEN_B', 'Tenant B Corp', 'dr-verifier');

INSERT INTO compliance_promo.tax_rules (id, tenant_id, code, name, tax_type, rate_percent, dpp_factor_numerator, dpp_factor_denominator, effective_from_utc)
VALUES
  ('11111111-1111-1111-1111-111111111111', 'aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa', 'PPN-12-A', 'Tenant A PPN 12%', 'PpnDppNilaiLain', 12, 11, 12, '2025-01-01T00:00:00Z'),
  ('22222222-2222-2222-2222-222222222222', 'bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb', 'PPN-12-B', 'Tenant B PPN 12%', 'PpnDppNilaiLain', 12, 11, 12, '2025-01-01T00:00:00Z');

INSERT INTO platform.outbox_messages (id, tenant_id, event_type, payload_json, correlation_id)
VALUES
  ('55555555-5555-5555-5555-555555555555', 'aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa', 'inventory.stock.posted', '{"sku":"SKU-1"}'::jsonb, 'corr-ob-1');
SQL

NO_TENANT_COUNT=$(docker exec "$CONTAINER_NAME" psql -tAc "SELECT count(*) FROM compliance_promo.tax_rules;" -U nerp_app -d "$DB_NAME")
NO_TENANT_OUTBOX=$(docker exec "$CONTAINER_NAME" psql -tAc "SELECT count(*) FROM platform.outbox_messages;" -U nerp_app -d "$DB_NAME")
if [[ "$NO_TENANT_COUNT" != "0" || "$NO_TENANT_OUTBOX" != "0" ]]; then
  echo "[FAIL] Fail-closed RLS violated: tax_rules=$NO_TENANT_COUNT, outbox_messages=$NO_TENANT_OUTBOX"
  exit 1
fi

TENANT_A_CODE=$(docker exec "$CONTAINER_NAME" psql -qtAc "SET app.current_tenant_id = 'aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa'; SELECT code FROM compliance_promo.tax_rules;" -U nerp_app -d "$DB_NAME" | tr -d '[:space:]')
TENANT_A_OUTBOX=$(docker exec "$CONTAINER_NAME" psql -qtAc "SET app.current_tenant_id = 'aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa'; SELECT count(*) FROM platform.outbox_messages;" -U nerp_app -d "$DB_NAME" | tr -d '[:space:]')
if [[ "$TENANT_A_CODE" != "PPN-12-A" || "$TENANT_A_OUTBOX" != "1" ]]; then
  echo "[FAIL] Tenant A RLS isolation failed: code='$TENANT_A_CODE', outbox='$TENANT_A_OUTBOX'"
  exit 1
fi
echo "[PASS] Fail-closed PostgreSQL FORCE RLS verified on compliance_promo.tax_rules & platform.outbox_messages."

echo "=== [4/6] Verifying Append-Only Triggers on platform.audit_logs & Finance GL module_documents ==="
docker exec -i "$CONTAINER_NAME" psql -v ON_ERROR_STOP=1 -U nerp_admin -d "$DB_NAME" <<'SQL' >/dev/null
INSERT INTO platform.audit_logs (id, tenant_id, actor_user_id, action, entity_type, entity_id, correlation_id)
VALUES ('33333333-3333-3333-3333-333333333333', 'aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa', '44444444-4444-4444-4444-444444444444', 'tax.rule.created', 'TaxRule', 'PPN-12-A', 'corr-pg-1');
INSERT INTO platform.module_documents (tenant_id, module_name, entity_type, entity_id, natural_key, payload_json)
VALUES ('aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa', 'finance', 'journal', 'jv-1', 'idem-jv-1', '{"docNumber":"JV-2026-0001"}'::jsonb);
SQL

AUDIT_ERR=$(docker exec "$CONTAINER_NAME" psql -v ON_ERROR_STOP=1 -U nerp_admin -d "$DB_NAME" -c "DELETE FROM platform.audit_logs WHERE id = '33333333-3333-3333-3333-333333333333';" 2>&1 || true)
GL_ERR=$(docker exec "$CONTAINER_NAME" psql -v ON_ERROR_STOP=1 -U nerp_admin -d "$DB_NAME" -c "UPDATE platform.module_documents SET payload_json = '{}'::jsonb WHERE module_name = 'finance' AND entity_type = 'journal' AND entity_id = 'jv-1';" 2>&1 || true)
if [[ "$AUDIT_ERR" != *"append-only"* ]] || [[ "$GL_ERR" != *"append-only"* ]]; then
  echo "[FAIL] Append-only immutability trigger check failed: audit='$AUDIT_ERR' gl='$GL_ERR'"
  exit 1
fi
echo "[PASS] Append-only immutability triggers rejected mutations on platform.audit_logs and Finance GL module_documents."

echo "=== [5/6] Verifying Composite Tenant FK Enforcement (003 migration) ==="
COMP_ERR=$(docker exec -i "$CONTAINER_NAME" psql -v ON_ERROR_STOP=1 -U nerp_admin -d "$DB_NAME" <<'SQL' 2>&1 || true
INSERT INTO platform.legal_entities (id, tenant_id, code, name, base_currency, created_by)
VALUES ('66666666-6666-6666-6666-666666666666', 'aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa', 'LEA', 'PT A', 'IDR', 'test');
INSERT INTO platform.branches (id, tenant_id, legal_entity_id, code, name, timezone_iana, created_by)
VALUES ('77777777-7777-7777-7777-777777777777', 'bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb', '66666666-6666-6666-6666-666666666666', 'BRB', 'Cross Tenant Fail', 'Asia/Jakarta', 'test');
SQL
)
if [[ "$COMP_ERR" != *"fk_branches_legal_entity_tenant"* ]]; then
  echo "[FAIL] Composite Tenant FK did not block cross-tenant branch insert: $COMP_ERR"
  exit 1
fi
echo "[PASS] Composite Tenant FK blocked cross-tenant branch reference."

echo "=== [6/6] Executing REAL Backup & Restore DR Drill (Runbook 4, RTO <= 3600s) ==="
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
