#!/usr/bin/env bash
# Build the browser once, then publish the requested RIDs serially.
set -euo pipefail
cd "$(dirname "$0")/.."
export DOTNET_CLI_TELEMETRY_OPTOUT=1 NG_CLI_ANALYTICS=false
export NG_BUILD_MAX_WORKERS=1 DOTNET_PROCESSOR_COUNT="${DOTNET_PROCESSOR_COUNT:-2}"
if [[ $# == 0 ]]; then set -- osx-arm64 osx-x64 linux-x64 win-x64; fi
for rid in "$@"; do
  case "$rid" in osx-arm64|osx-x64|linux-x64|win-x64) ;; *) echo "Unsupported play target: $rid" >&2; exit 2;; esac
done
mkdir -p artifacts/preview dist
work=$(mktemp -d "$PWD/artifacts/preview/build.XXXXXXXX")
trap 'rm -rf "$work"' EXIT
(
  cd src/Cna.Maproom
  npm ci --no-audit --no-fund
  npm run ng -- build maproom-alpha --configuration production,preview --stats-json --output-path "$work/maproom"
)
for rid in "$@"; do
  dotnet publish src/Cna.OrleansHost/Cna.OrleansHost.csproj -c Release -r "$rid" --self-contained true \
    --artifacts-path "$PWD/artifacts/preview/sdk" -o "$work/$rid" -m:1 \
    -p:CustomAfterMicrosoftCommonTargets="$PWD/scripts/preview/Preview.targets" -p:PublishSingleFile=true -p:PublishTrimmed=false \
    -p:EnableCompressionInSingleFile=false -p:DebugType=None -p:DebugSymbols=false
  python3 scripts/preview/bundle.py pack "$rid" "$work/$rid" "$work/maproom"
done
