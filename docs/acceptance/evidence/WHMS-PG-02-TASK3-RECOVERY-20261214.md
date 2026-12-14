# WHMS-PG-02 Task 3 recovery evidence — 2026-12-14

## Status and scope

**FOCUSED_IMPLEMENTATION_VERIFIED / INDEPENDENT_REVIEW_APPROVED. Complete Names134, including real synchronous and asynchronous native saves, passed at `07bd6e35`. The affected Scope47 result at `f2040437` and unchanged Schema170 result at `8fcd43c3` retain their original tested identities under the bounded impact analysis. Independent source review is Approved. Task 7 and PG-02 remain incomplete.**

This is new execution after the [recovery search](WHMS-PG-02-REIMPLEMENTATION-20261214.md), not recovery of the unavailable `1dcff9f` source or its historical Names result. Task 3 starts from the Task 6 approval/documentary checkpoint `5cdcca39833ef5600ae700c90c84be660fa8e355`. Its closed contract remains **Names134: 125 business observations plus nine harness observations**.

The approved eight named catalogs are Warehouse, UnitMeasure, ProductGroup, CustomerGroup, CustomerCategory, VendorGroup, VendorCategory and Tax. The database key and unique indexes already exist in the reviewed Task 2 schema. This task adds their native precheck/exact-list integration while preserving raw display spelling, Warehouse scope, native broader search and SQL Server paths. R10 also brings forward the Tax.PercentageText dialect projection required by actual Tax List/Retrieve; the Product and ProductUnitConversion projections remain Task 4.

## Source and artifact identities

| Input | Exact identity |
|---|---|
| Task 3 reviewed predecessor / BASE | `5cdcca39833ef5600ae700c90c84be660fa8e355` |
| Initial local fixture freeze | `1b3d22063b3adbc1ea66ba4350c8588abcc32908` |
| Published fixture freeze used for RED | `f6b444c9149a281001990c603c1c0d8099556200` |
| Equal local/published fixture tree | `3a0d89d5307982b681e3f42d13c2dcabf24a8ff7` |
| Unchanged application used for RED | `8fcd43c3427c60cc97890202b2b13645d07292f0` |
| RED application DLL SHA-256 | `f0b3d75cc298c72d3af80a9d224b52f8d416fb52b566c50b938503797db8c776` |
| RED application manifest SHA-256 | `9ea25b8fa16d59a9a577bcfc16fcaff0bb9a37156150f686506b0d0eb32c71bd` |

The RED consumes the immutable qualified Task 6 Default/Release publication. Its build/source evidence remains in the [Task 6 record](WHMS-PG-02-TASK6-RECOVERY-20261214.md). It is not rebuilt or relabeled as the newer fixture SHA. The fixture-only freeze changes CatalogNameCases, Program Names dispatch and the shared finalizer's Names count/admission; it does not change application code or any closed parent vector.

## First recreated production publication

Local production commit `6c8f2060e275c220c9d9b5eecf0f09d1c8c01936` maps to published `e39de5cd5a8fd0e0cdd8c912ef6b678896e73fe3`, with identical tree `353c33032f33f5871fc88ed849dc914fdada0c53`. Its 13 files comprise the three Name helpers, eight list integrations, Tax projection and the fixture warning/R12 security changes. The closed parent vector is unchanged.

`pg02-task3-build1` qualified the actual Default/Release publication at `e39de5cd` (full SHA above): compiler/MSBuild reported zero warnings and zero errors; generated-code and dependency-lock parity passed; stderr was empty. The separate known npm esbuild install-script notice remains in stdout. The DLL SHA-256 is `9272bbf087dca2666b21ce9fa2a597746ba0cffeb4bf4e2605e667ac8c1397c9`; the provenance manifest SHA-256 is `944e03270a3ef18406688faf81aa7b17d6d9ca4806cea7bfc0d420828f5c4048`. The coordinator independently rehashed both selected files before admitting execution.

The original publication slot is `q4cfc805fa927`. The separately rebuilt exact65 baseline and preceding Task6 publication remain immutable while their current consumers/review require them. No artifact has been assigned a historical hash or source identity.

## Meaningful RED — task3-names-red1

