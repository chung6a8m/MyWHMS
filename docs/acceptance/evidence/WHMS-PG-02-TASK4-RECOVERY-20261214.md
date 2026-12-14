# WHMS-PG-02 Task 4 recovery evidence — 2026-12-14

## Entry and status

**IMPLEMENTED_CANDIDATE / FOCUSED_LOCAL_VERIFIED / INDEPENDENT_REVIEW_APPROVED.** Task4 recreates the remaining native catalog/decimal projection and transactional numbering behavior after Task5 independent approval. The new qualified application and complete Catalog71 result below retain their actual source identities. Task7 and PG02 remain incomplete.

The final Task5 documentary checkpoint is `747b50a888dc739dd72d14f7284c754265915b11` (tree `cebb0b3d1f723d6e2db57bcae8b5f09bbbf98f80`), which is Task4's fixed BASE. The [Task5 evidence](WHMS-PG-02-TASK5-RECOVERY-20261214.md) and verbatim independent review retain the actual application/fixture identity `377d88b9`, new raw Uom53 result, explicit twelve-value adapter limitation and original-SHA reuse disposition. No historical Catalog result qualifies this recreation.

The [recovery record](WHMS-PG-02-REIMPLEMENTATION-20261214.md), [specification](../../engineering/WHMS-PG-02.md) and [plan](../../superpowers/plans/2026-12-13-whms-pg02-catalogs.md) govern the work. The closed focused contract is **Catalog71: 30 CRUD/projection, 32 numbering/owner and nine harness parents**. Expected vectors and literal values precede execution; missing, duplicate, failed, unexpected or skipped required rows cannot pass.

## Preceding qualified application for meaningful RED

| Input | Exact identity |
|---|---|
| Task4 BASE | `747b50a888dc739dd72d14f7284c754265915b11` |
| Unchanged application source | `377d88b92fece18ffeced84fc877f881f01f3e93` |
| Qualified publication | Task5 build1, Default/Release, original slot `q9d36ed4f1d1d` |
| Application DLL SHA-256 | `5c10bd8983dd83e655bdeb9779d1a799b2bc366e629e773dd2002aee6f184290` |
| Provenance manifest SHA-256 | `09b9da1f6110c38dfc2d77f13627bc56cdd04f9a549dde7460e55188591a7ff6` |

The fixture is committed/published before its first actual execution and consumes this immutable qualified publication without relabeling it as the fixture/documentary source. Production remains held until meaningful behavioral RED. The complete fixture must retain both independent missing behaviors before a stopping assertion: native Product/Conversion List/Retrieve with the selected decimal text expressions, and the real allocator or a valid native numbered Create on an active caller transaction. Direct SQL may prepare independent projection rows; it cannot replace their native read. Compilation, permission setup or an unsupported selector does not establish these REDs.

## Scope and required native observations

Preserve the Task3 Tax.PercentageText dialect expression and execute actual Tax projections within this complete Catalog set. Remaining production changes belong to DocumentNumberAllocator, Product.UnitPriceText and ProductUnitConversion.FactorText. Retain native Save/Retrieve/List/Delete handlers, real behavior/localizer/cache/row-field initialization, the explicit fixture permission set including Warehouse:ManageScope, and SpecialPermissionKeys.Deny=false. Warehouse bootstrap authorization stays separate from the grant being CRUD-tested; an administrator has no implicit warehouse scope.

Catalog observations cover exact submitted/persisted values, all five actual numbered creates, normal update-number retention, joined/nullable contact data, protected dependencies, singleton CompanySettings and read-only counters, defaults, exact min/max decimal string transport and native validation/error behavior. ProductCreate's managed excessive-scale price failure occurs after actual number allocation: retain the pending increment and absent Product while the caller remains usable, then prove rollback from an independent connection. Do not replace it with a pre-allocation required-field failure or helper-owned commit.

The allocator's PostgreSQL path uses one quoted parameterized UPDATE/RETURNING on the supplied active owner, typed reads, invariant Prefix-D6 and the final int value 2147483647; no sequence/cache/read-then-write or separate transaction. Twelve independent transactions must produce the exact expected committed consecutive business numbers after rollback, with bounded release/join cleanup. Retain native completion markers, active successors and callback cases, requested and server-altered isolation checks, actual counter visibility and caller-owned completion. SQL Server branches, arithmetic, provider pins, vendor, migrations and capability boundaries remain unchanged.

## Concrete impact plan

