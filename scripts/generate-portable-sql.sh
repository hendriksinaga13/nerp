#!/usr/bin/env bash
set -euo pipefail

# Generates a single 100% portable, vendor-neutral, idempotent PostgreSQL 16 bootstrap SQL file
# compatible with Supabase, AWS RDS, Neon, DigitalOcean, Railway, VPS Linux, or Windows PostgreSQL.

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
ROOT_DIR="$(cd "${SCRIPT_DIR}/.." && pwd)"
OUT_FILE="${1:-${ROOT_DIR}/deploy/nerp-v3-portable-bootstrap.sql}"
mkdir -p "$(dirname "$OUT_FILE")"

TMP_FILE="$(mktemp "${OUT_FILE}.tmp.XXXXXX")"
trap 'rm -f "$TMP_FILE"' EXIT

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
)

cat > "$TMP_FILE" <<'HEADER'
-- =============================================================================
-- NERP Enterprise V3 — 100% Portable, Idempotent PostgreSQL 16 Bootstrap SQL
-- =============================================================================
-- Vendor-neutral standard PostgreSQL 16 DDL (14 Schemas, 32 Migrations, ZERO vendor lock-in):
--   Works identically on Supabase, AWS RDS, Neon, Railway, Render, VPS Linux,
--   Docker, and Windows PostgreSQL — and is safe to re-run idempotently.
--
-- Usage:
--   1. Supabase SQL Editor : Copy-paste & Run this entire file.
--   2. Any PostgreSQL CLI  : psql "$DATABASE_URL" -v ON_ERROR_STOP=1 -f deploy/nerp-v3-portable-bootstrap.sql
--
-- After running this schema file, create your least-privilege runtime role
-- (NOSUPERUSER NOBYPASSRLS) with your own strong password:
--   CREATE ROLE nerp_app LOGIN PASSWORD '<STRONG_PASSWORD>' NOSUPERUSER NOBYPASSRLS;
--   GRANT USAGE ON SCHEMA platform, iam, masterdata, inventory, procurement, sales, finance, wms, distribution, sfa, compliance_promo, integrations_bi, hr, pricing TO nerp_app;
--   GRANT SELECT, INSERT, UPDATE, DELETE ON ALL TABLES IN SCHEMA platform, iam, masterdata, inventory, procurement, sales, finance, wms, distribution, sfa, compliance_promo, integrations_bi, hr, pricing TO nerp_app;
--   REVOKE UPDATE, DELETE ON platform.audit_logs, inventory.stock_ledger_entries, finance.journal_entries, finance.journal_lines, hr.payroll_items FROM nerp_app;
-- =============================================================================

BEGIN;
HEADER

for mig in "${MIGRATIONS[@]}"; do
  {
    echo ""
    echo "-- -----------------------------------------------------------------------------"
    echo "-- Source: $mig"
    echo "-- -----------------------------------------------------------------------------"
    cat "${ROOT_DIR}/${mig}"
    echo ""
  } >> "$TMP_FILE"
done

cat >> "$TMP_FILE" <<'FOOTER'
COMMIT;
FOOTER

mv -f "$TMP_FILE" "$OUT_FILE"
trap - EXIT
echo "[OK] Generated portable PostgreSQL 16 SQL: $OUT_FILE ($(wc -l < "$OUT_FILE") lines, ${#MIGRATIONS[@]} migrations)"
