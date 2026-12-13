# WHMS-PG-01 — Foundation implementation and evidence

**Record date:** 2026-12-13. **Branch:** `v2`. **Authority:** [OWN-WHMS-PG-01](../../decisions/PG-01-POSTGRESQL-CI-FIRST.md).

**Current disposition: IMPLEMENTED_CANDIDATE / LOCAL_VERIFIED / CI_VERIFIED for the final reviewed foundation.** Local application and fixture `d66789d` and actual hosted source `65cc659` each pass **140/140 required PostgreSQL assertions**. Both current SQL Server runtimes pass **84/84**, and all **five hosted jobs** succeed. The independent hosted reconciliation passes **89/89 checks**. The integrated review's sole Important FR-I1 is **ADDRESSED** by the **Approved scoped fix review** at `befccda`, with no new findings. Task 1–4 approvals and the Minor M1 warning disposition remain retained. Owner implementation acceptance is **NOT_RECORDED**; PG-01 is not OWNER_ACCEPTED or CLOSED. PG-02–PG-06 remain **PLANNED / NOT_VERIFIED**, with the separate PG02-STRING-01 policy decision approved.

[Acceptance vector](../WHMS-PG-01.md) · [Engineering contract](../../engineering/WHMS-PG.md) · [Roadmap](../../roadmap/WHMS-PG-ROADMAP.md) · [Composite receipt](WHMS-PG-01-COMPOSITE.json) · [Raw evidence archive](WHMS-PG-01-RAW-EVIDENCE.tar.gz) · [Exact member/hash manifest](WHMS-PG-01-RAW-EVIDENCE-MANIFEST.json).

## Current final review and execution

The original integrated review of `03f70f882282daaafd5065207a0a6017d27d3df5..cdc01ce5cb6b12f4c304abf967953ef7300268b3` returned **Needs fixes** for one Important finding, **FR-I1**. A completed permission unit of work could use a successor's transaction while its invalidation callbacks remained attached to the completed owner. The review found no current HTTP caller deliberately supplying a stale object; it did not establish a remote authorization failure. The original review, all 20 Declined-to-judge dispositions, actual RED and diagnostics remain unchanged in the archive.

The single correction binds supported PostgreSQL callers at creation and records native completion permanently, with nonthrowing handlers subscribed before consumer callbacks. A completed owner rejects before provider properties, locking or mutation, even when Npgsql recycles the transaction object or a native endpoint completion callback creates a successor. Native completion/event forwarding, SQL Server permission behavior, stored spelling, parent-before-read locking and ReadCommitted remain intact. The initial creation-bound correction at `41e085f` was insufficient under observed provider reuse; Ruling 14 authorized the narrow common-adapter marker and one superseding publication. No vendor, historical migration, workflow, dependency or identity-policy change was made for this correction.

The scoped review of `cdc01ce5cb6b12f4c304abf967953ef7300268b3..befccdae0721af1bab5382bf52770bc9d5908fb0` is **Approved: FR-I1 ADDRESSED**, with zero new Critical, Important or Minor findings. This closes the integrated review through its bounded fix; it is not a second broad review or Owner acceptance. Archived review/report pending-hosted statements describe their original dates. Actual later fixed-source jobs and the current composite close those technical obligations.

### Current source and artifact identities

| Role | Exact identity |
|---|---|
| Final local application and fixture | `d66789deb81e1d671e3b895647534d3ed2bb09b4` |
| Tested local tree | `40e0fcd42c774d62b893162c7422faf1dd4ca289` |
| Scoped reviewed documentation closeout | `befccdae0721af1bab5382bf52770bc9d5908fb0`; exactly three documentation paths after tested source |
| Separate Owner name-policy documentation / extension base | `c0157dafc086b5def3f9deb82cab99c00d6d43a9`; exactly six documentation paths after closeout |
| Actual hosted application and fixture source | `65cc659bf12c3a7572edf8b119c77ca340890e1e` |
| Local policy/hosted common tree | `a784d96d2c23fa02345c6b97180b5280b914d0ae` |
| This evidence extension | Later containing Git commit, recorded in `final-evidence-extension-report.md` and repository history; no new runtime execution at that documentation SHA |
| Local application DLL SHA-256 | `87e9a0a6c31794fc6997e84e07fd8d154e768ad76ffc094d143e29adeba3c3fe` |
| Local fixture DLL SHA-256 | `89517ac5e07730c3eb214055f7b36b2b2a2429d5e58071844191c715d3d65e77` |
| Local publish manifest SHA-256 | `4e7f3af9cc48576d7b43731db08961bb4d286ba6668ac707134ed5094f237e03` |
| Local inner / outer receipt SHA-256 | `eb8eeae58ef0f9af18377789cc59c8fc915305b38d9e44cb40573bf00958e559` / `716da63860fea8c44cf562838a52c30e079be942328d6f88d280a15c77f77546` |
| Hosted application DLL SHA-256 | `cd1de27a1db681ec1d15ad1832d02ee0529f25be3d146c6d4c19d5ceb02ca47c` |
| Hosted fixture DLL SHA-256 | `4d6fd5f67e308c32801a5c2b320737136ee6cbe77f02db25266b630caf47677b` |
| Hosted publish manifest SHA-256 | `d803a4485ee338fef52c636351c168c5ecd1b0b9459aed3c9c3b744b0a7005e6` |
| Hosted inner receipt SHA-256 | `306d592e8df9fbd3a8cd1947363e5f44bdfd7f54486c4e1b8fd77c5c473c5cdd` |

Both current PostgreSQL publications use qualified **Default**, with **563 distinct manifest files** and no source overlay. The local and hosted DLL hashes differ and remain bound to their actual builds. No downloaded hosted publish binaries are present; hosted binary identities are reconciled among the source-bound manifest and receipts. The independent audit checks all **1,100 source inventory path/mode/blob entries**, all **11 fixture inputs** and the adapter against the same tree. The local original inventory reconciliation remains retained; this evidence task checks actual local DLL/manifest bindings without repeating the full publication rehash.

The new original-local-history bundle `source/final-fix/local-candidate-c0157da.bundle` is **5,092,184 bytes**, SHA-256 **`db39de1a389a498c8d6c2024c64794b2099bd8ba2f36929ee78ce5c3d1ee6c6b`**, with prerequisite `93b46aec2478f480b28567d1da62a8d4fc71cd73`. Its **11 original commits** and the new `source/final-fix/publication-map.json` preserve every local/mapped identity. All 11 local trees/parents match the retained remote commit objects and mapped sequence; `git bundle verify` succeeds. The observed remote update used the expected prior head and `force=false`. Original 20-pair publication mapping and original review-history bundle remain separate. Local refs intentionally retain the original local history; this task performs no fetch, realignment or push.

### Current complete PostgreSQL and SQL Server results

| Case | Required | Local d66789d | Hosted 65cc659 |
|---|---:|---:|---:|
| PG01-01 | 5 | 5/5 | 5/5 |
| PG01-02 | 3 | 3/3 | 3/3 |
| PG01-03 | 3 | 3/3 | 3/3 |
| PG01-04 | 26 | 26/26 | 26/26 |
| PG01-05 | 5 | 5/5 | 5/5 |
| PG01-06 | 12 | 12/12 | 12/12 |
| PG01-07 | 71 | 71/71 | 71/71 |
| PG01-08 | 7 | 7/7 | 7/7 |
| PG01-09 | 8 | 8/8 | 8/8 |
| **Total** | **140** | **140/140** | **140/140** |

