#!/usr/bin/env bash
set -euo pipefail

codex="https://codex.fellowshipanalyzer.com/api/export"
out="$(cd "$(dirname "$0")/.." && pwd)/codex-export"
mkdir -p "$out"
for file in entities.jsonl settings.json; do
  curl --fail --silent --show-error --location --user-agent "FellowshipSim/1.0" -o "$out/$file.part" "$codex/$file"
  mv "$out/$file.part" "$out/$file"
done
curl --fail --silent --show-error --user-agent "FellowshipSim/1.0" -o "$out/export.json" "$codex"
echo "Codex export $(sed -E 's/.*"build":"([^"]*)".*/\1/' "$out/export.json") in $out"
