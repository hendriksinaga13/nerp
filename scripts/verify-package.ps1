$ErrorActionPreference = "Stop"
$root = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path

$requiredFiles = @(
  ".agents\skills\nerp-enterprise-v3-full-production\SKILL.md",
  ".agents\skills\nerp-enterprise-v3-full-production\references\decision-register.md",
  ".agents\skills\nerp-enterprise-v3-full-production\references\engineering-standards.md",
  ".agents\skills\nerp-enterprise-v3-full-production\references\domain-catalog.md",
  ".agents\skills\nerp-enterprise-v3-application-audit\SKILL.md",
  ".agents\skills\nerp-enterprise-v3-database-engineering\SKILL.md",
  ".agents\rules\nerp-architecture.md",
  "deploy\nerp-v3-portable-bootstrap.sql",
  "docs\00-product-blueprint.md",
  "docs\03-database-blueprint.md",
  "prompts\00-project-initialization.md"
)

$missing = @()
foreach ($file in $requiredFiles) {
  if (-not (Test-Path (Join-Path $root $file))) { $missing += $file }
}

if ($missing.Count -gt 0) {
  Write-Host "PACKAGE INCOMPLETE. Missing:" -ForegroundColor Red
  $missing | ForEach-Object { Write-Host " - $_" }
  exit 1
}

Write-Host "PACKAGE STRUCTURE OK. All $($requiredFiles.Count) required V3 files found at: $root" -ForegroundColor Green
