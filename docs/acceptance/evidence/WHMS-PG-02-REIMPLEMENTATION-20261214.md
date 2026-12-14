# WHMS-PG-02 reimplementation after recovery search — 2026-12-14

## Entry and status

**IN_PROGRESS / NOT_VERIFIED. Task 7 and PG-02 are not complete.**

The Owner requested continuation from `v2` at `0b872b75e8d50dd764d50d8e6e594d0b9c97543a`, prioritizing recovery of `1dcff9fbea5c9feb71595d37a968571da12bd9a6`. This record supplements the [original recovery checkpoint](WHMS-PG-02-RECOVERY-CHECKPOINT-20261214.md); it does not replace its historical identities or claim recovery of the missing source.

A fresh clone on 2026-12-14 has the exact remote commit and its actual Git history. Local object checks and bounded archive searches have not found the missing checkout, original application publication or original Task 2–7 raw evidence. GitHub's commit-object endpoint also returns 404 for `1dcff9f`. No historical result is relabeled as a new execution.

At the recovery entry, the published application was still the PG01 foundation. Task 1's independent PG02 contracts and artifact harness were present, while the Task 2–7 implementation was absent. Task 2 has now been recreated and its closed Schema set has new focused evidence; independent review is Approved after the I1 correction at `7ea73dd2`. Task 6 warehouse scope now has new Scope47 and covering Schema170 focused evidence at `8fcd43c3`; its independent source review is Approved. Task 3 native Name integration now has new complete Names134 evidence at `07bd6e35`, including real sync/async prechecks after a demonstrated interface-dispatch fix; independent review is Approved. Task5 UOM/history now has original Uom53 focused evidence at `377d88b9`, with an explicit new-pair numeric projection disposition and independent review Approved. Task4 numbering/remaining projections now have new Catalog71 evidence at `a12ef49e`, with independent review pending. Task7 native HTTP still requires reimplementation and new execution.

## New evidence boundary

| Input or obligation | Disposition |
|---|---|
| Original `1dcff9f` source and `d6a5090` publication | Not recovered; no synchronization or artifact-equivalence claim |
| Historical focused Schema/Scope/Names/UOM/Catalog/HTTP results | Preserve in the original checkpoint only; cannot qualify recreated code |
| New development base | Authentic `0b872b75e8d50dd764d50d8e6e594d0b9c97543a` on `v2` |
| Available genuine PG01 source | `65cc659bf12c3a7572edf8b119c77ca340890e1e`; present in fetched history |
| New local PG01 baseline | Exact `65cc659` separately rebuilt and qualified with new hashes; see the [Task 2 record](WHMS-PG-02-TASK2-RECOVERY-20261214.md) |
| Missing local d667 baseline | Do not fabricate it, reuse its hashes, or label a new build as the old publication |
| Task 2–7 verification | New meaningful failing/passing checks and independently reviewed code at new source identities |
| Browser, Full, hosted, affected SQL regressions | Remain required and pending until actual execution/reconciliation |
| Owner result acceptance, main merge, production activation | Not performed or implied |

The complete application/toolchain/workflow delta from `65cc659` to the recovery entry is empty in `src`, `global.json`, `.node-version`, `.github` and `scripts/build/ToolchainPins.ps1`. Task 1 changed the PG adapter/fixture and documentation; those changes retain their published source identities. The rebuilt baseline therefore remains a distinct PG01 source/artifact, while the recreated candidate will acquire its own inputs and receipts.

## Impact and resource plan

Follow the [PG02 specification](../../engineering/WHMS-PG-02.md) and [implementation plan](../../superpowers/plans/2026-12-13-whms-pg02-catalogs.md) with one application implementer and one coordinated heavy operation. This recovery uses a separate checkout; existing unrelated working trees remain untouched. Keep historical SQL Server migration bytes and all dependency/toolchain/profile pins unchanged.

Create the portable qualification runtime and owned disposable PostgreSQL target outside the repository. Use the existing `New-QualificationScratch` and `Remove-QualificationScratch` helpers for publication slots, preserve the original ownership objects, and retain raw receipts, source/input/output hashes and failure logs before retiring reproducible copies. Do not recreate markers on historical paths. The new local baseline uses available exact published PG01 source rather than the missing historical local publication.

Requalify in the dependency order Task 2 schema/upgrade → Task 6 scope → Task 3 names plus its Tax.PercentageText native-read prerequisite → Task 5 UOM/history → Task 4 complete catalog/numbering → Task 7 native HTTP. The plan records the concrete native-handler dependencies and unchanged closed vectors. All shared SQL Server changes retain explicit affected regression obligations. A focused success remains `FOCUSED_PASS` and ineligible for Full qualification.

The original checkpoint corrects the required HTTP vector from 124 to 128 and Full from 587 to 591 with four exact parent rows. Its required ordered Full database phases are fresh, upgrade, scope, names, uom, catalog, http and browser. Carry those corrections into their owning implementation before execution; never convert child counts into extra top-level rows or synthetic Full evidence.

## Execution log

At initial record creation, runtime setup was in progress and no new application build or PG02 execution had run.

