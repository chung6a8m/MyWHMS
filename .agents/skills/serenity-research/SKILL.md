---
name: serenity-research
description: Use when checking a Serenity API, Sergen command, or template convention against the version installed by MyWHMS.
---

# Workflow

1. Read `AGENTS.md`, the relevant contracts, and the generated application. Resolve the template, runtime, tool, and npm versions from the acceptance record, project, and lockfiles.
2. Resolve the matching release commit. Compare the relevant vendor file blob IDs with that commit before using a vendor snapshot as version-specific evidence. Use matching release source if a file has changed.
3. Run a minimal check with the restored tool or runtime. Record the exact command, relevant source paths, version or commit, and observed output or exit code. Treat vendor as read-only reference.

Status **VERIFIED** for the Sergen generation and migration entry points exercised in [WHMS-00C](../../../docs/acceptance/WHMS-00C.md).
