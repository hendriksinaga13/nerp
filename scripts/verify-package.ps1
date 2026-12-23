$ErrorActionPreference = "Stop"
$root = (Get-Location).Path

$requiredFiles = @(
  ".agents\skills\nerp-enterprise-v3-full-production\SKILL.md",
  ".agents\skills\nerp-enterprise-v3-full-production\references\decision-register.md",
  ".agents\skills\nerp-enterprise-v3-full-production\references\engineering-standards.md",
  ".agents\skills\nerp-enterprise-v3-full-production\references\domain-catalog.md",
  ".agents\rules\nerp-architecture.md",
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

Write-Host "PACKAGE STRUCTURE OK. Required files found." -ForegroundColor Green
