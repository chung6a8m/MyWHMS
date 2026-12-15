# WHMS-PG-02 — Catalogs and warehouse scope engineering specification

**Status** · [IMPLEMENTED_CANDIDATE / CI_VERIFIED at 40d41f9d](../acceptance/evidence/WHMS-PG-02-IMPLEMENTATION.md). [Task 8 closed](../acceptance/evidence/WHMS-PG-02-TASK8-CLOSEOUT-20261215.md) under [PG02-11-B](../decisions/PG02-11-B-NATIVE-CONSOLE.md). Task 9 reconciled all [23 external rows](../acceptance/evidence/WHMS-PG-02-COMPOSITE.json). Owner accepted and PG-02 is [CLOSED / OWNER_ACCEPTED](../acceptance/evidence/WHMS-PG-02-CLOSEOUT.md) on 2026-12-15 (UTC+07).

**Goal:** qualify existing master data, settings, transactional numbering, UOM configuration and warehouse scope on PostgreSQL through the actual application and native UI, while preserving SQL Server support.

**Authority:** [PG02-STRING-01 Owner decision](../decisions/PG02-STRING-01-CATALOG-NAMES.md), [approved PG roadmap](../roadmap/WHMS-PG-ROADMAP.md), [PostgreSQL engineering contract](WHMS-PG.md), and [incremental requalification](INCREMENTAL_REQUALIFICATION.md). The approved Name rule is case-insensitive, accent-sensitive, NFC-equivalent, with leading/trailing whitespace ignored for uniqueness and display spelling preserved. Native accent-tolerant lookup/search remains a separate operator and must preserve distinct IDs, correct displayed names and authorization.

**Execution:** [bounded SDD implementation plan](../superpowers/plans/2026-12-13-whms-pg02-catalogs.md). That plan owns task sequencing, exact fixture/adapter interfaces, artifact acquisition, one-heavy-slot scheduling and resource retirement. Paths below are repository-relative unless an evidence record supplies an actual execution location.

## 1. Global constraints and entry inputs

- The corrected PG01 foundation entry is qualified as recorded below. Use its actual local/hosted source, artifact and receipt identities. Historical 96/96 evidence remains historical and does not replace the corrected lifetime proof.
- Consume the final **Ruling14** implementation of `BusinessUnitOfWork`: creation-bound native owner, captured transaction, and a native commit/rollback completion marker registered before consumer callbacks. Npgsql 10.0.3 can recycle a transaction object, so object reference identity alone is insufficient. The qualified foundation vector is 140, including 44 lifecycle assertions; retain its actual source identities and explicitly map changed PG02 schema/capability expectations. It is not an immutable expected PG02 count. Preserve the bounded SQL Server allocator lifecycle checks too.
- Keep every historical file and ID under `src/MyWHMS.Web/Migrations/DefaultDB/` byte-identical. SQL Server retains its existing 28-version vector and four-version legacy runtime baseline. Add two marked PostgreSQL migrations; do not retag historical business migrations.
- Retain .NET SDK 10.0.405/runtime 10.0.16, Serenity 10.12.1, FluentMigrator 8.0.1, Npgsql 10.0.3, PostgreSQL 18.7, Node 24.23.0 and the existing Playwright 1.65.1 lock. CI uses Default publication. No vendor edits or runtime dependency on vendor; native framework source is reference material only.
- Preserve repository style: UTF-8 without BOM, LF, four-space C#/general indentation and the existing two-space JSON/csproj/CSS overrides from `src/MyWHMS.Web/.editorconfig`. Common code and PG fixtures already use UTF-8/LF; no formatting-only churn.
- Primary qualification is CI. An actual complete hosted run can satisfy the increment's CI gate without a laptop PostgreSQL installation or duplicate full local run. An absent local browser/database is recorded as NOT_EXECUTED/NOT_VERIFIED locally, never LOCAL_VERIFIED; it does not waive any required hosted browser/database case.
- Preserve `dbo`, quoted PascalCase application identifiers, `Search Path=dbo`, actual provider/dialect validation and environment-only maintenance credentials. No database-default collation change, username/permission normalization change, SQLCLR component, Unicode mapping service or new client normalization library.
- Keep one active caller-owned business UOW for lock-dependent work. PostgreSQL statement errors require rollback; no MVC replay, fragment retry, generic transaction framework or PG03 inventory retry machinery. The existing native endpoint remains the commit/rollback owner.
- Use independently committed schema, equality and case expectations. Discovery and candidate query output may be observed, but cannot generate the expected answers. Preserve actual SQLSTATE/constraint facts and incomplete ledgers.
- Keep inventory, documents, purchasing/sales, reports/dashboard aggregation, attachments, Todo, profile and Mobile API closed. No placeholder history tables, workflow counters, seeded warehouse grants or superadmin scope bypass.
- Use impact-based incremental requalification before expensive execution. Record the full delta from every reused receipt's tested SHA. Preserve original evidence as historical; do not replay all historical builds or all WHMS-06A groups automatically.
- Work is the authorized development increment on `v2`. Implementation status, required CI, Owner result acceptance, merge to `main`, data conversion and production deployment remain separate facts.

### Confirmed foundation entry

