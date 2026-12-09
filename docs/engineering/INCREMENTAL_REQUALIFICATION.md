# Impact-based Incremental Requalification

## Purpose and authority

Maintain complete applicable acceptance coverage while executing checks affected by the actual change. An increment's acceptance record can combine new candidate executions with unaffected evidence inherited from earlier revisions. The [WHMS-06A closeout](../acceptance/evidence/WHMS-06A-CLOSEOUT.md) and [WHMS-MAINT-01 closeout](../acceptance/evidence/WHMS-MAINT-01-CLOSEOUT.md) already record accepted incremental evidence. This contract makes the method explicit in shared guidance; each new increment still needs its own impact analysis and evidence review.

Use this contract with [Testing and CI policy](TESTING_CI_POLICY.md), [Development workflow](DEVELOPMENT_WORKFLOW.md), the relevant acceptance cases and Owner decisions. Existing business, security, vendor and production gates remain applicable. Historical Owner waivers apply only to their stated closeouts.

## Three distinct records

| Record | What it establishes | What it must not imply |
|---|---|---|
| Execution receipt | A named check actually ran against identified source/artifacts, fixture and environment, with its observed result | That the check ran on another SHA or environment |
| Reuse disposition | A reviewed delta leaves a specific prior result applicable to the candidate's stated acceptance obligation | That the prior receipt is a new execution or proves previously unverified behavior |
| Composite acceptance receipt | Every applicable obligation is accounted for by candidate executions, justified reused evidence or an explicit unresolved disposition | That all checks ran together on final HEAD, or that local acceptance qualifies production |

Cache reuse concerns build artifacts. Evidence reuse concerns demonstrated behavior and its applicability. Neither implies the other. A cache hit still needs artifact validation; a prior PASS still needs impact and provenance review.

## Required impact plan

Prepare the plan before building historical baselines or starting expensive suites. The plan may be a reviewed PR section or a versioned document; the executed receipt must retain its exact content or hash. Record:

1. **Identity and scope:** increment, candidate full SHA, reviewed base, relevant input cleanliness, applicable gates/case IDs, non-goals and target environment. The PR base is useful context but does not replace each evidence baseline below.
2. **Complete deltas:** for every inherited evidence source, its original tested SHA and the full change to the candidate. Account for source, schema/migrations, dependencies and lockfiles, generated assets, configuration, runtime/toolchain, publish inputs, test harness and independent oracle. Do not decide solely from business-file paths or the latest commit.
3. **Coverage decisions:** map each applicable case or bounded group to execution, evidence reuse, NOT_APPLICABLE, NOT_VERIFIED or BLOCKED. Explain why each reused behavior is unaffected and why any exclusion is valid. Shared changes can require broad regression even when business files are unchanged.
4. **Execution inputs:** selected suite entry points and arguments, required baseline source SHAs and artifact identities, effective toolchain and environment, SQL/browser requirements, and required raw outputs. Prepare only the baselines these selections need. Existing runner granularity can require a broader invocation than the ideal case set; disclose that rather than silently skipping checks.
5. **Evidence references:** original receipt location, tested SHA, artifact/archive and manifest hashes where applicable, fixtures, environment/toolchain, counts, failures, verification extent and accepted limitations. A link alone does not establish payload integrity or applicability.
6. **Review and resources:** reviewer/disposition, expected bounded workload, phase timings and disk measurements to collect, cleanup boundary and preserved evidence. Documentation review alone does not prove a resource improvement.

A minimal coverage table is:

| Gate / cases | Disposition | Execution or original tested SHA | Delta and rationale | Evidence / verification limits |
|---|---|---|---|---|
| Named affected obligation | EXECUTE | Candidate SHA | Explain changed inputs and required checks | Record actual receipt after execution |
| Named unaffected obligation | REUSE_EVIDENCE | Original tested SHA | Explain complete delta and unaffected scope | Preserve original receipt, hashes, environment and limits |
| Named unresolved obligation | NOT_VERIFIED or BLOCKED | Relevant SHA, if known | State missing evidence or blocker | No PASS until resolved |
| Excluded obligation | NOT_APPLICABLE | Candidate SHA | State why outside this increment's applicable scope | No execution claimed |