Execute the complete Catalog71 set against the newly qualified changed application. It directly covers the changed projections/allocator and all their native catalog consumers, plus the reviewed Task5 locking/history prerequisite. The coordinator owns the one heavy slot and the disposable target; the implementer performs source/static work only. Explicit Catalog dispatch must preserve Program's two cleanup parents and the shared finalizer's other seven exactly once.

If the actual production delta remains the allocator and two Row expressions, with only explicit Catalog admission added to unchanged shared harness predicates, reuse Schema170 at `8fcd43c3`, Scope47 at `f2040437`, Names134 at `07bd6e35` and original Uom53 at `377d88b9` under their original source/artifact identities and documented limitations. The earlier fixtures do not call the new number allocation or Product/Conversion native text projections; their implementations and predicates are unchanged. Independent review must assess the actual delta. A broader concrete change requires a revised impact decision before verification; no automatic Full rerun or candidate-SHA relabeling is permitted.

Task7 separately owns authenticated native HTTP/session/capabilities. Local Browser/Full remain NOT_EXECUTED/NOT_VERIFIED under the accepted CI-first route; actual hosted Full/browser, selected SQL allocator/projection/UOM/history regressions and composite reconciliation remain mandatory. A sum of focused results cannot qualify Full. Owner result acceptance, main merge and production activation are not performed.

## Frozen fixture source

Local fixture commit `5d15cb6aacd4c61b3cde92faae676bc1252f9106` maps to published `6b79540351fedcd5c6cadbbff37ee9f709da477a`, equal tree `e816431bc0b8572a420884289033b44ac4803701`. Exactly four fixture files change: the two new Catalog case files, Program's explicit migration/dispatch/finalizer admission and the Catalog71 count. No application or required-vector source changes. The coordinator inspected the shared dispatch and real context/entry-observation boundary and aligned the identical tree before granting execution.

The fixture retains Product/Conversion/Tax List/Retrieve entry observations plus a real caller-owned allocator attempt together before any stopping assertion. It explicitly grants nine fixture permissions including Warehouse:ManageScope and denies the native Deny key. The closed contract retains all native CRUD/decimal/settings/error parents, all five actual numbered saves, forged Number ReadOnly failures, exact transaction ownership/isolation/lifetime cases and twelve separately connected concurrent workers. Static delimiter/encoding/diff and parent accounting checks are preparation only; compile/runtime results remain pending.

## Meaningful initial RED — task4-catalog-red1

The actual run uses fixture `6b79540351fedcd5c6cadbbff37ee9f709da477a` and unchanged qualified application `377d88b92fece18ffeced84fc877f881f01f3e93`. Fixture compilation exited0 in6.38 seconds with two CS8602 nullable-flow warnings at CatalogNumberCases lines126 and359, and zero errors. Current migration exited0 with the exact seven-version stage; the real native context initialized. This is not a compilation, selector or permission-setup failure.

All four Product native List/Retrieve values fail with Npgsql SQLSTATE42601 near a comma, position155. All three ProductUnitConversion values independently fail at the same native SQL boundary, position115. Their independently read typed decimal storage equals every fixed expected literal. All four Tax native List/Retrieve values succeed. Before any stopping assertion, the real allocator also fails with SQLSTATE42601 near OUTPUT, position57. Its actual owner was ReadCommitted; caller rollback fires once, Commit never fires, and the complete five-key counter snapshot remains unchanged. These independent observations are retained together in catalogEntryObservations.

The terminal receipt is **FAIL, 3/71 checked**: product-decimal-text is false and the two actual cleanup rows pass. The other68 required rows are missing; no business or complete focused PASS is inferred. Fixture exit is1. The fresh owned database was removed; migrate-catalog PID12403 exited0 and drained both streams; cleanup failures and undrained logs are empty; adapter scratch is REMOVED.

The original fixture SHA-256 is `828fc0867c20da235d2e445bd8dbb67a3fed3eef3aeb244d10861830aa70266a`; adapter SHA-256 is `dedf15679990385286dbf723e3dc2d19ef19f3e9dfc78ca101e205996f3b8ef8`. The coordinator independently rehashed the originals, checked all typed entry values/errors/caller rollback, and saved a fresh read-only reconciliation: **182 numeric leaves exactly equal, zero mismatches, two date projections representing the same precise instants**. The original FAIL is preserved.

After this meaningful observation, the coordinator released only the authorized allocator/two Row changes plus explicit non-null predicates for the two fixture warnings. No warning suppression, expected-outcome weakening or additional parent is authorized. A new qualified publication and complete Catalog71 execution are required next; SQL Server and later HTTP/browser/Full/hosted obligations remain separate.

