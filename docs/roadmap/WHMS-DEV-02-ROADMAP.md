# WHMS-DEV-02 detailed roadmap

**Recorded 2026-12-09.** [Engineering contract](../engineering/WHMS-DEV-02.md) · [Acceptance cases](../acceptance/WHMS-DEV-02.md) · [Owner toolchain decision](../decisions/DEV-02-SINGLE-TOOLCHAIN.md) · [Implementation plan](../superpowers/plans/2026-12-09-whms-dev-02.md).

DEV-02 improves the local build, test and trial workflow. The plan validator, composite receipts and laptop measurements from DEV-02A are **CLOSED (LOCAL VERIFIED / PR CI VERIFIED / OWNER ACCEPTED)**. The selected runner, shared cache, single-toolchain historical rebuild and trial recovery transition are **CLOSED (LOCAL VERIFIED / PR CI VERIFIED / OWNER ACCEPTED)**. Incremental dependency and generated builds are **LOCAL VERIFIED** on the laptop. [DEV-02C laptop closeout](../acceptance/evidence/WHMS-DEV-02C-CLOSEOUT.md). [DEV-02B laptop closeout](../acceptance/evidence/WHMS-DEV-02B-CLOSEOUT.md) [Incremental requalification policy](../engineering/INCREMENTAL_REQUALIFICATION.md) · [DEV-02A laptop closeout](../acceptance/evidence/WHMS-DEV-02A-CLOSEOUT.md)

## Sequence and exit criteria

Each increment starts from current main after its prerequisite merge/closeout, has its own PR and records actual verification. The tasks within an increment are separate reviewable commits; they do not imply independent acceptance of the whole increment.

| Increment | Deliverables | Exit evidence | Depends / status |
|---|---|---|---|
| **WHMS-DEV-02A — Impact plan and resource baseline** | Reviewed plan with per-evidence tested SHA, complete delta, affected gates, selected suites and required baselines; composite receipt that distinguishes new execution from reused evidence; small suite-to-baseline registry; comparable phase/disk measurements | DEV02-A01–A06: plan negative cases, MAINT-01 worked example, honest missing/failure dispositions, final-tree/CI boundaries, bounded local workload measurements | Closed MAINT-01 and approved policy; **CLOSED (LOCAL VERIFIED / PR CI VERIFIED / OWNER ACCEPTED)** |
| **WHMS-DEV-02B — Shared artifacts and selected execution** | Execute only the reviewed selection; prepare only its required baselines; reuse one immutable candidate publish per compatible build input set; current exact .NET 10 toolchain for selected historical sources through an explicit overlay; versioned provenance/cache identity; short process-scoped scratch; safe trial recovery transition and artifact inventory/cleanup | DEV02-B01–B08: selected-run receipts, effective SDK/runtime checks, altered-input and corrupt-cache rejection, concurrent-copy isolation, scratch failure cleanup, isolated real SQL/filesystem restore and protected-artifact negatives | 02A closed. **CLOSED (LOCAL VERIFIED / PR CI VERIFIED / OWNER ACCEPTED)**. |
| **WHMS-DEV-02C — Incremental dependency and generated build** | Measured lockfile-aware dependency reuse; correct npm/codegen/TypeScript invalidation; valid no-op skips; new and deleted generated files handled; errors reach build failure; quick local loop remains distinct from qualified Release publication | DEV02-C01–C06: controlled no-op/change/failure cases, exact final publish provenance and assets, affected runtime/browser checks, bounded before/after resource comparison | 02B closed, **LOCAL VERIFIED** on the laptop |

**DEV-02C** has laptop verification for DEV02-C01–C06. Hosted CI and Owner acceptance are tracked separately. [Implementation entry](../engineering/WHMS-DEV-02C-ENTRY.md). [WHMS-06B.1](WHMS-06B-ROADMAP.md) remains the next production-readiness increment. If both tracks change the same build or runtime contracts, the later PR updates its impact plan against current main and reruns the affected checks.

## DEV-02A — make the selection reviewable

1. Record the candidate, evidence identities and complete deltas before choosing execution scope. Include build scripts, fixtures, generated inputs, schema, package and toolchain changes. A path filter can assist the review; it cannot establish unaffected behavior by itself.
2. Make the smallest explicit registry that maps existing runner selections to required baseline artifacts. A suite that cannot yet be separated safely remains a larger selected unit. Unknown or invalid selection must not default to an empty successful run.
3. Validate inherited receipt hashes and their applicability. Preserve original tested SHAs, environment, limitations and failed attempts. Record new results independently; an accepted composite does not mean every suite executed at candidate HEAD.
4. Measure the existing path before optimizing it. Use actual phase duration and retained byte measurements, with any sampled maximum labelled as observed. Separate test preparation, test execution, durable reports, cache, temporary source/build output and DEV workspace storage.