The original 96 assertion pairs are retained, with **44 mandatory PG01-07 lifecycle additions**. Both final ledgers have no missing, duplicate or unexpected assertion and no parent primary/cleanup/completeness error. The additions cover 16 native/bound committed/disposed predecessor cases, 16 valid-successor/cache outcomes, four unbound-owner rejections, four native endpoint completion outcomes and four native completion callbacks. Real stored rows, independent observers, permission services, cache generations, native events and usable successors supply the oracles. Commit invalidates the correct user/role groups; rollback preserves committed row/cache state. Original HTTP permission, parent-lock, isolation, spelling, missing-parent, authentication, schema and type cases remain present.

Both local and hosted final receipts reconcile **20 outer completed logs, 18 inner completed logs and two explicitly partial/undrained stdout logs**, plus the child completed logs. The main database and both negative-test databases were removed; scratch is REMOVED. Deliberate children retain FAIL/SQLSTATE 42703 and the induced cleanup diagnostics. Both ordinary application processes exited **137 with stoppedByFixture=true**; this is fixture-directed stopping, not graceful shutdown. Raw receipt hosted fields remain PENDING/PENDING_COMPOSITE and are joined to actual hosted records only in the composite.

Both existing SQL Server OS jobs execute **84/84 assertions** at `65cc659`, retaining the previous 79 assertion-name occurrences and adding four actual public `DocumentNumberAllocator`/business-UOW lifecycle outcomes plus completeness. Fresh/repeat/baseline/upgrade counts remain **28 / 28 / 4 / 28**. Sync/async commit/dispose reject the completed predecessor, preserve a usable same-connection successor and native event ownership, observe pending count 1, and persist respectively 1 on commit or 0 on rollback/dispose. SQL versions are **17.0.4025.3 Windows LocalDB** and **16.0.4305.5 Linux**. Windows DLL SHA-256 is `c4065432c91c07da66888054782e8326a2ad2ced3442d4e6883808527ad371ae`; Linux is `346022aefdfd140f0666c1ce47b045356d8ddef45152fbb91cce6027abfbef78`.

The ordinary Default SQL receipts retain **artifactSourceSha:null**. Their binding is the exact same-job checkout, machine-settings/toolchain source fields, observed Release/net10.0/framework-dependent build, publication-directory runtime invocation and actual runtime DLL/head. No qualified SQL manifest or populated source field is fabricated. Local 21/21 provider-only results remain separate compatibility evidence, with no local SQL Server execution claimed. Hosted database and platform cleanup succeeded. This is bounded shared-code regression, not full business-suite qualification.

### Current actual hosted runs and reconciliation

All runs below are **push / v2 / attempt 1**, with actual source `65cc659bf12c3a7572edf8b119c77ca340890e1e`.