These are planning/receipt dispositions, not a replacement for existing gate or increment statuses. A planned EXECUTE becomes observed PASS/FAIL with an actual receipt; a planned reuse is not accepted until its evidence and rationale are reviewed.

## Rules for execution and reuse

- Execute affected checks on the candidate and preserve the published artifact identity and effective inputs actually used. Where a later reviewed SHA differs only by documentation, retain the true tested SHA and review the full intervening delta; do not call it a new execution.
- Reuse evidence only for the behavior, fixture, environment and acceptance level it demonstrates. A runtime/toolchain or harness change requires explicit analysis of its effects; unchanged business source alone is insufficient. Reuse of a guard test is not evidence that a changed guard executed correctly.
- Keep the original tested SHA, receipt content, hashes, expected/actual observations and failed attempts. Verify the evidence available for review and state exactly what was inspected or rehashed. An inherited limitation remains a limitation; an accepted historical receipt does not acquire stronger independent verification through copying.
- Missing payload/provenance needed for the claimed scope, invalid hashes, ambiguous identity, unresolved impact or a failed required check cannot silently become PASS. Mark the affected obligation NOT_VERIFIED or BLOCKED and either obtain valid evidence, execute the needed checks or resolve the blocker. Do not edit an old manifest to make an artifact appear to belong to another source or toolchain.
- Do not aggregate overlapping checks as additional independent passes. Show newly executed counts separately from reused groups. Explicitly identify retries and failed attempts instead of implying a single all-green run.
- Expand execution to the full applicable suite when dependencies or impact cannot be bounded, or when an acceptance contract expressly requires that run. If trustworthy coverage still cannot be established, block the affected gate. Full WHMS-06A is available when justified; it is not an unconditional per-increment command.
- An unexpected skip, cancellation or incomplete selection of a required check is a failure of coverage. Planned evidence reuse is a distinct documented disposition, not a skipped execution relabeled PASS. Required hosted CI remains governed by its existing workflow and branch requirements.

## Final candidate, merge and closeout

Refresh the impact plan after every relevant candidate change, including review fixes and harness changes. The final composite record names the final reviewed SHA and includes separate execution and reuse tables, complete delta dispositions, unresolved gates, actual CI SHAs/outcomes, reviewer findings and Owner acceptance where required. Preserve the distinction between LOCAL_VERIFIED, CI_VERIFIED, native Linux and TARGET_HOST_VERIFIED.

If a merge has a new SHA, verify tree/relevant-input equivalence to the reviewed candidate and record the actual relationship. A changed tree requires renewed impact analysis. A documentation-only follow-up can retain prior qualified inputs with a recorded delta; it cannot claim a new runtime execution. Verify main CI separately after merge. G-DEPLOY and go-live require their own WHMS-06B evidence and authorization.

## MAINT-01 precedent and DEV-02 boundary

MAINT-01 reused MAINT-04 business qualification and unaffected DEV evidence from `7b9c53dbc88338d3a964f0567f9044978a9d1cd8`, while executing affected guard, build/publish, runtime and targeted DEV filesystem checks at the final reviewed candidate. Its closeout records the deltas, failed attempt and retry, original evidence hashes, independent-review limits and explicit Owner acceptance without another full WHMS-06A run. Use that record as an example of evidence accounting, not a reusable decision about a different change.

The [DEV-02 engineering contract](WHMS-DEV-02.md) plans selection support, resource measurements, shared build artifacts and incremental build improvements. Manual reviewed plans can apply this policy before those tools exist. The [single-toolchain Owner decision](../decisions/DEV-02-SINGLE-TOOLCHAIN.md) permits preproduction historical `net10.0` sources to be rebuilt with the current exact pinned toolchain. Such a build has an original source SHA and distinct effective inputs/toolchain; its new receipt must say so. Historical tested-runtime facts remain unchanged, and old binary execution is not inferred from source compatibility. DEV-02 implementation and all its new acceptance cases remain PLANNED / NOT_VERIFIED until executed and reviewed.
