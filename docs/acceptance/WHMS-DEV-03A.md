# WHMS-DEV-03A — Laptop workflow and candidate runtime selection

**CLOSED (LOCAL VERIFIED / PR CI VERIFIED / MAIN CI VERIFIED / OWNER ACCEPTED) — 2026-12-10 (UTC+07).** The Owner accepted DEV-03A and authorized PR #34 to merge. Source and foundation PR CI passed 4/4 at the final reviewed head; main push CI passed 4/4 at the implementation merge. [Owner-accepted closeout](evidence/WHMS-DEV-03A-LAPTOP.md#owner-accepted-closeout). [Laptop evidence](evidence/WHMS-DEV-03A-LAPTOP.md) · [Decision](../decisions/DEV-03-LAPTOP-WORKFLOW.md) · [Operating guide](../engineering/LAPTOP_WORKFLOW.md) · [Implementation plan](../superpowers/plans/2026-12-10-whms-dev-03a.md)

## Scope and source mapping

| Concern | Implementation |
|---|---|
| Shared default paths | scripts/build/QualificationPaths.ps1; selected and full qualification entry points |
| Candidate-only runtime | selected-runtime-candidate in tests/qualification/suite-registry.json; existing runtime adapter and receipt checks in Invoke-Requalification.ps1 |
| Complete routing/storage references | storageRoots in selected-run.json and full qualification.json |
| Small regression checks | Test-QualificationPaths.ps1 and Test-SelectedQualification.ps1; existing Windows CI job |
| Operating policy and retention | LAPTOP_WORKFLOW.md and the dated Owner decision |

There is no application, migration, dependency, toolchain-pin or build-key schema change. Cache/provenance/SQL cleanup implementations remain unchanged. Coordinator scheduling and retirement are operating policy, not automatic global locks or quotas. Actual storage reduction and SSD writes are not established here. DEV-03B remains planned for current-business/historical-replay separation.

## Owner-reported laptop starting state

On 2026-12-10 (UTC+07), the Owner reported manually deleting C:\MyData\wd2c and C:\MyData\wd2r to reclaim disk space before this verification. Their retirement preview and cleanup are no longer tasks for DEV-03A. Do not recreate those roots or their historical builds to reconstruct an inventory or a before/after measurement.

Use the remaining laptop state as the starting measurement for DEV-03A. Pre-deletion contents and reclaimed bytes were not measured by this increment; the earlier 16.52/19.65 GiB estimates remain historical references, not a verified saving attributable to this change. Evidence available only in deleted roots is unavailable unless an intact saved copy is found; its absence cannot supply an inherited PASS. Keep previously accepted historical statuses and tested identities as recorded, without claiming a fresh rehash or a new verification using missing payloads.

## Acceptance cases

| Case | Required result | Current evidence boundary |
|---|---|---|
| DEV03-A01 | Three modes, one heavy coordinator across agents, impact-triggered expensive checks, original evidence identities and protected trial/recovery data | Reviewed workflow and observed single-coordinator handoff; prior independent implementation review retained |
| DEV03-A02 | Shared selected/full defaults; explicit overrides win; invalid override fails without preparation; ValidateOnly creates no preparation roots; existing path/ownership checks remain | Native Windows path and synthetic routing checks passed; actual ValidateOnly made no preparations and both runs used native defaults |
| DEV03-A03 | Candidate-only prepares exactly the candidate, verifies the existing complete runtime proof, rejects missing/failed/mismatched evidence and extra artifacts; existing pair/browser/full routing remains | Candidate-only verified on Windows/LocalDB; negative and alternate routing checks are synthetic |
| DEV03-A04 | One actual Windows/LocalDB candidate-only run and one unchanged-input repeat; both have the existing named runtime assertions; second preparation HIT; no historical artifacts | LOCAL_VERIFIED at `473ce725`; both passed 37/37, observed MISS then HIT with the same key and only the candidate |
| DEV03-A05 | Both run identities and proof hashes, all participating coordinator/subagent roots, retained bytes before/after this verification using the post-cleanup starting state, byte kind, cleanup and leftover reasons | LOCAL_VERIFIED; archive and hashes checked, disposable SQL and scratch cleaned, measured cache and evidence retained. Retirement of the Owner-deleted roots is not applicable |

