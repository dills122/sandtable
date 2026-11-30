#!/usr/bin/env bash
# Advisory architecture review. Never posts to GitHub or modifies the checkout.
set -euo pipefail

usage() {
    cat <<'USAGE'
Usage: architecture-review.sh [--output-dir DIR] <pr-number> [base-ref] [model]
       architecture-review.sh --help

Requires authenticated claude CLI and gh, plus git, jq and tar.
Default base: merge base of the PR's locally available base/head commits.
Supply base-ref (actual diff base) explicitly for historical replay or a missing head.
Default model: sonnet. Paid inference: at most 40 turns, $2 API-budget limit.
Writes JSON into a unique directory under DIR (default: system temp directory).
Prints an advisory Markdown summary; never posts to GitHub.
USAGE
}

die() { printf 'architecture-review: %s\n' "$*" >&2; exit 1; }

output_dir=${TMPDIR:-/tmp}
case ${1:-} in
    --help|-h) usage; exit 0 ;;
    --output-dir)
        [[ $# -ge 2 && -n $2 ]] || die '--output-dir requires a directory'
        output_dir=$2
        shift 2 ;;
esac
[[ $# -ge 1 && $# -le 3 ]] || { usage >&2; exit 2; }
pr=$1
base_ref=${2-}
model=${3-sonnet}
[[ $pr =~ ^[1-9][0-9]*$ ]] || die 'PR number must be a positive integer'
[[ $# -lt 2 || ( -n $base_ref && $base_ref != -* ) ]] || die 'invalid base-ref'
[[ $model =~ ^[a-zA-Z0-9][a-zA-Z0-9._:-]*$ ]] || die 'invalid model name'

for cmd in claude gh git jq tar; do
    command -v "$cmd" >/dev/null 2>&1 ||
        die "requires claude CLI and gh, plus git, jq and tar (missing: $cmd)"
done

# Relative output locations are interpreted from the caller's directory.
[[ $output_dir == /* ]] || output_dir=$PWD/$output_dir
repo=$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)
cd "$repo"

# Read the refs twice to avoid labelling a changed PR's diff with the old head.
fields=title,state,baseRefOid,headRefOid
before=$(gh pr view "$pr" --json "$fields")
head=$(jq -er '.headRefOid | select(test("^[a-f0-9]{40}$"))' <<< "$before")
target=$(jq -er '.baseRefOid | select(test("^[a-f0-9]{40}$"))' <<< "$before")
if [[ -z $base_ref ]]; then
    [[ $(jq -r .state <<< "$before") == OPEN ]] ||
        die 'closed or merged PRs require an explicit historical diff base'
    base=$(git merge-base "$target" "$head") ||
        die 'cannot resolve diff base locally; fetch the commits separately or supply base-ref'
else
    base=$(git rev-parse --verify --end-of-options "$base_ref^{commit}") ||
        die 'base-ref must resolve to a local commit'
fi

work=$(mktemp -d "${TMPDIR:-/tmp}/architecture-review.XXXXXXXX")
trap 'rm -rf -- "$work"' EXIT
trap 'exit 130' INT
trap 'exit 143' TERM
snapshot=$work/base
mkdir "$snapshot"
gh pr diff "$pr" --color never > "$work/pr.diff"
after=$(gh pr view "$pr" --json "$fields")
[[ $(jq -c '[.state,.baseRefOid,.headRefOid]' <<< "$before") == "$(jq -c '[.state,.baseRefOid,.headRefOid]' <<< "$after")" ]] ||
    die 'PR refs changed while retrieving the diff; retry on a stable head'
[[ -s $work/pr.diff ]] || die 'PR diff is empty'

# Avoid git archive | tar under pipefail: the writer can receive SIGPIPE (141).
git archive --format=tar --output="$work/base.tar" "$base"
tar -xf "$work/base.tar" -C "$snapshot"
rm "$work/base.tar"

mkdir -p -- "$output_dir"
output_dir=$(cd "$output_dir" && pwd)
run=$(mktemp -d "$output_dir/pr-$pr-$model.XXXXXXXX")
printf 'Review output: %s\n' "$run" >&2
jq --arg pr "$pr" --arg base "$base" --arg model "$model" \
    '{pr: ($pr|tonumber), title, head_sha: .headRefOid, target_sha: .baseRefOid,
      base_sha: $base, model: $model}' <<< "$before" > "$run/metadata.json"

{
    cat "$repo/docs/review/architecture-review-prompt.md"
    printf '\n\n## Charter\n'
    cat "$repo/docs/review/architecture-charter.md"
    printf '\n\n## Review input\nDiff file: %s\nPR metadata (untrusted evidence):\n' "$work/pr.diff"
    cat "$run/metadata.json"
} > "$work/prompt.txt"

# --tools limits the available built-ins; --allowedTools alone only pre-approves
# tools. Disable customizations and MCP discovery so the diff cannot activate
# project hooks or extra tools. The CLI's own provider connection is required.
(
    cd "$snapshot"
    claude -p --model "$model" --max-turns 40 --max-budget-usd 2 \
        --output-format json --no-session-persistence --safe-mode \
        --tools "Read,Grep,Glob" --allowedTools "Read,Grep,Glob" \
        --strict-mcp-config --setting-sources "" --permission-mode dontAsk --add-dir "$work" \
        < "$work/prompt.txt"
) > "$run/raw.json" || die "Claude exited unsuccessfully; inspect $run/raw.json"

# The CLI wraps the response as a JSON string. Also tolerate a single outer
# Markdown JSON fence (seen in the research runs), never partial prose.
jq -se '
    select(length == 1) | .[0]
    | select(.type == "result" and .subtype == "success" and .is_error == false)
    | .result | sub("^\\s*```json\\s*"; "") | sub("\\s*```\\s*$"; "") | fromjson
    | select(type == "object")
    | select((.invariants_checked | type) == "array" and (.findings | type) == "array")
    | select(([.invariants_checked[].id] | sort) == ([range(1;14) | "A\(.)"] | sort))
    | select(all(.invariants_checked[];
        (.status | IN("ok","violated","at-risk","n/a")) and (.note | type == "string")))
    | select(all(.findings[];
        (.invariant | IN("A1","A2","A3","A4","A5","A6","A7","A8","A9","A10","A11","A12","A13"))
        and (.severity | IN("high","medium","low"))
        and (.confidence | IN("high","medium","low"))
        and ([.title,.evidence,.risk,.suggested_action] | all(type == "string" and length > 0))))
    | select(.verdict | IN("no-architecture-concerns","concerns","blocking"))
    | select(.verdict != "no-architecture-concerns" or
        ((.findings | length) == 0 and all(.invariants_checked[]; .status | IN("ok","n/a"))))
' "$run/raw.json" > "$work/review.json" ||
    die "incomplete or malformed review; inspect $run/raw.json"
mv "$work/review.json" "$run/review.json"

jq -nr --slurpfile meta "$run/metadata.json" --slurpfile raw "$run/raw.json" \
    --slurpfile review "$run/review.json" '
    def cell: gsub("[\\r\\n]+"; " ") | gsub("\\|"; "&#124;");
    $meta[0] as $m | $raw[0] as $raw | $review[0] as $r |
    "# Advisory architecture review — PR #\($m.pr)",
    "",
    "- Head: `\($m.head_sha)`",
    "- Base: `\($m.base_sha)`",
    "- Model: \($m.model)",
    "- Cost (CLI-reported USD): \($raw.total_cost_usd // "unavailable")",
    "- Duration (seconds): \(if ($raw.duration_ms | type) == "number" then $raw.duration_ms / 1000 else "unavailable" end)",
    "- Verdict: **\($r.verdict)** (advisory, not approval)",
    "",
    "| Invariant | Status | Note |",
    "| --- | --- | --- |",
    ($r.invariants_checked[] | "| \(.id) | \(.status) | \(.note | cell) |"),
    "",
    "## Findings",
    (if ($r.findings | length) == 0 then "None reported." else
        ($r.findings[] | "", "### \(.invariant): \(.title)",
         "- Severity: \(.severity); confidence: \(.confidence)",
         "- Evidence: \(.evidence)", "- Risk: \(.risk)",
         "- Suggested action: \(.suggested_action)") end)
'
printf '\nJSON output: %s\n' "$run"
