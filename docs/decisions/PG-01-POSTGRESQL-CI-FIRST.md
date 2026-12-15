# PG-01 — PostgreSQL CI-first workstream

**Decision:** `OWN-WHMS-PG-01` — APPROVED, 2026-12-13 (UTC+07).

**Implementation branch:** `v2`.

**Source audit baseline:** `03f70f882282daaafd5065207a0a6017d27d3df5`.

**Historical status at this decision:** PG-00 documentation candidate; PG-01 IN_PROGRESS; PG-02–PG-06 PLANNED. PostgreSQL runtime, CI, business parity and production qualification were NOT_VERIFIED when this decision was recorded.

**Current implementation evidence:** PG-00 documentation/static review LOCAL_VERIFIED; PG-01 IMPLEMENTED_CANDIDATE / LOCAL_VERIFIED / CI_VERIFIED with 140/140 local and hosted assertions, both SQL Server runtimes 84/84 and five successful jobs. Task 4 documentation review is Approved; integrated FR-I1 review is resolved by the Approved scoped fix at `befccda`. [Foundation evidence](../acceptance/evidence/WHMS-PG-01-IMPLEMENTATION.md) retains every original reviewed/tested SHA, failed attempt and publication identity. Owner implementation acceptance of PG-00/01 is NOT_RECORDED; [PG-02](../acceptance/evidence/WHMS-PG-02-IMPLEMENTATION.md) is [CLOSED / OWNER_ACCEPTED](../acceptance/evidence/WHMS-PG-02-CLOSEOUT.md) (CI_VERIFIED at `40d41f9d`). PG-03A entry IN_PROGRESS / NOT_VERIFIED; PG-03B/C and PG-04–PG-06 remain PLANNED.

## Authority and scope

The Owner accepted the PostgreSQL analysis and roadmap and requested implementation on `v2`, including commits and pushes to that branch. This authorizes the workstream through PG-06 in independently reviewable increments. The current foundation implementation plan is the first unit of that work, not a replacement for the remaining roadmap. The Owner has not thereby accepted future implementation results, authorized merging `v2` into `main`, selected PostgreSQL for production or authorized deployment.

Keep Serenity, one business model and the existing Owner-approved policies. Continue SQL Server support and its regression evidence. PostgreSQL becomes an additional implementation of those contracts, with capabilities exposed only as their schema, service behavior and tests are ready. [Engineering contract](../engineering/WHMS-PG.md) · [Source map](../engineering/WHMS-PG-SOURCE-MAP.md) · [Roadmap](../roadmap/WHMS-PG-ROADMAP.md).

## Why a separate workstream is necessary

