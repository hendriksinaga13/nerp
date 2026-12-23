#!/usr/bin/env bash
set -euo pipefail
SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
cd "$SCRIPT_DIR"

# Jalankan NERP Vendor License Studio (GUI di desktop / Tanya-Jawab di terminal headless)
# Opsional bisa diberi argumen, misal: ./terbitkan-lisensi.sh init  atau  ./terbitkan-lisensi.sh wizard
if [ $# -eq 0 ]; then
  exec ./gradlew :nerp-license:run --quiet --console=plain
else
  exec ./gradlew :nerp-license:run --quiet --console=plain --args="$*"
fi
