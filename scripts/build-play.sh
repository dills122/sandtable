#!/usr/bin/env bash
# Developer build, from this checkout. The play command never installs or compiles anything.
set -euo pipefail
cd "$(dirname "$0")/.."
export DOTNET_CLI_TELEMETRY_OPTOUT=1 NG_CLI_ANALYTICS=false
dotnet build src/Cna.OrleansHost/Cna.OrleansHost.csproj -c Release -m:1
(
  cd src/Cna.Maproom
  npm ci --no-audit --no-fund
  npm run ng -- build maproom-alpha --configuration production --output-path ../../artifacts/bin/Cna.OrleansHost/release/maproom-client
)
bundle="artifacts/bin/Cna.OrleansHost/release/maproom-client"
target="$bundle/browser/notices"
mkdir -p "$target"
cp LICENSE "$target/LICENSE.txt"
cp "$bundle/3rdpartylicenses.txt" src/Cna.Maproom/projects/field-atlas/licenses/*.txt "$target/"
cp NOTICE "$target/NOTICE.txt"
