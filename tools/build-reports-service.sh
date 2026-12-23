#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
case "${1:-arm64}" in
  arm64) sam=arm64 rid=linux-arm64 platform=linux/arm64 ;;
  x86_64) sam=x86_64 rid=linux-x64 platform=linux/amd64 ;;
  *) echo "usage: $0 [arm64|x86_64]" >&2; exit 2 ;;
esac
docker build --platform "$platform" --build-arg SAM_ARCH="$sam" --build-arg RUNTIME_ID="$rid" \
  -f deploy/aws/reports-service.Dockerfile --output type=local,dest=artifacts/reports-service .
ls -l artifacts/reports-service/function.zip
