# PostgreSQL stage-aware fixture

This focused `net10.0` executable consumes a **qualified Default publication**.
It references that publication's assemblies and runs with its dependency and
runtime manifests. It has no application ProjectReference or independent NuGet
driver graph. The PowerShell adapter reuses the existing qualification identity,
inventory, exact-toolchain and guarded-scratch helpers.

```powershell
# Historical PG01/Full only. For PG02 use the explicit stage and check set below.
# Set both in the parent process before launching pwsh/dotnet.
# POWERSHELL_TELEMETRY_OPTOUT=1; DOTNET_CLI_TELEMETRY_OPTOUT=1
$head = git rev-parse HEAD
$build = '/absolute/fresh/build-report'
./scripts/build/Invoke-BuildSmoke.ps1 -Qualification -BuildProfile Default -ReportDirectory $build
$hash = (Get-FileHash "$build/published/MyWHMS.Web.dll" -Algorithm SHA256).Hash
# WHMS_PG_ADMIN_CONNECTION is supplied in the environment, never on the command line.
./scripts/build/Invoke-PostgresSmoke.ps1 -PublishDirectory "$build/published" `
  -ReportDirectory '/absolute/fresh/pg-report' -ExpectedPublishHead $head `
  -ExpectedPublishAssemblySha256 $hash -DisposableServer
```

The connection must name maintenance database `postgres`, a single numeric
loopback endpoint and explicit credentials on an exclusively disposable server.
The fixture generates its own names, records successful creation and rejects
every non-owned cleanup target before connecting or issuing mutation SQL.
Callers cannot select the migrate/drop database. The owned application copy may
contain temporary native upload files and data-protection keys; only retained
receipts/logs are uploaded, and the copy is removed through the existing guards.

## Independent oracle and source trace

`FoundationContract.cs` independently records the five PostgreSQL migration IDs,
the retained 28 SQL Server IDs, all columns/types/nullability/defaults, primary
keys, named indexes (including sort order), foreign keys and declared local case
IDs/subassertions. It is not generated from the tested application or database.
PostgreSQL 18 `pg_attribute.attnotnull` is authoritative for nullability;
additional not-null catalog constraints are not mistaken for application checks.
Primary-key semantics are asserted without inventing a provider-specific name.

