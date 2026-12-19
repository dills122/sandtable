#!/usr/bin/env bash
set -euo pipefail
case "$(uname -s)" in
  MINGW*|MSYS*|CYGWIN*|Windows*) echo 'Windows: not covered'; exit 0 ;;
esac
umask 077
exec python3 -E -B "$(dirname "$0")/preview/rehearse.py" "$@"
