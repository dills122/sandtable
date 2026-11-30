# Advisory architecture review

Use the [charter](architecture-charter.md) and [structured prompt](architecture-review-prompt.md)
to look for cross-file architecture regressions that ordinary PR review may miss. Run the local
[runner](../../scripts/architecture-review.sh) on stable, ready risk PRs after focused checks:
event contracts/versions, Host dispatch, authority/fog or validators, owner offer derivation,
replay/persistence, and executor or hot-file changes. Prefer the exact head intended for review.

## Run locally

Requires Bash, Git, authenticated GitHub CLI (`gh`), authenticated Claude Code CLI
(`claude`, with the read-only tool and budget flags), jq and tar. The diff and selected base
code are sent to the model provider; initiate a paid run deliberately.

```bash
scripts/architecture-review.sh --help
scripts/architecture-review.sh --output-dir /tmp/architecture-reviews 724
scripts/architecture-review.sh --output-dir /tmp/architecture-reviews 724 BASE_SHA sonnet
```

By default the script resolves the merge base of the PR's reported base and head SHAs from
local Git objects. Fetch missing commits separately if necessary; for closed/merged PRs or
a missing local head, supply the actual historical diff base commit explicitly. The runner does not fetch,
checkout or change repository state. It archives the base into a fresh temporary directory,
reads the PR diff/title and refs with `gh pr diff/view`, and checks that refs did not move
during retrieval. It invokes Claude in read-only tool mode (Read/Grep/Glob; no shell or web
tools), with a 40-turn and $2 API-budget limit, default model `sonnet`.

A unique run directory under the requested output directory (system temporary directory by
default) contains metadata, raw CLI JSON and validated review JSON on success. The rendered
Markdown summary goes to stdout. A failed/truncated/malformed response is not a clean review;
inspect the retained raw output. The script never posts to GitHub or changes labels, checks,
review state or settings. Tool restrictions are not an OS sandbox; use a trusted local CLI
installation and review only code authorized for the provider.

## Record and dispose

Add a short **architecture review** section to the PR note (manually):

- Reviewed head SHA, base SHA, model, actual cost and duration, verdict, and partial/failure status.
- Each finding: invariant ID, title, evidence and disposition:
  `accepted` (fix and verification), `deferred(issue #)`, or `rejected(reason)`.
- Distinct findings versus native review, OCR or CI; any maintainer time saved or spent on noise.
- Re-run on a changed head when risk remains; never pass off a stale result as current.

This is advisory and never approves a PR. Native Orchestrator review remains required by
project practice, exact-head CI remains required, and the proposed human architecture/contract
checkpoint remains separate. Deterministic tests and planned ratchets (legality equivalence,
event byte pins, file-size and coverage checks) should enforce measurable properties; this
pass looks for cross-file omissions they cannot yet detect. The owner-applied `ocr-scrutiny`
label triggers a separate paid OpenCodeReview pilot, currently scoped to tests and specs,
not production implementation. See the [review process](../work/2026-11-review-process.md)
and [OCR runbook](../runbooks/optional-code-review.md). No label, workflow or CI integration
is added by this aid.

## Evidence and rollout

November 2026 research replayed six merged PRs with Sonnet (21–36 seconds, $0.16–$0.29 per run,
$1.29 total, CLI-reported). Of 16 findings, two were confirmed by later fixes, four matched
known tracked items, five were plausible but unverified, and five were doubtful/out of scope.
The sample is small (n=6) and subject to selection and hindsight bias; those counts are not
a measured production precision or recall rate. The two confirmed findings identified
siblings subsequently fixed in #720 and #723.

A first live run on [PR #724](https://github.com/dills122/sandtable/pull/724) cost $0.24 and
took 34 seconds. It flagged weakened frozen-oracle parity, a duplicated Reserve candidate
predicate and a possible advertised/refused successor Movement choice already tracked in
[#725](https://github.com/dills122/sandtable/issues/725). These are reviewer observations,
not three independently confirmed defects.

Pilot on the next **10 risk PRs**: tally accepted, deferred and rejected findings, novel
material findings versus known/duplicate issues, missed material defects discovered later,
cost, duration and maintainer disposition time. Review the tally before deciding whether to
continue or expand automation. No automatic posting or gating during this pilot.