Actual invocation on the owned replacement PostgreSQL 18.7 target at loopback port 55433 used `-Stage PG02 -CheckSet Names`, application `8fcd43c3` and fixture `f6b444c9`. No baseline copy is needed for this focused selector. The original private environment and ownership guards remain outside retained evidence.

| Observation | Actual result |
|---|---|
| Fixture compilation | Exit 0; one CS8604 nullable warning in the Retrieve helper; zero errors |
| Current migration process | Exit 0; exact seven PostgreSQL migration IDs; stdout/stderr drained |
| Seven non-Tax catalogs | Both scalar and array Name EqualityFilter returned no row for the independently chosen case-equivalent stored name |
| Tax equality entry | Both native requests failed PostgreSQL `42601` near comma, position 101 |
| Tax projection prerequisite | Native List and Retrieve each failed the same `42601` for `0.000000`, `0.000001`, `7.125001` and `100.000000`; separate typed storage reads matched all four exact values |
| First stopping assertion | `PG02-09/equality-filter`, failed |
| Checked vector | 3/134: the failed equality assertion and two successful cleanup assertions; the remaining 131 are missing, not passes |
| Fixture / adapter status | FAIL / FAIL; fixture exit 1; qualification flags false |
| Cleanup | One actually created fresh database removed; migration process exited/drained; zero cleanup failures; adapter scratch REMOVED |

Early observations are retained before the first stopping assertion, so the native Name failure does not hide the independent Tax prerequisite. This is a real behavioral RED, not a compile or unsupported-selector failure. It does not claim the existing database index failed to enforce uniqueness.

The raw fixture SHA-256 is `a0fcfa42059cb8df6804a56bbdf4049476e992d875602103706b43224157226b`; the adapter SHA-256 is `79722adf549bb4d919aa39ab72b67d41a22d5a5098b1117823d46f047708daea`. Independent reconciliation compared **78 numeric leaves exactly**, found zero projection mismatches, and admitted only two timestamp spellings representing the exact same instants. Reconciliation preserves the FAIL status.

## Retained first current attempt and fixture correction

`task3-names-green1` used application and fixture `e39de5cd5a8fd0e0cdd8c912ef6b678896e73fe3`. It remains **FAIL, 115/134 checked**: `PG02-09/unreadable-field-rejected` failed and 19 required rows were missing. The preceding native Name/key/precheck/race/Tax observations passed, but do not qualify the incomplete set. Compilation exited 0 with one CS9107 fixture warning; the fixture exited 1. Actual fresh database/process ownership cleanup succeeded, with no cleanup failures and adapter scratch REMOVED.

The lone incorrect child was `nested-criteria-value`. The native `In<T>` factory treats a single BaseCriteria as an expression overload, so the fixture had constructed a raw RHS field rather than a value array containing a nested criteria. The SQL error `42601` near T0 did not test the intended rejection. The single-enumerable shortcut also flattened the intended nested-array child by one level. The correction constructs both BinaryCriteria/ValueCriteria arrays explicitly and records each actual input-node tree before execution. The expected `UnsupportedCriteriaType` rejection stays unchanged. The missing-entity error message now uses the inherited Table property to avoid a duplicate primary-constructor capture; no warning is suppressed.

Only CatalogNameCases changes in local `cae20fe56384c8b0364ff67738403cd8fe696dbf`, published as `c9732fc758c03e47e3cebe8ceea4dbf183d15c96`, equal tree `097502a6daa5c1e08e41a2c5234ed7c89a56004a`. Production inputs and the selected qualified application remain `e39de5cd`; no rebuild was performed for the fixture correction.

The failed attempt's original raw fixture hash is `e3c9bf27f9ab8d0b0b775535eb4ccb697db6c5d849a12a41f197790dd95cd7d3`; adapter hash is `53d424e8a935d5410f511b14e565c21be4074d6be0ed12ae5197b1814bb76809`. Independent reconciliation compared **671 numeric leaves exactly**, with zero mismatches and two exact-instant timestamp projections, without changing the FAIL status. The next attempt retains a separate report and fixture identity.

## R12: bounded native criteria compatibility correction

The same RED independently observed native raw empty `IN` and `NOT IN` failures (`42601` near the closing parenthesis). Empty EqualityFilter is a different native path and remains ignored. No false/true rewrite of raw empty lists is introduced.