| Workflow | Run | Exact job IDs | Result |
|---|---|---|---|
| WHMS PostgreSQL foundation | [49112647316](https://github.com/chung6a8m/MyWHMS/actions/runs/49112647316) | 151075763885 | SUCCESS |
| WHMS foundation build and runtime smoke | [49112647355](https://github.com/chung6a8m/MyWHMS/actions/runs/49112647355) | 151075764109, 151075764373 | SUCCESS |
| G-VENDOR source verification | [49112647353](https://github.com/chung6a8m/MyWHMS/actions/runs/49112647353) | 151075763952, 151075764277 | SUCCESS |

Every required step succeeds. The four retained Windows-only skips occur only in the Linux foundation job and retain their declared conditions. The normalized job export omits per-job source/attempt/timestamps and logs_url; source identity is established through actual run_id, parent run metadata, artifact workflow_run fields and exact checkout logs. Missing fields are not invented.

The independent read-only CI reconciliation passes **89/89**, SHA-256 **`109e0a1c707c7450719400c49a77b31c6e255ce0d51cf4674c0b5922537d7624`**; its narrative SHA-256 is **`4548fd169cc2e47f0da00bbfa0a81c1b398c3f196f3164a6e2003e3d419ee76a`**. Both are retained under `hosted/final-fix/`. All 207 original evidence files present to that audit remained unchanged.

**Timestamp representation:** the hosted outer embedded fixture object reserializes exactly **34 ISO timestamp strings** by dropping trailing fractional zeros: **33 InsertDate values and one nested startedUtc**. Recursive comparison finds the same structure and all other values; each differing string retains the same timestamp prefix/zone and fractional value. The standalone inner file SHA-256 matches exactly. Embedded byte/string equality is not claimed, and no original timestamp or receipt was rewritten. The audit's initial literal-string assumption and assumption that human-friendly step names would appear verbatim in raw logs were corrected from the existing timestamp values, step metadata and executed command/output logs. These are reconciliation-method corrections, not application failures or reruns. The evidence-preparation record also documents its corrected normalized job/map field assumptions.

Observed PostgreSQL is **18.7 / 180007**, UTF8 / `en_US.utf8`, `dbo`, initially `Etc/UTC`. Its configured and observed repository digest is `postgres:18.7-bookworm@sha256:e742a2668255221388004f3a42b6150a2103f5054ab3a4a93ae9e4f01e551c35`; image ID is `sha256:b13c09fd6715320d084ad6f6f91373d07129f4678d3776b63291f1354a838be3`, health healthy. The native local PostgreSQL UTF8/C.UTF-8 build remains distinct. Approved SDK/framework/Serenity/FM/Npgsql/Node versions are unchanged; observed local PowerShell is 7.7.1 and hosted 7.6.10.

Current storage checks pass **40 metrics / 35 cleanup on Linux** and **36 / 27 on Windows**. Windows records 11 path checks, 125 current-business contract/preflight assertions, selected-routing orchestration and seven foundation-practice groups with 28 baseline versions and cleanup. Those routing receipts are synthetic orchestration evidence, not full SQL/browser business execution. Both vendor jobs pass their four-test regression output and committed path/blob/mode verification.

### New original hosted artifacts

All **nine new original ZIPs**, totaling **544,334 bytes**, match their retained GitHub API size/digest. Their 160 members are safe/unique and CRC-readable; all 159 selected extracted files match exactly. Synthetic `runtime/login.html` remains only inside the original PG ZIP. Together with the nine unchanged historical ZIPs, the package preserves **18 original ZIPs / 1,077,594 bytes**, 320 original members and 318 selected separate extractions.

| Artifact ID | Name | Bytes | SHA-256 |
|---|---|---:|---|
| 16675129582 | qualification-storage-windows-2025 | 3,069 | `e5ab01b603f788aa896e7e379264e9f9460c493ba75e197a4badccdcd57dcb97` |
| 16675264172 | qualification-routing-windows | 134,047 | `a8ab26cc9d232be0752f197ceff9f92b265b1727d11bb3a4e31d0cdabe97f16b` |
| 16675268485 | build-vendor-windows-2025 | 59,266 | `60667c886a73a1578e2d1d1750017e0356b558728fffa18842386d99d5339824` |
| 16675457829 | runtime-sql-windows-2025 | 4,379 | `f1ddcc69b226b7ab94d1e04bc669a4ada8c1d6a41631f4487368173dff2c14b9` |
| 16675717468 | postgres-foundation-65cc659bf12c3a7572edf8b119c77ca340890e1e-49112647316-1 | 217,546 | `2d52ffb833d56b1b746165e6712dae9f2dfdfe505c88e7e662be4b0fcaf23eef` |
| 16675836689 | qualification-storage-ubuntu-24.04 | 3,060 | `fa6f168a0f31295945efc7803a06c38b7ee5d54c2256a15d7255a31fb052ead1` |
| 16675836996 | build-vendor-ubuntu-24.04 | 58,706 | `4ee9a13e0d42f48174ab343074f902e58667305e2d0156cdd6cacc0ec200ae89` |
| 16675846871 | runtime-sql-ubuntu-24.04 | 4,733 | `af75871b75ba18c56ff32179a1cd5863e2033839a42f736e7d512328d5067c35` |
| 16675912456 | foundation-practice-windows | 59,528 | `272c7a2f8618802b003cfea3c67f53c8eeda8645ed14adc80fc53084292bf609` |

### Preserved final-fix chronology

| Attempt | Application / fixture | Original result and disposition |
|---|---|---|
| `red-4009d0f-app6295ce3` | 6295ce3 / 4009d0f | FAIL, 47/136 observed; 46 PASS and one failed native-predecessor rejection. Actual row deletion in the active successor reproduces FR-I1 before the app edit. |
| `green-41e085f` | 41e085f / 41e085f | FAIL, 47/136 observed. Native rejection succeeds; the fixture's provider-object detachment/distinctness assumption fails. Its directory name does not change its status. |
| `diagnostic-58839b5-app41e085f` | 41e085f / 58839b5 | FAIL, 46/136 observed; ObjectDisposedException while inspecting an already-disposed provider property. Diagnostic oracle failure. |
| `diagnostic-af4238e-app41e085f` | 41e085f / af4238e | FAIL, 55/136 observed; 54 PASS and one actual bound-predecessor mutation. Native completion and providerTransactionReused=true are observed; this motivates Ruling 14. |
| `green-d66789d` | d66789d / d66789d | PASS, one complete final 140/140 local run; all original and added assertions, original failures and cleanup details retained. |

Each parent attempt removed its owned main DB and scratch copy. Original source IDs, partial counts, primary errors and log bytes remain unchanged. The intermediate 41e qualified manifest/DLL are retained as superseded proof, with no publication binaries or caches in the archive. Detailed impact, commands and limitations remain in [the final-fix record](WHMS-PG-01-FINAL-FIX.md), immutable archived fixer report and scoped review.

## Historical foundation implementation scope

The following original implementation, identity, 96/79 execution and failure records retain their original source scope. They precede FR-I1 and do not qualify the later ownership correction. Current 140/84 proof and resolved final review are above; the complete pre-fix composite is preserved as `snapshots/composite-cdc01ce.json`.


The application registers Npgsql 10.0.3, validates the provider/dialect and PostgreSQL search-path configuration before database work, and selects an explicit PostgreSQL migration stream. Its five reused identity migrations execute against `dbo` with quoted PascalCase names. Existing SQL Server migration files and IDs remain byte-for-byte unchanged. No PostgreSQL business migration or synthetic foundation stamping version was introduced.

The independent fixture observes the exact selected migration types/IDs before execution and the complete nine-table catalog afterward: eight foundation tables plus `VersionInfo`. Fresh and repeated **published application processes** perform migration. Real application startup, cookie/antiforgery login, protected identity reads, bounded session behavior, signout, admin and ordinary accounts, restart preservation, capability rejection and typed database round-trips run on a disposable PostgreSQL server. Direct requests to unported business, warehouse, report and dynamic-data surfaces are rejected before their denied feature work. Route admission, permission filtering, navigation and the client permission envelope share the bounded foundation policy documented in the [implemented policy](../../engineering/WHMS-PG.md#implemented-foundation-policy).

Two related permission corrections are included. Changed user grants target the stored row ID while preserving key spelling and native one-row validation. PostgreSQL user/role full-set replacement locks the existing parent under an actual active ReadCommitted native transaction before reading the current set. Two real connections establish blocking, replacement, no-op and rollback behavior; unsupported isolation and completed/absent transactions reject before mutation. This is a guarantee for cooperating native APIs from clean state. It supplies no direct-SQL casefold uniqueness, arbitrary normalization, preexisting-duplicate repair or stale-editor conflict detection.

The shared qualification helper now accepts explicitly opted-in, ordinary, one-hop, in-root POSIX directory/file aliases while retaining Windows Junction behavior and default rejection. External, dangling, chained, linked-ancestor and root-target aliases remain rejected before cleanup. It unlinks aliases before traversing ordinary owned contents. The existing Ubuntu/Windows foundation jobs gain focused storage-boundary checks; all prior jobs, matrices, assertions, Default calls and timeouts remain. Both existing workflows now trigger on `v2`; a separate pinned PostgreSQL job supplies the new provider's hosted qualification.

The final fixture correction rejects unexpected expression indexes instead of omitting them during catalog observation. Process cleanup preserves the original database error, records cleanup failures separately, bounds drain waiting and distinguishes completed stream hashes from retained partial files. These are executed negative cases, not catch-all-exception PASS handling.

## Historical source, artifact and publication identities

| Role | Exact identity | Meaning |
|---|---|---|
| Original audit/main baseline | `03f70f882282daaafd5065207a0a6017d27d3df5` | Source-map baseline and prerequisite of the original-history bundle |
| Task 1 reviewed documentation | `c54ff1ba4490cfb976dbeb38e3c6cbd0b9194cf5` | Reviewed from `2e02d56f4a7f0455198404afc23461fc47fe7354` |
| Task 2 reviewed implementation | `8a38749485682cd11bb09118c7f7a66b5542cab5` | Original Task 2 plus the approved F1/F2/F3 fix |
| Qualified local application source | `6295ce33b178da3fe64b42c21d5ae888020140a1` | The only completed local qualified Default application publication |
| Earlier 93-assertion fixture | `9016b7b3108495156adf57e1b8051d3c1a1319e2` | Original complete run retained; superseded for I1/I2 scope |
| Final local fixture and reviewed Task 3 | `e40588af9f08461e7c3fe42d3bbe5afc0a4df2a6` | Full 96-assertion run and separate focused 26-assertion run |
| Original local handoff | `36154e4f9cf2eee39faadfbb19aa8a694c9cdf8b` | Task 3 plus documentation-only handoff |
| Published hosted source / Task 4 base | `93b46aec2478f480b28567d1da62a8d4fc71cd73` | Actual `v2` push workflow source; different commit metadata, identical handoff tree |
| Common original/published handoff tree | `5dd0998d0089d65443fbc2b668a8a785caf3a471` | Source content equality, not a new local execution |
| Original evidence documentation / Task 4 reviewed head | `779c5fa08830ee8999995b5d6c6a4e65e2655537` | Independent Task 4 review Approved for `93b46aec2478f480b28567d1da62a8d4fc71cd73..779c5fa08830ee8999995b5d6c6a4e65e2655537`; documentation-only, with no execution at this SHA claimed |
| Minor M1 documentation closeout | Later containing Git commit, recorded in `task-4-minor-m1-report.md` and repository history | Warning clarification, review status and immutable Task 4 report/review retention; no new runtime execution or whole-branch review claim |

Direct CLI push failed because no GitHub username credential was configured. It did not mutate the remote and was not an automatic approval-review rejection. The coordinator used the already authorized connected GitHub Git-data API to publish all 20 commits in sequence. Each created tree was compared with the original local tree before publication; the update was fast-forward-only from the expected baseline with `force=false`. Changed commit metadata gives new SHAs without changing source bytes. The preserved backup ref is `local/pg-foundation-reviewed-36154e4`.

The archive retains `source/publication-map.json` and `source/local-review-36154e4.bundle`. The bundle is **126,325 bytes**, SHA-256 **`f08eadf672cb1eff6ff165d9f400bd1e1e83e9c56940221fc4f4292d51e90558`**, and requires baseline `03f70f88` in the reviewing repository. All 20 local/remote tree pairs and their sequential remote parents were independently reconciled during evidence preparation; `git bundle verify` succeeded. Original review and execution SHAs stay unchanged in every raw record.

### Qualified local artifact

| Item | SHA-256 or observed value |
|---|---|
| `MyWHMS.Web.dll` | `1196320fa67b0cdc0ba088b66414eacff156bbd4271b1ba3a59b9944b06af8f3` |
| `publish-provenance.json` | `a2acc430dc81b356367e98b032f46dd7092acf4ed3794f8b369561de2dc2725a` |
| Build identity key | `93d44d69d87acdc17f0315dba9c09c60c7c4427584320de3685e716fb17467db` |
| Source inventory SHA-256 | `03cd299157482971517864e41cee43b062e6d050259136005d0bdd2584025320` |
| Original publication inventory | 563 files; 57 ES modules; provenance schema version 3; Default, Release, framework-dependent `net10.0` |
| Final full `PostgresFixture.dll` | `6127e4e8f6121a468fc7e1309cb97ee1287f2a6352f10f2b3233bb8640c26650` |
| Full `postgres-smoke.json` | `43d7837160af10d2a7c95a982072df15268406cb71b3130810d97aec097e68eb` |
| Full `fixture.json` | `d714a39f1fc816c1307dcd8d85dc9ee856d43905d30accd4081789991b89d6c5` |
| Focused `PostgresFixture.dll` | `b64738390dfdcc0ee0ba0e61587bbf8552860ea025547085d8e7d3bee9a04699` |
| Focused `verification.json` | `28ff4b20661451bc4532f15191fb6b837178e210c9db0da00cccd0352e2a25b7` |
| Focused `fixture.json` | `0e28173c42f2501495f11fe32d278a9b3827007ad24cda9b80d0669ee18744cb` |

These files are under archive prefix `local/pg-task3/`: publication metadata in `build-6295ce3/`, full receipts in `attempt-08-e40588a/`, focused receipts in `review-r1-focused-e40588a/`. The binary publication is excluded from the portable archive; its full inventory, evaluated inputs, profile, dependency observations, toolchain, machine-file exclusion and guarded cleanup records are retained. Evidence preparation rehashed the immutable manifest and application DLL and matched all ten final fixture input hashes to their original Git objects. The qualified-copy receipts retain the earlier complete publication inventory verification.

### Complete delta and reuse disposition

From application `6295ce3` to fixture `e40588a`, the **entire delta is eight files**: `scripts/build/Invoke-PostgresSmoke.ps1`, and `tests/postgres/{ApplicationProcess.cs,FixtureRegressionCases.cs,FoundationContract.cs,PostgresDatabase.cs,Program.cs,README.md,Receipt.cs}`. It contains fixture diagnostics, index observation, process cleanup, required regression cases and completed/partial log accounting. Application, migration, vendor, dependency, lockfile, build driver, profile and toolchain inputs are unchanged. Reusing the verified publication therefore retained its original app identity while executing the affected fixture and adapter at `e40588a`.

From `e40588a` to original handoff `36154e4` and its tree-equivalent published `93b46ae`, only `docs/superpowers/plans/2026-12-13-whms-pg-foundation.md` changes. The hosted run builds its own artifact at the published SHA; the local app/fixture evidence is not renamed. The later evidence revision changes only acceptance/status/decision guidance, the plan completion record and portable evidence. It does not create a new application or fixture execution. The [composite](WHMS-PG-01-COMPOSITE.json) records these deltas explicitly.

## Historical local verification and case reconciliation

The final local full run is `local/pg-task3/attempt-08-e40588a/`. Both adapter and fixture report PASS/exit 0. Required and observed ledgers have **96 entries, 96 passing, zero missing, duplicate, unexpected or failed assertions**, and no parent primary or cleanup error. The actual hosted run independently passed the same 96-assertion vector at its own app/fixture SHA. Each local row below retains the original local count; hosted-specific obligations use their separate retained evidence.

| Case | Required / passing local assertions | Observed scope |
|---|---:|---|
| PG01-01 | 5 / 5 | Registered provider and real connection; driver/server identity; unsupported provider/dialect/settings rejected before forbidden work |
| PG01-02 | 3 / 3 | Independent exact five-type PostgreSQL and 28-ID SQL Server selections; invalid selection rejected |
| PG01-03 | 3 / 3 | `dbo` search path, all nine objects in the expected schema, no public shadows, runtime user metadata agreement |
| PG01-04 | 26 / 26 | Actual fresh migrate, exact versions/columns/keys/indexes, generated identities, seeds, allocation, native unique/FK errors and expression-index rejection |
| PG01-05 | 5 / 5 | Repeat migrate/startup/restart preserve version metadata, seeds and sentinel data; login/read after restart |
| PG01-06 | 12 / 12 | Login dependencies, real credentials/cookies/antiforgery, protected read, rejected anonymous/invalid requests, account binding, session and signout |
| PG01-07 | 27 / 27 | Exact native action/transport/parameter boundaries, denied downstream counters, real HTTP, permission mutation and two-connection user/role replacement protocol |
| PG01-08 | 7 / 7 | Exact numeric/date/UTC/bigint/UUID/boolean mappings, overflow, timezone change and inherited timestamp semantics |
| PG01-09 | 8 / 8 | Cleanup ownership, real command failure, original SQL error, closed ledger, process exit/drain accounting and bounded combined failure |
| PG01-10 | PASS — CI_VERIFIED | Actual PostgreSQL job, healthy pinned image, qualified artifact, complete 96-assertion ledger and successful evidence upload |
| PG01-11 | PASS — CI_VERIFIED | All four retained jobs; actual SQL Server fresh/repeat/upgrade and bounded HTTP regression on both OS entries; storage and Windows practice |
| PG01-12 | PASS — technical evidence | Local/hosted/source/artifact/required-case/ZIP digest/portable archive reconciliation complete; independent Task 4 documentation review Approved; later integrated FR-I1 review resolved by the scoped fix above |

The applied PostgreSQL versions are exactly `20141103140000`, `20141111113000`, `20160515072600`, `20161029130000`, `20261105120000`. Pinned FluentMigrator 8.0.1 uses the Postgres15 generator and Postgres10 column implementation: observed identity columns are **GENERATED ALWAYS AS IDENTITY**, not the initially hypothesized serial/bigserial form. The schema oracle was corrected before its implementation. `LanguageName` is NOT NULL; `VersionInfo.Version` is bigint/NOT NULL with unique `UC_Version`, no primary key, nullable `AppliedOn` and nullable `Description(1024)`.

Observed local versions are SDK **10.0.405**, both shared frameworks **10.0.16**, Node **24.23.0**, npm **11.21.3**, PowerShell **7.7.1**, Serenity **10.12.1**, FluentMigrator **8.0.1**, Npgsql **10.0.3** (assembly `10.0.3.0`) and PostgreSQL **18.7** (`180007`). The native Linux PostgreSQL build used no ICU/readline/zlib, UTF8 and `C.UTF-8`; initial timezone was Asia/Bangkok and typed round-trips also ran in Pacific/Auckland. This local source-built server is distinct from the hosted pinned container.

The full final process vector is migrate-fresh **0**, migrate-repeat **0**, migrate-rejected **1**, application-first **137**, application-restart **137**, failure-child **1**, cleanup-failure-child **1**. The two application exits are explicitly **fixture-initiated stops** with completed streams. They are not graceful exit-0 evidence. All seven parent process facts have obtained exits, completed stdout/stderr and no parent cleanup failure.

Both intentional child receipts remain **FAIL** with the actual Npgsql `42703` missing-column error. The original failure child has successful cleanup and no cleanup error. The combined-failure child separately retains an `IOException` and `TimeoutException`; both real probe exits are 0, while both stdout streams remain classified as undrained. Its stalled disposal took **510.6672 ms** against a 500 ms deadline and 1,500 ms scheduling allowance; the controlled completion stall is 5,000 ms. Their database cleanup succeeds independently. The full main database and both child databases were removed. The two partial stdout files are hashed only in the adapter's `partialLogHashes`; they are absent from completed-log hash sets.

The separate focused fix run passed **26/26** assertions at the same fixture source, with its own assembly/receipt hashes and **510.2664 ms** stalled disposal. It overlaps the full run and is not added to 96. Evidence preparation checked full-run **20 outer + 18 inner + 2 child completed-log entries**, plus **2 partial entries**; focused-run **10 outer + 8 inner + 2 child completed-log entries**, plus **2 partial entries**. All final recorded hashes match. Repeated entries identify the same logs and are not additional tests.

Other scoped local evidence remains at its tested source: `storage-6295ce3-metrics` **40 assertions**, `storage-6295ce3-cleanup` **35 checks**, and retained-provider fixture `9016b7b` **21 registration-only assertions** against application `6295ce3`. The exhaustive retained failed-build inventory found exactly **six** aliases (five directories, one file), all rejected by default and admitted only by the owned opt-in proof. **912,712,533 bytes** is observed logical file length counted once; allocated disk and I/O were unavailable, and the live filesystem walk was not atomic. No SQL Server database runtime was executed locally.

## Historical hosted execution at 93b46ae

The coordinator retained terminal GitHub run/job/step observations, all five job logs and all nine original artifact ZIPs. All three `v2` **push** workflows finished **successfully on attempt 1** at **`93b46aec2478f480b28567d1da62a8d4fc71cd73`**. The authoritative `hosted/ci-reconciliation.json` passed **53/53 checks** and has SHA-256 **`bf35b5af9b78d35bd326c9613359b44bc7724d7656eaa31ed4c7ac2e7139795b`**. Archive preparation independently rehashed its bytes, the nine ZIP/API digests and selected extracted payloads, and reconciled the final PostgreSQL ledger/log hashes. It did not rerun the jobs.

| Actual required job | Job ID | Run / workflow | Terminal result |
|---|---:|---|---|
| PostgreSQL foundation (ubuntu-24.04) | 151047122244 | [49103619032, run 1 — PostgreSQL](https://github.com/chung6a8m/MyWHMS/actions/runs/49103619032) | SUCCESS |
| Build and runtime (ubuntu-24.04) | 151047121340 | [49103618986, run 135 — foundation](https://github.com/chung6a8m/MyWHMS/actions/runs/49103618986) | SUCCESS |
| Build and runtime (windows-2025) | 151047121465 | [49103618986, run 135 — foundation](https://github.com/chung6a8m/MyWHMS/actions/runs/49103618986) | SUCCESS |
| Verify source (windows-latest) | 151047121458 | [49103618971, run 170 — vendor](https://github.com/chung6a8m/MyWHMS/actions/runs/49103618971) | SUCCESS |
| Verify source (ubuntu-latest) | 151047121727 | [49103618971, run 170 — vendor](https://github.com/chung6a8m/MyWHMS/actions/runs/49103618971) | SUCCESS |

Every required step was observed successful, including real PostgreSQL publication/migration/HTTP execution, service-log retention and evidence upload; both retained build/SQL Server paths; both OS storage checks; Windows qualification routing and foundation practice; and both vendor verifications. Windows-only steps are intentionally conditional and do not create missing Linux obligations. Four successful baseline jobs at `03f70f88` remain historical context only.

### Original PostgreSQL CI artifact and environment

The configured image is `postgres:18.7-bookworm@sha256:e742a2668255221388004f3a42b6150a2103f5054ab3a4a93ae9e4f01e551c35`. Its actual observed repository digest matches that pin. The observed image ID is **`sha256:b13c09fd6715320d084ad6f6f91373d07129f4678d3776b63291f1354a838be3`**, and recorded health is **healthy**. The running server is PostgreSQL **18.7 / 180007**, Debian package `18.7-1.pgdg12+5`, with UTF8 / `en_US.utf8`, `dbo` schema/search path and initial timezone `Etc/UTC`. These observations are distinct from the native local server's `C.UTF-8`/Asia-Bangkok build.

Both hosted application and fixture source are the actual checked-out `93b46ae`. The build uses Default with SDK **10.0.405**, both shared frameworks **10.0.16** and the approved dependency/Node pins. Its qualified publication retains **563 files** and independent profile/input/toolchain/cleanup metadata. Exact hosted hashes:

| Hosted item | SHA-256 |
|---|---|
| Application DLL | `679470178f20e9eb531445907cf25b79400e663330e6e719eba039215c15a5ee` |
| Fixture DLL | `470799fb9744afe0083d8a96aa0e6427ccedda2e980d6de7f16b931cb33374ed` |
| Publication manifest | `ff18e61082e7249bab6cc1126cb6fec5d8cccea5098ae7ab9266fec83dbacc07` |
| Native fixture receipt | `f847b07904a207c0fb348d83a00488d75a20e158cb29a584ffd75fd9e457f459` |

The actual hosted ledger passed **96/96**, all nine local case groups, with no primary/parent-cleanup/completeness error. Its 20 outer completed, 18 inner completed and two partial log hashes match; the two combined-child completed stderr hashes also match. Both negative children preserve SQLSTATE 42703, with exactly two separate expected cleanup errors in the combined child. The main and both child databases were removed, scratch was removed, and parent processes have obtained exits/completed streams. Fixture-stopped application processes remain exit 137. Raw `Hosted` fields in the local and hosted fixture receipts intentionally stay PENDING: their scope is PG01-01–PG01-09. This independent actual-run reconciliation supplies composite PG01-10/11/12 without editing those receipts.

### Retained SQL Server and platform regressions

| Actual environment | SQL Server version | Runtime assertions | Migration paths | Storage metrics / cleanup |
|---|---|---:|---|---:|
| Ubuntu 24.04 | `16.0.4305.5` | 79 PASS | Fresh 28; repeat 28; baseline 4 → upgrade 28 | 40 / 35 PASS |
| Windows 2025 / LocalDB | `17.0.4025.3` | 79 PASS | Fresh 28; repeat 28; baseline 4 → upgrade 28 | 36 / 27 PASS |

Both actual SQL Server runtimes preserve the complete repeat migration history and execute the new current-only HTTP/UserData/SessionStatus/UnitMeasure list and user/role permission-mutation coverage, with successful owned cleanup. Windows foundation migration/scaffold practice and qualification routing also pass. The routing artifact includes intentional synthetic success/failure receipts that exercise harness decisions; they are neither failed hosted jobs nor real browser/business acceptance.

The retained foundation workflows intentionally keep their **ordinary Default build** path. Their raw runtime `artifactSourceSha` is **null**, as `Invoke-RuntimeSmoke.ps1` populates it only when an expected qualified build context is supplied. That field has not been synthesized. Source binding is instead the observed job checkout at `93b46ae`, same-job machine-settings/toolchain build receipts at that SHA, the workflow's shared publish directory and the actual runtime DLL hashes: Ubuntu **`41f480c5867f4606a023b22d1c480aca3f643bea7e2f08d2613b48f752ecf8c2`**, Windows **`dfe4c41e6d5c8d62a073f391ee60d590a134c00fc810dad1ff68c946a4b15f98`**. These are same-job publications, not qualified-cache artifacts. The PostgreSQL artifact has its separate strict qualified manifest. No local SQL Server execution or broader SQL Server business-suite result is inferred.

### Original hosted artifacts

Every ZIP below is archived unchanged at `hosted/artifacts/<ID>.zip`; its API digest and `download-verification.json` agree with independently rehashed bytes. Selected `.json`, `.log` and `.txt` extractions are byte-matched to those originals. The uploaded synthetic PostgreSQL login HTML remains inside its original ZIP to preserve the digest; no duplicate standalone HTML is needed. No signed download URLs, production credentials or data-protection keys are retained.

| Artifact ID | Actual artifact name | ZIP bytes | SHA-256 |
|---|---|---:|---|
| 16670879939 | qualification-storage-windows-2025 | 3,062 | `dc41aa5b3957a4964a9af114b0e71bbb4e00370c9c7f0acef98a73e441ee760b` |
| 16671544646 | build-vendor-windows-2025 | 59,274 | `68498e145f841726389b2fdd69739840f43d6cc3959e9e91c5ae417fd0688066` |
| 16671788568 | runtime-sql-windows-2025 | 4,036 | `17bce10de2e7c70ddac36d407fc6bec856af5663a5cfb67e7e4c45ad1707d8e7` |
| 16671802390 | foundation-practice-windows | 59,536 | `adec4560b5e349aa2dea584adab254316cf88e89f3ae4833df819e5d93203dea` |
| 16672086303 | build-vendor-ubuntu-24.04 | 58,710 | `6286a7980b250988d0d49690c4a35d76aa779aaf98aebba0f51b1002b83439b7` |
| 16672275160 | qualification-storage-ubuntu-24.04 | 3,050 | `ba455256b4ec9afd1f0459d583ad0e7c199cf213685986a8b62e4aa7dd95549d` |
| 16672275404 | runtime-sql-ubuntu-24.04 | 4,357 | `145098b43df471643a9c53916355562d11fa17b9ba4cca41bde1996a66c2cbff` |
| 16672275446 | postgres-foundation-93b46aec2478f480b28567d1da62a8d4fc71cd73-49103619032-1 | 207,281 | `f50a69ffee2037330168984e7f5fa5a05d5633e57fdaf98d5149d119f37b25fa` |
| 16672280416 | qualification-routing-windows | 133,954 | `fd36ea92e10e253f4afe3ef6097ebd9bbd48606ac21e03a0c715c9082abd7892` |

The coordinator initially assumed normalized job metadata contained `html_url`, then assumed the retained SQL Server optional source field was populated. Both were metadata-parser/interpretation errors. Actual observed parent run URLs plus exact job IDs and the ordinary Default source-binding contract resolved them. The original provisional **FAIL** `hosted/ci-reconciliation-optional-field-assumption.json` remains beside the corrected 53-check PASS. No source or raw test receipt changed, and no application/test/CI rerun was needed.

## Preserved failures and review dispositions

No failed or stale receipt was overwritten. Raw archived statuses are intentionally mixed: failed attempts, successful later runs and deliberate negative children have different purposes. The manifest hashes their actual bytes; it does not repair old internal hash fields.

| Attempt or finding | Observed result and resolution | Portable evidence |
|---|---|---|
| Baseline PostgreSQL migrate | Exit 1: Npgsql factory absent. Diagnostic RED before the provider addition. | `local/baseline/baseline-postgres-migrate.log` |
| Task 2 initial build | TS2314: generic WidgetProps misuse; corrected before the qualified Task 2 candidate. | `local/pg-task2/build.log`, `reviews/task-2-report.md` |
| Task 2 temporary HTTP attempts | Native indented JSON, binary favicon decoding and omitted-null warehouse property assumptions failed; corrected harness assertions preserved actual application behavior. | `local/pg-task2/run-20261213-162832/`, `162856/`, `162922/` and root probe logs |
| Task 2 F1/F2/F3 review | Protected page/download account-binding precedence, query-source binding and script-only JSON admission required fixes. Corrected RED had 13 expected finding failures; the fix at `8a38749` and scoped re-review are Approved. | `reviews/task-2-review*.md`, `local/pg-task2/fix-1/`, `run-20261213-165238/` |
| Task 2 fix helper attempts | Recursive compile glob, reused simulated auth scope and an incorrect RegisteredScripts permission expectation failed. Final native 403/NotLoggedIn/header distinctions were retained; permissions were not relaxed. | Original build/probe logs and `run-20261213-165113/receipt.json` |
| Task 3 run01, `a9d9243` | **Automatic approval review rejected an unexpected external Application Insights/Visual Studio telemetry operation.** No qualified publication or fixture DB existed. This is a blocked tool attempt, not an application finding. Documented PowerShell and .NET opt-outs were set before tool startup for the safer subsequent path. | `local/pg-task3/attempt-01-approval-block.json`, original build/run logs |
| Task 3 run02, `b7b62f0` | Build/publish succeeded, but qualification cleanup rejected an owned POSIX directory alias before provenance completion. No fixture DB started; output remains unqualified. | `attempt-02-cleanup-failure.json`, `build-b7b62f0/`, original logs |
| Owned-link focused candidate `a031780` | Tests reached expected rejection cases, then test cleanup mishandled a dangling POSIX alias. Forward test-only `5334949` correction passed 36/27 checks. | `storage-a031780*`, `storage-5334949*` |
| Task 3 run03, `5334949` | Directory aliases passed, generated npm `.bin/esbuild` file alias remained rejected. No completed qualified manifest or DB fixture. File-alias scope was amended and tested. | `attempt-03-cleanup-failure.json`, `build-5334949/`, inventory receipts |
| Diagnostic-only fixture compiles | CS4007 span/await issue and native API observation deprecation warning; corrected before the final qualified run. Unqualified publication compiles are not acceptance. | `compile-5334949-unqualified/`, `compile-cf17fcc-unqualified/` diagnostic metadata/logs |
| Task 3 run04, `6295ce3` | First completed qualified app; fixture expected an exception type absent from native CLI output. Corrected to the real exit/message contract. Original failure and cleanup remain. | `attempt-04-6295ce3/` |
| Task 3 run05, `c78efe9` | Fixture-only schema `pg_fixture` rejected by PostgreSQL with SQLSTATE 42939; changed to nonreserved `whms_fixture`. Application/HTTP behavior already passed. | `attempt-05-c78efe9/` |
| Task 3 run06, `533d822` | Functional 93/93 PASS, but inner own stdout hash was taken while open. Original PASS metadata is retained as **superseded evidence requiring receipt refinement**. | `attempt-06-533d822/` |
| Task 3 run07, `9016b7b` | Original 93/93 PASS with completed-stream hashes. Independent review then found I1 expression-index omission and I2 primary-error/drain-bound defects. | `attempt-07-9016b7b/`, `reviews/task-3-review.md` |
| Task 3 fix, `e40588a` | I1/I2 resolved; full 96/96 and focused 26/26 PASS. Scoped re-review Approved with no new findings. | `attempt-08-e40588a/`, `review-r1-focused-e40588a/`, `reviews/task-3-review-fix-1.md` |

The portable integrity record also preserves stale own-stream hashes in the earlier already-failed run04/run05 receipts (stdout/stderr) as well as run06 stdout. Their actual member hashes are correct in the archive manifest. None is used as final integrity evidence. Review reports retain their original scope and chronology: Task 1 Approved; Task 2 initial Needs fixes then F1/F2/F3 Approved; Task 3 initial Needs fixes then I1/I2 Approved. Independent Task 4 documentation review is Spec compliant / Approved for `93b46ae..779c5fa`, with no Critical or Important findings. Minor M1 remains documented. The later integrated FR-I1 review is resolved by the scoped fix and actual fixed-source evidence above.

### Task 4 review and build-warning disposition

The independent Task 4 review of `93b46aec2478f480b28567d1da62a8d4fc71cd73..779c5fa08830ee8999995b5d6c6a4e65e2655537` is **Spec compliant / Approved**, with no Critical or Important findings and one Minor, **M1**. Its unchanged review and the original implementation report are retained as `reviews/task-4-review.md` and `reviews/task-4-report.md`. M1 was addressed as an evidence clarification at `cdc01ce`. That historical follow-up does not expand the original Task 4 approval's range; the later integrated review and scoped FR-I1 disposition are recorded above.

The successful local and hosted application builds report **0 Warning(s), 0 Error(s) in their C# compiler/MSBuild summaries**. Their complete logs also retain npm's **nonfatal install-scripts advisory for `esbuild@0.28.2`**, identifying `postinstall: node install.js` as not yet covered by `allowScripts`. The archived Task 3 report's zero-warnings statement describes the compiler summary. The advisory remains a distinct observed diagnostic in every original log below; no dependency or script policy was changed for this disposition. Successful build/job results and the foundation PASS remain as recorded, with no runtime rerun.

| Original archived log | npm advisory lines | Compiler summary lines |
|---|---|---|
| `local/pg-task3/build-6295ce3.stdout.log` | 17–20 | 63–64: zero warnings/errors |
| `hosted/artifacts/16672275446/build.stdout.log` | 17–20 | 68–69: zero warnings/errors |
| `hosted/artifacts/16672086303/build-smoke.log` | 17–20 | 68–69: zero warnings/errors |
| `hosted/artifacts/16671544646/build-smoke.log` | 17–20 | 53–54: zero warnings/errors |

These logs and the original Task 3/4 reports retain their exact bytes. The composite's `buildDiagnostics` gives their archive-member hashes and the bounded disposition.

## Recorded scope rulings

The original 12 explicit rulings remain verbatim in unchanged archive member `reviews/progress.md`. All **14** rulings, including the runtime-confirmed final-fix amendments, are retained in `reviews/final-fix/progress-terminal-c0157da.md`. This table preserves their purpose and cost if wrong after the working SDD directory is retired. Costs not expressly stated in the original ledger are evidence-preparation risk assessments, not new scope authorizations.

| Ruling | Reason and retained boundary | Cost if wrong |
|---|---|---|
| R01 — Use the dedicated clone in place | Already isolated from the Owner's Windows workspace; the Owner selected `v2`. No additional worktree is needed for isolation. | Rework of branch isolation; bounded by the dedicated clone and preserved original refs. |
| R02 — Act under existing `v2` implementation/push approval | The accepted proposal already authorizes execution and commits/pushes; skill plan-review prompts do not create a new approval requirement. Main merge and Owner result acceptance remain separate. | Unauthorized destination/scope risk; bounded to the explicitly authorized `v2` branch. |
| R03 — Treat PG-00/01 as the first roadmap unit | Foundation cannot close later business increments; whole-roadmap authorization remains in force. | Misstated delivery/acceptance status; avoid by retaining PG-02–PG-06 as PLANNED. |
| R04 — Add native permission/navigation and localized capability hooks to Task 2 | Root/dashboard and query-sensitive session dependencies would otherwise reach unported business SQL. Adds no business capability. | Bounded shared UI/session changes requiring SQL Server impact regression. |
| R05 — Include shared service classification and hardcoded login/sidebar/key-list paths | Navigation filtering does not cover direct requests or every existing entry point. Extra paths require justification and native SQL Server preservation. | Session or transport regression; independently reviewed and covered by F1/F2/F3 fixes. |
| R06 — Correct stored-row targeting for changed user grants | Native OrdinalIgnoreCase identity and PostgreSQL text predicates can disagree; native one-row validation makes the symptom a failed mutation, not silent success. Preserve schema/collation and spelling. | Small reversible repository/test delta, reviewed with Task 3 and both providers' bounded functional coverage. |
| R07 — Set documented telemetry opt-outs before starting tools | The prior wrapper omitted PowerShell's switch. `POWERSHELL_TELEMETRY_OPTOUT=1` and `DOTNET_CLI_TELEMETRY_OPTOUT=1` remove the rejected operation; another rejection must stop that route. | A remaining telemetry path would keep execution blocked; no transmission authorization is inferred. |
| R08 — Serialize native PostgreSQL permission replacement on the parent | Stored-ID targeting alone cannot serialize concurrent case variants. Require a real active ReadCommitted transaction, not a stale HasStartedTransaction flag; reject other isolation before mutation. Preserve SQL Server and spelling. | Focused reversible repository/helper/test delta; no unsupported-isolation or direct-SQL uniqueness guarantee. |
| R09 — Admit owned POSIX directory aliases through explicit opt-in | Needed Linux equivalent of the approved Windows-owned alias behavior. One-hop ordinary target/ancestors, strict root, Ordinal comparison and unlink-before-recursion retain the guard. | Ownership/cleanup damage if checks were weak; focused rejection/sentinel/counting cases are required. |
| R10 — Add focused storage checks/uploads to both retained foundation OS jobs | Newly affected shared storage behavior needs actual Windows coverage. Reuses existing runners; preserves every original job/assertion/profile/timeout. | Bounded CI time/artifact increase; documented exception to branch-filter-only workflow scope. |
| R11 — Extend the same ownership proof to ordinary POSIX file aliases | npm's in-root esbuild alias remained after directory support. Retain plain target/ancestor checks, generic non-following unlink and Windows Junction-only behavior; inventory all aliases before rebuilding. | Guard broadening or misleading storage accounting; covered by file-specific rejected shapes and exhaustive six-link inventory. |
| R12 — Publish through the connected GitHub Git-data API | CLI lacks credentials; the authorized repository connection can preserve all 20 trees while changing commit metadata. Keep the original tested/reviewed history, map and bundle. No access-control change. | Provenance/traceability rework, bounded by per-tree equality, expected-baseline fast-forward update and original refs/bundle; no source bytes or user data discarded. |
| R13 — Require creation-bound permission UOW ownership | A completed supplied owner can borrow a successor transaction and misbind cache callbacks; first-use capture cannot recover the owner. Reuse the existing native-bound adapter/endpoint pattern and preserve SQL Server/native event semantics. | Bounded endpoint/repository integration rework plus affected PG/SQL Server qualification; no broad policy change. |
| R14 — Retain native completion before provider-object access | Actual Npgsql transaction-object reuse defeats the first bound-reference correction. Subscribe a nonthrowing permanent completion marker at construction before consumer callbacks; permit one superseding qualified Default publication and bounded current SQL business-UOW regression. | One additional publication and affected PG/SQL checks; preserve the failed candidate/evidence. No vendor/schema/identity change, broad history replay, extra CI job or second broad review. |

The separate corrected identity-generator research is retained in `reviews/task-3-schema-context.md`; the earlier serial/bigserial inference is historical and superseded. The separate [PG02-STRING-01 decision](../../decisions/PG02-STRING-01-CATALOG-NAMES.md) now approves case-insensitive, accent-sensitive, NFC-equivalent uniqueness with leading/trailing whitespace ignored and display spelling preserved. Its eight-catalog scope and native trimming remain explicit. This closes the policy question; its PG-02 implementation and qualification remain pending, and existing username/permission/currency/prefix rules stay separate.

## Portable archive and documentation validation

The archive uses sorted ordinary-file members with deterministic metadata. `MANIFEST.json` inside it is byte-identical to the [adjacent manifest](WHMS-PG-01-RAW-EVIDENCE-MANIFEST.json); it gives each other member's SHA-256, byte length and original observed path. Its own hash and the archive hash are in the [composite](WHMS-PG-01-COMPOSITE.json), avoiding a self-hash cycle. The unchanged `PORTABLE-PATHS.json` and additive `PORTABLE-PATHS-FINAL-FIX.json` map observed absolute paths to archived members and explicitly describe excluded payloads; `FINAL-FIX-README.md` explains the current versus historical namespaces. Raw absolute paths are historical observations, not required paths on the reviewer's machine.

| Portable package fact | Exact value |
|---|---|
| Compressed archive | 9,285,157 bytes; 877 ordinary-file members including internal manifest |
| Archive SHA-256 | `3214fa97285121ec6a8f1ff378b24a33c1f33ad746c777e67367a94ba52fddcf` |
| Internal/external manifest SHA-256 | `ce4ee06b859186276f0a28736a3602aaed9a99cae18a1fd1ee171b2a55233529` |
| Original GitHub artifact bytes | 18 ZIPs, 1,077,594 bytes total; all 18 original API digests matched, including nine new ZIPs / 544,334 bytes |
| ZIP member coverage | All 320 original members preserved inside 18 ZIPs; 318 selected separate extractions retained, including 159 newly byte-matched; each synthetic login HTML remains only in its original ZIP |

This final extension preserves **all 553 preexisting payloads byte-for-byte, with every manifest entry unchanged** from `cdc01ce` and adds **323 payloads**, yielding **876 payloads plus the manifest**. The previous 2,510,586-byte / 554-member package has archive SHA-256 `8284d93a67765e620bcdbb529ea73341752f935c51d370830c4ccb56c8c9d0a4` and manifest SHA-256 `13addd150821a3de0a77c8e08b3df27e776bb3631fe777f15fcaaac3ae397037`. That Minor M1 package had preserved its prior 551 payloads and added the original Task 4 report/review. Every historical report keeps its original hashes, counts and pending statuses. The new full progress snapshot retains all 14 Rulings; the original twelve-ruling snapshot remains unchanged.

Added final namespaces retain the original integrated/scoped reviews, amended brief and fixer report, all four failed/incomplete trials and final 140 execution, current local/hosted provenance and logs, both source-history bundles/maps, the Owner-policy snapshot, new nine original ZIPs/extractions and independent 89-check reconciliation. Transfer/base64 scratch exports are excluded. The new source bundle accounts for 5,092,184 bytes of retained original Git history; it is intentionally distinct from the raw receipt package.

Included historical data covers baseline diagnostics; Task 2/3 failed and final receipts/logs; original qualified inventory/profile/effective inputs/toolchain/cleanup; focused storage and provider evidence; task reports/reviews and the original rulings; the source publication map and original-history bundle; terminal hosted run/job metadata/logs, all nine original ZIPs and selected matching extractions, both coordinator reconciliation records and read-only integrity checks. Application publications, caches, `obj`/`node_modules`, database files, credential/environment files and data-protection keys are excluded. No standalone captured HTML is copied; original hosted ZIP bytes retain their uploaded synthetic login HTML unchanged. The archive is a review/diagnostic package, not a runnable app backup.

Evidence preparation performs only read-only source/receipt/hash reconciliation and documentation checks. It does not rerun builds, migrations, database fixtures, browser flows or historical suites. Original `vendor` and `Migrations/DefaultDB` content matches baseline. Markdown file/heading links, composite references, current-status consistency and the complete documentation-only delta are validated separately from runtime execution. Original Task 4 and Minor M1 validation counts remain in their unchanged reports and historical composite. Current final-extension counts, added paths, source bindings and actual checks are recorded separately in `final-evidence-extension-report.md` and the current composite. No original report or receipt is overwritten.

## Limits and next increment

This evidence qualifies bounded identity/foundation behavior only. It does not establish business parity, full browser/client behavior, complete session recovery, PostgreSQL upgrade replay, SQL Server business-suite requalification, cross-provider data conversion, restricted runtime-role/owner ACL proof, target-host or offsite recovery, production activation, G-DEPLOY PASS, main merge, or Owner implementation acceptance. Local synthetic-superuser success is not restricted-role qualification. Later capability activation needs its own schema, application and acceptance evidence.

PG-02 remains the next authorized implementation increment: master data, exact decimal/Row mappings, settings/UOM, transactional numbering and warehouse-scope security with real CRUD/browser/concurrency evidence. It must retain the verified foundation identities, add PostgreSQL migrations forward and prove current/earlier PostgreSQL upgrade behavior when required. [PG02-STRING-01](../../decisions/PG02-STRING-01-CATALOG-NAMES.md) is Owner approved and closes that choice; implement its explicit case/accent/NFC/trim uniqueness and display rules in PG-02 without repeated approval. Foundation execution does not prove that future implementation. Transaction/core qualification still precedes PG-04 purchasing. The branch remains prepared for continued authorized development; the foundation does not close the roadmap.
