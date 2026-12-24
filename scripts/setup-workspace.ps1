$ErrorActionPreference = "Stop"

$root = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
$required = @(
  ".agents\skills\nerp-enterprise-v3-full-production\references",
  ".agents\skills\nerp-enterprise-v3-application-audit\references",
  ".agents\rules",
  "docs",
  "prompts",
  "scripts"
)

foreach ($path in $required) {
  New-Item -ItemType Directory -Force -Path (Join-Path $root $path) | Out-Null
}

Write-Host "NERP workspace folders verified/created at: $root" -ForegroundColor Green
Write-Host "This script does not install dependencies or modify application/database files."
