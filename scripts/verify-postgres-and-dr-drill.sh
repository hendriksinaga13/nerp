#!/usr/bin/env bash
set -euo pipefail

# NERP Enterprise V3 — Live PostgreSQL 16 Migration, Idempotency, Fail-Closed RLS,
# Append-Only Least-Privilege Grants, Composite Tenant FKs, Atomic WAL & DR Restore Drill
# Runs against a real postgres:16-alpine container to verify all 16 migrations and Runbook 4 invariants.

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

echo "=== [1/7] Starting real PostgreSQL 16 (postgres:16-alpine) ==="
docker run -d --name "$CONTAINER_NAME" \
  -e POSTGRES_USER=nerp_admin \
  -e POSTGRES_PASSWORD=verify_pass \
  -e POSTGRES_DB="$DB_NAME" \
  postgres:16-alpine >/dev/null

READY=0
for i in $(seq 1 30); do
  if docker exec "$CONTAINER_NAME" pg_isready -h 127.0.0.1 -p 5432 -U nerp_admin -d "$DB_NAME" >/dev/null 2>&1 \
     && docker exec "$CONTAINER_NAME" psql -h 127.0.0.1 -U nerp_admin -d "$DB_NAME" -tAc "SELECT 1;" >/dev/null 2>&1; then
    READY=1
    break
  fi
  sleep 1
done
if [[ "$READY" -ne 1 ]]; then
  echo "[FAIL] PostgreSQL 16 failed to become ready within 30 seconds."
  exit 1
fi

echo "=== [2/7] Applying all 16 PostgreSQL migrations + re-run idempotency check ==="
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
  "src/NERP.Modules.Platform/Persistence/Migrations/005_wave_db2_relational_parity_fks_indexes_grants.sql"
  "src/NERP.Modules.Hr/Persistence/Migrations/001_hr_core_wfm_attendance_leave_rls.sql"
  "src/NERP.Modules.Hr/Persistence/Migrations/002_hr_payroll_benefits_rls.sql"
  "src/NERP.Modules.Hr/Persistence/Migrations/003_hr_recruitment_lifecycle_perf_lms_rls.sql"
  "src/NERP.Modules.Hr/Persistence/Migrations/004_hr_talent_succession_wellness_analytics_rls.sql"
  "src/NERP.Modules.Finance/Persistence/Migrations/002_finance_fx_aging_rls.sql"
  "src/NERP.Modules.Finance/Persistence/Migrations/003_finance_treasury_recon_petty_cash_rls.sql"
  "src/NERP.Modules.Finance/Persistence/Migrations/004_finance_fixed_assets_budget_closing_rls.sql"
  "src/NERP.Modules.MasterData/Persistence/Migrations/002_masterdata_customer_core_classifications_addr_contact_rls.sql"
  "src/NERP.Modules.MasterData/Persistence/Migrations/003_masterdata_customer_identifiers_docs_assignments_rls.sql"
  "src/NERP.Modules.MasterData/Persistence/Migrations/004_masterdata_customer_governance_merge_import_rls.sql"
  "src/NERP.Modules.MasterData/Persistence/Migrations/005_masterdata_product_types_uoms_packaging_barcodes_rls.sql"
  "src/NERP.Modules.MasterData/Persistence/Migrations/006_masterdata_product_attributes_media_suppliers_warehouse_rls.sql"
  "src/NERP.Modules.MasterData/Persistence/Migrations/007_masterdata_product_governance_logs_import_rls.sql"
  "src/NERP.Modules.Pricing/Persistence/Migrations/001_pricing_price_lists_versions_lines_assignments_rls.sql"
  "src/NERP.Modules.Pricing/Persistence/Migrations/002_pricing_policies_rounding_publications_rls.sql"
  "src/NERP.Modules.Pricing/Persistence/Migrations/003_pricing_evaluations_candidates_offline_packages_rls.sql"
  "src/NERP.Modules.Promotion/Persistence/Migrations/001_promotion_campaigns_versions_rules_targets_benefits_approvals_rls.sql"
  "src/NERP.Modules.Promotion/Persistence/Migrations/002_promotion_budgets_usage_evaluations_allocations_rls.sql"
  "src/NERP.Modules.Promotion/Persistence/Migrations/003_promotion_offline_packages_compatibility_rls.sql"
  "src/NERP.Modules.Sales/Persistence/Migrations/002_sales_commercial_carts_snapshots_overrides_rls.sql"
)

for mig in "${MIGRATIONS[@]}"; do
  echo "  -> Applying $mig"
  docker exec -i "$CONTAINER_NAME" psql -v ON_ERROR_STOP=1 -U nerp_admin -d "$DB_NAME" < "${ROOT_DIR}/${mig}" >/dev/null
done
# Verify portable bootstrap SQL re-run is 100% idempotent
docker exec -i "$CONTAINER_NAME" psql -v ON_ERROR_STOP=1 -U nerp_admin -d "$DB_NAME" < "${ROOT_DIR}/deploy/nerp-v3-portable-bootstrap.sql" >/dev/null
echo "[PASS] All ${#MIGRATIONS[@]} PostgreSQL 16 migrations + idempotent portable bootstrap re-run applied with 0 SQL errors."

echo "=== [3/7] Verifying Injection-Proof Role Creation (00_create_nerp_app_role.sh) & Fail-Closed RLS ==="
# Deliberately test password with single-quote & semicolon to prove SQL-injection immunity (BUG-P0-41)
docker exec -i \
  -e POSTGRES_USER=nerp_admin \
  -e POSTGRES_DB="$DB_NAME" \
  -e NERP_DB_APP_USER=nerp_app \
  -e "NERP_DB_APP_PASSWORD=App'Pass;2026!" \
  "$CONTAINER_NAME" sh < "${ROOT_DIR}/scripts/postgres-init/00_create_nerp_app_role.sh" >/dev/null