At the audited baseline, the application references `FluentMigrator.Runner.Postgres` and selects a Postgres runner, but does not reference/register the Npgsql application provider. Its migration discovery selects the shared historical DefaultDB stream. The source inventory contains 28 migration files, 24 files containing 92 lexical `Execute.Sql` call sites, and 52 distinct historical trigger names. There are also SQL Server-specific runtime queries, locking/savepoint behavior, Row expressions and SQL test oracles. These counts measure review surface; they are neither 92 proven PostgreSQL failures nor a count of live database triggers. The normalized-user migration includes dialect-aware SQL. [Audited source and count definitions](../engineering/WHMS-PG-SOURCE-MAP.md#audit-boundary-and-count-definitions).

Registering a driver can establish connectivity only. Business assurance requires equivalent transaction, security, decimal, date, replay, database-guard and workflow behavior on a real PostgreSQL server. Existing SQL Server acceptance keeps its original provider, tested SHA and scope.

## Selected approach

1. **CI-first execution.** Start with a disposable PostgreSQL 18.7 service on Ubuntu CI, the actual Default-profile publication and real application migration/login. Local execution supplies useful evidence when available. Windows laptop PostgreSQL setup is optional and is not the entry gate for this workstream.
2. **Fresh PostgreSQL migration stream.** Preserve every existing SQL Server migration source file and ID unchanged. Select the PostgreSQL stream explicitly before migration execution. Reuse the first five identity/foundation migrations only after their actual PostgreSQL execution, schema, seed and repeat behavior are verified. Add PostgreSQL migrations forward for subsequent capabilities. This is fresh PostgreSQL support, not SQL Server history replay or cross-provider data conversion.
3. **Stable names and types.** Use schema `dbo` and quoted PascalCase identifiers. Match migration conventions, version metadata, runtime resolution and fixtures. Preserve the approved numeric precision, UTC/business-date separation and string representation of browser-facing bigint identities. [Type contract](../engineering/WHMS-PG.md#identifiers-and-data-types).
4. **Bounded application access.** Foundation permits only its explicitly implemented and tested routes. Unsupported PostgreSQL capabilities return a clear rejection before their database work. Authentication, authorization, session binding and antiforgery remain applicable. SQL Server retains its existing capability paths.
5. **Preserve business invariants.** Port database guards and transaction behavior with their owning business increment. Do not delete immutable-ledger, frozen-fact, warehouse-scope or lifecycle protections to make migration or UI smoke pass. Tests must exercise rejected direct writes, multirow behavior, races, rollback and exact replay as applicable.
6. **Keep existing CI.** The baseline has two two-OS matrices, four job instances in total: foundation build/SQL Server runtime and vendor verification. It has no aggregate `validate` job. Retain their names, assertions and Default build profile; add `v2` push triggers and a separate PostgreSQL job. Report all actual outcomes at their tested SHAs.

## Options considered

| Option | Disposition and reason |
|---|---|
| Register Npgsql and run the existing full migration stream | Rejected as a support claim: it admits historical business T-SQL and does not address transaction or guard semantics. |
| Rewrite historical SQL Server migrations into dual-provider migrations | Rejected: changes accepted history and increases SQL Server regression risk. |
| Fork the business model or replace Serenity | Rejected: duplicates policies and exceeds the approved application architecture. |
| Require a complete laptop PostgreSQL environment before starting | Not selected: CI-first foundation gives reproducible database/application evidence while preserving an optional laptop route. |
| Explicit fresh PostgreSQL stream with staged shared business contracts | Selected: bounds each capability and keeps both providers' evidence reviewable. |

## Sequence and first business milestone

PG-00 establishes contracts and inventory. PG-01 proves PostgreSQL foundation. PG-02 ports master data and warehouse scope. PG-03 establishes transaction/lock/error behavior, quantity/balance/valuation and reservation/replay/reversal/document primitives. **PG-04, a complete purchasing PO-to-receipt flow, is the first business milestone after the transaction/core work.** PG-05 ports the remaining business workflows. PG-06 qualifies the complete application and CI, including reports, dashboard, export/print data, attachments, Todo, profile, session, Mobile API and PostgreSQL upgrade paths. See the [increment boundaries and exit evidence](../roadmap/WHMS-PG-ROADMAP.md).

## Consequences and qualification boundaries

The fresh PostgreSQL stream has its own explicit migration/version contract. Historical SQL Server source and receipts remain intact, including the current 28-version SQL Server oracle and its earlier four-version upgrade baseline. PostgreSQL version expectations must be written independently of the assembly or database under test. Shared provider, startup, dependency, route or harness changes require [impact-based requalification](../engineering/INCREMENTAL_REQUALIFICATION.md).

Retain exact SDK 10.0.405, Microsoft.NETCore.App and Microsoft.AspNetCore.App 10.0.16, Serenity 10.12.1, FluentMigrator 8.0.1 and Node 24.23.0. Add Npgsql 10.0.3 using locked restore for both Default and LaptopWinX64. CI stays on Default; LaptopWinX64 remains an explicitly selected Windows profile. No unrelated dependency upgrade is authorized here.

A PG-01 PASS establishes only foundation capability. PG-02 carries its own hosted evidence and is Owner accepted/closed. PG-03A entry has begun; later units remain planned. CI success, local verification, Owner acceptance and merge authorization are separate records. Existing [Q-11 production decisions](Q-11-PRODUCTION-READINESS.md) and their environment inputs remain authoritative; G-DEPLOY stays NOT_VERIFIED. A future production-provider change, migration of existing business data, changed business policy, or merger into `main` needs its own explicit decision or authorization.

## Records

- [PG-00 acceptance](../acceptance/WHMS-PG-00.md) records source/contract review.
- [PG-01 acceptance](../acceptance/WHMS-PG-01.md) defines required provider, migration, HTTP, typing, CI and provenance cases; no unexecuted case is PASS.
- [Foundation implementation plan](../superpowers/plans/2026-12-13-whms-pg-foundation.md) coordinates the first implementation unit on `v2`.
- [Owner decision register](OWNER_DECISIONS.md#postgresql-workstream-approved-2026-12-13) and [open qualification boundaries](OPEN_DECISIONS.md#postgresql-decision-and-qualification-boundary--2026-12-13) retain the approval/implementation distinction.
