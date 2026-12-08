# WHMS-06B entry design and acceptance cases

**ENTRY DESIGN APPROVED / IMPLEMENTATION PLANNED / ALL 06B CASES NOT_VERIFIED — 2026-12-08.** [06A closeout](evidence/WHMS-06A-CLOSEOUT.md) and [Q-11 12/12 approved](../decisions/Q-11-PRODUCTION-READINESS.md) satisfy policy prerequisites. Baseline main `1847f3f6cc898196c6f99fad272186d4bbde51fa`. Actual host/provider/access/workload inputs ENV-01–05 still open for dependent runs. No live activation. All rows below are required planned checks, not observed results.

## Baseline and scope

Existing locked net10.0 release build, Serene 10.12.1, 28 migrations through 20261207230000; 06A accepted on full local qualification + affected-suite regression, not independent Linux runtime. Program existing migrate entry and Startup automatic Initialize; DP filesystem option, native cookie/CSRF and forwarded-header setup; SQL attachments/Todo/profile; bounded PDF child process; ClamAV config default on but not invoked in custom upload paths. No committed production deploy/backup/restore units or health endpoints at baseline. Build/provenance and disposable SQL/HTTP/Chrome fixtures are reusable. Do not replace framework/business workflows, add multi-tenancy or expand functional scope. Native production only; no Docker runtime/HA/Vault/Redis/full observability stack. See [runtime](../engineering/WHMS-06B-RUNTIME.md), [recovery](../engineering/WHMS-06B-RECOVERY.md), [qualification](../engineering/WHMS-06B-QUALIFICATION.md) contracts. Source baseline findings are observations, not new test results.

## 06B.1 — Production runtime foundations

| Case | Expected evidence / PASS condition | Gate |
|---|---|---|
| 06B-CFG-01 | Valid PROD config starts only against compatible existing DB; invalid/missing required config exits nonzero, no listener/business writes, redacted diagnostic; DEV behavior unchanged | G-BOOT,G-DEPLOY |
| 06B-SECRET-01 | Missing/invalid credentials or disallowed secret override rejected; valid systemd credential source works; test secret precedence | G-SEC,G-DEPLOY |
| 06B-SECRET-02 | Synthetic secret canaries absent from Git/artifact, logs, argv/env, child process and diagnostic outputs; unrelated service cannot read credentials | G-SEC |
| 06B-SECRET-03 | Rotate SQL credentials with controlled restart; new works, old denied, no unintended data change | G-SEC,G-REC |
| 06B-DBAUTH-01 | Real SQL runtime account passes applicable business suite, cannot DDL/grant/backup/restore/bypass triggers/access other DB; missing/newer/unknown schema read-only startup failure | G-SEC,G-MIG |
| 06B-DBAUTH-02 | Dedicated migrator and backup identities work only for intended responsibilities/DB; runtime cannot obtain credentials; negative privilege probes | G-SEC |
| 06B-ADMIN-01 | Fresh secure admin bootstrap before ingress; template default rejected, no demo seed; existing users/credentials/grants preserved on upgrade | G-SEC |
| 06B-DP-01 | Encrypted persistent key ring, unexpired session/CSRF survive restart/reboot/compatible switch; revocation still enforced | G-SEC,G-REC |
| 06B-DP-02 | Restore ring and certificate/private key, validate old/new key generations; wrong/missing key rejects required recovery | G-REC,G-SEC |
| 06B-DP-03 | Different environments reject each other's protected cookie; no shared ring | G-SEC |
| 06B-HEALTH-01 | Liveness independent of DB; bounded readiness 503 on SQL outage/missing schema/maintenance, no restart storm, recovers on safe restoration | G-DEPLOY,G-REC |
| 06B-HEALTH-02 | Public minimal health only; restricted details; no schema/credentials in public output | G-SEC |
| 06B-MIG-05 | Production runtime cannot auto-create/migrate; explicit migrate only under appropriate role, failed schema cannot serve | G-MIG,G-SEC |
| 06B-AV-01 | Default scanner disabled and explicit NOT_SCANNED; no CLEAN claim; mandatory future mode unavailable fails closed, if implemented; otherwise document not applicable | G-SEC |

## 06B.2 — Versioned Linux deployment and lightweight operations

