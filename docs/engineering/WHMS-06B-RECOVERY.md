# WHMS-06B backup, restore and controlled upgrade

Design contract. [Q-11](../decisions/Q-11-PRODUCTION-READINESS.md) · [Acceptance](../acceptance/WHMS-06B-ENTRY.md). All destructive drills restricted to explicit disposable targets; never restore over sole database copy.

| Failure | RPO | RTO |
|---|---|---|
| App crash/intact durable SQL | 0 committed loss | <=5 min |
| DB/disk failure | <=15 min | <=2 h |
| Total VPS loss | <=15 min | <=4 h |

Measure UTC failure/recoverable point and monotonic elapsed RTO from injected loss through detection, operator response, provision/download/decrypt/restore, configuration, reconciliation and service ready to transact. Replacement provisioning/DNS/TLS counts; pre-provisioned rehearsal cannot silently exclude it. RPO = failure time minus latest demonstrated recoverable committed point on continuous offsite chain, not timer success or upload timestamp. Use independent transaction markers before/after STOPAT, no tail log reliance for total loss. Tail-log backup when available for DB-only recovery. Disable delayed durability or verify actual durable commit settings for zero-loss app crash.

## Backup and offsite (06B.3)

FULL recovery, initial full base; CHECKSUM backups, weekly full (proposed Sun 02:00), daily diff other days, log every 5 min 24/7. UTC schedules or explicit business timezone; handle missed runs and clock changes. Systemd timers + bounded Bash/CLI oneshots, no SQL Agent required. Local 7 days, offsite continuous 30-day PITR, monthly standalone full archives 3 months (not 3-month PITR). Pre-migration verified backup/recovery point; COPY_ONLY full if ad hoc full must not change diff base. Do not switch recovery model/shrink log to mask failure. Prevent duplicate jobs but do not block log backup/upload behind long full/diff in violation of RPO; prove overlap scheduling. Monitor log growth, spool, retries, free disk. Preserve chain and alert critical if RPO exceeded.

Edition-independent authenticated client-side encryption before offsite upload; choose/pin audited CLI/format, prefer public-key recipients with recovery private key separately held, never custom crypto. Native SQL encryption/compression optional only when licensed/supported; escrow SQL encryption cert/key if used. Restrict SQL plaintext staging, encrypt promptly, clean plaintext only after safe handoff; maintain encrypted local retention, restrict temp and failed files. Never expose credentials in args/logs. Measure transient encryption/transfer memory. Independently encrypted recovery bundle after each config/key change.

Manifest per backup: DB identity, kind, backup-set ID, actual SQL header first/last/checkpoint/database-backup LSN, recovery fork/diff base, UTC start/end, bytes/plain/cipher SHA-256, encryption/key identifier (not key), object/version/lock expiry, verified upload time, errors/retries. Check SQL CHECKSUM and RESTORE VERIFYONLY plus hashes; neither replaces actual restore. Unique immutable object identity; verify remote bytes via cryptographic checksum/readback, not multipart ETag. Durable success only after verified object + continuous usable chain. Atomically publish recoverable point, do not advance past missing predecessor. Idempotent retry verifies same immutable bytes and refuses collision; preserve failed transfers. Warning >10 min, critical >15 min proposed. External heartbeat detects host loss.

S3-compatible provider must actually support retention/immutability, versioning, independent read identity and recovery access. Writer cannot delete protected versions, shorten retention or bypass governance. Exercise actual denied operations, no production test data. Emulator/script tests not provider qualification. Retention based on reachable chains and recovery forks: keep older base and dependent logs needed for 30-day offsite/7-day local window, monthly archives, pre-upgrade protected recovery points and key generations. Dry-run planned deletions; never mtime-only deletion or prune before verified successor and expiry. Monthly restore and before major upgrade. No snapshots as sole backup.

## Recovery inventory and drills

DB incl ledger, balances/reservations, workflow bindings, attachments, Todo/profile; instance build/edition/compatibility, logins/SIDs/config/provisioning; release artifact/hash; systemd/Caddy/DNS/TLS config; DP ring/cert and old decryptors; required native filesystem state; secrets, offsite read/key escrow and independent operator access. Encrypt bundles, update on relevant change and verify version compatibility. Original VPS, SSH agent or host-bound credentials cannot be required for replacement restore. Rotate after compromise.

Select unique isolated target and explicit identity allowlist (never default PROD). From offsite only for total-loss drill: download, verify identity/hash/retention, decrypt in private scratch, provision compatible SQL and logins, restore full NORECOVERY, matching diff if used, ordered logs NORECOVERY then selected STOPAT/RECOVERY. Validate actual LSNs/fork and markers; DBCC CHECKDB and migration history; reject missing/corrupt/wrong DB/fork/base/key/target. Reconcile independent expected quantities/values/reservation/ledger, document state/bindings and in-transit transfers/count/reversal, bytes of attachments/profile and Todo, roles/grants, operation identities. Expected facts come from independent pre-failure committed marker manifest, not production service output. Validate login, scope, config/DP state; reconcile grants revoked since recovery point, decide session invalidation, rotate compromised secrets; no real mail/callback/production traffic in drill. Record lost/uncertain IDs and re-entry plan. Replay is idempotent only when durable binding survived; do not claim lost transactions can never duplicate. Prove new legitimate post and unchanged replay fingerprint for restored operation; RPO/RTO measured separately per class.

## Controlled upgrade and rollback (06B.4)

Proposed 60-min maintenance outside business hours, pre-register window and abort if insufficient recovery time. Host deployment lock + DB migration guard, durable journal and exact target checks. State:

PRECHECK -> MAINTENANCE -> QUIESCED -> RECOVERY_POINT_VERIFIED -> MIGRATING -> SCHEMA_VERIFIED -> RELEASE_SWITCHED -> PRIVATE_READY -> VERIFIED -> OPERATOR_RESUME.

Block ingress writes, drain/stop app/background and other business writers; verify no active writer transactions, prevent bypass via DB access controls. Hold across migration/checks/rollback. Preserve backup chain during maintenance. Verify artifact, free disk, version/edition, exact intended DB and migration list, pre-upgrade offsite recovery chain/decryptability. Dedicated migrator; inspect actual history/schema (partial migration possible), repeat no-op; no auto Down. Run independent oracle, proven schema-set compatibility from release manifest (SHA, runtime, migration IDs, compatible schema sets, rollback candidate, recovery point). Switch current with service stopped; private readiness/smoke without ordinary writes. Document smoke writes or use read-only/isolated checks. Mark resume boundary durably BEFORE opening traffic. Interruption/unknown phase fail closed.

| Failure/state | Action |
|---|---|
| Bad artifact/config/unverified backup | Stop, no migration |
| Partial migration | Keep maintenance, inspect actual persisted schema, forward fix or deliberate recovery |
| New app fails, prior app proven compatible with actual schema | App-only rollback, preserve current DB and reconcile |
| Incompatible schema, no post-backup business commits | Operator-authorized restore verified pre-upgrade point + prior artifact, verify before open |
| New commits or uncertainty after resume | NEVER auto-restore older DB; preserve current DB/logs, prefer forward fix/compatible app rollback; explicit Owner decision and lost-data reconciliation for destructive recovery |
| Interrupted stage/lost lock | Inspect journal and actual DB/release/traffic, never guess or auto-resume |

Prove absence of post-backup business writes independently (journal plus persisted audit/fingerprints/markers). For real incident preserve current recovery copy if possible. Dry-run target validation and negative tests, failure injection per consequential phase, concurrency and post-resume refusal. Qualification must not perform destructive action on real production; operator authority required. No go-live by scripts/tests.
