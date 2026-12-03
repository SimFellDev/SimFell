#!/usr/bin/env bash
set -euo pipefail

cd "$(dirname "$0")/.."
dotnet build src/FellowshipSim.Core -c Release --no-incremental -p:RegenerateCodex=true -nologo -v:q
