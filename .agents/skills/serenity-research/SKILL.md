---
name: serenity-research
description: Use when checking a Serenity API, Sergen command, or template convention against the version installed by MyWHMS.
---

# Workflow

1. Read `AGENTS.md`, the relevant contracts, and the generated application. Resolve the template, runtime, tool, and npm versions from the acceptance record, project, and lockfiles.
2. Resolve the matching release commit. Compare the relevant vendor file blob IDs with that commit before using a vendor snapshot as version-specific evidence. Use matching release source if a file has changed.
3. Run a minimal check with the restored tool or runtime. Record the exact command, relevant source paths, version or commit, and observed output or exit code. Treat vendor as read-only reference.

For a transaction-bound service on Serenity 10.12.1, open the unit of work and record the provider transaction at the creation boundary. `IUnitOfWork.HasStartedTransaction` records whether a transaction ever started and remains true after commit or rollback. `GetCurrentActualTransaction()` exposes the connection's current transaction. Compare it with the recorded transaction and verify commit, rollback and reuse of the same connection with real SQL. Compare the relevant connection source blobs with the installed release.

Status **VERIFIED** for the Sergen generation and migration entry points exercised in [WHMS-00C](../../../docs/acceptance/WHMS-00C.md).
