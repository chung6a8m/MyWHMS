# WHMS-DEV-03B laptop evidence

**CLOSED (LOCAL VERIFIED / PR CI VERIFIED / MAIN CI VERIFIED / OWNER ACCEPTED) — 2026-12-10 (UTC+07).** DEV03-B01–B06 are Owner accepted. Both current selections passed natively at `db8c7270517fd04acbbbf60f932da7fc289e18dd`; final reviewed PR `db363a75fc234195dc0c32d0148c232f304a14c3` merged as `3965ff87f9a80b60052ab1d50b5ea56588804ad6` with an identical tree. Final PR CI passed 4/4 and separate main push CI is 4/4 PASS. [Owner-accepted closeout](#owner-accepted-closeout) · [Acceptance](../WHMS-DEV-03B.md) · [Scope contract](../../engineering/WHMS-DEV-03B.md) · [Merged PR #35](https://github.com/chung6a8m/MyWHMS/pull/35).

## Tested identities and scope

| Identity | Value |
| --- | --- |
| Reviewed base | `89d606168bbe0862fe8f83c6a29bbad529fd0602` |
| Original Linux script-tested SHA and tree | `8a50ee52825c1b9dfb814a9658100786d08b40d8` / `98011dc787da5239777107714045123d3bf2da11` |
| Initial hosted delivery with Windows test failure | `0a030806d94005027c35c85e5a9deea9d6e5722d` |
| Corrected script and hosted CI SHA | `bb69d53fb3cbaf94d587d38c9371db753a96abed` |
| Passing native SHA and tree | `db8c7270517fd04acbbbf60f932da7fc289e18dd` / `4924ab1f424020d25bac84add32bb3f59bdf0382` |
| Passing plan file SHA-256 | `481ec100dc28005929bd3df6147225ee854c93da05954a0b5c31c0b194c98547` |
| Passing plan embedded UTF-8 SHA-256 | `3dfad1099acc7729dfaf3327fd2611c020c0a1cc07483becbcf7791d027f7b4d` |
| Passing Release build key | `598147533656873e8f4bda102fee63187d1de3c718c477206763a906967db030` |
| Candidate manifest SHA-256, 567 files | `4702834d29a674d61eeca0df14e4e42b1a40e2dd6d5aa6792fa75a67649c7c8a` |
| Independently rehashed cached `MyWHMS.Web.dll` SHA-256 | `ace7c823ea0e69161aa2b8f650d82d5d5deaa0d0e504219a60b50be59a93f071` |

Windows x64 10.0.26300, PowerShell 7.7.0, .NET SDK 10.0.405, .NET and ASP.NET Core 10.0.16, SQL Server Express LocalDB 15.0.4382.1, Node v24.23.0, npm 11.21.3 and Chrome 158.0.8127.108. The coordinator used the existing Node toolchain through a process PATH prefix and restored PATH, TEMP and TMP. The candidate inputs were clean at each execution. The passing 37-path impact plan accounts for the complete reviewed-base delta and has two `EXECUTE` obligations with empty arguments and one candidate artifact. Each `ValidateOnly` call recorded zero executions. Qualification cache metadata, scratch contents, and LocalDB registrations and directories matched before and after validation.

The selected runner executed inventory then browser without overlap. It prepared one Release artifact at the candidate SHA per attempt. Each preparation was a cache `MISS` for its distinct SHA and build key in the existing DEV-03A cache. Both suites in each attempt copied the same manifest. The qualifying run used 126,928 ms for preparation. Its scope is `current-business` and both child receipts specify `historicalUpgrade = NOT_EXECUTED`.

## Native results

| Suite | Observed result |
| --- | --- |
| Current inventory, WHMS-06A | **19/19 groups PASS**. Seven current fixture processes emitted 1,236 passing lines, including 84 golden and six replay checks. All 35 corruption cases in nine groups and 91 before/after fingerprint log pairs were verified. Fresh, after-fixture, and repeat each matched the same independently specified 28 migration versions. The fresh fixture ran `HistoricalInventoryContracts` and both transaction-sensitive writes rejected with their original SQL errors. |
| Current master data and Chrome | **6/6 main groups and 198 Chrome checks PASS**. All 12 feature flags and 12 browser receipts were present, with the same Chrome version and empty `pageErrors`. The repeat preserved warehouse and profile sentinels and matched the fresh 28-version sequence. The HTTP fixture emitted 2,001 passing lines, including 17 PDF admission checks and browser output. Master-data and warehouse contracts emitted 57 and 42 passing lines. The run retained 23 document, 32 master, two Todo and two profile XLSX downloads. Purchasing and sales each recorded nine expected console errors under existing assertions. |

The 204 normalized master-data passes count six named groups and 198 named browser checks. Fixture output line counts are separate observations and can include checks already counted by the browser receipts.

| Final receipt | SHA-256 |
| --- | --- |
| `current-inventory.json` | `ac1c190900dc49039f325120adfcc97952de5d07632319d85cbb08a8e8403369` |
| Inventory `current-business-raw.zip` | `50b23ad1828399e9f94d8e7f6270573767f45c0eb8f624bb49e709dc52460893` |
| `current-browser.json` | `59c861c4142cdd519f42de014a1dfc4e75a1c6ecf5d7c3c231ea42650172ddd5` |
| Master-data `current-business-raw.zip` | `414cc7a173ff30d8dead325818434fdf0b87c213103ab5c70d863f55038b0f66` |

Each normalized raw reference was rehashed. The coordinator checked 313 inventory and 128 master-data index entries against the original files and their ZIP copies, then checked the ZIP hashes against the normalized receipts. The passing receipt pair has zero failed or skipped checks. The consolidated receipt records local `PASS` and leaves hosted CI to its separately declared jobs.

## Failures, retries and historical impact

| Tested SHA | Windows execution, UTC+07 | Result |
| --- | --- | --- |
| `bb69d53fb3cbaf94d587d38c9371db753a96abed` | 12:46:43–12:54:45 | Inventory received SQL 3918 in the frozen-quantity probe. Transfer reversal restored In transit under a confirmation that remained on screen, and the locator timed out. |
| `a25ba4fcbb383b0b493b70aff09b308481f78f48` | 12:58:03–13:04:50 | Inventory passed all 19 groups with the first transaction correction. Transfer Dispatch timed out using focus as the confirmation readiness signal. |
| `03cae5d500f057f98a760df8f0acb8a05703c99e` | 13:08:26–13:12:55 | The frozen-quantity check passed. Another rejected direct write received 3918. Purchasing timed out when its stale-save alert remained open after the OK click. |
| `db8c7270517fd04acbbbf60f932da7fc289e18dd` | 13:16:18–13:28:15 | Both selected scopes passed after the shared fixture corrections. |

A small disposable SQL diagnostic reproduced 3918 in autocommit and reached the expected synthetic 51061 with an explicit transaction and preserved row. A focused transfer diagnostic on a verified copy of the `a25ba4f` publish passed eight real Chrome checks with an event-based confirmation wait and showed that focus could be elsewhere. It prepared zero new publishes. Diagnostic and selected receipts retain different scopes.

The retry delta from `bb69d53` changes test fixtures only. The nonbaseline inventory rejection probes now execute in explicit per-probe transactions and retain every expected rejection and persisted-value check. The Chrome fixtures wait for Bootstrap's shown event and dialog closure. The commercial barrier still releases its held response before awaiting closure. An independent read-only review compared the original traces, screenshots, equivalent current runner bodies, pinned Serenity/Bootstrap behavior and historical fixture mode branches. Both shared current runner blocks and the full orchestrator match the base. The optional historical commercial browser probes share the timing changes and retain the original assertions with the same pinned dialog assets. The historical SQL branches and baseline source identities match the reviewed sources. The four selected plans performed zero historical preparations or upgrades. Prior accepted history stays anchored to its original evidence. See [script evidence and source preservation](WHMS-DEV-03B-IMPLEMENTATION.md#source-preservation-and-independent-review).

## Cleanup, storage and archive

All four selected attempts and both diagnostics removed their owned scratch and disposable LocalDB resources. Before/after comparisons preserved all 53 existing registrations and 279 existing LocalDB directories. The selected attempts touched only `InventoryFresh` and `MasterDataFresh` in their new LocalDB instances. Diagnostics used `tempdb` and a fresh `MasterDataFresh` in separate disposable instances. The two Owner-deleted paths remained absent.

| Observed roots | Retained logical bytes before | Retained logical bytes after | Delta |
| --- | ---: | ---: | ---: |
| 34 identified roots in total | 14,318,161,061 | 17,700,288,492 | +3,382,127,431 |
| Qualification cache, included above | 838,583,807 | 4,192,921,137 | +3,354,337,330 |
| DEV-03B evidence root, included above | 145,004 | 27,788,883 | +27,643,879 |

The first-before and final-after snapshots sum file lengths before packaging. They exclude reparse entries, can count hardlinked names, and include earlier reports and the shared dependency roots. Transient candidate copies, fixture builds and disposable SQL files still occur. Allocated bytes, peak occupancy and SSD host writes were unavailable.

The local archive `%LOCALAPPDATA%/MyWHMS/Evidence/WHMS-DEV-03B/WHMS-DEV-03B-laptop.zip` is **8,298,851 bytes** with SHA-256 `32f72175992b1335e31dbb370648fbd46cb23825514e470be05e20efb80f35fa`. ZIP CRC and SHA-256 verification covered 454 payloads. It contains the impact plans, commands, environments, normalized and child receipts, indexed raw archives, build manifests, snapshots and failed attempts. Its payload excludes complete source exports, publish trees, bin/obj/node_modules, dependency caches and database files.

Independent read-only native evidence review reproduced the archive digest and all 454 payload hashes. It checked both suites' 441 indexed originals against the ZIP copies, normalized references, candidate and plan identity, actual assertion groups and migration vectors, cleanup and storage limits. It also rehashed the actual cached manifest and application DLL. Its runtime and storage conclusions come from receipts and file inspection. The reviewer found no blocker in the laptop evidence.

## Hosted CI and delivery delta

The four required jobs passed on the earlier corrective `bb69d53` PR delivery. The archived hosted metadata keeps that exact SHA and the [original source](https://github.com/chung6a8m/MyWHMS/actions/runs/48479699586) and [build/runtime](https://github.com/chung6a8m/MyWHMS/actions/runs/48479699523) runs. The final native run's selected receipt records those job names as `NOT_VERIFIED` in the local CI field; that original receipt is unchanged. Live GitHub review separately confirmed all four jobs at evidence delivery `4dded153cb59463defcb5d56c05cc5d704904b4a`, tree `98e425ce66a61c3a2504ce7dea6c8e1a6f12a2dc`. [PR checks](https://github.com/chung6a8m/MyWHMS/pull/35/checks).

| Required job at `4dded153cb59463defcb5d56c05cc5d704904b4a` | Observed result |
| --- | --- |
| Verify source (ubuntu-latest) | [PASS](https://github.com/chung6a8m/MyWHMS/actions/runs/48488136857/job/148952053701) |
| Verify source (windows-latest) | [PASS](https://github.com/chung6a8m/MyWHMS/actions/runs/48488136857/job/148952053288) |
| Build and runtime (ubuntu-24.04) | [PASS](https://github.com/chung6a8m/MyWHMS/actions/runs/48488136962/job/148952054034) |
| Build and runtime (windows-2025) | [PASS](https://github.com/chung6a8m/MyWHMS/actions/runs/48488136962/job/148952054512), including qualification path/current-contract/selected-routing verification |

The evidence delivery `db8c727` to `4dded153` changes exactly `docs/INDEX.md`, `docs/acceptance/ACCEPTANCE_MATRIX.md`, `docs/acceptance/WHMS-DEV-03B.md`, this evidence record, `docs/engineering/LAPTOP_WORKFLOW.md`, `docs/roadmap/INCREMENTS.md` and `docs/roadmap/ROADMAP.md`. These status and link updates preserve the tested application, fixtures, dependency locks, toolchain and workflow inputs. The native receipts retain `db8c727`.

## Independent PR review — 2026-12-10

**No blocking finding. DEV03-B01–B06 are technically ready for Owner acceptance within the documented current-business scope.** Three read-only review tracks covered inventory, browser/storage and provenance, with a separate check of the uploaded archive and live GitHub jobs. The review did not execute uploaded scripts or repeat native SQL/Chrome qualification.

- Recomputed the uploaded archive's exact size and SHA-256 above and all 454 unique payload hashes. ZIP path, entry and CRC checks passed.
- Recomputed all four file-plan and embedded-plan hashes; verified the candidate/base/tree identities and the complete Git delta path sets of 25, 27, 27 and 37 paths. Each attempt retains its own FAIL/PASS disposition and SHA.
- Recomputed each candidate build key, source and effective-input inventory against Git. Verified preparation and both suite manifest copies agree. The final 567-file manifest, build key and recorded application DLL hash agree across the evidence.
- Verified the final 313 inventory and 128 master-data indexed payloads inside their raw ZIPs, expanded originals where supplied, normalized raw references and aggregate receipt hashes. The two raw ZIPs contain 314 and 129 entries respectively, including their indexes.
- Independently inspected all 19 inventory groups, 35 mutation cases and exact error numbers, 91 before/after fingerprint pairs, the 28-version vectors and current fixture output. The 14 inventory SQL oracle hashes and the remaining master-data guard/oracle hashes match the tested Git source.
- Independently inspected all six master-data groups, twelve feature flags, twelve Chrome receipts and 198 named checks, preserved sentinels, PDF admission and 59 XLSX outputs. Expected purchasing/sales console failures remain checked against their exact expected lists.
- Reviewed the native fixture corrections against `bb69d53`: explicit SQL transaction preconditions and dialog lifecycle synchronization retain the original business statements, expectations and assertions. Full orchestration and historical SQL branches remain; current execution is not new historical qualification.
- Recomputed storage from the first-before and last-after raw snapshots. The retained increase is 3,382,127,431 logical bytes across all four attempts; 3,354,337,330 bytes (about 99.18%) are the four distinct candidate cache entries. It is not a per-run figure or a measurement of SSD writes. Final ZIP packaging occurs after those snapshots.
- Verified unchanged observed LocalDB registrations/directories and recorded preexisting SQL-file metadata, empty owned scratch and restored process environment. These metadata comparisons do not constitute a content-hash audit of every preexisting database.

The uploaded package deliberately excludes the cached application DLL and complete publish tree. This remote review verifies their recorded hashes, source/build provenance and receipt agreement; it does not independently rehash the live laptop binary or observe the original browser/SQL processes. The earlier cached-DLL rehash is a recorded laptop observation. Allocated bytes, peak occupancy and SSD host writes remain unavailable. There is no comparable full-history storage run from which to claim a measured saving or SSD-lifetime improvement.

This review follow-up changes only `AGENTS.md`, `docs/engineering/WHMS-DEV-03B.md`, `docs/acceptance/WHMS-DEV-03B.md` and this record: status, fixture-impact explanation, evidence/CI identities and review limits. The complete native-to-review delta therefore contains the seven delivery documents above plus the two additional guidance files. No tested executable, dependency, toolchain, SQL oracle or CI input changes. Consistency, link and delta review applies; another native campaign is not required for these documentation changes. The PR records the review-delivery SHA and its own hosted CI separately, preserving both `db8c727` native execution and `4dded153` reviewed CI.

At the time of this independent review, Owner acceptance and merge authorization were pending, PR #35 was draft and no merge/main CI had occurred for DEV-03B. The later [Owner-accepted closeout](#owner-accepted-closeout) records the subsequent authorization and results. DEV-03A's existing acceptance is unchanged.

## Owner-accepted closeout

**CLOSED (LOCAL VERIFIED / PR CI VERIFIED / MAIN CI VERIFIED / OWNER ACCEPTED) — 2026-12-10 (UTC+07).** The Owner explicitly accepted the reviewed result, authorized [PR #35](https://github.com/chung6a8m/MyWHMS/pull/35) to merge, and requested main CI verification and closeout with the correct SHA for each evidence stage:

> Tôi chấp nhận kết quả DEV-03B và cho phép merge PR #35. Hãy ghi nhận Owner acceptance, kiểm tra CI trên main sau merge và cập nhật closeout với đúng SHA của từng bằng chứng.

DEV03-B01–B06 are **6/6 Owner accepted within their documented current-business scopes**. B01 covers one shared candidate; B02/B03 cover actual current inventory and complete master-data/HTTP/Chrome; B04 is source preservation and synthetic full routing, with no new historical execution; B05/B06 cover strict evidence, cleanup, storage, independent review and required hosted CI. Acceptance includes the disclosed retained-storage increase and measurement limits. It is distinct from the earlier workflow-policy approval.

### Evidence identities retained

| Evidence stage | Actual source SHA | Git tree / scope |
| --- | --- | --- |
| Original cloud script execution | `8a50ee52825c1b9dfb814a9658100786d08b40d8` | `98011dc787da5239777107714045123d3bf2da11`; 123 contract assertions, path/plan/routing/provenance fixtures; no native business execution. |
| Initial hosted delivery | `0a030806d94005027c35c85e5a9deea9d6e5722d` | `2d4fdc7305e7b71a04798343e8d3786335eed5d7`; original Windows test-platform restoration failure retained. |
| Corrected cloud script/CI delivery | `bb69d53fb3cbaf94d587d38c9371db753a96abed` | `61457a4d37684c913f101483d5dfb1df3e27381a`; 125 contract assertions and 4/4 hosted jobs. Its later first native attempt remains FAIL. |
| Passing native Windows/LocalDB/Chrome execution | `db8c7270517fd04acbbbf60f932da7fc289e18dd` | `4924ab1f424020d25bac84add32bb3f59bdf0382`; two current selections PASS; original three failed aggregate attempts remain recorded above. |
| Initial laptop evidence delivery / PR CI | `4dded153cb59463defcb5d56c05cc5d704904b4a` | `98e425ce66a61c3a2504ce7dea6c8e1a6f12a2dc`; seven-document delivery delta; PR CI 4/4. |
| Accepted final reviewed PR / PR CI | `db363a75fc234195dc0c32d0148c232f304a14c3` | `07f9a4ca8862ed6bc8261f7bcba1022028882a25`; independent review and documentation synchronization; PR CI 4/4. |
| Implementation merge / main push CI | `3965ff87f9a80b60052ab1d50b5ea56588804ad6` | `07f9a4ca8862ed6bc8261f7bcba1022028882a25`; identical to accepted final PR tree; main CI PASS, 4/4. |

The merge parents are `89d606168bbe0862fe8f83c6a29bbad529fd0602` and `db363a75fc234195dc0c32d0148c232f304a14c3`. The expected-head merge and independent Git-object comparison verified **zero changed paths** from accepted PR HEAD to merge. This establishes source equivalence, not a new laptop execution or independently rehashed publish equivalence. The complete native-to-final-PR documentation delta remains the nine files enumerated in the review above.

The original archive remains **8,298,851 bytes**, SHA-256 `32f72175992b1335e31dbb370648fbd46cb23825514e470be05e20efb80f35fa`. Independent review verified all 454 outer payload hashes, the final 313 inventory and 128 master-data indexed payloads, plan/source/build identities and actual assertions. Raw receipts, archives and failed attempts were not changed by acceptance or closeout. The package excludes live publish payloads and databases; recorded binary hashes were correlated, while the actual cached-DLL rehash remains a laptop observation.

### Final PR CI and independent main CI

At final reviewed PR SHA `db363a75fc234195dc0c32d0148c232f304a14c3`, [source run 48491554246](https://github.com/chung6a8m/MyWHMS/actions/runs/48491554246) and [foundation run 48491554242](https://github.com/chung6a8m/MyWHMS/actions/runs/48491554242) passed all four required jobs. Marking the accepted draft ready caused the source workflow's declared `ready_for_review` trigger to run two source jobs again at the **same SHA**: [run 48494069416](https://github.com/chung6a8m/MyWHMS/actions/runs/48494069416), Ubuntu job `148971849725` and Windows job `148971849509`, both PASS before merge. The foundation workflow did not repeat for that event.

Main CI was independently checked at exact implementation merge `3965ff87f9a80b60052ab1d50b5ea56588804ad6`. Both workflows are `push` runs on `main` with that `head_sha`; their outcome is **PASS (4/4 jobs)**.

| Main job | Run / job | Outcome |
| --- | --- | --- |
| Verify source (ubuntu-latest) | [48494250792 / 148972455473](https://github.com/chung6a8m/MyWHMS/actions/runs/48494250792/job/148972455473) | PASS |
| Verify source (windows-latest) | [48494250792 / 148972455869](https://github.com/chung6a8m/MyWHMS/actions/runs/48494250792/job/148972455869) | PASS |
| Build and runtime (ubuntu-24.04) | [48494250727 / 148972455822](https://github.com/chung6a8m/MyWHMS/actions/runs/48494250727/job/148972455822) | PASS |
| Build and runtime (windows-2025) | [48494250727 / 148972455541](https://github.com/chung6a8m/MyWHMS/actions/runs/48494250727/job/148972455541) | PASS |

The Windows qualification routing, build/publish, runtime SQL and migration/scaffold steps succeeded. Ubuntu runtime SQL succeeded; Windows-only routing/scaffold steps were skipped by their declared platform conditions. Hosted verification inspects live workflow/job/step outcomes; it does not claim independent rehashing of a new CI artifact set. This CI evidence remains separate from the original laptop archive review.

### Accepted limits and documentation follow-up

Current evidence remains `scope = current-business` and `historicalUpgrade = NOT_EXECUTED`. The 19 inventory groups, 35 mutation cases, 28-version migration vector, six master-data groups and 198 Chrome checks retain their original native SHA. B04 preserves full/historical support without creating a new historical PASS. Prior DEV-02, DEV-03A and full-business acceptance retain their original evidence. No G-DEPLOY or production go-live qualification follows from this closeout.

The four-attempt campaign retained **3,382,127,431 additional logical bytes**, of which **3,354,337,330 bytes** are four candidate cache entries. These pre-packaging snapshots do not measure allocated storage, peak use, SSD host writes or a saving against a comparable full-history run. The Owner-deleted wd2c/wd2r roots remain outside the measurement. Observed cleanup and existing-registration/directory/file-metadata comparisons are preserved; they do not constitute content hashing of every protected database.

This authorized closeout follows the merge and changes only `AGENTS.md` and Markdown under `docs`: acceptance/status, Owner decisions, roadmap/index, this closeout and the implementation-plan completion note. Application, fixture, SQL oracle, dependency, generated asset and workflow inputs are unchanged. No runtime result is relabeled to this later documentation commit. Its actual delivery SHA and any separate hosted CI are recorded on [PR #35](https://github.com/chung6a8m/MyWHMS/pull/35); the merge-CI table above remains tied to `3965ff87f9a80b60052ab1d50b5ea56588804ad6`.
