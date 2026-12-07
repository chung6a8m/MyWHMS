---
name: serenity-migrations
description: Use when creating or verifying a FluentMigrator schema change in MyWHMS.
---

# Workflow

1. Read `AGENTS.md` and the database and acceptance contracts. In `src/MyWHMS.Web/Migrations`, follow the database tag and ordered `MigrationKey` conventions for new FluentMigrator migrations. Review constraints and indexes against each schema invariant.
2. Use an isolated real SQL database. For Serene 10.12.1, run `dotnet MyWHMS.Web.dll migrate` with the connection and provider configured in the process environment. The native command accepts `migrate` as its sole argument.
3. Verify a fresh database, upgrade from the previous schema with sentinel data, and repeat execution. Check real schema metadata and `VersionInfo` rather than inferring from the command exit. Record engine and version, expected and observed results, and cleanup. Apply the project's forward migration and recovery policy to production.

Status **VERIFIED** for forward migration, upgrade, and repeat on LocalDB in [WHMS-00C](../../../docs/acceptance/WHMS-00C.md). Rollback and production engine qualification belong to their applicable gates.
