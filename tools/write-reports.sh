#!/usr/bin/env bash
set -euo pipefail

if [ $# -ne 1 ]; then
  echo "Usage: tools/write-reports.sh <patch>" >&2
  exit 2
fi
patch=$1
cd "$(dirname "$0")/.."
if [ ! -d "profiles/$patch" ]; then
  echo "profiles/ has no $patch folder." >&2
  exit 1
fi

mkdir -p reports
profiles=()
for file in "profiles/$patch"/*.simc; do profiles+=(--profile "$file"); done
for format in html json; do
  dotnet run --project src/FellowshipSim.Cli -c Release -- "${profiles[@]}" --dungeon Default --iterations 5000 --threads 4 --format "$format" --output "reports/$patch.$format"
done