| Case | Expected evidence / PASS condition | Gate |
|---|---|---|
| 06B-REL-01 | Clean locked publish with exact manifest/hash/architecture; no vendor/machine settings/secrets; modified/missing/extra/unsafe archive rejected | G-BOOT,G-VENDOR,G-DEPLOY |
| 06B-LINUX-01 | Fresh native Ubuntu 24.04/systemd/SQL 2025/Caddy, actual supported edition/CU and runtime; no SDK/Node on target; service ready over TLS with approved domain | G-DEPLOY |
| 06B-LINUX-02 | Service stop/start/reboot, durable current/state, graceful drain and bounded restart; valid session continuity; no orphan worker | G-REC |
| 06B-HARDEN-01 | Non-root/read-only release; only approved writable roots; denial probes | G-SEC,G-DEPLOY |
| 06B-HARDEN-02 | External port scan/probes show only authorized ingress; Kestrel/SQL nonpublic; SQL validated certificate, wrong cert rejected | G-SEC |
| 06B-HARDEN-03 | Trusted forwarded headers and host allowlist; spoof/redirect loop denied; HTTPS redirect/HSTS/Secure cookie/CSRF; valid cert and renewal test | G-SEC |
| 06B-HARDEN-04 | No production debug/demo/development surfaces or leaked mail; SMTP/recovery feature disposition | G-SEC |
| 06B-HARDEN-05 | systemd isolation compatible with native libs, child processes, SQL and DP; stop cleans descendants | G-DEPLOY |
| 06B-LOG-01 | JSON logs, correlation IDs, persistent journal, bounded retention/rotation/disk | G-DEPLOY |
| 06B-LOG-02 | Redacted logs and diagnostics, canary scan incl SQL failures | G-SEC |
| 06B-MON-01 | External HTTPS and missed heartbeat detect crash/host outage within frozen thresholds | G-DEPLOY,G-REC |
| 06B-MON-02 | Real measured resource/disk/TLS alert thresholds, deliberate safe fixture alerts | G-DEPLOY |
| 06B-MON-04 | External alert delivery and recovery notification with timestamps | G-DEPLOY |
| 06B-MON-05 | Deduplicate incident and bound retries/rate; no alert storm | G-DEPLOY |
| 06B-DIAG-01 | Bounded sanitized diagnostic bundle with provenance, release, health, resources, schema, backup status and TLS | G-SEC,G-DEPLOY |
| 06B-PATCH-01 | Controlled supported runtime/OS/SQL/proxy patch procedure and applicable regression; no uncontrolled reboot | G-DEPLOY |
| 06B-PATCH-02 | Locked dependency/security review, known findings disposition, no unsupported package fallback | G-SEC,G-VENDOR |

## 06B.3 — Backup and restore

| Case | Expected evidence / PASS condition | Gate |
|---|---|---|
| 06B-BACKUP-01 | Actual FULL/diff/log SQL backups, CHECKSUM, initialized FULL model, actual timer receipts, overlap schedule including 5-min logs | G-REC |
| 06B-BACKUP-02 | SQL header/LSN/fork/base chain complete; missing predecessor detected, status not advanced; actual restore | G-REC |
| 06B-BACKUP-03 | Encrypted payload before offsite, independent decrypt access, remote cryptographic integrity/version/retention proof; tampered ciphertext rejected | G-REC,G-SEC |
| 06B-BACKUP-04 | Interrupt transfer, retry same immutable identity/hash, no collision or lost chain; durable point advances only after verification | G-REC |
| 06B-BACKUP-05 | Chain-aware dry run + disposable retention test including older base, monthly full, key generations, pre-upgrade pin; no invalidated PITR window | G-REC |
| 06B-BACKUP-06 | Actual storage writer denied protected delete/overwrite/shorter retention/bypass; independent restore credential can read | G-SEC,G-REC |
| 06B-BACKUP-07 | Recoverable point age computed from continuous verified offsite chain; detect warning/critical age, missed backup | G-REC |
| 06B-BACKUP-08 | Posting concurrent with full/diff/log/encrypt/upload; resource and RPO receipt, no lost committed facts or broken chain | G-REC,G-CONC,G-DEPLOY |
| 06B-BACKUP-09 | Restore from offsite only including artifact/config/keys on separate replacement host, no dependency on original host | G-REC,G-DEPLOY |
| 06B-RESTORE-01 | Restore named isolated DB with DBCC CHECKDB, correct exact schema, LSNs and marker SQL; reject wrong target/chain/corrupt/key cases | G-REC,G-MIG |
| 06B-RESTORE-02 | Measure RPO/RTO using timed actual failure and independent transaction markers, all approved classes | G-REC,G-DEPLOY |
| 06B-PITR-01 | Restore to specified STOPAT between committed markers; earlier expected present/later absent, consistent facts | G-REC |
| 06B-REC-01 | Independent ledger/balance/reservation/value and source-binding reconciliation after restore | G-QTY,G-VAL,G-RES,G-REC |
| 06B-REC-02 | Documents/transfer transit/count/reversal, attachment bytes, Todo/profile, account/grant checks and fingerprints | G-SEC,G-STATE,G-REV,G-REC |
| 06B-REC-03 | Recover SQL instance/logins, TLS, config, DP keys, necessary state; new host-specific credentials; reconcile revocations | G-SEC,G-REC |
| 06B-REC-04 | Post new legitimate command and replay restored operation identity without duplicate; account for missing/uncertain operations | G-IDEMP,G-REC |
| 06B-REC-05 | Total VPS-loss drill incl actual provision, download, restore, service-ready and smoke, RPO<=15m/RTO<=4h; source host inaccessible | G-DEPLOY,G-REC |
| 06B-MON-03 | Backup failure or chain gap triggers external alert, resolves only after verified recoverable point restored | G-REC,G-DEPLOY |

