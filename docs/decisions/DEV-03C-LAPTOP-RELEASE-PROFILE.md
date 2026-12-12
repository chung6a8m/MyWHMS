# DEV-03C — Laptop Release profile decision

**Roadmap addition requested by the Owner: 2026-12-12 (UTC+07). Implementation: CLOSED (2026-12-12, UTC+07); see the separate Owner-accepted closeout below.**

Decision ID: `OWN-WHMS-DEV03-02`.

The Owner requested laptop .NET CLI Release work with `RuntimeIdentifier=win-x64` and `SelfContained=false`, while keeping CI unchanged, to reduce retained disk use and preserve meaningful LOCAL VERIFIED evidence. After reviewing the analysis, the Owner requested adding this increment to DEV-03. On 2026-12-12 the Owner also requested adding removal of `FluentMigrator.Runner.Firebird`, `FluentMigrator.Runner.MySql` and `FluentMigrator.Runner.Oracle`, each currently referenced at 8.0.1. This record authorizes the roadmap/design addition and that bounded dependency-removal scope. At entry, this decision recorded no implementation result, measured saving, acceptance or merge authorization. Subsequent acceptance is recorded separately below.

## Decision

1. Add **WHMS-DEV-03C — Laptop Windows x64 Release profile** after the closed DEV-03A/03B work. Keep it a bounded development-tooling increment; application increments can continue independently.
2. Define an explicit `LaptopWinX64` application-artifact profile: `Release`, `net10.0`, target RID `win-x64`, `SelfContained=false`. Preserve the current exact SDK/runtime pins and `RollForward=Disable`.
3. Preserve the shared runner's `Default` profile selection and all existing CI build/publish arguments, operating-system matrix, workflow triggers and required checks. Select the laptop profile through an explicit parameter or a versioned impact-plan artifact; do not infer it from Windows or Release alone. The three authorized package removals apply to the shared application dependency graph, including CI; unchanged CI configuration does not mean an unchanged package inventory.
4. Apply the profile consistently to locked restore, evaluation, build, publish, cache identity and execution evidence. Keep host RID/process architecture separate from target RID. Require observed output properties as well as requested metadata.
5. Retain locked dependency resolution. Update the default lock for the three authorized removals and only their now-unreachable transitive dependencies, then derive/review the source-specific laptop lock from that pruned graph. Preserve versions/content hashes of retained dependencies; no unrelated upgrades or provider removals. A selected historical source cannot borrow the candidate's dependency graph.
6. Preserve supported historical/default routes, accepted receipts, trial releases and backup references. The initial delivery qualifies current candidate artifacts and newly prepared laptop trial releases. Historical `LaptopWinX64` rebuilds require an explicitly selected, compatible source-specific lock; missing support is a clear blocker. The existing `Default` historical route remains available when explicitly selected by impact.
7. Keep one heavy-work coordinator, one preparation per compatible effective key, shared roots and scoped retirement. Compare both profiles once on the same candidate/toolchain and record actual publication and retained-task storage. No fixed percentage, whole-laptop GiB limit or SSD-endurance improvement is promised.
8. LOCAL VERIFIED applies to the identified Windows x64 artifact, runtime and executed obligations. CI, native Linux, target-host qualification and Owner acceptance keep their existing separate meanings.
9. Remove the three named PackageReferences and their application runner registrations, obsolete Firebird-only culture workaround in DataMigrations and misleading enablement hints. Reject removed/unsupported provider selection explicitly before database creation or migration; it must not silently fall through to SQL Server. Retain `FluentMigrator.Runner.SqlServer`, `.Postgres` and `.SQLite`, historical migration bodies and the existing SQL Server migration contract. This does not newly qualify PostgreSQL or SQLite business support.

## Why this change

Source inspection at [main `0d8cb43bbc07dc875db7d817b110c51c3c4730c4`](https://github.com/chung6a8m/MyWHMS/tree/0d8cb43bbc07dc875db7d817b110c51c3c4730c4) found that MyWHMS already enforces framework-dependent publication. `SelfContained=false` makes that choice explicit; the expected new saving is from platform-specific asset selection and avoiding unnecessary retained copies. The dependency graph includes Magick.NET, SkiaSharp native assets, SqlClient SNI and SQLite native assets. Their exact contribution to the output has not been measured for the proposed profile.

The [DEV-03A laptop receipt](../acceptance/evidence/WHMS-DEV-03A-LAPTOP.md) records a cache entry of 838,583,807 logical bytes. The [DEV-03B receipt](../acceptance/evidence/WHMS-DEV-03B-LAPTOP.md) records 3,354,337,330 additional logical cache bytes across four attempts. These are historical observations, not a same-candidate baseline or a measured DEV-03C saving.

## Delivery and acceptance boundary

- The planning change creates the contract, acceptance cases, implementation plan and shared documentation links. Executable scripts, application project, lockfiles and CI remain unchanged by this planning PR.
- Future implementation uses the [engineering contract](../engineering/WHMS-DEV-03C.md), [DEV03-C01–C09 acceptance cases](../acceptance/WHMS-DEV-03C.md) and [implementation plan](../superpowers/plans/2026-12-12-whms-dev-03c.md).
- Existing DEV-02/03A/03B acceptance remains on its original evidence. DEV03-C01–C09 start NOT_VERIFIED; the new resource objective is not inherited from G-DEV-EFFICIENCY's earlier PASS.
- Application changes are limited to the named provider cleanup and explicit unsupported-provider rejection. Preserve SQL Server business/migration behavior, schema, retained dependency versions, supported historical upgrade paths, WinForms `net48`, MobileWeb tooling and WHMS-06B deployment scope. G-DEPLOY remains outside this acceptance.

[DEV-03 workflow decision](DEV-03-LAPTOP-WORKFLOW.md) · [Laptop operating guide](../engineering/LAPTOP_WORKFLOW.md)

## Subsequent implementation acceptance

CLOSED (LOCAL VERIFIED / PR CI VERIFIED / MAIN CI VERIFIED / OWNER ACCEPTED) — 2026-12-12 (UTC+07). [Owner-accepted closeout](../acceptance/evidence/WHMS-DEV-03C-LAPTOP.md#owner-accepted-closeout) records 9/9 scoped cases, actual tested identities, measured publication-only reduction, retained-storage increase and verification limits. No change to the original policy or other gate acceptance.