The five unchanged historical migrations are the direct application sources.
The implicit details were resolved against FluentMigrator **8.0.1**, commit
[`1a4eabcd3275eeb747734addc913580f89e0a22c`](https://github.com/fluentmigrator/fluentmigrator/tree/1a4eabcd3275eeb747734addc913580f89e0a22c):

- `ColumnDefinition`, `CreateTableExpressionBuilder` and `ColumnBase.FormatNullable`: an unspecified `IsNullable` emits NOT NULL, including Languages.LanguageName.
- `PostgresRunnerBuilderExtensions.AddPostgres` selects `Postgres15_0Generator`; its inherited `Postgres10_0Column` emits **GENERATED ALWAYS AS IDENTITY** by default, with PostgreSQL-owned sequences. The older serial generator is not selected.
- `PostgresTypeMap`: DateTime maps to timestamp without time zone, DateTimeOffset to timestamp with time zone, bounded String to varchar, `String(int.MaxValue)` to text, Guid to uuid and Int16 to smallint.
- `DefaultVersionTableMetaData` plus VersionMigration/VersionUniqueMigration/VersionDescriptionMigration: VersionInfo has Version bigint NOT NULL, nullable AppliedOn timestamp and Description varchar(1024), unique UC_Version and no primary key.

Serenity **10.12.1** release
[`1ff34a2e903ae8c06a76a7d2699fe62137633873`](https://github.com/serenity-is/Serenity/tree/1ff34a2e903ae8c06a76a7d2699fe62137633873)
is the native API reference. `MigrationUtils.IdentityKey` applies
NotNullable/PrimaryKey/Identity without an alternate generation feature.
Native SqlUpdate.Execute retains ExpectedRows.One; native permission dictionaries
and sets use OrdinalIgnoreCase. Vendor is read-only research, not a dependency.

## Receipt, failures and limits

The adapter writes `postgres-smoke.json` before preparation. `fixture.json`
records exact required local cases PG01-01..09 and their predeclared subassertions,
source/artifact/fixture identities, runtime/driver/server metadata, expected and
observed schema/migrations, HTTP observations, process exits/stream paths,
original exceptions/SQLSTATE and database ownership/cleanup. The final validator
rejects missing, duplicated, unexpected and failed entries. A group that checks a
declared vector records that complete vector and requires every member.

Two distinct negative paths execute: the actual application migrate command
rejects a mismatched Npgsql/SQL Server dialect before selection; a child fixture
creates its own database, encounters deliberate SQLSTATE 42703, exits nonzero and
preserves its original error while separately attempting cleanup. Cleanup uses a
fresh deadline and never replaces the primary failure.

The [PG01 implementation record](../../docs/acceptance/evidence/WHMS-PG-01-IMPLEMENTATION.md) records the separate hosted results for PG01-10 through PG01-12. Local HTTP proves the
rendered dependencies and real authentication, not browser execution, full
session recovery, business parity, production qualification or Owner acceptance.
Fixture-only numeric/date probes use `whms_fixture`, outside the `dbo` application
schema. Historical SQL Server source and all historical fixture paths are kept.

`PermissionConcurrencyCases` exercises the native repositories with independent
native wrapped connections and creation-bound `BusinessUnitOfWork` adapters. It observes actual server blocking
through `pg_blocking_pids`, then tests additions, replacements, empty/case-only
no-ops, commit/rollback release, another owner's independent progress, and
unsupported/completed-transaction rejection. This is the cooperating PostgreSQL
permission-update API protocol at ReadCommitted; it does not claim direct-SQL
casefold uniqueness or broaden the current SQL Server sequential regression.

`PermissionLifecycleCases` adds 44 required normal-run assertions for FR-I1.
Both user and role run all combinations of native/bound predecessor,
commit/dispose and empty/replacement, always completing the predecessor before
its first-ever permission repository call and starting a successor on the same
wrapped connection. Rejection checks compare full stored row IDs/keys/grants
inside the successor and through an independent observer. Each successor then
performs a valid mutation: commit expires the real relevant native cache groups;
rollback preserves rows and caches. Fresh request contexts resolve the actual
native permission services, so request-local memoization cannot hide missing
invalidation. Role changes cover both role and user permission generations.
Native async filters on the two actual endpoint classes additionally prove
creation binding and native-owned success/failure completion. Each native completion
callback starts a same-connection successor before the endpoint closes its
connection, checks the completed adapter's rejection and preserved rows, then
mutates and rolls the successor back. This distinguishes constructor-bound native
completion tracking from a flag set only by wrapper Commit/Dispose methods.
Npgsql's provider transaction object may be recycled; the fixture records native
completion before starting the successor and observes reuse without requiring a
particular allocation policy or reading a disposed transaction property. Fresh unbound
native callers are rejected. The full required vector is 140 assertions, including
the original 96; this file adds no optional selector. The existing real HTTP
user/role mutation cases remain required.

`FixtureRegressionCases` covers the schema/process review findings. The index
observation starts from every non-primary index, including expression-only
indexes with no ordinary attribute keys. A real extra expression index is
rejected by name while the clean independent index contract is accepted before
and after removal.

Process cleanup bounds both exit and stream completion, preserves obtainable
exits, cancels real copying and closes process handles. It records cleanup
errors separately instead of throwing over an unwinding primary error. A child
creates its owned database and raises actual SQLSTATE 42703 while a partial
stdout drain fails and a controlled five-second completion stalls. A 500 ms
cleanup deadline plus 1,500 ms scheduling tolerance proves bounded progress to
database cleanup. Undrained streams are explicit and excluded from completed
log hashes; the adapter records their retained partial-file hashes separately
after the fixture process exits. No hidden unbounded follow-up wait is used.

The fixture-only `--review-fixes` mode runs these focused regressions with real
fresh and repeated migrations, the clean schema oracle, row/identity/schema/
VersionInfo preservation and the rejected-dialect command. Every migrate call
uses the native lone `migrate` argument; its verified artifact working directory
supplies the content root. The receipt records that binding and completed drains.
Its closed subset contains 31 existing foundation assertions; the original Full
vector remains 140. Its success is `FOCUSED_PASS` and cannot qualify Full PG01 or PG02.

Receipts capture the nonsecret execution identity at construction. Fixture
children inherit only the admitted `GITHUB_RUN_ID`, `GITHUB_RUN_ATTEMPT`,
`GITHUB_SHA`, `GITHUB_REPOSITORY`, `GITHUB_WORKFLOW` and `GITHUB_JOB` values from
that immutable parent snapshot. Their maintenance connection remains an
environment-only fixture credential; neither it nor CI identity is admitted to
application processes by this path. Other ambient variables and CI tokens stay
excluded. Failure/cleanup checks reconcile the child's environment and run
identity with its parent. Synthetic child-context tests do not prove a hosted run.


## PG02 contract and diagnostic admission

[CatalogContract.cs](CatalogContract.cs) and [PG02 acceptance](../../docs/acceptance/WHMS-PG-02.md) freeze the seven migration IDs/types, all new schema and Name-key expectations and the complete required vectors. `FoundationContract` retains its original five-version/140-row contract. PG02 explicitly maps migration/schema/capability/permission/cleanup facts to the current stage while retaining authentication, typed-value and Ruling14 lifecycle intent.

The adapter defaults to PG01/Full. PG02 adds the closed selections `Full`, `Schema`, `Names`, `Catalog`, `Uom`, `Scope`, `Http` and `Browser`; arbitrary case filters are rejected. Non-Full success is `FOCUSED_PASS`, `QualificationEligible=false`, exact checked IDs and the complete outstanding Full vector. External `HostedRequired` obligations remain separate even after Full succeeds. The hosted integration below describes the implemented runtime sets.

PG02-13 independently requires `sqlserver-company-currency-history-freeze` and
`sqlserver-product-history-freeze`. `HostedHistoryEvidence` assigns both to Task 9
and binds their actual SQL Server evidence to the native
`HistoricalInventoryContracts.Run` currency and both product-attribute paths.
Real blocking/rollback/retry, durable and zero-balance history freezes, direct
SQL rejection and allowed unchanged-field saves are required. These rows cannot
be satisfied by PG02 no-history checks or historical migration vectors/bytes.

```powershell
# Credentials stay in WHMS_PG_ADMIN_CONNECTION. All paths must be disjoint plain directories.
# candidateArgs contains PublishDirectory, ReportDirectory, ExpectedPublishHead,
# ExpectedPublishAssemblySha256 and DisposableServer.
./scripts/build/Invoke-PostgresSmoke.ps1 @candidateArgs -Stage PG02 -CheckSet Names

# Use a fresh report directory for each invocation.
# Schema and Full additionally require all five independently verified baseline arguments.
$baselineSource = $baselineToolchainSource = '65cc659bf12c3a7572edf8b119c77ca340890e1e'
./scripts/build/Invoke-PostgresSmoke.ps1 @candidateArgs -Stage PG02 -CheckSet Schema `
  -BaselinePublishDirectory $baselinePublish -BaselineSourceRepository $baselineRepository `
  -ExpectedBaselineHead $baselineSource -ExpectedBaselineAssemblySha256 $baselineDllHash `
  -BaselineToolchainSourceRef $baselineToolchainSource
```

The d66789de publication is historical PG01 evidence. Both local recovery and hosted PG02 Schema/Full require baseline source and toolchain refs of `65cc659bf12c3a7572edf8b119c77ca340890e1e`. Use its own qualified Default rebuild and actual new DLL and manifest hashes. Hosted CI uses a separate sibling checkout. Distinct source roots cannot be nested. Publications, report and scratch cannot overlap either source root or each other. Both qualified manifests and assembly hashes are checked before report/scratch creation, then copied with the existing inventory guards. The original publications are immutable.

`ApplicationArtifact(Directory, SourceSha, AssemblySha256, ManifestSha256)` binds every application migration/serve process to its own working directory and content root. The current fixture references only current assemblies. Baseline migration is a separate real process, immediately disposed when upgrade setup finishes. The adapter retains its one measured baseline copy until final original-token scratch cleanup. There is no new cleanup API or communication protocol.

`PostgresDatabase` retains its original generated-name/create-ownership guards and accepts a purpose (`fresh` or `upgrade`), never a caller-selected database name. Schema/Full plan separate fresh and upgrade instances; focused business sets use a fresh instance. All successfully created databases must be removed. Fresh one-admin seed assertions are separate from populated upgrade snapshots, which can record the original stage and explicit identity state. CHECK names/flags and definitions are observed separately: the owning schema task must execute all required predicate/negative-mutation rows. Function metadata/body, exact approved expression indexes and unexpected-expression rejection stay distinct obligations.

## Pure contract probe

`Program --contract-probe` runs before artifact/database/host setup. It uses real `Receipt.Validate`, in-memory synthetic receipts, fixed oracle structure, exact trim literals and pure path/artifact identity admission helpers. External-history omissions, duplicates and failures exercise that same validator. Pure local/hosted child-environment construction tests exercise the actual admission helper without changing the process environment. It launches no SQL server, application host or child application process. Its PASS qualifies only those fixture contract checks.

Compile fixture sources in a separately owned directory against `SmokePublishDirectory=$retainedPublication`, then execute the fixture DLL using the retained application's absolute `--depsfile` and `--runtimeconfig` paths. Keep the output directory separate; do not place the fixture DLL or build output inside the retained publication. Do not invoke the PostgreSQL adapter for this pure probe. Retain compiler/probe diagnostics, exact copied input hashes and unchanged baseline inventory before/after. The Task 1 report owns the actual granted command and result.

Normal fixture invocations now receive `--artifacts <artifact-plan.json>`, `--stage` and `--check-set` from the adapter. The plan binds original qualified publications, source repositories, owned copied roots and fixture DLL hash. Direct failure children inherit that same plan and stage; `--process-probe` retains its original output-only behavior. Original exceptions and stalled-drain cleanup remain actual database/process tests, separate from ContractProbe.

## Hosted PG02 integration

The PostgreSQL job runs Http (128), Browser (26) and a separate Full (591) with one qualified Default candidate and the sibling PG01 rebuild for Full. Inspect both original fixture and adapter receipts, service health, exact source, input/log hashes, cleanup, all child HTTP bodies, vi/en browser files and XLSX downloads. The two focused runs are diagnostic. Full covers the fixture portion only.

[PG02-11-B](../../docs/decisions/PG02-11-B-NATIVE-CONSOLE.md) requires zero page and JS runtime errors. Retain every browser error, including the literal console count. A network diagnostic needs a one-to-one Chromium request match to an actual stale Warehouse Save denial, its original actor, click window, visible outcome and SQL oracle. Unexpected, unmatched and duplicate errors fail.

The Windows job runs [the PG02 coordinator](../qualification/Invoke-PG02SqlBusiness.ps1) after PostgreSQL. Its bounded checkout must resolve PG01 as an ancestor. It checks the historical migration tree and supplies a complete schema-v2 impact plan to the registered runner before building. One Default publication supplies selected-inventory-current and selected-masterdata-current-browser. Inspect impact.json, source.json, validation, selected-run, normalized and original business receipts, raw-files indexes, archives and retirement.json. The runner's localStatus belongs to this Windows host. Its requiredCi remains separate until the coordinator reconciles both matrices and the two PG02 jobs. Keep all archives and failed attempts under their actual SHAs.

The reviewed [PG02 plan](../qualification/pg02-impact.json) covers every path from hosted PG01. Renew the path list and dispositions when the reviewed candidate changes. The coordinator substitutes only the three SHA slots, preserves exact Git identities in impact-source.json and invokes the unmodified validator. For a single-parent push containing only guidance, Markdown and the two closing inventories, the additional Windows business job is unnecessary. Such a push cannot produce a new six-job qualification. Existing PostgreSQL and matrix jobs continue normally. Manual qualification still requires a complete plan.
