# Deployment architecture — approved WHMS-06B target

**DESIGN APPROVED / NOT IMPLEMENTED OR QUALIFIED.** [Q-11 ADR](../decisions/Q-11-PRODUCTION-READINESS.md) supersedes open topology, recovery and secrets options. [06A closed](../acceptance/evidence/WHMS-06A-CLOSEOUT.md); G-DEPLOY NOT_VERIFIED.

```text
Browser -> HTTPS Caddy -> loopback Kestrel/systemd MyWHMS.Web
                             -> local TLS SQL Server 2025
                             -> bounded PDF child processes
systemd timers -> SQL backup -> protected spool -> encrypted immutable offsite
External monitor -> HTTPS probe + host/backup heartbeat -> operator
Operator -> restricted SSH -> install/migrate/restore/diagnose
```

One Ubuntu 24.04 LTS VPS, supported SQL Server 2025 CU1+, compatibility 150, ASP.NET Core 10. Framework-dependent release requires exactly Microsoft.NETCore.App and Microsoft.AspNetCore.App 10.0.16 with roll-forward disabled (SDK 10.0.405 on build hosts only; see [WHMS-MAINT-01](../acceptance/WHMS-MAINT-01.md)). Record actual supported pins and production-licensed edition; verify both installed frameworks and the release runtime configuration before activation. No SDK/Node/source/vendor snapshots on production. DEV remains Windows SQL/LocalDB or container; Linux QUAL disposable; PREPROD target VPS with synthetic isolated DB/state; PROD only by separate authorization. Never share database, keys or credentials across environments.

| Proposed path | Contract |
|---|---|
| /opt/mywhms/releases/<release-id>/ | Immutable root/operator-owned publish; runtime read-only |
| /opt/mywhms/current | Atomic symlink on same filesystem, app stopped before switch |
| /etc/mywhms/ | Nonsecret config and restricted credential sources |
| /var/lib/mywhms/keys/ | Stable certificate-encrypted DP key ring |
| /var/lib/mywhms/state/ | Inventoried necessary non-SQL state; private temp/cache separate |
| /var/lib/mywhms/backup/ | Protected staging, encrypted local spool, manifests/receipts |
| systemd journal | Bounded structured logs |
| Offsite | Encrypted DB chain, artifacts and recovery bundles, independently held keys |

Warehouse attachments, Todo, profile and avatar are in SQL; not separate attachment backup. Inventory native Serenity upload/mail state and relocate necessary files outside release; avoid writes to immutable package. SQL and Caddy configuration/TLS reprovisioning in recovery inventory. No mandatory infrastructure beyond SQL/app/Caddy and transient tools. 2 GiB budget covers app/support (including PDF workers, Caddy, backup/encryption/upload/monitoring); account OS and SQL separately and verify whole-host pressure. No silent resource exclusions.

Runtime never auto-creates/migrates production DB. Dedicated migration step and SQL role; secure admin bootstrap; persistent DP ring; trusted forwarded headers, strict TLS, firewall, health readiness. Operator-controlled release state machine; compatible rollback only, actual offsite recovery drill. [Runtime contract](../engineering/WHMS-06B-RUNTIME.md) · [Recovery](../engineering/WHMS-06B-RECOVERY.md) · [Qualification](../engineering/WHMS-06B-QUALIFICATION.md) · [Entry](../acceptance/WHMS-06B-ENTRY.md).