Both the unchanged concrete handler and the native reference handler also returned `42703` for explicit `UPPER(Name)`: the pinned native validator visits the original field but retains its unmapped function argument. The coordinator permits a narrow PostgreSQL-only correction in the application-owned replacer: validate the original native function and Name field, map that allowed field, and reconstruct native UPPER. Preserve readable/filterable-field checks, bound values and UPPER's own semantics; do not apply CatalogNameKey to this explicit transformation. Other fields/functions/operators and SQL Server retain their native paths.

The successful explicit-transform obligation remains required. It is not weakened to accept the inherited unmapped-field error. Additional denied/unsafe UPPER child observations belong under the existing security parent, with no extra parent IDs. The risk if this correction is wrong is a field-permission or native-search regression; complete Names execution and independent source review must assess it. The [engineering specification](../../engineering/WHMS-PG-02.md) and [recovery plan](../../superpowers/plans/2026-12-13-whms-pg02-catalogs.md) carry this technical clarification; the Owner's Name policy is unchanged.

## Retained second current attempt and R13 literal-search correction

`task3-names-green2` used unchanged application `e39de5cd` and corrected fixture `c9732fc7`. It remains **FAIL, 122/134 checked**, with `literal-wildcards-and-escape` failed and 12 required rows missing. The corrected nested-value security parent and the successful, validated explicit UPPER parent both passed. Compilation exited 0 with zero warnings/errors; the fixture exited 1. The actual fresh database was removed, migration exited/drained, cleanup failures were empty and adapter scratch was REMOVED.

Only the literal backslash Contains child was incorrect: it expected the independently inserted `Search A\B` record but received no rows. The captured SQL used `UPPER(Name) LIKE UPPER(@p1)` without ESCAPE; the parameter was the literal pattern percent/backslash/percent. Native BinaryCriteria removes the explicit escape when its marker is absent from the mask. On PostgreSQL that is not inert for a mask containing a backslash. Other literal percent, underscore, escape-marker, bracket and apostrophe children and the explicit escaped-LIKE child passed.

R13 permits the smallest PostgreSQL/eight-catalog Name Contains/StartsWith adaptation that preserves literal backslashes through native bound LIKE/UPPER/escape APIs and original preconditions. Escape the literal mask so its chosen native escape remains explicit. Do not apply the canonical Name key, interpolate client input, change raw intentional LIKE, other fields/modes, SQL Server or vendor. Add StartsWith and repeated/combined escape children beneath the existing parents, retaining every original expected match. The risk if wrong is incorrect literal/wildcard search membership; the complete Names, covering Scope and independent review remain required. The failed second attempt is real RED for this correction and is retained unchanged.

The raw fixture hash is `b100ebcb49623c5fe0ac9118c22529ed0aa6887ed221ee7ced2b96fe87aee3c0`; adapter hash is `de529fe76d45417421dad03355d895146848648db74b3d70c6fc7c65ab0d1489`. Independent reconciliation compared **746 numeric leaves exactly**, with zero mismatches and two exact-instant timestamp projections. A corrected application requires its own qualified publication; no successful result is inferred from this partial attempt.

R13 local source `b40c6b82ae662255b0254024ad33ce2c2a9aa61c` maps to published `f204043730be806f61fadc13d877da5aa39c286f`, equal tree `f2e93dd7441d828ed04a67d27725c7f299f2a70c`. Its two-file delta is the narrow Name list-helper correction and nine additional Contains/nine StartsWith literal children, with a separately observed raw backslash LIKE case. Every existing parent and earlier expectation remains required. The subsequent publication and complete asynchronous focused execution are recorded below. They retain their actual source identity and do not prove the later synchronous obligation.

## Complete asynchronous result and affected Scope result

`pg02-task3-build2` qualified Default/Release source `f204043730be806f61fadc13d877da5aa39c286f`, original slot `q7f5de1cc8d8e`. Compilation reported zero compiler warnings/errors, generated/lock parity passed, and stderr was empty. The separate existing npm notice remains. The DLL SHA-256 is `9d7db704c091b870a6613e7b90b8f9d3bcfca969a600064b56f2fd7518b7fb7a`; the provenance manifest SHA-256 is `96f0550c72e74631d33f79f88784e085d930de589faa1243c4f7691dfe83764b`.