## First recreated production candidate

Local `970ab564e05b18ddec2f195159131fca68ef2669` maps to published `a12ef49ea401abf01e59094a66262899202c2307`, equal tree `1be72d86926a55bef92284973687165cb6e3f656`. The coordinator read the complete four-file delta (11 insertions, three deletions) and aligned the identical tree before qualification.

Product and Conversion gain PostgreSQL CAST-to-varchar(40) expressions while their SQL Server expressions stay intact. The allocator retains active-owner validation, then invokes the existing unchanged actual ReadCommitted guard, which immediately returns for non-PostgreSQL connections. Its PostgreSQL branch uses a quoted parameterized atomic UPDATE/RETURNING with the2147483647 bound; SQL Server OUTPUT, parameter configuration, typed reads, unavailable error and invariant D6 formatting are unchanged. The two nullable fixture predicates now explicitly require a non-null error; expected types/messages and all71 parents remain unchanged. Tax, shared isolation/ownership implementations, vectors, dispatcher, finalizer, capabilities, migrations, pins and vendor are untouched.

At the candidate entry, qualification and Catalog71 were pending. Their subsequent original results are recorded below. The exact65 baseline and preceding Task5 build1 remain retained for their genuine consumers until independent Task4 review and final retirement reconciliation.

## Qualified publication and complete Catalog GREEN1

Task4 build1 completed on 2026-12-14 at08:35:14.7774359Z from exact published source `a12ef49ea401abf01e59094a66262899202c2307`, using Default/Release and original owned slot `q77313db90739`. The actual Release compile took28.65 seconds with zero compiler/MSBuild warnings or errors. Generated/lock parity was clean, the intentional generator-failure gate rejected as expected, and no vendor path changed. The separate known npm esbuild0.28.2 unreviewed-script notice remains disclosed; no dependency or script-approval policy changed. The temporary source/build was removed after its report and publication were retained.

| Qualified input | SHA-256 |
|---|---|
| MyWHMS.Web.dll | `53f41da66df83085cc1e9efa6b3344cdb5330d9b8e29813463d526f93ee17a12` |
| publish-provenance.json | `4a2c47e16f4ea87b9f93a225763b1ef1e8a334d2e376be2e557bf72eecd044ec` |
| Compiled Catalog fixture | `d6002b5b36ba993c0a2c98a5072e0451ff986b379ec89c9efa77daba0803e159` |

After independently rehashing/admitting that publication, the coordinator ran `task4-catalog-green1` with both fixture and application source `a12ef49ea401abf01e59094a66262899202c2307`. It completed at08:36:40.9467614Z with **Catalog71/71 FOCUSED_PASS**. The19 committed fixture-input hashes match their actual source blobs. Compilation exited0 in5.88 seconds with zero warnings/errors; fixture exit was0. The original raw receipt has every exact required parent once, all true, and no missing, unexpected or duplicate ID, primary failure, completeness error, cleanup failure or undrained log.

All15 native CRUD parents, five numbered saves and all five namespace counters passed. Actual Product4, Conversion3 and Tax4 List/Retrieve entry projections equal the independent literal text vectors. The downstream Product InvalidDecimal attempt reaches allocation first: its pending counter increment is visible to its owner but absent from another connection; the caller remains usable and its rollback restores both entity/counter state before the successful retry. Requested and server-altered unsupported isolation are rejected before a counter write lock. All16 native/bound completion/successor/callback parents pass with actual owners. Twelve independent transactions allocate exactly PRD-000010 through PRD-000021 after the real holder rolls back, commit once each and are all released/joined. The server probe observes at least one worker blocked by that holder; it does not census all twelve as simultaneously blocked.

The owned fresh database was removed. Actual migrate-catalog PID13472 exited0, drained both streams and retained its source-bound logs; adapter scratch is REMOVED. These are local component/native-handler facts, not HTTP, SQL Server, Browser, Full or hosted evidence. Both qualification eligibility flags remain false.

| Original result / audit | SHA-256 |
|---|---|
| fixture.json | `3dd7510e019d98460dd6a7dca139b34477ba39e78448f2d16a13679cea48bb1f` |
| postgres-smoke.json | `4f75e267df0f5dcb5acb16c5f9cf05fb157b21929267ec509f8d0752990c3e7e` |
| New-pair read-only reconciliation | `19767f5f97faa3a29c3bfa1a71da2e384745db08015525394805b7ec09a908f5` |

