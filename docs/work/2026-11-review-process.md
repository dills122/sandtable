# Review process and optional OpenCodeReview — November 2026

This dated note records present practice and the review hardening proposed in
[#732](https://github.com/dills122/sandtable/issues/732). The
[contributor guide](../../CONTRIBUTING.md) remains the general workflow; the
[optional OCR runbook](../runbooks/optional-code-review.md) owns detailed pilot operations.

## Today: review and merge gates

- Request Orchestrator's native reviewer on every PR when ready; address findings and request
  another pass for the changed head. Record review verdict and exact head SHA. The isolated
  AI reviewer is useful for catching defects, but its approval is not human or GitHub approval.
- Run focused local tests, contract/authority and affected-consumer checks as applicable; require
  exhaustive exact-head CI, including aggregate verification. Merge as green: merge only the
  reviewed head with all required checks green and findings addressed; a new commit needs fresh
  evidence. Attempt-keyed proof currently requires full same-head CI reruns after infrastructure
  failures, not partial retries. Do not mistake a CI rerun for a fix to a failing assertion.
- Most engine changes have been AI-authored and AI-reviewed. Static review and passing tests can
  share omissions. The human architecture/contract checkpoint proposed in #732 is additional
  work, not something already completed.

## When to request optional OCR scrutiny

Select ready PRs changing event contracts/versions, Host dispatch, authority or validators,
owner offer derivation, or replay/persistence. Also consider substantial fog/seat or Maproom
interaction changes per the existing runbook. Prefer a stable head after focused checks pass.
OCR is a paid, advisory second pass, not mandatory CI or a merge approval.

## Request a pass

1. Confirm the PR is **ready (non-draft)**, targets `main`, and its head is in the **same repository**.
   The repository owner alone applies `ocr-scrutiny`; the label is explicit authorization for
   that paid run. The Sandtable Actions secret must be configured.
2. The [workflow](../../.github/workflows/open-code-review-pilot.yml) uses `pull_request_target`
   on the label event and reads its workflow and rules from trusted `main`. It runs the pinned
   `alibaba/open-code-review` action via OpenRouter (`openai/gpt-5.4-mini`, medium effort), with a
   750,000-token soft cap per run (the final round can exceed it), one review group at a time,
   a 45-minute timeout, sticky summary and incremental/checkpoint ranges. Selected PR content
   and review context are sent to the provider.
3. Each paid run needs a fresh owner label event. Pushes, ready toggles and Actions reruns do
   not trigger another paid review. For a new head the owner removes and re-adds the label on the
   ready PR; treat every re-application as a potential charge, even on the same head if the prior
   checkpoint is incomplete. Remove the label when finished.

## Current scope is limited

The tracked [OCR rule](../../.opencodereview/rule.json) includes C# `tests/**`, Maproom unit specs
and e2e tests, Python verifier tests under `.github/scripts`, and Python tests, schemas and
Markdown under `docs/specs`. Exclusions include generated Maproom clients, fixture/golden data,
work/review/research notes and lockfiles. **Production `src/` implementation is not in the
pilot's admitted scope.** A label on a Core or Host PR today may review associated tests and
contracts, not its production implementation. Do not interpret zero selected files as a clean
source review.

[#732](https://github.com/dills122/sandtable/issues/732) proposes widening the include list to
`src/Cna.Core` and `src/Cna.OrleansHost`, excluding generated code, and adjusting review background
as needed. That needs a separate reviewed PR merged to trusted `main` before it affects the
pilot. Monitor actual cost against the soft cap. No scope/configuration change is made here.

## Read and record the result

Open the workflow run and OCR's sticky PR summary/inline findings. Confirm reviewed head SHA,
range mode/reason, checkpoint (including `checkpoint_after`), selected/completed/failed file
counts and any budget/time truncation. A stale, partial or skipped review is not a full review,
and success exit status alone is not proof of coverage. Reproduce concrete findings, fix or
explain each disposition, and keep regular native review and exact-head CI current.

Record a short PR note for each requested pass: run link and reviewed SHA; model, actual range
and scope/counts; partial/failure status; input/output tokens or provider charge; accepted and
rejected findings with rationale; fix/test evidence and maintainer time. Compare with native
review and CI for the same head to judge whether OCR found distinct material issues or saved
review time. If no OCR pass was requested, say so when helpful; it is optional, not approval.

## Advisory architecture review pilot

Run the [local architecture review aid](../review/README.md) on the next ten risk PRs to
check cross-file architecture concerns. The [charter](../review/architecture-charter.md),
[structured prompt](../review/architecture-review-prompt.md) and
[runner](../../scripts/architecture-review.sh) complement native review, OCR and deterministic
CI, without replacing any gate. Record findings and dispositions in the PR note; no automatic
posting, workflow or label change.

## Before Technical Preview (proposed human checkpoint)

Arrange human review of event contracts and version transitions, the save-compatibility policy
and retained-game behavior, source-derived data and licensing notices, and Host admission,
authority and fog boundaries. Record reviewer, reviewed revision, findings and dispositions.
Neither AI review nor green CI substitutes for this checkpoint. See the
[engineering hardening register](2026-11-engineering-hardening-register.md) for the related gates.
