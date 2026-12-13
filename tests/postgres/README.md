# PostgreSQL foundation fixture

This focused `net10.0` executable consumes a **qualified Default publication**.
It references that publication's assemblies and runs with its dependency and
runtime manifests. It has no application ProjectReference or independent NuGet
driver graph. The PowerShell adapter reuses the existing qualification identity,
inventory, exact-toolchain and guarded-scratch helpers.

```powershell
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

PG01-10/11 remain pending actual hosted PostgreSQL and existing SQL Server CI;
PG01-12 remains pending the composite reconciliation. Local HTTP proves the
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

The fixture-only `--review-fixes` mode runs these focused regressions with a real
fresh migration and the clean schema oracle. Its separate closed case ledger
and receipt scope cannot stand for a full foundation run. The normal mode
includes the same three new assertions in its full required vector.