The coordinator independently verified original receipt/log/source-input hashes and the complete parent vector. Exact Decimal reconciliation compares **5,296 numeric leaves, all equal**, with zero mismatches and two date projections representing the same precise instants; `projectionEquivalent=true` for this pair only. Original bytes remain authoritative. Task5's separately documented twelve non-equivalent projections are neither erased nor generalized to this new pair.

## Preserved original evidence and review boundary

The immutable [Task4 archive](raw/WHMS-PG-02-TASK4-RECOVERY-20261214.zip) contains59 entries,410,103 compressed bytes and5,573,908 original/archive-index bytes. Its SHA-256 is `dc03a45b11366fa6f6fc3ae729514890db75b28d10e56cf151c45cab6453e15c`. It preserves both actual attempts, result/audit documents and the consumed preceding/current qualified build reports. Every archived file was rehashed against its original bytes. Publications and credentials are not embedded.

The fixed independent source-review range is `747b50a888dc739dd72d14f7284c754265915b11..a12ef49ea401abf01e59094a66262899202c2307`, two commits,118,128 diff bytes. The implementer completed its self-review and a fresh independent reviewer assessed all fixture/source predicates and the concrete original-SHA reuse decision above; the separately recorded approval is described below. Task7/PG02, actual hosted Full/browser, selected SQL regressions and final composite/whole-branch review remain open.

## Independent approval and M2 wording correction

The [verbatim independent review](WHMS-PG-02-TASK4-RECOVERY-REVIEW-20261214.md) is **Approved for spec compliance and task quality**, with no Critical or Important findings. Its22,120 bytes have SHA-256 `11718b78a65c6b5005d1c25ee815979ff03fba79403407865af594eb62c71134`. The reviewer independently reconstructed all71 parents, checked all19 fixture-input hashes, original logs, all58 archive payloads plus its index, exact numerical/date equivalence, native owner/successor state, downstream rollback and actual concurrent outcomes. The original-SHA evidence reuse above is accepted with all existing limits intact. The existing npm notice remains disclosed as Minor M1.

Minor M2 corrected an overstatement in the concurrency description. The observed `EXISTS(pg_blocking_pids)` predicate proves at least one worker blocked by the real holder; it does not establish all twelve simultaneously blocked. Twelve distinct actual callers, exact committed outputs and successful joins remain proven. Local `785e0b52a7530c370b6aa5afc1d37d9a36f5d1e8` maps to published `a0750d2f37c1b329d53076e6e0143aa3dd3955e6`, equal tree `df3af30e257461a1bcac2f47ab5c440e14c9e66c`. That closing commit changes only one expected-text line. The reviewer separately approved `7a18f638981ed818769566c2434b81b1a02ec307..a0750d2f37c1b329d53076e6e0143aa3dd3955e6` and verified that an in-memory reversal of that wording exactly reconstructs the original tested input hash, with the other18 inputs unchanged.

There is **no new execution at a0750d2**. The application/fixture execution, build and all original hashes remain at `a12ef49ea401abf01e59094a66262899202c2307`. Original receipts retain their original wording; this explicit bounded reuse disposition supplies the later source interpretation without rewriting evidence. Documentary checkpoint `7a18f638` and subsequent approval documentation are separate from both executed and corrected source identities.

## Superseded publication retirement

After independent approval and completion of the prior publication's consumers, the coordinator retired only Task5 build1 through its original ownership object/token. The [original retirement receipt](raw/WHMS-PG-02-TASK5-BUILD1-RETIREMENT-20261214.json), SHA-256 `a21c0fe82cbf6afd1dbfc8a41f07466cc1167daded6fe4125a2274ca88cee066`, records actual removal of slot `q9d36ed4f1d1d` at09:01:15.4362040Z. All17 build documents,1,662,773 bytes, were preserved and rehashed before removal. The superseded publication measured838,350,267 logical bytes across563 files.

The coordinator independently verified the retained document hashes and absence of the original slot, and rehashed the still-retained exact65 baseline and Task4 build1 DLL/manifests. Both PostgreSQL targets remain untouched. Original Uom53 evidence and its twelve-value numeric projection limitation remain preserved at their actual source. The immutable Task4 archive predates this retirement; its original bytes are unchanged and the retirement receipt is separately retained. Task7 uses the actual Task4 application publication for its first behavioral RED. Task7 and PG02 remain incomplete.
