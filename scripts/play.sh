#!/usr/bin/env bash
# Run the prebuilt Host and Maproom together. exec lets the Host receive Ctrl+C directly.
set -euo pipefail
if [[ "$#" -gt 0 ]]; then
  echo 'Usage: scripts/play.sh (SANDTABLE_PREVIEW_SCENARIO=wells-v2|combat-gt1, SANDTABLE_PREVIEW_BROWSER=0 for manual launch, SANDTABLE_LOCAL_PLAY_DATA for save directory)' >&2
  [[ "$#" == 1 && "$1" == --help ]] && exit 0
  exit 2
fi
cd "$(dirname "$0")/.."
host="artifacts/bin/Cna.OrleansHost/release"
if [[ ! -f "$host/Cna.OrleansHost.dll" || ! -f "$host/maproom-client/browser/notices/NOTICE.txt" ]]; then
  echo 'Local build missing. Run scripts/build-play.sh first.' >&2
  exit 1
fi
umask 077
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_ENVIRONMENT=Development ASPNETCORE_ENVIRONMENT=Development
export SANDTABLE_PREVIEW_BROWSER="${SANDTABLE_PREVIEW_BROWSER:-1}"
exec dotnet "$host/Cna.OrleansHost.dll" --play
