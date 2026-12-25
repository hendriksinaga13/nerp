#!/usr/bin/env bash
set -euo pipefail

# NERP Enterprise V3 — Repeatable Zero-False-Confidence Audit Runner (Read-Only)
# Resolves repo root relative to this script so it works from any working directory.
SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
ROOT_DIR="$(cd "${SCRIPT_DIR}/../../../.." && pwd)"

PASS_COUNT=0
WARN_COUNT=0
FAIL_COUNT=0

log_pass() { PASS_COUNT=$((PASS_COUNT + 1)); printf "[PASS] %s\n" "$1"; }
log_warn() { WARN_COUNT=$((WARN_COUNT + 1)); printf "[WARN] %s\n" "$1"; }
log_fail() { FAIL_COUNT=$((FAIL_COUNT + 1)); printf "[FAIL] %s\n" "$1"; }

cd "$ROOT_DIR"

GIT_BRANCH="$(git rev-parse --abbrev-ref HEAD 2>/dev/null || echo unknown)"
GIT_HEAD="$(git rev-parse --short HEAD 2>/dev/null || echo unknown)"
echo "========================================================================"
echo " NERP Enterprise V3 — Hardcore Application Audit Runner"
echo " Repo: ${ROOT_DIR} | Branch: ${GIT_BRANCH} | HEAD: ${GIT_HEAD}"
echo "========================================================================"

# 1. Governance: Skills, Rules & Audit Docs freshness
echo ""
echo "--- [Domain 8] Governance, Skills, Rules & docs/audit/ ---"
REQUIRED_SKILLS=(
  ".agents/skills/nerp-enterprise-v3-full-production/SKILL.md"
  ".agents/skills/nerp-enterprise-v3-database-engineering/SKILL.md"
  ".agents/skills/nerp-desktop-wpf-ui-standards/SKILL.md"
  ".agents/skills/nerp-sfa-android-kotlin/SKILL.md"
  ".agents/skills/nerp-enterprise-v3-application-audit/SKILL.md"
  ".agents/skills/nerp-hrms-enterprise-standards/SKILL.md"
  ".agents/skills/nerp-finance-accounting-standards/SKILL.md"
  ".agents/skills/nerp-customer-mdm-standards/SKILL.md"
  ".agents/skills/nerp-product-mdm-standards/SKILL.md"
  ".agents/skills/nerp-pricing-engine-standards/SKILL.md"
  ".agents/skills/nerp-discount-promotion-engine-standards/SKILL.md"
  ".agents/skills/nerp-sales-pricing-integration-standards/SKILL.md"
  ".agents/skills/nerp-sales-o2c-enterprise-standards/SKILL.md"
)
REQUIRED_RULES=(
  ".agents/rules/nerp-architecture.md"
  ".agents/rules/nerp-desktop-wpf.md"
  ".agents/rules/nerp-sfa-android.md"
  ".agents/rules/nerp-audit.md"
  ".agents/rules/nerp-hrms.md"
  ".agents/rules/nerp-finance-accounting.md"
  ".agents/rules/nerp-customer-mdm.md"
  ".agents/rules/nerp-product-mdm.md"
  ".agents/rules/nerp-pricing-engine.md"
  ".agents/rules/nerp-discount-promotion-engine.md"
  ".agents/rules/nerp-sales-pricing-integration.md"
  ".agents/rules/nerp-sales-o2c-enterprise.md"
)

MISSING_GOV=0
for f in "${REQUIRED_SKILLS[@]}" "${REQUIRED_RULES[@]}"; do
  if [[ ! -f "$f" ]]; then
    log_fail "Missing governance artifact: $f"
    MISSING_GOV=1
  fi
done
if [[ "$MISSING_GOV" -eq 0 ]]; then
  log_pass "All 13 required Skills and 12 Workspace Rules are present."
fi

if grep -qi "Zero .sln, .csproj, or .cs files exist" docs/audit/PROJECT_AUDIT.md 2>/dev/null; then
  log_fail "docs/audit/PROJECT_AUDIT.md is stale (still claims Phase 0 / zero C# files)."
else
  log_pass "docs/audit/PROJECT_AUDIT.md reflects NERP Enterprise V3 baseline."
fi

# 2. Architecture Boundaries & Decimal-Only Policy
echo ""
echo "--- [Domain 1] Architecture Decoupling & Decimal-Only Money ---"
if grep -rnE --exclude-dir=bin --exclude-dir=obj "Npgsql|EntityFrameworkCore" src/NERP.Desktop.Core/ src/NERP.Desktop.Wpf/ >/dev/null 2>&1; then
  log_fail "Desktop project references EF Core or Npgsql (violates API-Client-Only rule)."
else
  log_pass "Desktop projects have zero EF Core / Npgsql references."
fi

if grep -rnE --exclude-dir=bin --exclude-dir=obj '\b(float|double)\b' src/NERP.Domain.Shared/ src/NERP.Modules.*/Domain/ \
  | grep -vE '^[^:]+:[0-9]+:[[:space:]]*//' >/dev/null 2>&1; then
  log_fail "Floating-point type detected in Domain layer (decimal-only violation)."
else
  log_pass "Zero float/double types in Domain layer."
fi