| Execution | Actual result | Original fixture SHA-256 | Adapter SHA-256 | Independent exact numeric reconciliation |
|---|---|---|---|---|
| `task3-names-green3` | FOCUSED_PASS 134/134 at app/fixture `f2040437` | `684f63698d3e49c8e12a94a084ee3151130cca8f1c1112cd6779f2aa8009df0d` | `a4a54ec29258c771e18d198826f52acb45a5fe9215db3c08e2e70825ed7ce384` | 1,122 leaves; zero mismatches |
| `task3-scope-green1` | FOCUSED_PASS 47/47 at app/fixture `f2040437` | `393ebc075929c349dba4c753888621d2997f30c0d2ee9e2bb359e038ded8e63e` | `e3b20f86aafeae44c438191709bca057cb84f323842215d0b84259be08ce6cb0` | 220 leaves; zero mismatches |

Both runs have exact required/checked membership with no failures, missing, duplicate or extra IDs and no primary, completeness, cleanup or adapter errors. Compilation and fixture exited 0 with zero compiler warnings/errors. Each fresh database was actually removed; its migration process exited 0 and drained; scratch is REMOVED. Each reconciliation admits only two timestamp spellings representing the exact same precise instants. Both qualification flags remain false. The actual outstanding Full counts are 453 and 540 at the then-current Full587 contract, not the future Full591 declaration.

R12 validated/invalid transformed criteria and R13 literal versus intentional LIKE children passed. The Scope execution covers the new implicit behavior and Warehouse list integration. Neither result independently establishes synchronous interface dispatch, which was identified during implementer self-review before DONE.

## Real synchronous dispatch RED and bounded fix

Fixture-only local `fa3a7ec20c3b69bf83e11577da5dcdb0a6c1c1bd` maps to published `aa713d1c1774f57f884e9a10dfb20f6bc560616f`, equal tree `7f90abd5a3b49e8dc2a68d9f4b3a5b146503dc9e`. Its only changed file is CatalogNameCases. It records the loaded native interface map and exercises synchronous UnitMeasure create/update/self paths through the actual native SaveRequestHandler, real behavior provider and caller-owned transactions. It does not invoke the concrete behavior method directly. Existing async observations and the Names134 parent vector remain required.

`task3-names-sync-red1` consumes this fixture and the unchanged qualified `f2040437` application. It is **FAIL, 64/134 checked: 63 passed, one failed, 70 missing**. The first failed parent is `PG02-09/UnitMeasure/create-duplicate`. The loaded interface map resolves OnBeforeSave to the inherited `Serenity.Services.ISaveBehaviorSync.OnBeforeSave` default body. The asynchronous duplicate produces the native Name precheck validation error while keeping the transaction usable. The synchronous duplicate falls through to provider `23505` / `UX_UnitMeasure_Name`; the native humanized error lacks the precheck Name arguments, and a subsequent transaction probe receives `25P02`. Durable rows remain unchanged after rollback. Later synchronous update/self paths were not reached and are not reported as passed.

Compilation exited 0 with zero warnings/errors; the fixture exited 1. The fresh database was removed, migration exited 0 and drained, cleanup failures were empty and scratch was REMOVED. The raw fixture SHA-256 is `2e83d345c585f6f308c88e20c3cd9861907cb588d3d9b8f7bec83d6d1ae12daf`; adapter SHA-256 is `5e935ab87e5f7255812987b790668b6ac43bf12183fc07a52de926eee9d11646`. Independent reconciliation compared **465 numeric leaves exactly**, with zero mismatches and two precise-instant timestamp projections, preserving FAIL.

This confirms an existing Task3 requirement, without changing business policy. The authorized fix is explicit `ISaveBehaviorSync` reimplementation on the application behavior so the native interface call reaches its existing method. The frozen real sync fixture precedes that production fix. A separate qualified application publication and complete Names134 execution are required. The earlier Scope47 can retain its original tested SHA if the actual application delta is only this synchronous mapping: its native async dispatch, Warehouse scope and list paths remain unchanged. Review must assess that precise delta; a broader change requires reassessment.

