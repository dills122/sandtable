#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")/app"
umask 077
export DOTNET_ENVIRONMENT=Development ASPNETCORE_ENVIRONMENT=Development
export DOTNET_CLI_TELEMETRY_OPTOUT=1 SANDTABLE_PREVIEW_BROWSER=1
exec ./Cna.OrleansHost --play
