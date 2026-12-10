# WHMS-DEV-02C — Implementation entry and bounded qualification

**Historical implementation handoff, 2026-12-10 (UTC+07); DEV-02C is CLOSED (LOCAL VERIFIED / PR CI VERIFIED / OWNER ACCEPTED).** The delivered results and aggregate gate acceptance are in the [DEV-02C closeout](../acceptance/evidence/WHMS-DEV-02C-CLOSEOUT.md). DEV-02B implementation merge: `aed32c98b9b8891533f559ab32c6f526216032a8`. Start an independent C PR from current main after B closeout and verification of merge-SHA main CI. This is an engineering handoff, not implementation or a new Owner policy.

Read the [B closeout](../acceptance/evidence/WHMS-DEV-02B-CLOSEOUT.md#owner-accepted-closeout), [engineering contract](WHMS-DEV-02.md), [C01–C06 acceptance](../acceptance/WHMS-DEV-02.md), [roadmap](../roadmap/WHMS-DEV-02-ROADMAP.md), [Task 6](../superpowers/plans/2026-12-09-whms-dev-02.md) and [incremental requalification](INCREMENTAL_REQUALIFICATION.md). Respect the current exact pins and approved single-toolchain policy.

## Starting point

A/B evidence retains its original execution identities. B supplies an immutable v2 shared publish cache, current-toolchain historical rebuilds, isolated consumers, bounded same-key contention and trial recovery mappings. Its fixed workload had 2 cold preparations, 6 warm hits, zero warm rebuilds and slower phase totals in all four observations than A. Do not use the two remediation cold/warm runs to replace the fixed benchmark. Inspect the original phase receipts and actual project targets before choosing the measured bottlenecks. Preserve the post-generation `TransformRunTSBuild` guarantee. No numerical speedup is preauthorized.

## Execution order

| Stage | Scope | Acceptance |
|---|---|---|
| Entry | Clean main; inventory actual dependency, codegen, TS and build inputs, imported targets, effective identity and all reused tested-SHA deltas; write impact plan. | A/B boundaries |
| Dependency reuse | Validate complete locked installation and exact package/lock/tool/platform/config inputs. Missing dependencies, changed inputs or interrupted/failed install invalidate reuse. Preserve locked restore. | C01 |
| Generation/bundling | Skip only validated matching inputs and outputs. Re-enumerate new, renamed and deleted generated files after generation. Generator, compiler and TS failures cannot advance a valid success stamp. | C02/C03 |
| Qualified vs quick loop | Compare qualified clean and incremental Release outputs with exact effective inputs, generated/static assets, input/dependency audits and runtime checks. Keep mutable quick-loop output distinct from immutable trial publication; preserve restart without rebuild. | C04/C05 |
| Bounded comparison | Repeat the fixed protocol: one cold, three warm; candidate and compatible historical baseline with the same 37 named assertions each, plus no-op Release control. Same laptop/toolchain, declared external-cache state and individual observations. | C06 |

Use the smallest measured changes. Optional fixture caching requires separate measured justification. Existing Task 6 file names are proposals, not mandatory new interfaces if a smaller implementation satisfies the contract. Use disposable exported sources and workspaces. No business-rule, migration, vendor or unrelated dependency upgrade, no production changes, no Owner trial-data changes and no automatic merge.

## Impact and evidence

- Include actual dependency/tool/configuration, imported targets, generated membership and build-driver changes in invalidation. Never rewrite an old cache key or manifest to claim a new effective identity. Preserve B cold contention, partial publication, copy isolation, lease and cleanup protection.
- Execute C01–C05 positive, no-op, mutation and failure cases, applicable exact pin, vendor, generator-failure, cache/build and consumer-provenance guards, and real SQL/runtime and affected browser/asset checks. Expand business/recovery suites only if full impact deltas justify it; no blanket 06A rerun or waiver.
- C06: compare original A/B observations, record skipped/executed work, phases, preparation counts, cache dispositions, validated inventory and logical retained bytes by category. Label unmeasured allocated bytes, I/O and peaks. Report any slower outcome honestly; remove unjustified complexity or explicitly disposition its tradeoff.
- Provide a new external raw evidence ZIP plus SHA-256, final tested SHA/tree, complete deltas, impact plan, commands/toolchain, success/failure receipts, input/output/stamp identities, raw affected SQL/browser evidence, original reused hashes and required PR CI. Verify manifest hashes. Record post-test documentation changes separately and preserve all original tested SHAs. Unavailable historical 06A archives are not new inherited PASS.
- Track laptop verification, independent review, required CI and Owner acceptance as separate closeout results. At entry G-DEV-EFFICIENCY and G-DEPLOY were NOT_VERIFIED; the [aggregate closeout](../acceptance/evidence/WHMS-DEV-02C-CLOSEOUT.md#whms-dev-02-aggregate-closeout--g-dev-efficiency) now records G-DEV-EFFICIENCY PASS. G-DEPLOY remains NOT_VERIFIED; WHMS-06B.1 remains the independent production track.