## 06B.4 — Controlled migration and rollback

| Case | Expected evidence / PASS condition | Gate |
|---|---|---|
| 06B-MIG-01 | Fresh production-provisioned DB and exact migration set on native SQL, no default credential or demo | G-MIG,G-SEC |
| 06B-MIG-02 | Populated supported upgrade from 06A/baseline, exact historical fingerprints and independent SQL expected/actual preserved | G-MIG,G-QTY,G-VAL |
| 06B-MIG-03 | Repeat migration no effect, same applied versions/timestamps and data | G-MIG |
| 06B-MIG-04 | Inject migration failure after durable partial step; fail closed, preserve prior recovery point, inspect actual schema, controlled recovery | G-MIG,G-REC |
| 06B-MIG-06 | Two deployment/migration attempts; one admitted, other rejected before change; guard recovery after crash | G-CONC,G-MIG |
| 06B-MIG-07 | Quiesce/drain in-flight writers, block new HTTP/background/SQL business writes; no writes between backup and resume | G-TXN,G-MIG |
| 06B-ROLLBACK-01 | Prior app proven compatible with actual schema; atomic app-only rollback and preserve new commits | G-REC |
| 06B-ROLLBACK-02 | Incompatible schema before resume, explicit restore authorization and verified no new business writes; correct recovery point and prior release | G-REC,G-MIG |
| 06B-ROLLBACK-03 | Inject new commits or uncertain state after resume; refuse destructive automatic restore, preserve current data | G-REC,G-TXN |
| 06B-ROLLBACK-04 | Interrupt at each consequential deployment phase; durable journal, fail closed and explicit recovery, no silent resume | G-DEPLOY,G-REC |
| 06B-ROLLBACK-05 | Independent SQL reconciliation and login/scope/business smoke after each rollback branch | G-REC,G-SEC |

## 06B.5 — Final native/target qualification

| Case | Expected evidence / PASS condition | Gate |
|---|---|---|
| 06B-NATIVE-01 | Linux image/PDF/Office/XLSX, localization and runtime native dependency checks; actual download/print samples, no physical printing claim | G-DEPLOY,G-I18N,G-PARITY |
| 06B-FILE-01 | Reject invalid/oversized/mismatched content and unauthorized paths; unchanged SQL and valid control | G-SEC,G-TXN |
| 06B-FILE-02 | Bounded PDF/image/Office processing, timeout/cancel/reap, scope reauthorization and SQL pool release; real Linux fixture | G-SEC,G-REC |
| 06B-FILE-03 | Concurrent uploads/exports/backup within resource budget; recover from saturation without wrong saves | G-DEPLOY,G-CONC |
| 06B-RES-01 | Pre-registered synthetic dataset/workload ladder and soak; whole app/support <=2 GiB, no OOM/unexpected crash/unreconciled effects, actual CPU/disk/swap/SQL/latency metrics; accepted tier meets frozen objectives | G-DEPLOY,G-CONC |
| 06B-RPO-01 | Actual crash/intact SQL RPO 0, DB/disk and total loss <=15m via independent markers and offsite point | G-REC |
| 06B-RTO-01 | Actual measured crash <=5m, DB/disk <=2h, total loss <=4h, incl detection and verified business-ready | G-REC,G-DEPLOY |
| 06B-E2E-01 | Golden business scenario + affected/inherited business regressions under native runtime principal, real SQL and browser, exact expected quantities/values/reservations/operation identity; security/replay/negative/control cases | all applicable business gates |
| 06B-OPS-01 | Operator runbook exercises external detection, diagnose, recovery, resume, alert and evidence; no live production drill | G-DEPLOY,G-REC |

## Exit and evidence policy

Each row NOT_VERIFIED until actual evidence at candidate/environment; cite prior receipts only as inherited evidence, not new execution. Case may be exercised earlier and requalified on target when dependent. Use [qualification receipt contract](../engineering/WHMS-06B-QUALIFICATION.md); raw evidence before cleanup including failures, exact release/hash and independent oracle. Earlier gates retain regressions. Subincrements can close scoped evidence with explicit Owner acceptance without final host; G-DEPLOY remains NOT_VERIFIED until all applicable mandatory target-host, offsite-only timed restore, rollback, resource and security cases PASS, independent review finds no actionable items, and Owner accepts. Real provider/target absent => BLOCKED for affected cases; no mock replacement. Hosted CI supplemental subject to applicable policy/explicit waiver, never substitute. Owner go-live authorization separate. [Detailed roadmap](../roadmap/WHMS-06B-ROADMAP.md).