The Owner accepted DEV03-A01–A05 on 2026-12-10 (UTC+07), within the evidence boundaries above. Cloud script execution, hosted CI, laptop runtime execution, Owner acceptance and main verification are distinct. Existing DEV-02 20/20 and G-DEV-EFFICIENCY acceptance remain on their historical scoped evidence. This increment does not create a new full WHMS-06A or G-DEPLOY PASS.

[Cloud script evidence](evidence/WHMS-DEV-03A-CLOUD.md) records exact tested identity, raw outputs, failed attempts and execution limits.

## Impact and verification plan

Base: 5780473d7f13557de7cfe788c255d9ac7d5a348d. At each tested candidate, record the complete base-to-candidate delta and exact helper/runner/registry/test hashes. Changed orchestration needs path and selection checks; changing the existing Windows job needs its actual CI outcome. Documentation needs consistency and link review. No old baseline preparation or cold/warm performance comparison is selected merely to verify this orchestration patch.

The new runtime selection retains the original assertion and provenance logic. The laptop evidence records the completed candidate-only execution and unchanged-cache repeat as functional reuse checks. Reassess scope if review fixes touch additional inputs.

## Codex laptop handoff

The following prompt records the handoff used for this verification. See the completion record for the observed results.

> Continue WHMS-DEV-03A on branch codex/whms-dev-03a-laptop-workflow in the existing chung6a8m/MyWHMS checkout. Read AGENTS.md, tests/AGENTS.md, docs/engineering/LAPTOP_WORKFLOW.md and this acceptance record. Preserve user changes, record the full checked-out HEAD/tree and compare the actual PR delta with base 5780473d7f13557de7cfe788c255d9ac7d5a348d. Update the scoped impact note if the branch has advanced.
>
> Use one coordinator for all heavy work; subagents may review but do not independently restore, publish, create benchmark caches or prepare historical sources. Keep exact repository toolchain pins. Do not install old runtimes or change pins to obtain a PASS.
>
> The Owner has already manually deleted C:\MyData\wd2c and C:\MyData\wd2r to reclaim disk space. Start the inventory from the remaining task/agent roots, active trial releases, backup references and test leftovers before this verification. This post-cleanup state is the starting measurement. Capture logical or allocated byte counts with the measurement method and exclusions. Do not count overlapping roots/hardlinks twice in an allocated total. A logical-only measurement is acceptable when labelled. Optional SMART snapshots may be taken during this ordinary session if tooling already exists; do not run an SSD benchmark or infer writes/wear from directory size.
>
> Run tests/qualification/Test-QualificationPaths.ps1 and Test-SelectedQualification.ps1 with reports outside the checkout. These are synthetic routing tests and must be labelled separately from real runtime evidence. Use the existing hosted results if they cover unchanged code with valid provenance; still perform the actual laptop steps below.
>
> Create a valid v1 impact plan for the current HEAD with one EXECUTE obligation DEV03-A04, suite selected-runtime-candidate, and only the candidate Release artifact. Use the existing plan contract and validator. Record the full delta and the actual environment; do not invent inherited business PASS or count old runtime-pair evidence as a new single-candidate execution. Track the existing required Windows/Linux source and foundation jobs separately at their actual tested SHA.
>
> Choose one stable shared cache for this project. The default resolver uses LocalApplicationData/MyWHMS/QualificationCache and temp/wq. A process-only absolute WHMS_QUALIFICATION_ROOT may select a short suitable project root, such as C:\MyData\whms-q, with cache/scratch children. If a suitable existing verified cache is reused explicitly, record that choice and separately exercise the resolver's native Windows defaults. The first actual preparation may legitimately be MISS after the manual cleanup; record its observed result. The unchanged-input repeat must be HIT. Do not purge caches to manufacture a cold run. Restore any process environment overrides when finished.
>
> Run Invoke-Requalification.ps1 -Plan <plan.json> -ReportDirectory <fresh-validation-report> -ValidateOnly. Verify no preparation occurred. Then run the same entry point without ValidateOnly, using a fresh report directory. Repeat once with the same HEAD, toolchain, effective inputs and shared cache but another fresh report directory. Make no source edits or commits between these two runs. Use the default roots unless the recorded path decision requires an explicit override.
>
> For each run verify the normalized receipt, raw runtime receipt, named assertion list/results, actual tested SHA, artifact source SHA, assembly hash, build key and publish manifest hash. Expect the existing 37 named runtime assertions for the current runtime runner; investigate any actual change to this set. Exactly one candidate artifact may be prepared; the second run must report HIT for the same effective key. Do not describe synthetic fixture counts as real SQL checks. Do not run the 13 historical inventory builds, full WHMS-06A, C04 or cold-plus-three-warm C06 unless a concrete newly discovered impact requires a documented expansion.
>
> Verify TEMP/TMP restoration, actual disposable SQL cleanup and removal of owned run scratch. Preserve failure receipts and required diagnostic inputs before retiring reproducible leftovers. Keep run reports, manifests and their hashes. Inventory all participating roots again, including the shared cache, reports, exports, subagent paths and relevant test SQL files. Distinguish retained bytes from an unmeasured peak, allocated bytes or SSD writes.
>
> Record the old wd2c/wd2r retirement item as not applicable because the Owner already removed those roots. Do not recreate them, republish historical versions or reconstruct their contents merely to measure the previous state. Pre-deletion bytes and the amount reclaimed are unavailable for this verification; do not present the earlier 16.52/19.65 GiB estimates as newly measured savings or attribute the manual deletion to DEV-03A. If a required old receipt existed only in those roots, record it as unavailable unless an intact saved copy is found; do not invent inherited PASS. Keep accepted historical statuses and tested identities as recorded. Missing proof for a newly selected obligation remains NOT_VERIFIED/BLOCKED rather than being reported as freshly rehashed evidence. Keep cleanup scoped to eligible current entries and disposable artifacts from this verification, using existing exact-entry guards. Preserve remaining MDF/LDF, uploads, backups and trial releases according to their references and ownership.
>
> Deliver one compact evidence archive and update the PR acceptance record on this same branch. Include the plan and hash, full tested identities, environment, commands, raw and composite receipts, manifest/hash list, per-run assertions and preparation/HIT counts, all-root byte inventory, cleanup results, failures/retries and remaining limitations. Exclude complete source exports, bin/obj/node_modules, caches and all publish trees from the archive unless a specific unresolved finding requires them. Preserve original evidence and never relabel it with a new SHA.
>
> If a laptop finding needs a code fix, fix only that scope and rerun affected checks. Do not mark DEV03-A04/A05, the whole increment or a resource saving PASS until the corresponding observations exist. Do not merge the PR as part of this handoff.

## Completion record

The handoff ran at `473ce7252ac20d0126c7306ba8d1fbcaad6921ed`, tree `7f31e21a97a45d6ff2ddd57e061a4a38effb3c50`. The [laptop verification record](evidence/WHMS-DEV-03A-LAPTOP.md) provides the full delivery delta, retained evidence and archive hash, cleanup and storage observations, original review scope and hosted CI links. The final reviewed PR head was `a0956c26d7f0ca4a3ea4d7889568e3314ff5ac27`; its seven-file Markdown delta preserves the tested executable inputs. The Owner explicitly accepted DEV-03A and authorized merge. PR #34 merged at `0c285c915c480b636eb8e0cbe95f34632415b918`, whose tree equals the reviewed head. PR CI and main push CI passed separately, 4/4 jobs at each SHA. The [closeout](evidence/WHMS-DEV-03A-LAPTOP.md#owner-accepted-closeout) records exact identities, job links, independent review and limits. Later documentation commits do not acquire a new laptop execution or inherit a main-CI execution identity.
