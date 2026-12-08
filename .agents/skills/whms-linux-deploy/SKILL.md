---
name: whms-linux-deploy
description: Implement or review MyWHMS native Linux runtime, immutable release, systemd and Caddy deployment contracts.
---

Status: DRAFT; verify by real use, not documentation.

Read Q-11-PRODUCTION-READINESS, WHMS-06B-RUNTIME, WHMS-06B-RECOVERY and entry cases in docs. Inspect exact main and native Serenity APIs. Keep Linux native Ubuntu 24.04/SQL 2025/ASP.NET Core 10, non-root, 2 GiB app/support, no additional resident stack. Validate credential source, exact schema set and fail closed; never auto-migrate on PROD start. Build from clean locked source, verify all hashes and safe archive, stage unique read-only release, stop/drain and atomic current switch only under operator-controlled maintenance. Use actual schema compatibility, durable phase/locks and recovery point; never auto-restore after new business commits. Test trusted proxy, TLS, nonpublic Kestrel/SQL, native libs, keys/permissions and restart. No live target or secrets without explicit authorization. Record exact case IDs, SHA, commands, receipts, failures, environment and cleanup. Mark absent native/target evidence BLOCKED; no merge/go-live. Refer to authoritative docs, not new policy.