Scoped source review is Approved. The corrected local foundation executed 140/140 at `d66789deb81e1d671e3b895647534d3ed2bb09b4`. Hosted PostgreSQL executed 140/140 and both SQL Server runtime OS entries executed 84/84 at published source `65cc659bf12c3a7572edf8b119c77ca340890e1e`; all five hosted jobs succeeded. Independent CI reconciliation passed 89/89, with reconciliation JSON SHA-256 `109e0a1c707c7450719400c49a77b31c6e255ce0d51cf4674c0b5922537d7624`. The coordinator's foundation evidence extension preserves these source/hash/cleanup facts. Owner implementation acceptance remains NOT_RECORDED and does not block the already-authorized PG02 increment. See the [foundation correction record](../acceptance/evidence/WHMS-PG-01-FINAL-FIX.md).

The historical local PG01 Default/Release publication used d66789d with DLL SHA-256 `87e9a0a6c31794fc6997e84e07fd8d154e768ad76ffc094d143e29adeba3c3fe`, manifest SHA-256 `4e7f3af9cc48576d7b43731db08961bb4d286ba6668ac707134ed5094f237e03`, build key `290925ec685a7b657fb3ebd53a529a342732e471028b5afcf86c675aad70f9a7`. After recovery, Schema and Full require the exact 65cc659 rebuild, its own new artifact hashes and its explicit rebuilt-baseline identity. Never relabel the local d667 binary as the hosted source. The published 65cc659 tree equals the reviewed local c0157da tree; this does not make their commit IDs or publications interchangeable.


Source contracts: [BusinessUnitOfWork.cs](../../src/MyWHMS.Web/Modules/Common/BusinessUnitOfWork.cs), constructor/`MarkCompleted`/`RequireActiveConnection`; [BusinessServiceEndpoint.cs](../../src/MyWHMS.Web/Modules/Common/BusinessServiceEndpoint.cs), `OnActionExecuting`; [foundation final-fix record](../acceptance/evidence/WHMS-PG-01-FINAL-FIX.md), Ruling14; [incremental requalification](INCREMENTAL_REQUALIFICATION.md).

## 2. Selected implementation of the approved equality rule

### 2.1 Scope and algorithm

Apply the new key only to the eight existing unique `Name` fields: **Warehouse, UnitMeasure, ProductGroup, CustomerGroup, CustomerCategory, VendorGroup, VendorCategory and Tax**. Product, Customer, Vendor, their contacts, CompanySettings and user display names remain nonunique display fields. Number, Prefix, SequenceKey and permission identities retain their own existing rules.

Select **Unicode canonical caseless matching**, with a final NFC representation, as the engineering definition of “case-insensitive + NFC-equivalent.” For the pinned PostgreSQL 18.7 Unicode 16.0 data, define:

`Key(s) = NFC(casefold(NFD(TrimWhitespace(s)) COLLATE pg_catalog.pg_unicode_fast))`

