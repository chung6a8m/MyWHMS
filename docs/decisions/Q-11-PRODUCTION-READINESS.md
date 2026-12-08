# Q-11 — Production readiness (Owner approved 2026-12-08)

**APPROVED 12/12.** Refines OWN-WHMS-11.1–11.6; does not reopen WHMS-06A. Baseline: main `1847f3f6cc898196c6f99fad272186d4bbde51fa`, [06A closeout](../acceptance/evidence/WHMS-06A-CLOSEOUT.md). The Owner selected the following options in the WHMS-06B interview and authorized this documentation commit. This is design approval, not implementation, qualification, purchase or go-live approval.

| ID | Approved selection | Binding outcome | Alternatives not selected |
|---|---|---|---|
| Q-11.1 | A — Single VPS / Colocated | Native app and SQL on one Linux VPS; offsite backup and external monitoring in separate failure domain | Separate DB host, dual topology |
| Q-11.2 | B — Modern LTS Baseline | Ubuntu 24.04 LTS, SQL Server 2025 native, compatibility 150, ASP.NET Core 10, controlled exact pins | Ubuntu 22.04/SQL 2022; unqualified existing stack |
| Q-11.3 | D — Application budget-first | Max 2 GiB (2,048 MiB) for app and all supporting services/processes outside SQL Server; no fixed VPS size or promised concurrency; measure whole process trees | Fixed 4/8/16 GB configurations |
| Q-11.4 | B — Versioned Releases + Atomic Switch | Immutable artifact, checksum manifest, persistent state outside releases, atomic current symlink, operator controlled; schema-aware rollback | In-place overwrite; .deb |
| Q-11.5 | B — Caddy + Automatic HTTPS | Automatic TLS, loopback-only Kestrel, nonpublic SQL, no required CDN | Nginx/Certbot; existing proxy |
| Q-11.6 | B — Native Hardened | systemd credentials, non-root app, separated runtime/migration/backup/DBA identities, explicit production migration, certificate-encrypted persistent Data Protection ring, encrypted recovery bundle and controlled rotation | Environment-file baseline; external secret manager |
| Q-11.7 | B — Balanced Business Recovery | FULL recovery/PITR. Crash with intact SQL: RPO 0/RTO 5 min. DB/disk failure: RPO 15 min/RTO 2 h. Total VPS loss: RPO 15 min/RTO 4 h. No HA/replication/standby requirement | Daily-only basic; enhanced |
| Q-11.8 | B — Balanced Offsite Backup | Weekly full, daily diff on other days, log every 5 min, local 7 days, offsite PITR 30 days, monthly full archives 3 months, encrypted immutable S3-compatible storage, monthly and pre-major-upgrade restore drill, systemd timers/Bash | Economy; extended retention |
| Q-11.9 | B — Controlled Maintenance & Compatibility-aware Rollback | Stop writers, verified pre-upgrade recovery point, explicit forward migration, verify before resume, compatible app-only rollback or deliberate DB recovery; no automatic loss of new commits | Always restore; online expand-contract |
| Q-11.10 | B — Lightweight Proactive Monitoring | Structured logs, persistent journal, health, periodic resource/backup/TLS checks, external probes/heartbeat, alerts/recovery notification and sanitized diagnostics; no resident full stack | Local-only; full observability stack |
| Q-11.11 | B — Resource-aware Security / Optional Antivirus | No required ClamAV; default disabled; structural checks, bounded processing, authorization and hardening mandatory; NOT_SCANNED not CLEAN. Owner accepts residual malware risk; future mandatory scanning fails closed | Mandatory local/external AV |
| Q-11.12 | B — Hybrid Evidence-based Qualification | Laptop DEV, disposable Linux QUAL, actual target VPS PREPROD with synthetic isolated data, offsite-only replacement-host restore drill, independent review, Owner acceptance and separate go-live decision. Hosted CI supplemental, not substitute for host evidence | Laptop-only; persistent staging |

## Engineering defaults versus approved policy

Paths, port 5080, framework-dependent tar.gz, current + two prior releases, 02:00 schedule, 60-min maintenance target, journal/alert thresholds, workload ladder, latency and soak targets are proposed engineering defaults, not proven capacity or independent SLA. Pre-register values before testing; justify changes, never lower targets after failure to obtain PASS. Changes to the approved choices, RPO/RTO, RAM ceiling, security or acceptance scope require Owner approval. No silent fallback.

| Input | Still needed | Required before |
|---|---|---|
| ENV-01 | Actual VPS CPU/RAM/disk/filesystem/architecture/network, SQL memory budget, edition/license, exact serviced SQL/.NET/Caddy package versions | Native target qualification |
| ENV-02 | Owned DNS name, public/private access model, SSH allowlist, certificate issuance details | TLS qualification |
| ENV-03 | S3 provider/region, object lock capability, quota/cost, encryption tool/key custody and independent restore access | Offsite qualification |
| ENV-04 | External monitoring/alert channel, operator contacts and SMTP or explicit account-mail disposition | Operations qualification |
| ENV-05 | Expected users, data size/growth, attachment mix, business hours, actual workload/SLO and replacement host access | PREPROD/restore drill |

These are environment/qualification inputs, not reopened Q-11 architecture decisions. Missing inputs block dependent evidence, not earlier safe implementation. Never put real credentials or business data in Git.

## Platform constraints and consequences

Ubuntu 24.04 support starts with SQL Server 2025 CU1; use a supported security-serviced build on ext4/XFS. Express may be considered if its 50 GB DB and compute/buffer-pool limits and actual recovery/workload fit; Express lacks native backup encryption/compression. Developer is non-production only. Select a legally licensed production edition and qualify its actual capabilities; do not assume Standard or Express. Require edition-independent encrypted offsite upload, not native SQL encryption/compression as a prerequisite. References checked for design: [SQL Linux installation](https://learn.microsoft.com/en-us/sql/linux/quickstart-install-connect-ubuntu?view=sql-server-ver17), [Linux release notes](https://learn.microsoft.com/en-us/sql/linux/sql-server-linux-release-notes-2025?view=sql-server-ver17), [SQL 2025 Linux editions](https://learn.microsoft.com/en-us/sql/linux/sql-server-linux-editions-and-components-2025), [FULL restore chain](https://learn.microsoft.com/en-us/sql/relational-databases/backup-restore/complete-database-restores-full-recovery-model). No mandatory Redis, broker, Vault, Kubernetes, standalone worker daemon or resident telemetry stack.

[Entry/acceptance](../acceptance/WHMS-06B-ENTRY.md) · [Deployment](../architecture/DEPLOYMENT_ARCHITECTURE.md) · [Runtime](../engineering/WHMS-06B-RUNTIME.md) · [Recovery](../engineering/WHMS-06B-RECOVERY.md) · [Qualification](../engineering/WHMS-06B-QUALIFICATION.md) · [Roadmap](../roadmap/WHMS-06B-ROADMAP.md) · [Codex](../engineering/WHMS-06B-IMPLEMENTATION.md).