The minimal application fix is local `70f8b8229afa25b02a610fc7af534b91d25e2fe5`, published as `07bd6e35e613257b51b6579c6f467803e7fdb77c`, equal tree `1e4428d2420baca4bfa085f77cde2654589c547d`. Its one-file delta adds the explicit interface and explanatory comment only; existing methods and the frozen fixture are unchanged. The coordinator fetched and aligned the identical tree before granting build3. The regenerated task brief incorporates R12/R13, and the final source review package covers `5cdcca3..07bd6e3`, six commits, 100,769 bytes.

`pg02-task3-build3` subsequently qualified Default/Release source `07bd6e35e613257b51b6579c6f467803e7fdb77c`, original slot `q88ab87ad2648`. Actual compilation took 27.59 seconds with zero compiler/MSBuild warnings and errors; generated/lock parity passed and stderr was empty. The separate known npm notice remains. The DLL SHA-256 is `16f62fbf5927068b069881450888d5b8cf5dfbc53e5ddeaa1b8b3d17d31d49bc`; the provenance manifest SHA-256 is `907b619aa4fa77a048bf63df0ffbe131c2a2478f3b2a6720946fe8e67119e5aa`. The coordinator independently rehashed both before admitting the complete new Names execution.

### Complete synchronous-fix execution

`task3-names-sync-green1` is **FOCUSED_PASS 134/134** at matching application and fixture `07bd6e35e613257b51b6579c6f467803e7fdb77c`, using qualified build3. Every required parent executes exactly once and passes, with no missing, duplicate or extra IDs. Both qualification flags remain false; its actual outstanding Full vector contains 453 IDs at the then-current Full587 declaration.

The loaded synchronous interface now targets `MyWHMS.MasterData.CatalogNameUniqueBehavior.OnBeforeSave`. Actual native synchronous duplicate create and update both produce the expected UniqueViolation with Name arguments before a provider error; each transaction remains usable and durable snapshots are unchanged. Synchronous self/same-Id and unchanged-name edits preserve native trimming and stored display spelling. All original async, independent key, direct SQL, race, exact-list, native broader search, Tax read, security, lookup and pagination observations also pass in this complete run.

Compilation exited 0 in 6.34 seconds with zero compiler warnings/errors; the fixture exited 0. The actual fresh database was removed, migration process PID9854 exited 0 and drained both streams, and scratch was REMOVED. Primary, completeness, cleanup and adapter error collections are empty. The raw fixture SHA-256 is `bf47872efc0865192acfd7ae3d7875bce834571aa7a0656333aaf133e6250569`; adapter SHA-256 is `ef011e7fa187e503fb1a25cf52e338fa9a6c0b328daf5174231560594b69e3dc`. Independent reconciliation compared **1,124 numeric leaves exactly**, found zero mismatches, and admitted only two timestamp spellings representing identical precise instants.

The final application delta from the prior Names/Scope-tested source `f2040437` is solely the explicit synchronous interface mapping and explanatory comment. The intervening fixture adds real sync children without changing Scope or Schema execution paths. The coordinator therefore carries Scope47 forward at its original `f2040437` identity instead of repeating it. Schema170 remains at original `8fcd43c3`, with unchanged migrations/stage/Schema logic and only the reviewed Names selector admission in the shared finalizer. Independent review must assess these boundaries; none of the reused receipts is relabeled as `07bd6e35`.

## Bounded publication storage

Before building the synchronous fix, the coordinator refined the earlier temporary hold-until-review policy: the Task6 build1 and Task3 build1 execution consumers had successful replacements at `f2040437`. Their source and immutable reports remain sufficient for independent review; retaining their full publications was unnecessary. Both slots were retired through the existing guarded helper using their original ownership objects after all copied reports and selected artifact hashes were verified.

| Superseded publication | Retained reports | Removed published bytes / files | Original retirement receipt SHA-256 |
|---|---:|---:|---|
| Task6 build1 / `8fcd43c3` | 17 documents / 1,658,512 bytes | 838,339,367 / 563 | `376b25171703c4e9627c99ecca2bdc6d68b04ca99c60fb3df8db7edae5a6b579` |
| Task3 build1 / `e39de5cd` | 17 documents / 1,662,615 bytes | 838,347,435 / 563 | `ebcf701c1ce03850ffe5265a954f2e73d702d1043a948c176cc30fd7e0ec6e6e` |

