#!/usr/bin/env bash
# Verify actual archives. Run the connected browser route once for the native RID.
set -euo pipefail
cd "$(dirname "$0")/.."
inspect_only=false
if [[ ${1:-} == --inspect-only ]]; then inspect_only=true; shift; fi
if [[ $# == 0 ]]; then set -- dist/Sandtable-*.zip; fi
case "$(uname -s)/$(uname -m)" in
  Darwin/arm64) native=osx-arm64 ;;
  Darwin/x86_64) native=osx-x64 ;;
  Linux/x86_64) native=linux-x64 ;;
  *) native=none ;;
esac
work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT
found=false
if "$inspect_only"; then native=none; fi
for archive in "$@"; do
  if [[ ${archive##*/} == "Sandtable-$native.zip" ]]; then found=true; fi
  python3 scripts/preview/bundle.py check "$archive" "$native" "$work"
done
if ! "$inspect_only" && ! "$found"; then
  echo "No native archive for $native. Pass --inspect-only for cross-target checks." >&2
  exit 1
fi