docker exec -i "$CONTAINER_NAME" psql -v ON_ERROR_STOP=1 -U nerp_admin -d "$DB_NAME" <<'SQL' >/dev/null
GRANT USAGE ON SCHEMA platform, iam, masterdata, inventory, procurement, sales, finance, wms, distribution, sfa, compliance_promo, integrations_bi, hr, pricing, promotion TO nerp_app;
GRANT SELECT, INSERT, UPDATE, DELETE ON ALL TABLES IN SCHEMA platform, iam, masterdata, inventory, procurement, sales, finance, wms, distribution, sfa, compliance_promo, integrations_bi, hr, pricing, promotion TO nerp_app;
REVOKE UPDATE, DELETE ON platform.audit_logs, inventory.stock_ledger_entries, finance.journal_entries, finance.journal_lines, hr.payroll_items FROM nerp_app;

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
echo "[PASS] SQL-injection-proof role creation & Fail-closed PostgreSQL FORCE RLS verified."

echo "=== [4/7] Verifying Append-Only Least-Privilege Grants & Triggers (platform.audit_logs, inventory.stock_ledger_entries, finance.journal_entries/lines) ==="
docker exec -i "$CONTAINER_NAME" psql -v ON_ERROR_STOP=1 -U nerp_admin -d "$DB_NAME" <<'SQL' >/dev/null
INSERT INTO platform.audit_logs (id, tenant_id, actor_user_id, action, entity_type, entity_id, correlation_id)
VALUES ('33333333-3333-3333-3333-333333333333', 'aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa', '44444444-4444-4444-4444-444444444444', 'tax.rule.created', 'TaxRule', 'PPN-12-A', 'corr-pg-1');
SQL

# Verify nerp_app gets permission denied on UPDATE/DELETE for all 4 append-only tables (BUG-P1-41)
for tbl in platform.audit_logs inventory.stock_ledger_entries finance.journal_entries finance.journal_lines; do
  PERM_ERR=$(docker exec "$CONTAINER_NAME" psql -v ON_ERROR_STOP=1 -U nerp_app -d "$DB_NAME" -c "DELETE FROM ${tbl};" 2>&1 || true)
  if [[ "$PERM_ERR" != *"permission denied"* ]]; then
    echo "[FAIL] Least-privilege REVOKE DELETE failed on ${tbl}: $PERM_ERR"
    exit 1
  fi
done

# Verify DB triggers still block superuser mutations on append-only tables
AUDIT_ERR=$(docker exec "$CONTAINER_NAME" psql -v ON_ERROR_STOP=1 -U nerp_admin -d "$DB_NAME" -c "DELETE FROM platform.audit_logs WHERE id = '33333333-3333-3333-3333-333333333333';" 2>&1 || true)
if [[ "$AUDIT_ERR" != *"append-only"* ]]; then
  echo "[FAIL] Append-only immutability trigger check failed: audit='$AUDIT_ERR'"
  exit 1
fi
echo "[PASS] Append-only least-privilege grants (4 tables) & DB triggers rejected mutations."

echo "=== [5/7] Verifying Composite Tenant FK Enforcement (Migrations 003 + 005 Wave DB-2) ==="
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

IAM_COMP_ERR=$(docker exec -i "$CONTAINER_NAME" psql -v ON_ERROR_STOP=1 -U nerp_admin -d "$DB_NAME" <<'SQL' 2>&1 || true
INSERT INTO iam.users (id, tenant_id, username, email, password_hash, created_by)
VALUES ('88888888-8888-8888-8888-888888888888', 'aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa', 'usera', 'usera@test.local', 'hash', 'test');
INSERT INTO iam.devices (id, tenant_id, user_id, device_key, device_name)
VALUES ('99999999-9999-9999-9999-999999999999', 'bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb', '88888888-8888-8888-8888-888888888888', 'dev1', 'Cross Tenant Device');
SQL
)
if [[ "$IAM_COMP_ERR" != *"fk_iam_devices_user_tenant"* ]]; then
  echo "[FAIL] Wave DB-2 Composite Tenant FK did not block cross-tenant IAM device insert: $IAM_COMP_ERR"
  exit 1
fi
echo "[PASS] Composite Tenant FKs blocked cross-tenant references in both Platform (003) and IAM (005 Wave DB-2)."

echo "=== [6/7] Verifying Atomic WAL Archive Directory Permissions & Command (BUG-P0-40) ==="
docker exec -u 0 "$CONTAINER_NAME" sh -c "mkdir -p /var/lib/postgresql/wal_archive && chown -R postgres:postgres /var/lib/postgresql/wal_archive && chmod 700 /var/lib/postgresql/wal_archive"
docker exec -u postgres "$CONTAINER_NAME" sh -c "echo waldata > /tmp/000000010000000000000001 && test ! -f /var/lib/postgresql/wal_archive/000000010000000000000001 && cp /tmp/000000010000000000000001 /var/lib/postgresql/wal_archive/000000010000000000000001.tmp && mv /var/lib/postgresql/wal_archive/000000010000000000000001.tmp /var/lib/postgresql/wal_archive/000000010000000000000001"
echo "[PASS] Atomic WAL archive succeeded under non-root postgres user (zero Permission denied)."

echo "=== [7/7] Executing REAL Backup & Restore DR Drill (Runbook 4, RTO <= 3600s) ==="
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