The coordinator independently rechecked all retained report hashes and original slot absence. The exact65 baseline and Task3 build2 remain intact for baseline consumers and the unresolved synchronous before/after comparison. Neither PostgreSQL target directory was touched. Retained historical failures, test identities and statuses are unchanged.

## Original documentary archive

[WHMS-PG-02-TASK3-RECOVERY-20261214.zip](raw/WHMS-PG-02-TASK3-RECOVERY-20261214.zip) preserves 153 entries, 1,028,738 compressed bytes and 13,425,879 original uncompressed bytes. Its SHA-256 is `215fb170f3ba290f53df62b8c1e9defbfe256b73df5ef6244aa163d5c63c7b0c`. The archive includes the preceding consumed Task6 publication documents, all three Task3 publication documents, both predecessor retirement receipts, every retained failed and successful Task3 run, original raw/adapter bytes, logs, source/artifact plans and the independent reconciliation reports. Its manifest enumerates each preserved entry's length and SHA-256; the coordinator checked all entries after creation.

No application binaries, database contents or credentials are included. Original failure statuses and mixed source identities remain authoritative; the archive itself confers no qualification. The initial documentary checkpoint preceded independent review; its bytes and hash remain unchanged. The final review and later retirement receipt are recorded separately below.

## Impact plan and outstanding gates

The complete asynchronous Names134 and affected Scope47 runs above satisfy the original affected-path plan at their actual SHA. After the minimal synchronous fix, execute complete Names134 again against its new qualified publication. The implicit Name save behavior and Warehouse list base participate in native Warehouse paths; scope authorization must remain in ValidateRequest before the native BeforeSave uniqueness behavior. Preserve the native active owner/completion marker and caller-owned transactions.

Schema170 can be carried forward from `8fcd43c3`, retaining its original source and artifact identity, if the actual delta only admits Names and leaves the existing schema/stage/shared predicates unchanged. Do not automatically rerun or relabel that evidence. Any concrete wider change expands this impact plan.

The nullable fixture warning requires an explicit missing-entity guard, not suppression. The pre-existing nonfatal npm esbuild install-script warning remains separately disclosed by the publication record; it is not a compiler warning.

The synchronous fix and new complete Names execution are verified above. The original documentary archive and independent Task3 approval are preserved here. Task5 is the next authorized recovery implementation after this final documentary checkpoint. Affected SQL Server runtime, native HTTP/session, Browser, Full, hosted/composite evidence, Owner acceptance, main merge and production activation remain separate obligations. Task 7 and PG-02 remain incomplete.

## Final independent review and successor boundary

The [independent Task3 review](WHMS-PG-02-TASK3-RECOVERY-REVIEW-20261214.md) is copied verbatim from the reviewer report. It assesses fixed source `5cdcca39833ef5600ae700c90c84be660fa8e355..07bd6e35e613257b51b6579c6f467803e7fdb77c`: specification compliance and task quality are **Approved**, with no Critical or Important findings. It explicitly accepts the bounded original-SHA Scope47/Schema170 evidence reuse and retains all later SQL Server, HTTP/session, browser, Full and hosted obligations. M1 is the already disclosed nonfatal npm install-script notice; no dependency, pin or approval-policy change is made.

After approval, Task3 build2 was retired with its original ownership token. The coordinator verified all 17 retained documentary files (1,662,614 bytes), the original slot's absence and the retained exact65 baseline/current build3 DLL identities. The removed publication contained 838,347,523 logical bytes in 563 files. The [original retirement receipt](raw/WHMS-PG-02-TASK3-BUILD2-RETIREMENT-20261214.json) has SHA-256 `5d6fd6b781d0ea3930266ffb0f1c9f54b1f78d9ed93874da69346c691c596b8c`; it remains separate from the earlier immutable archive. PostgreSQL targets were untouched.

Task5 starts from the final documentation checkpoint and will use the unchanged qualified Task3 build3/application `07bd6e35` for its fixture-first RED. No Task5 implementation or new execution is implied by this handoff. Task7 and PG02 remain incomplete, and no Owner result acceptance, main merge or production activation occurred.