The pre-fold NFD is an internal step needed for canonical caseless matching, including Greek combining cases; the resulting key is NFC. This is not NFKC or accent removal. PostgreSQL supplies the folding operation; application and database do not maintain separate folding tables. The built-in collation uses the full Unicode mappings and does not require ICU. The local PostgreSQL installation lacks ICU, which makes an ICU-only solution unsuitable for the actual local qualification target. See [PostgreSQL 18 string functions](https://www.postgresql.org/docs/18/functions-string.html), [built-in collations](https://www.postgresql.org/docs/18/collation.html), and [Unicode 16 §3.13.5, D145](https://www.unicode.org/versions/Unicode16.0.0/core-spec/chapter-3/). The inspected PostgreSQL 18.7 source also pins `PG_UNICODE_VERSION` to `16.0` in `src/include/common/unicode_version.h`.

Trim the explicit .NET `Char.IsWhiteSpace` set used by the established application trimming behavior: U+0009–000D, U+0020, U+0085, U+00A0, U+1680, U+2000–200A, U+2028, U+2029, U+202F, U+205F and U+3000. Default PostgreSQL `btrim` trims only ordinary space, so it is insufficient. Interior whitespace remains significant; U+200B and U+FEFF are not silently removed. [Microsoft's definition](https://learn.microsoft.com/en-us/dotnet/api/system.char.iswhitespace?view=net-10.0) lists these characters. Assert the pinned runtime's trim vector separately.

Full case folding has explicit technical consequences: `ß`/`SS`, final/ordinary Greek sigma and `ﬀ`/`ff` compare equal; `I`/`i` compare equal, while dotless `ı` and dotted `İ` do not collapse to plain `i`. Fullwidth letters remain distinct from ASCII letters. These are a fixed engineering vector for the selected algorithm, not further Owner choices. No locale-tailored Turkish rule, width-insensitive ICU comparison or general compatibility normalization is introduced.

### 2.2 Database enforcement

The master-data migration owns exactly one application function, `dbo."CatalogNameKey"(text) RETURNS text`, using fully qualified built-ins, `LANGUAGE sql IMMUTABLE STRICT PARALLEL SAFE`, without security-definer behavior. The intended SQL body is:

```sql
RETURN pg_catalog.normalize(
  pg_catalog.casefold(
    pg_catalog.normalize(
      pg_catalog.btrim(input_name,
        U&'\0009\000A\000B\000C\000D\0020\0085\00A0\1680\2000\2001\2002\2003\2004\2005\2006\2007\2008\2009\200A\2028\2029\202F\205F\3000'),
      'NFD') COLLATE pg_catalog.pg_unicode_fast),
  'NFC');
```

The migration supplies `input_name text` as its argument. Create each existing `UX_<table>_Name` as a unique expression index over `(dbo."CatalogNameKey"("Name") COLLATE pg_catalog."C")`. Explicit deterministic `C` comparison belongs on both index and query expressions; a function's internal collation does not by itself fix its caller's comparison collation. Use the same exact expression in equality queries. Do not truncate the key to 120 characters: full folding can expand input.

This enforces INSERT and UPDATE uniqueness, including direct SQL and concurrent callers, while preserving the stored Name. HTTP keeps its established outer whitespace trimming but does not rewrite case, accents or normalization form; direct SQL may retain outer whitespace in the display column, while its key trims it. No new blank-name database policy is added: existing HTTP required validation stays, and the existing SQL `NOT NULL` contract stays. A first empty/whitespace-only direct SQL value and a second equivalent value must follow the key's ordinary uniqueness behavior; do not smuggle in an unapproved nonblank CHECK.

Startup/migration preflight records UTF8, PostgreSQL/server/driver identity, `unicode_version()`, built-in `pg_unicode_fast` provider/locale/version/determinism and `C`. Missing required built-ins, unsupported encoding or Unicode semantics differing from the qualified 16.0 baseline fails explicitly; it must not fall back to libc `lower`, ICU defaults, `citext` or client-only validation. Version upgrades that change the algorithm require an explicit future migration/requalification and index rebuild assessment. No new application collation object or generated NameKey column is needed.

### 2.3 Native handler integration, with bounded search behavior

Add a small application-owned `CatalogNameEquality` helper and trusted `FunctionCallCriteria` subclass for `dbo."CatalogNameKey"(...) COLLATE "C"`. Only fixed row metadata/function names become SQL syntax; supplied strings remain native bound parameters. Do not register the helper as a new client-callable criteria function.

Add an implicit `CatalogNameUniqueBehavior` derived from native `BaseUniqueConstraintSaveBehavior`, activated for the eight closed row types and doing work only on PostgreSQL. Its sync/async precheck uses the same key on stored Name and bound candidate Name, excludes the edited row's Id and retains native `UniqueViolation` localization. Do not add a raw `[Unique]` precheck that compares the unnormalized Name. SQL Server's existing handler path remains unchanged. The database index remains authoritative for races; qualify native `HumanizeSqlExceptionBehavior`/`ISqlErrorExtractor` on the expression-index 23505 response before adding any application error adaptation.

For exact Name lookup through native list APIs, add a narrow application base derived from `ListRequestHandlerAsync` and use it in the eight existing list handlers. Override only PostgreSQL Name equality handling: `ApplyFieldEqualityFilter`, and `ReplaceFieldExpressions` through a native `CriteriaFieldExpressionReplacer` subclass for bare Name `EQ`, `NE`, `IN` and `NOT IN` leaves. Preserve native validation of bare field names, readable/filterable fields, values and nested trees before constructing trusted server expressions; retain parameter binding and NULL/empty-array semantics. In arrays, canonicalize each bound string through the database function. Non-Name fields, relational order operators and all SQL Server paths continue through the base implementation. Explicit client transformations retain their native operator and validation semantics; they do not become canonical Name comparisons. The recovery RED at fixture `f6b444c9` / application `8fcd43c3` demonstrated that the pinned native validator leaves the field argument of `UPPER(Name)` unmapped on PostgreSQL (`42703`). For that exact form only, the application-owned PostgreSQL replacer may map the already validated Name field and reconstruct native UPPER, retaining field/read/filter checks and bound values. Other function/field forms remain native. Raw empty IN/NOT IN retains the separately observed native outcome (`42601` in that RED); an empty EqualityFilter remains ignored. These bounded compatibility facts do not redefine SQL NULL or Name uniqueness. If a target Name's server-owned quick-search mode is `Equals`, dispatch that mode to the same exact comparison; the present default Contains mode stays native.

Do not use a global field-expression mapping: it would change the selected/displayed Name and does not cover native `ApplyFieldEqualityFilter`, which directly uses the Field. Warehouse's existing `PrepareQueryAsync` scope predicate must compose with the new equality hook; it must not be replaced by it.

**Keep native Contains, StartsWith, LIKE, lookup filtering and display ordering.** Their search behavior is separately observed and tested, not described as the unique-key predicate. In particular, native `LookupEditor` strips diacritics for local matching; both accent-distinct IDs must remain present, distinguishable, selectable and display their stored spelling. Do not replace the seven UOM/classification editor attributes, add a ScopeWarehouse service, normalize lookup item keys or change every joined/nonunique display field. Exact Name filters use the explicit key; broader native searching remains a convenience operator. Literal `%`, `_` and escape characters must retain native literal-search behavior. Test ordering/pagination with explicit `Name, Id` request sorts; do not invent a cross-provider linguistic order requirement. The recovery execution also demonstrated a pinned native LIKE-escape optimization that drops `ESCAPE` when the mask has no escape marker, leaving a literal backslash subject to PostgreSQL's default escape. When a PostgreSQL Name Contains/StartsWith input contains a backslash, the application list base may use the native bound LIKE/UPPER APIs with a correctly escaped literal mask that retains the explicit native escape. Keep raw intentional LIKE patterns, other fields/modes and SQL Server unchanged; no CatalogNameKey is applied to broader search. Retain real backslash, repeated/combined escape and StartsWith observations under the existing literal/search parents.

Native reference points: [ListRequestHandlerBase.cs](../../vendor/serenity/src/services/RequestHandlers/List/ListRequestHandlerBase.cs), `AddFieldContainsCriteria`, `ReplaceFieldExpressions`, `ApplyFieldEqualityFilter`, `ApplySort`; [CriteriaFieldExpressionReplacer.cs](../../vendor/serenity/src/services/RequestHandlers/Helpers/CriteriaFieldExpressionReplacer.cs), `VisitBinary`/`VisitCriteria`; [BaseUniqueConstraintSaveBehavior.cs](../../vendor/serenity/src/services/RequestHandlers/IntegratedFeatures/UniqueConstraints/BaseUniqueConstraintSaveBehavior.cs), `BuildUniqueConstraintQuery`; [comboboxeditor.tsx](../../vendor/serenity/packages/corelib/src/ui/editors/comboboxeditor.tsx), `filterByText`; [WarehouseListHandler.cs](../../src/MyWHMS.Web/Modules/MasterData/Warehouse/RequestHandlers/WarehouseListHandler.cs), `PrepareQueryAsync`.

### 2.4 Independent equality and search cases

Commit explicit literal/escaped-code-point expectations, not values computed by the candidate function. Across all eight keys, exercise create duplicate, update-to-other-row duplicate, unchanged/self update, display spelling and direct SQL uniqueness. Use a common detailed vector on UnitMeasure plus Tax/Warehouse scope compositions:

| Fixed pair or operation | Exact-key expectation |
|---|---|
| `EA` / `ea`; `Á` / `á` | Equal |
| `a` / `á`; `a` / `ă`; `a` / `â`; `d` / `đ` | Distinct |
| Composed `ắ` / `a` + U+0306 + U+0301 | Equal |
| `é` / `e` + U+0301; canonically reordered combining marks | Equal |
| Every listed outer whitespace character around `EA` / `ea` | Equal |
| `A B` / `AB`; outer U+200B or U+FEFF / no such character | Distinct |
| `Straße` / `STRASSE`; `σ` / `ς` / `Σ`; `ﬀ` / `ff` | Equal |
| `I` / `i`; `İ` / `i` + U+0307 | Equal within each pair |
| `İ` / plain `i`; `ı` / `I`; fullwidth `Ａ` / ASCII `A` | Distinct |
| Greek U+0345/canonically equivalent decompositions before folding | Equal using independently written Unicode 16 expected literals |
| Self case/NFC-only edit | Allowed for same Id; stored submitted spelling retained |
| Two independent equivalent inserts/updates | Exactly one durable key; loser constraint rejection and no partial effects |
| Names containing `%`, `_`, backslash or apostrophe | No unbound SQL; equality remains literal |

For the same fixtures, record native Contains/StartsWith/LIKE, exact Criteria/EqualityFilter/IN, lookup payload, actual lookup selection, retrieval by Id, ListExcel and explicit ordered pagination separately. Accent-tolerant lookup may return both distinct records; it must never merge their IDs or show one spelling for the other. SQL Server CI collation observations can explain differences but no longer block PG policy, and cannot be relabeled as universal provider parity.

## 3. Independent schema and migration-stage contract

### 3.1 Versions, shapes and seeds

Add sealed `PostgresMigration` subclasses with `[DefaultDB, MigrationKey(20261213_0100)]` and `...0200`. Confirm the proposed IDs remain unused at task entry. The independently declared seven-version vector is:

```text
20141103140000
20141111113000
20160515072600
20161029130000
20261105120000
20261213010000
20261213020000
```

Expect 17 new tables, 17 non-PK unique definitions (eight expression indexes), 12 validated immediate foreign keys, eight CHECKs and one new application function. The final schema contains 25 application tables plus `dbo."VersionInfo"`. There are no new triggers, history tables or NameKey columns. All new Id keys are generated integer identities with `attidentity='a'`, owned sequences and working allocation, following the pinned FluentMigrator generator.

| Tables | Shape beyond generated Id |
|---|---|
| Warehouse, UnitMeasure, ProductGroup, CustomerGroup, CustomerCategory, VendorGroup, VendorCategory | Required Name varchar(120), nullable Description varchar(500); Name uniqueness as §2 |
| Product | Unique Number varchar(32); required Name(120), nullable Description(500); Physical boolean default true; UnitPrice numeric(19,6) default zero; required BaseUnitMeasureId→UnitMeasure and ProductGroupId→ProductGroup |
| ProductUnitConversion | Required ProductId→Product, UnitMeasureId→UnitMeasure, Factor numeric(19,9); unique pair ProductId/UnitMeasureId |
| Customer, Vendor | Unique Number(32), required Name(120), nullable Description(500); required group/category FKs; party fields below |
| CustomerContact, VendorContact | Unique Number(32); required Name(120), JobTitle(120), PhoneNumber(40), EmailAddress(254); nullable Description(500) and nullable parent FK |
| Tax | Required Name(120), nullable Description(500), required Percentage numeric(9,6); Name uniqueness as §2 |
| CompanySettings | Required Name(120); nullable Description(500); BaseCurrency char(3) default VND; DisplayDecimals smallint default 0; BusinessTimeZone varchar(100) default Asia/Ho_Chi_Minh; nullable company fields below; singleton Id=1 |
| NumberSequence | Required unique SequenceKey varchar(40), required unique Prefix varchar(8), required integer LastValue |
| UserWarehouseGrant | Required UserId→Users.UserId ON DELETE CASCADE; nullable WarehouseId→Warehouse without cascade; required AllWarehouses boolean default false; unique UserId/WarehouseId NULLS NOT DISTINCT |

Party required fields: Street(250), City(100), State(100), ZipCode(30), PhoneNumber(40), EmailAddress(254). Nullable party fields: Country(100), FaxNumber(40), Website(254), WhatsApp(254), LinkedIn(254), Facebook(254), Instagram(254), TwitterX(254), TikTok(254). Company nullable fields: Street, City, State, ZipCode, Country, PhoneNumber, FaxNumber, EmailAddress and Website at the same lengths. All ten master-data FKs have no delete cascade.

Unique names: `UX_<named-table>_Name` for the eight keys; `UX_<table>_Number` for Product/Customer/Vendor/CustomerContact/VendorContact; `UX_NumberSequence_SequenceKey`; `UX_NumberSequence_Prefix`; `UX_ProductUnitConversion_ProductId_UnitMeasureId`; `UX_UserWarehouseGrant_UserId_WarehouseId`.

| CHECK | Predicate |
|---|---|
| CK_Product_UnitPrice | UnitPrice >= 0 AND UnitPrice <> numeric NaN |
| CK_ProductUnitConversion_Factor | Factor > 0 AND Factor <> numeric NaN |
| CK_Tax_Percentage | Percentage BETWEEN 0 AND 100 |
| CK_CompanySettings_Singleton | Id = 1 |
| CK_CompanySettings_DisplayDecimals | DisplayDecimals BETWEEN 0 AND 6 |
| CK_NumberSequence_Prefix | Prefix COLLATE "C" matches `^[A-Z]+$` |
| CK_NumberSequence_LastValue | LastValue >= 0 |
| CK_UserWarehouseGrant_Scope | (AllWarehouses AND WarehouseId IS NULL) OR (NOT AllWarehouses AND WarehouseId IS NOT NULL) |

Seed CompanySettings as its first generated row, exactly Id=1, Name=MyWHMS, VND, 0, Asia/Ho_Chi_Minh, other fields null; assert actual identity state. Do not change identities to BY DEFAULT to force a seed. Seed exactly Product/PRD/0, Customer/CST/0, Vendor/VND/0, CustomerContact/CC/0 and VendorContact/VC/0 in NumberSequence. The other 15 tables, including grants, are empty.

The observer verifies exact columns/types/lengths/scales/nullability/defaults; PK and identity ownership; FK columns/order/actions/validation/immediacy; CHECK definitions and negative mutations; index columns or exact approved expression, uniqueness, validity, nonpartial state, collation and `indnullsnotdistinct`; and the function's signature, body/semantics and immutable/strict/parallel/security properties. Retain the foundation's rejection test for an **unexpected** expression index; approve only the eight specified expressions, not arbitrary expression indexes.

### 3.2 Source-stage validator before migration and before history-free answers

Introduce `PostgresSchemaContract` and call it in `DataMigrations.RunMigrations` **before `MigrateUp`**, then validate the complete current stage after migration. `MigrationStream.CreateConventions` currently selects types only; it does not provide this compatibility guard.

Encode admissible source stages explicitly: empty, or an exact contiguous prefix of the seven reviewed IDs with that prefix's expected object state. Foundation prefixes add Users/Languages, then UserPermissions/Roles/RolePermissions/UserRoles, then UserPreferences, then Exceptions, then the normalized identity columns/indexes. The sixth prefix adds all 16 master/settings tables plus the Name key function/indexes; the seventh adds the grant table. Materialize these expected stages from reviewed migration source in the application contract, and independently in the fixture. A prefix is a migration input, never a live PG02 “no history” state.

Reject unknown/later or duplicated versions, gaps, missing expected objects/columns for an applied version, incompatible relation kinds, unexpected application relations, and business objects with no VersionInfo. Check `dbo` and shadow application relations in `public`; census ordinary/partitioned/foreign tables, views and materialized views, with expected identity sequences accounted for. Do not copy an observer limited to `relkind='r'`. The fixture's explicitly owned `whms_fixture` probe schema is separate and must not become an arbitrary application-schema exemption.

`InventoryMasterData.HasProductHistory`, `HasCompanyHistory` and `HasConfirmedLines` may return false on PostgreSQL only after requiring the **full current PG02 version/object stage on the supplied active transaction connection**. Recheck each meaning-changing write, including in an already-running process. Never catch undefined-table errors and call them empty history; never cache a startup boolean. A named compatibility error must propagate and the caller must roll back.

Test later version without a table, later InventoryLedger/InventoryOperation or confirmed-document relation without a version, missing current table, unexpected relation kind, and a process started before the unsupported state is committed. Through real Product/CompanySettings handlers change BaseUnitMeasureId, Physical, BaseCurrency and BusinessTimeZone; assert unchanged persisted values/counters on rejection. At valid PG02 those changes work subject to existing conversion/current-validation rules. Keep SQL Server's real history reads and PG03/later stage obligations. This guard does not claim simultaneous old-writer/new-migration support: require deployment/migration ownership without concurrent mixed-stage writers.

Source anchors: [DataMigrations.cs](../../src/MyWHMS.Web/Modules/Common/AppServices/DataMigrations.cs), `RunMigrations`; [MigrationStream.cs](../../src/MyWHMS.Web/Modules/Common/AppServices/MigrationStream.cs), `CreateConventions`; [InventoryMasterData.cs](../../src/MyWHMS.Web/Modules/Inventory/Services/InventoryMasterData.cs), history methods; [UOM domain contract](../domain/UOM_CURRENCY_LOCALIZATION.md), master-data invariants.

## 4. Runtime SQL, lock and capability contract

### 4.1 Decimals, numbers and UOM

Retain existing SQL Server expressions and add Postgres-specific `CAST(... AS varchar(40))` expressions for Product.UnitPriceText, ProductUnitConversion.FactorText and Tax.PercentageText. Keep decimal strings, vi/en formatting, validation bounds and BigInteger conversion arithmetic. Native CRUD/joins/retrieve/lookup/export must return exact storage values; no double intermediary or new rounding rule.

`DocumentNumberAllocator.Next` continues to require `BusinessUnitOfWork.RequireActiveConnection`. PostgreSQL uses quoted, parameterized atomic `UPDATE dbo."NumberSequence" SET "LastValue" = "LastValue" + 1 WHERE "SequenceKey" = @SequenceKey AND "LastValue" < 2147483647 RETURNING "Prefix", "LastValue"`. Read typed values and format invariant `D6`. Do not use `nextval`, a separate transaction, cached increments or a changed public payload. Prove each of five namespaces, missing/exhausted counter, rollback, failed downstream save, uniqueness under the existing bounded concurrency intent, and current/native-completed/successor/callback ownership. Identity gaps and transactional business numbers remain separate contracts.

For PostgreSQL lock protocols that reread facts after waiting, require a live transaction at **ReadCommitted**. RepeatableRead/Serializable are not silently accepted: a parent read lock that did not update the parent does not refresh their earlier snapshot. Validate before acquiring PG02 business locks and reject unsupported isolation without mutation. Reuse the final active-UOW guard; do not infer ownership from `HasStartedTransaction` or transaction reference alone. Preserve the SQL Server branch and native endpoint completion.

Preview is a quoted nonlocking LEFT JOIN. Capture locks Product **FOR SHARE**, then the selected conversion **FOR SHARE**; base factor is implicitly one. Conversion create/factor update/delete and Product base-unit changes first lock Product **FOR UPDATE**, including when no conversion exists. InventoryMasterData product/company capture uses FOR SHARE; configuration changes use FOR UPDATE. Replace ProductSaveHandler's TOP conversion-existence query with a provider-specific LIMIT/native Exists under the same parent lock. Do not try to lock the nullable side of Preview's outer join.

Test both serial orders of base change versus conversion creation, capture versus factor edit/delete, absent conversion, commit and rollback release, unsupported isolation, exact minimum/maximum inputs, inexact six-decimal output, overflow and stale UOWs. Observe real server blocking/barriers; a timed sleep alone is not proof. Preserve existing product/current-settings field-change detection. PG03 owns future inventory posting/history integration.

### 4.2 Warehouse scope and session binding

`WarehouseScope.Filter(Field)` chooses PostgreSQL SQL from the field's dialect, retains server-owned expressions and a bound current user Id, quotes identifiers, uses boolean AllWarehouses and foundation smallint IsActive=1. Keep the SQL Server `ReadableWarehousesSql` constant for later unported consumers; add `GetReadableWarehousesSql(ISqlDialect)` for SessionContext's current read. No report/attachment activation follows from this helper.

Write authorization keeps the same business UOW, functional permission, current account, nonempty positive IDs, distinct ascending warehouse order and all-target existence validation. A reference locks Warehouse FOR SHARE; update/delete locks it FOR UPDATE. Lock the actual active Users row FOR SHARE, then one matching grant FOR SHARE using deterministic `ORDER BY "Id" LIMIT 1`, on that transaction. FOR KEY SHARE does not prevent IsActive changes. All scope never authorizes an absent warehouse. Warehouse creation requires an explicit all grant; no grant is seeded, including for admin.

Keep `ScopeWarehouseLookup` and `ScopeUserLookup` administrative and unscoped only under Warehouse:ManageScope. Keep operational warehouse selection scoped. Grant all/specific coexistence, patch-field merge behavior, FK deletion behavior and user cascade stay as existing contracts. No new scope lookup service is required by the Name policy.

Prove no-grant admin, specific/all/both grants, independent functional permissions, unauthorized-versus-missing responses, mixed two-warehouse intents, list/retrieve/Summary/service lookup/export/session results and cache revalidation with existing cookies. For a successful native WarehouseSaveHandler authorization, later grant revocation, account deactivation and warehouse deletion must wait until commit/rollback. Revocation committed first denies. Use actual repository/handler and HTTP role/membership/permission changes where applicable. Functional permission revalidation remains native next-request behavior; do not claim transaction-held role/permission freezes beyond the approved warehouse/account/grant facts.

`SessionStatus?refreshWarehouseScope=` admits absent or a single case-insensitive `true`/`false` query value, rejects empty/malformed/duplicate values consistently, and binds to the current account. The landed [AccountPage.Session.cs](../../src/MyWHMS.Web/Modules/Membership/Account/AccountPage.Session.cs), `SessionStatus`, already uses `[FromQuery]`; preserve that binding. Body/form/route values must not override the admitted GET query path or turn absent/false into refresh. Extend the capability query gate and test alternate inputs and account precedence; no speculative account endpoint rewrite is needed.

### 4.3 Exact capability expansion

Rename `IsPostgresFoundation` narrowly to `IsRestrictedPostgres` across DatabaseCapabilities, UserDataScript and DashboardIndex, keeping the provider restriction true at PG02. Use a code-owned PG02 capability identity, proposed `PostgresCatalogs`, including the response header and fixtures. Do not make stage selectable by configuration or enable native client `IsAdmin` bypass. Retain the bounded PostgreSQL landing instead of mounting unported report queries.

Add only these permissions, in addition to retained foundation permissions: MasterData:Read/Manage, Settings:Read/Manage, Warehouse:View/Create/Update/Delete/Export/ManageScope. Preserve established permission-key casing/normalization. SQL Server remains on its existing permissive provider path.

| Modules | Exact additions to admitted actions |
|---|---|
| MasterData: Warehouse, UnitMeasure, ProductGroup, Product, ProductUnitConversion, CustomerGroup, CustomerCategory, Customer, CustomerContact, VendorGroup, VendorCategory, Vendor, VendorContact; Settings: Tax | Their actual GET page Index; POST Create/Update/Delete/Retrieve/List/ListExcel; Warehouse also POST Summary |
| Settings.CompanySettings | GET Index; POST Update/Retrieve/List/ListExcel |
| Settings.NumberSequence | GET Index; POST Retrieve/List/ListExcel |
| WarehouseSecurity.UserWarehouseGrant | GET Index; POST Create/Update/Delete/Retrieve/List |

Enumerate the corresponding 17 Form/Columns names. Add exact Lookup.MasterData keys for UnitMeasure, ProductGroup, CustomerGroup, CustomerCategory, VendorGroup, VendorCategory, Product, Customer, Vendor, CustomerContact and VendorContact, plus Lookup.WarehouseSecurity.ScopeWarehouse/ScopeUser. There is no invented operational Warehouse lookup. Keep method/controller identity checks and exact dynamic names; no directory/prefix admission. Retain Login, antiforgery, logout, account and denied-route behavior from the foundation.

Source anchors: [DocumentNumberAllocator.cs](../../src/MyWHMS.Web/Modules/MasterData/Services/DocumentNumberAllocator.cs), `Next`; [ProductUnitSnapshots.cs](../../src/MyWHMS.Web/Modules/MasterData/Services/ProductUnitSnapshots.cs), `Preview`/`Capture`/`ProductUnitConfiguration`; [WarehouseScope.cs](../../src/MyWHMS.Web/Modules/WarehouseSecurity/Services/WarehouseScope.cs), `Filter`/`RequireForWrite`/`HasScope`; [WarehouseGrantLookups.cs](../../src/MyWHMS.Web/Modules/WarehouseSecurity/UserWarehouseGrant/WarehouseGrantLookups.cs); [security architecture](../architecture/SECURITY_ARCHITECTURE.md).

## 5. Required case ledger and cumulative compatibility

Each row below is expanded into immutable named subassertions in CatalogContract **before execution**. Do not invent a target assertion count; derive the count from the committed explicit vector, then reconcile actual observations exactly.

Keep the fixture execution ledger and hosted/composite obligations distinct. Fixture `Required` contains the applicable cumulative foundation assertions, PG02-01 through PG02-11 and the execution provenance/cleanup/completeness part of PG02-14. PG02-12, PG02-13 and composite PG02-14 stay in a separate obligation vector until actual external receipts are joined. Every result records the environment where it ran; a complete hosted fixture is CI evidence, not an unexecuted laptop result. The implementation plan's Task 1 freezes the split and every subassertion's owner, so neither ledger can silently omit the other. A focused diagnostic set is ineligible for full qualification even if all its checks pass.

| Case | Required evidence |
|---|---|
| PG02-01 | Seven selected/applied IDs and types; exact schema/function/index/identity/default/seed oracle; direct unique/FK/CHECK/null/numeric failures and SQLSTATEs |
| PG02-02 | Baseline real PG01 migrate, populated PG01→PG02 upgrade, current populated repeat/start/restart; preserved baseline metadata/rows/identity/VersionInfo with distinct artifact identities |
| PG02-03 | Native CRUD/joins/nullable contacts/singleton/read-only counters; exact decimal transport and native errors; all numbered entity paths |
| PG02-04 | Atomic numbers, commit/rollback/downstream failure, missing/exhausted namespace, concurrency and final native-completion/stale-successor/callback UOW ownership |
| PG02-05 | UOM min/max/exact/inexact/overflow/base-one/current rules; ReadCommitted validation; both parent-lock race orders and both releases |
| PG02-06 | Pre-migration prefix/source-stage guards; active current-stage checks; unknown/later/missing/shadow/relation-kind states; existing-process Product/Company changes rejected unchanged |
| PG02-07 | No/specific/all/both grants; ordinary/admin/functions; scoped reads, Summary, lookup, export and session; same-cookie role/membership/grant/account revalidation |
| PG02-08 | Native warehouse writes; before/after revocation, account and warehouse races; sorted mixed-target behavior; commit/rollback/denied cleanup |
| PG02-09 | Fixed approved key vector; direct SQL/native precheck/race/exact filters; display preservation; separately labeled native search/lookup/selection/pagination facts |
| PG02-10 | Exact permission/page/controller/action/method/script policy; restricted admin envelope; both dynamic transports; parameter binding and denied-before-DB behavior |
| PG02-11 | Actual vi/en decimal browser round trips, lookup distinct IDs/spelling, scope bootstrap/revalidation/navigation, workbook independent row/value/scope oracle, zero page and JavaScript errors, complete [PG02-11-B console accounting](../decisions/PG02-11-B-NATIVE-CONSOLE.md) |
| PG02-12 | Actual PostgreSQL hosted execution on the source-qualified candidate and verified baseline upgrade; required browser and complete receipts |
| PG02-13 | Candidate SQL Server affected runtime/business/browser/history obligations and unchanged historical stream; observed environment identities |
| PG02-14 | Artifact/source/profile/toolchain/fixture/lock provenance, closed required ledger, deliberate failure/process-drain behavior, all owned databases/processes/scratch cleaned or explicitly failed |

The current-stage fixture carries all applicable finalized foundation provider/auth/permission-lifecycle/concurrency/type/cleanup checks. Some foundation **expected facts** are superseded, not discarded: five versions become seven; foundation-only schema becomes the current schema; selected formerly denied catalogs become exactly admitted; the ordinary Warehouse:View envelope changes; the capability header/stage changes; known expression indexes are admitted while unexpected ones remain rejected. Historical five-version FoundationContract and original receipts stay reproducible at their own source. A `-Stage PG01` argument cannot make a PG02 binary an authentic historical baseline.

Specific existing traps to correct are `Receipt.Required`'s fixed foundation binding, `ProviderCases.BeforeDatabase`'s five type/version checks, `HttpCases.Run`'s hardcoded shell/permission/route expectations, `PostgresDatabase.ObserveSchema`'s old all-CHECK rejection and NO ACTION-only FK parser, `Snapshot`'s foundation-only rows and `Program`'s exactly-one-main-database assertion. These are necessary cumulative fixture changes, not optional test-framework expansion. [Receipt.cs](../../tests/postgres/Receipt.cs) and [PostgresDatabase.cs](../../tests/postgres/PostgresDatabase.cs) define the actual landed interfaces.

Existing test intent to port or execute remains anchored to:

- [tests/masterdata/Contracts/Program.cs](../../tests/masterdata/Contracts/Program.cs): exact UOM arithmetic, capture/edit/delete/base races, number rollback/exhaustion/concurrency and successor-UOW ownership.
- [tests/warehouse-security/Contracts/Program.cs](../../tests/warehouse-security/Contracts/Program.cs): `CheckWriteRace`, actual WarehouseSaveHandler composition, observable `AssertBlocked` intent and both transaction completions.
- [WarehouseSecurityMatrix.cs](../../tests/masterdata/Http/WarehouseSecurityMatrix.cs): native role/membership/ManageScope revocation and same-cookie account deactivation.
- [HistoricalInventoryContracts.cs](../../tests/inventory-core/Contracts/HistoricalInventoryContracts.cs): actual currency/product history freezes; PG02's history-free tests cannot replace affected SQL Server history proof.
- [MasterGridExcelMatrix.cs](../../tests/masterdata/Http/MasterGridExcelMatrix.cs): PG-owned fixture/independent expected values and `Cells.Read` workbook intent; the JS script alone does not assert the workbook's SQL truth.

## 6. Qualification environment and artifact contract

CI is the primary qualification route. Require an actual complete PostgreSQL current-stage fixture, baseline upgrade, native HTTP, vi/en browser and XLSX checks, plus the impact-selected SQL Server obligations. A complete hosted result can fulfill the CI gate without requiring a laptop PostgreSQL installation or a duplicate full local execution. Missing local browser/SQL resources are disclosed as local NOT_EXECUTED/NOT_VERIFIED. They never become LOCAL_VERIFIED or an implicit waiver of a required hosted case. A missing or unexpectedly skipped required hosted job remains unresolved.

Current application, fixture and baseline each retain their own source, profile, toolchain, manifest, assembly and input identities. Compile the current fixture against the current qualified publication. Run baseline migration out of process from its own verified publication and working directory, then run the current migration against the same owned upgrade database. Fresh current and baseline-upgrade scenarios use distinct owned databases. Source-prefix guards apply before migration and a live no-history answer requires the complete current stage.

The implementation plan owns the concrete adapter arguments and hosted retrieval. Both local recovery and hosted Schema/Full must resolve 65cc659bf12c3a7572edf8b119c77ca340890e1e independently and use its own qualified Default build with new provenance. Hosted CI uses a bounded sibling checkout. Baseline source and publication must not be confused with the candidate. Current and baseline checked-out repositories remain disjoint in CI, with evidence outside both under the runner's temporary evidence root. No unbounded fetch, local dependency on an unavailable remote Git object, or shared build-helper repository override is required.

The coordinator schedules one heavy operation and uses existing disposable-target, scratch-token, strict cleanup, qualification and cache guards. Native DB failures preserve SQLSTATE/constraint and primary error; cleanup failures are recorded separately. Every successfully created database and child process is reconciled, including failure probes. Existing unmarked historical publications are not cleanup targets. Full required vectors, actual execution scope, failed attempts and documentary hashes survive retirement of explicitly owned reproducible intermediates.

## 7. Technical support boundaries

The approved policy has a concrete ICU-independent implementation. Required capabilities are UTF8, PostgreSQL 18's qualified Unicode built-ins and the pinned native Serenity extension points. Validate them against the actual target/publication before changing schema; an unsupported target fails explicitly instead of silently changing the equality rule. Native expression-index error humanization and exact criteria hooks are qualified through their real paths.

The Name key avoids assuming that nondeterministic ICU level-2 comparison ignores only case/NFC distinctions. Existing native accent-tolerant lookup behavior is retained and tested, with exact equality handled separately; no new editor/service project is required. SQL Server keeps its historical comparison semantics and selected regressions. Future inventory history, document workflows, production migration/cutover and operational readiness remain with their owning stages.