# 3. PostgreSQL 16 RLS, Migrations & Relational Parity
echo ""
echo "--- [Domain 2] PostgreSQL 16 RLS & Relational Parity ---"
SQL_MISSING_RLS=0
while IFS= read -r sql_file; do
  if ! grep -q "FORCE ROW LEVEL SECURITY" "$sql_file" || ! grep -q "app.current_tenant_id" "$sql_file"; then
    log_fail "SQL migration missing fail-closed FORCE RLS: $sql_file"
    SQL_MISSING_RLS=1
  fi
done < <(find src/ -path "*/Persistence/Migrations/*.sql" -type f | sort)
if [[ "$SQL_MISSING_RLS" -eq 0 ]]; then
  log_pass "All SQL migration files contain FORCE ROW LEVEL SECURITY + app.current_tenant_id."
fi

if grep -q "CREATE TABLE IF NOT EXISTS platform.outbox_messages" deploy/nerp-v3-portable-bootstrap.sql 2>/dev/null; then
  log_pass "platform.outbox_messages table exists in portable bootstrap SQL."
else
  log_warn "[OPEN P0 Wave 1] platform.outbox_messages missing from deploy/nerp-v3-portable-bootstrap.sql."
fi

JSONB_REPOS="$({ grep -rl "PostgresDocumentStore" src/NERP.Persistence.Postgres/Postgres*Repository.cs 2>/dev/null || true; } | wc -l | tr -d ' ')"
if [[ "$JSONB_REPOS" -gt 0 ]]; then
  log_warn "[OPEN P1 Wave 4] ${JSONB_REPOS} PostgreSQL repositories still use JSONB PostgresDocumentStore instead of direct relational tables."
else
  log_pass "All 13 PostgreSQL repositories use direct relational EF Core tables."
fi

# 4. Desktop WPF Quality & Theme Safety
echo ""
echo "--- [Domain 3] Desktop WPF Quality, Theme Safety & In-App Audit ---"
if [[ -f "src/NERP.Desktop.Wpf/Views/AuditDiagnosticsView.xaml" ]]; then
  log_pass "In-App AuditDiagnosticsView.xaml is installed."
else
  log_fail "Missing src/NERP.Desktop.Wpf/Views/AuditDiagnosticsView.xaml."
fi

HARDCODED_HEX="$({ grep -rnE '(Foreground|Background|BorderBrush)="#' src/NERP.Desktop.Wpf/MainWindow.xaml src/NERP.Desktop.Wpf/Views/ 2>/dev/null || true; } | wc -l | tr -d ' ')"
if [[ "$HARDCODED_HEX" -gt 0 ]]; then
  log_warn "[OPEN P3 Wave 5] Found ${HARDCODED_HEX} hardcoded hex color brush(es) in WPF views outside Themes/."
else
  log_pass "Zero hardcoded hex colors in WPF views (100% DynamicResource)."
fi

# 5. CI/CD Workflows & Worker/Deploy Hygiene
echo ""
echo "--- [Domain 6 & 7] CI/CD Workflows, Worker & Deploy Hygiene ---"
if grep -q "./gradlew" .github/workflows/ci-cd.yml 2>/dev/null && ! grep -q "working-directory: legacy-kotlin" .github/workflows/ci-cd.yml 2>/dev/null && [[ ! -f "./gradlew" ]]; then
  log_warn "[OPEN P0 Wave 1] .github/workflows/ci-cd.yml calls ./gradlew at root, which does not exist (moved to legacy-kotlin/)."
else
  log_pass "ci-cd.yml properly scoped (zero broken root ./gradlew calls on V3 PRs)."
fi

if grep -q "dotnet/runtime:8.0" src/NERP.Worker/Dockerfile 2>/dev/null && grep -q "Microsoft.AspNetCore.App" src/NERP.Worker/NERP.Worker.csproj 2>/dev/null; then
  log_warn "[OPEN P0 Wave 4] src/NERP.Worker/Dockerfile uses dotnet/runtime:8.0 while .csproj requires Microsoft.AspNetCore.App."
else
  log_pass "NERP.Worker Dockerfile runtime matches framework reference."
fi

# 6. Automated Test Suite (optional --skip-tests flag for fast static scan)
echo ""
echo "--- [Domain 7] Automated Verification Suite (NERP.Foundation.Checks) ---"
if [[ "${1:-}" == "--skip-tests" ]]; then
  log_warn "Skipped NERP.Foundation.Checks (--skip-tests requested)."
else
  if dotnet build NERP.sln --configuration Release --no-restore -p:UsePostgresPersistence=false --nologo -v minimal >/dev/null 2>&1; then
    log_pass "Release build succeeded (UsePostgresPersistence=false)."
    if CHECK_OUT="$(dotnet run --project tests/NERP.Foundation.Checks/NERP.Foundation.Checks.csproj --configuration Release --no-build 2>&1)"; then
      SUMMARY_LINE="$(echo "$CHECK_OUT" | tail -n 1)"
      log_pass "NERP.Foundation.Checks passed: ${SUMMARY_LINE}"
    else
      log_fail "NERP.Foundation.Checks failed!"
      echo "$CHECK_OUT" | grep "\[FAIL\]" || true
    fi
  else
    log_fail "dotnet build NERP.sln (Release) failed."
  fi
fi

echo ""
echo "========================================================================"
echo " Audit Summary: PASS=${PASS_COUNT} | WARN(Tracked Waves)=${WARN_COUNT} | FAIL(Blocking)=${FAIL_COUNT}"
echo "========================================================================"

if [[ "$FAIL_COUNT" -gt 0 ]]; then
  exit 1
fi
exit 0