The [Task 2 recovery evidence](WHMS-PG-02-TASK2-RECOVERY-20261214.md) now records the exact rebuilt baseline, corrected application/fixture source `7ea73dd2405c45b43afd5ab1bcbbd647d99b1f19`, meaningful REDs, retained failures and final **Schema 170/170 FOCUSED_PASS**. The final receipt is ineligible for Full/composite qualification. Independent task review is Approved after a separately recorded index-expression correction and scoped re-review. The I1 runs use a new owned PostgreSQL target after the original process session became unavailable; earlier evidence retains its original identities. The next source recovery step was Task 6 Scope under the recorded dependency order. All 28 DefaultDB migration files remain byte-identical. Task 7 and PG-02 stay incomplete.


The [Task 6 recovery evidence](WHMS-PG-02-TASK6-RECOVERY-20261214.md) records application/fixture `8fcd43c3427c60cc97890202b2b13645d07292f0`, a retained compiler prerequisite failure, the meaningful native PostgreSQL read RED, and new **Scope47 / covering Schema170 FOCUSED_PASS** results. The source-specific raw/adapter pairs, qualified publication, cleanup and exact numerical audits are preserved. Task 6 independent source review is Approved, with no Critical or Important findings; Names implementation follows under the recorded recovery order. Actual session refresh, SQL Server execution, Browser, Full and hosted qualification remain separate.

The historical HTTP 345-child result is retained only as a reported historical total. The old child-ID vectors were not recovered in the scoped source/document search. Task 7 will freeze a new explicit obligation-to-child ledger and coverage crosswalk before execution; it must cover the approved requirements without padding or dropping cases to imitate the old counts. The four explicit added parent identities and Http128/Full591 remain unchanged. A new child vector will carry its own source and execution identity, not a recovered-evidence claim. The [preserved HTTP recovery ledger draft](../../superpowers/plans/2026-12-14-whms-pg02-http-recovery-ledger-draft.md) is a source-derived preparation proposal only, with explicit final-source freeze gates; its scenario counts are not frozen or executed evidence.

The [Task 3 recovery evidence](WHMS-PG-02-TASK3-RECOVERY-20261214.md) records original native Name/Tax RED, narrow validated UPPER and literal-backslash corrections, the real default-interface sync RED and final **Names134 FOCUSED_PASS** at `07bd6e35e613257b51b6579c6f467803e7fdb77c`. The covering Scope47 at `f2040437` and Schema170 at `8fcd43c3` retain their original tested identities under explicit impact analysis. Every failed attempt, all three qualified Task3 publication documents, cleanup and exact numerical audits are preserved in the new source-bound archive. Independent Task3 review is Approved against the fixed `5cdcca3..07bd6e3` implementation range, with no Critical/Important findings and the existing npm notice retained as Minor. Task5 follows from the final documentary BASE. Task7 and PG02 remain incomplete.

The [Task5 recovery evidence](WHMS-PG-02-TASK5-RECOVERY-20261214.md) records the genuine native Preview RED at fixture `143a5938` against application `07bd6e35`, then new qualified application/fixture `377d88b92fece18ffeced84fc877f881f01f3e93` and original **Uom53 FOCUSED_PASS**. The complete source-bound run covers real locks/races, server isolation/native owner completion and all32 same-host stage/meaning-field rejection children. Exact Decimal reconciliation finds15,204 equal numeric leaves and12 non-equivalent adapter projections among15,216 comparisons, plus411 exact-instant date projections. Only this new receipt pair is enumerated; original raw bytes remain authoritative, the embedded adapter is not numerically equivalent, and no historical allowance is generalized. Original reports and both audits are archived. Independent Task5 review is Approved against the fixed `42a88eb..377d88b` range, with no Critical/Important findings and the known npm notice retained as Minor. Its exact numerical limitation and original-SHA evidence reuse remain explicit. Task4 follows the final documentary BASE. Task7 and PG02 remain incomplete.

The [Browser/Full recovery design draft](../../superpowers/plans/2026-12-14-whms-pg02-browser-full-recovery-draft.md) and [hosted/SQL recovery preflight](../../superpowers/plans/2026-12-14-whms-pg02-hosted-recovery-preflight.md) preserve costly read-only preparation with their actual source-reading identities. They identify the eight real ordered phases, retained negative/cleanup predicates, native browser/XLSX inputs, pinned managed-browser lifetime guarantees and limits, and concrete existing Windows selected-run interfaces. They are not implemented or executed qualification and remain subject to final approved interfaces, source review and actual hosted evidence.

The [Task4 recovery evidence](WHMS-PG-02-TASK4-RECOVERY-20261214.md) preserves native Product/Conversion syntax and allocator OUTPUT RED against application `377d88b9`, then the new qualified `a12ef49ea401abf01e59094a66262899202c2307` and complete **Catalog71 FOCUSED_PASS**. The new raw/adapter pair has5,296 exact numeric leaves, zero mismatches and two same-instant date projections. Its archive retains original attempts and both consumed publication reports. Independent review is pending; no HTTP, SQL Server, Browser, Full or hosted execution is inferred. Task7 and PG02 remain incomplete.

The [external-evidence crosswalk draft](../../superpowers/plans/2026-12-14-whms-pg02-external-evidence-crosswalk-draft.md) preserves source-only preparation at reading BASE `747b50a8` for all23 PG02-12/13/14 external obligations. It identifies the absent SQL RoleRename producer, existing inventory history-freeze stdout producers and the actual provenance/cleanup limits of preserved runtime jobs. It is not an executed or approved Task9 result and must be refreshed against final Task7/8 source.
