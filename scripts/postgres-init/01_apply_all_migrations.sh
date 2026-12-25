#!/bin/sh
set -eu

# NERP Enterprise V3 — Zero-Touch Migration & Least-Privilege Grant Bootstrapper
# Applies portable bootstrap SQL (16 migrations, no ./src mount required — BUG-P1-44)
# and enforces append-only SELECT/INSERT-only grants on immutable audit/ledger/GL tables (BUG-P1-41).

MIG_ROOT="${NERP_MIGRATIONS_ROOT:-/nerp-migrations}"
APP_USER="${NERP_DB_APP_USER:-nerp_app}"
PORTABLE_SQL="${MIG_ROOT}/nerp-v3-portable-bootstrap.sql"

if [ -f "$PORTABLE_SQL" ]; then
  echo "[NERP-INIT] Applying portable NERP Enterprise V3 bootstrap SQL (16 migrations)..."
  psql -v ON_ERROR_STOP=1 --username "$POSTGRES_USER" --dbname "$POSTGRES_DB" < "$PORTABLE_SQL" >/dev/null
else
  echo "[NERP-INIT] Applying 16 individual NERP Enterprise V3 PostgreSQL migrations from ${MIG_ROOT}..."
  for rel in \
    "NERP.Modules.Platform/Persistence/Migrations/001_platform_schema_and_rls.sql" \
    "NERP.Modules.Platform/Persistence/Migrations/002_module_documents_and_sequences_rls.sql" \
    "NERP.Modules.Identity/Persistence/Migrations/001_iam_schema_and_rls.sql" \
    "NERP.Modules.MasterData/Persistence/Migrations/001_masterdata_schema_and_rls.sql" \
    "NERP.Modules.Inventory/Persistence/Migrations/001_inventory_schema_and_rls.sql" \
    "NERP.Modules.Procurement/Persistence/Migrations/001_procurement_schema_and_rls.sql" \
    "NERP.Modules.Sales/Persistence/Migrations/001_sales_schema_and_rls.sql" \
    "NERP.Modules.Finance/Persistence/Migrations/001_finance_schema_and_rls.sql" \
    "NERP.Modules.Warehouse/Persistence/Migrations/001_wms_schema_and_rls.sql" \
    "NERP.Modules.Distribution/Persistence/Migrations/001_distribution_schema_and_rls.sql" \
    "NERP.Modules.SfaSync/Persistence/Migrations/001_sfa_sync_schema_and_rls.sql" \
    "NERP.Modules.ComplianceAndPromotions/Persistence/Migrations/001_compliance_promo_schema_and_rls.sql" \
    "NERP.Modules.IntegrationsAndBi/Persistence/Migrations/001_integrations_bi_schema_and_rls.sql" \
    "NERP.Modules.Platform/Persistence/Migrations/003_composite_tenant_fks_and_locks.sql" \
    "NERP.Modules.Platform/Persistence/Migrations/004_platform_outbox_and_hardening.sql" \
    "NERP.Modules.Platform/Persistence/Migrations/005_wave_db2_relational_parity_fks_indexes_grants.sql" \
    "NERP.Modules.Hr/Persistence/Migrations/001_hr_core_wfm_attendance_leave_rls.sql" \
    "NERP.Modules.Hr/Persistence/Migrations/002_hr_payroll_benefits_rls.sql" \
    "NERP.Modules.Hr/Persistence/Migrations/003_hr_recruitment_lifecycle_perf_lms_rls.sql" \
    "NERP.Modules.Hr/Persistence/Migrations/004_hr_talent_succession_wellness_analytics_rls.sql" \
    "NERP.Modules.Finance/Persistence/Migrations/002_finance_fx_aging_rls.sql" \
    "NERP.Modules.Finance/Persistence/Migrations/003_finance_treasury_recon_petty_cash_rls.sql" \
    "NERP.Modules.Finance/Persistence/Migrations/004_finance_fixed_assets_budget_closing_rls.sql" \
    "NERP.Modules.MasterData/Persistence/Migrations/002_masterdata_customer_core_classifications_addr_contact_rls.sql" \
    "NERP.Modules.MasterData/Persistence/Migrations/003_masterdata_customer_identifiers_docs_assignments_rls.sql" \
    "NERP.Modules.MasterData/Persistence/Migrations/004_masterdata_customer_governance_merge_import_rls.sql" \
    "NERP.Modules.MasterData/Persistence/Migrations/005_masterdata_product_types_uoms_packaging_barcodes_rls.sql" \
    "NERP.Modules.MasterData/Persistence/Migrations/006_masterdata_product_attributes_media_suppliers_warehouse_rls.sql" \
    "NERP.Modules.MasterData/Persistence/Migrations/007_masterdata_product_governance_logs_import_rls.sql" \
    "NERP.Modules.Pricing/Persistence/Migrations/001_pricing_price_lists_versions_lines_assignments_rls.sql" \
    "NERP.Modules.Pricing/Persistence/Migrations/002_pricing_policies_rounding_publications_rls.sql" \
    "NERP.Modules.Pricing/Persistence/Migrations/003_pricing_evaluations_candidates_offline_packages_rls.sql" \
    "NERP.Modules.Promotion/Persistence/Migrations/001_promotion_campaigns_versions_rules_targets_benefits_approvals_rls.sql" \
    "NERP.Modules.Promotion/Persistence/Migrations/002_promotion_budgets_usage_evaluations_allocations_rls.sql" \
    "NERP.Modules.Promotion/Persistence/Migrations/003_promotion_offline_packages_compatibility_rls.sql" \
    "NERP.Modules.Sales/Persistence/Migrations/002_sales_commercial_carts_snapshots_overrides_rls.sql"
  do
    echo "  -> $rel"
    psql -v ON_ERROR_STOP=1 --username "$POSTGRES_USER" --dbname "$POSTGRES_DB" < "${MIG_ROOT}/${rel}" >/dev/null
  done
fi

echo "[NERP-INIT] Granting least-privilege schema & append-only table access to '${APP_USER}'..."
psql -v ON_ERROR_STOP=1 -v app_user="$APP_USER" --username "$POSTGRES_USER" --dbname "$POSTGRES_DB" <<'SQL'
GRANT USAGE ON SCHEMA platform, iam, masterdata, inventory, procurement, sales, finance, wms, distribution, sfa, compliance_promo, integrations_bi, hr, pricing, promotion TO :"app_user";
GRANT SELECT, INSERT, UPDATE, DELETE ON ALL TABLES IN SCHEMA platform, iam, masterdata, inventory, procurement, sales, finance, wms, distribution, sfa, compliance_promo, integrations_bi, hr, pricing, promotion TO :"app_user";
GRANT USAGE, SELECT ON ALL SEQUENCES IN SCHEMA platform, iam, masterdata, inventory, procurement, sales, finance, wms, distribution, sfa, compliance_promo, integrations_bi, hr, pricing, promotion TO :"app_user";
REVOKE UPDATE, DELETE ON platform.audit_logs, inventory.stock_ledger_entries, finance.journal_entries, finance.journal_lines, hr.payroll_items FROM :"app_user";
SQL

echo "[NERP-INIT] Zero-touch PostgreSQL 16 bootstrap complete (36 migrations, 15 schemas, append-only grants enforced)."
