#!/bin/sh
set -eu

MIG_ROOT="${NERP_MIGRATIONS_ROOT:-/nerp-migrations}"
APP_USER="${NERP_DB_APP_USER:-nerp_app}"

echo "[NERP-INIT] Applying 15 NERP Enterprise V3 PostgreSQL migrations..."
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
  "NERP.Modules.Platform/Persistence/Migrations/004_platform_outbox_and_hardening.sql"
do
  echo "  -> $rel"
  psql -v ON_ERROR_STOP=1 --username "$POSTGRES_USER" --dbname "$POSTGRES_DB" < "${MIG_ROOT}/${rel}" >/dev/null
done

echo "[NERP-INIT] Granting least-privilege schema & table access to '${APP_USER}'..."
psql -v ON_ERROR_STOP=1 -v app_user="$APP_USER" --username "$POSTGRES_USER" --dbname "$POSTGRES_DB" <<'SQL'
GRANT USAGE ON SCHEMA platform, iam, masterdata, inventory, procurement, sales, finance, wms, distribution, sfa, compliance_promo, integrations_bi TO :"app_user";
GRANT SELECT, INSERT, UPDATE, DELETE ON ALL TABLES IN SCHEMA platform, iam, masterdata, inventory, procurement, sales, finance, wms, distribution, sfa, compliance_promo, integrations_bi TO :"app_user";
GRANT USAGE, SELECT ON ALL SEQUENCES IN SCHEMA platform, iam, masterdata, inventory, procurement, sales, finance, wms, distribution, sfa, compliance_promo, integrations_bi TO :"app_user";
REVOKE UPDATE, DELETE ON platform.audit_logs, inventory.stock_ledger_entries, finance.journal_entries, finance.journal_lines FROM :"app_user";
SQL

echo "[NERP-INIT] Zero-touch PostgreSQL 16 bootstrap complete (15 migrations)."