Use the MAINT-01 closeout as a worked evidence-reuse fixture, including its explicitly accepted final affected checks. Do not claim to rerun MAINT-01 or revalidate an unavailable archive merely by validating a fixture. A mandatory full WHMS-06A run is not a prerequisite for building this plan validator.

## DEV-02B — prepare only artifacts the plan needs

The full qualification entry point prepares the candidate and 14 historical sources on demand. This includes 13 inventory baselines and the warehouse schema baseline previously built inside master-data acceptance. DEV-02B's selected entry point prepares the prerequisites of its reviewed plan and runs the corresponding SQL and browser checks. A solution build and the full qualification entry point are separate commands. [Full orchestration](../../tests/qualification/Invoke-Whms05R.ps1) · [Selection registry](../../tests/qualification/suite-registry.json).

The [Owner decision](../decisions/DEV-02-SINGLE-TOOLCHAIN.md) removes the requirement to preserve every historical source's SDK/runtime pair in preproduction. Current exact pins initially mean SDK **10.0.405**, .NET and ASP.NET Core **10.0.16**, `net10.0`, roll-forward disabled. Historical source identity remains unchanged, while an explicitly recorded build overlay produces a new artifact under that active toolchain. DEV-02B implemented the selected-source overlay, v2 identity and explicit trial recovery mapping. Its accepted Windows evidence qualifies the exercised paths; it does not make an old binary executable on a different runtime or qualify production recovery.

Build cache and acceptance evidence have different retention rules. A valid shared publish can avoid rebuilding identical effective inputs. It cannot supply a new test PASS. Missing or incompatible cache entries are rebuilt when selected; missing qualification evidence is reported as missing or re-executed according to the impact plan. Published files are immutable; each test or DEV release receives its own verified copy before mutable settings or runtime files are written.

Transition the trial workspace only after inventorying releases, backups and references, preparing an explicitly mapped compatible rebuilt release and verifying restore in an isolated workspace. Preserve original release/backup identities and manifests. Never remove the only usable recovery route as cache maintenance. Keep the existing exact-ID, active/reference and ownership checks; do not add automatic database-generation, backup or accepted-evidence deletion.

## DEV-02C — improve work that measurements identify

The current project deliberately restores npm packages for Release and bundles TypeScript after server type generation. Optimizations must preserve locked dependency correctness, newly generated-file inclusion and failure propagation. [Current project targets](../../src/MyWHMS.Web/MyWHMS.Web.csproj).

Start with the phase measurements from A/B. Give dependency installation, generation and bundling their own explicit invalidation inputs and validated outputs. A valid no-op can skip work; a changed lockfile, tool version, generator input, generated file set, build configuration or missing output must invalidate the affected result. Keep qualified publication tied to committed effective inputs; a quick developer loop must not rewrite an immutable trial release or its provenance.

## Bounded measurement and acceptance

Use two fixed comparison workloads: a representative selected qualification with candidate publication and one required historical baseline, and a no-op Release build. Record one defined cold and three warm observations before and after the relevant optimization, on the same laptop/current toolchain with the same functional checks. In 02A invoke the existing runners or a recorded manual sequence; the future 02B wrapper is not a prerequisite. Choose a historical source already compatible with the active pins for this comparison; rebuilding older-pinned sources is qualified separately in 02B, without installing an old runtime merely to benchmark. Plan-validation and controlled generated-type mutations remain correctness cases, not extra mandatory performance workloads.

Use isolated task-owned cold caches and declare external dependency-cache state. Report individual values and environment; these are comparative engineering observations, not statistical capacity claims. Reuse adequate existing baseline observations when their exact conditions are available. Additional repetitions need a concrete unexplained variance or failed criterion. Do not rebuild all 13 historical sources solely to obtain a performance baseline.

Compare equivalent selected coverage, source/toolchain/configuration, fixture data and environment. Explain any different test coverage instead of attributing all saved time to faster compilation. Report phase time, cache hits/misses and preparation counts, bytes retained before and after cleanup, and sampled disk occupancy where collected. Disk byte counts do not measure disk I/O utilization; record that separately only when actually measured. No fixed speedup or disk-reduction percentage is promised before baseline evidence exists.

Exit requires correctness and recorded improvement or an explicit disposition of a measured non-improvement. Do not retain complexity justified only by an assumed performance gain. G-DEV-EFFICIENCY and prior business gates are assessed from the actual evidence and impact scope; no PLANNED case becomes PASS by this roadmap.
