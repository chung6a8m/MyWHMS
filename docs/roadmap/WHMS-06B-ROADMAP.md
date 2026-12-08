# WHMS-06B detailed roadmap — approved design, planned implementation

[Q-11](../decisions/Q-11-PRODUCTION-READINESS.md) · [Entry and acceptance](../acceptance/WHMS-06B-ENTRY.md). Five sequential independent increments. Each starts from current main after prerequisite merge/closeout (unless explicitly authorized dependency change). No implementation or production acceptance in this documentation commit.

| Increment | Goal and deliverables | Exit / dependencies |
|---|---|---|
| WHMS-06B.1 — Production Runtime Foundations | Production config validation, explicit migration/read-only schema checks, systemd credential provider, SQL privilege/provisioning contract, admin bootstrap, encrypted DP, health, default AV policy; retain native Serene and DEV flows | 06A closed + Q-11 approved; 06B.1 cases, real SQL positive/negative and existing regression; scoped LOCAL/LINUX VERIFIED as available; no deployment PASS |
| WHMS-06B.2 — Versioned Linux Deployment | Locked Linux publish/provenance, immutable release package and install/switch scaffolding, systemd service/hardening, Caddy/TLS/firewall, journal/health/monitoring and diagnose; patch runbook | .1 closed; native disposable Linux smoke, artifact negatives, restart and permission checks; provider/domain-dependent tests may be BLOCKED until ENV supplied; never mark those PASS |
| WHMS-06B.3 — Backup & Recovery | FULL/diff/log timers, encrypted local/offsite chain and manifest, retention, immutable storage roles, recovery bundle and restore scripts, backup status and alerts, real isolated PITR/restore drill | .2 closed; real SQL and offsite provider evidence where available, chain/failure/retention/restore oracle; record timed drill, defer actual target/total-loss final evidence explicitly |
| WHMS-06B.4 — Upgrade & Rollback | Maintenance/writer quiescence, durable phase/lock and schema compatibility manifest, pre-migration recovery point, upgrade/failure/rollback branches and interruption runbook | .3 closed; verified usable recovery point, real populated migrations and compatible/incompatible/post-resume failure tests; no destructive recovery of live DB |
| WHMS-06B.5 — Production Qualification | Actual target VPS synthetic PREPROD, native dependencies, whole 2 GiB budget and real workload, external monitor, security, offsite-only replacement-host drill, full applicable business regression and final evidence | .4 closed, ENV-01–05 supplied, target/restore/remaining mandatory cases executed with acceptable RPO/RTO and resource evidence, independent review, explicit Owner acceptance |

## Status and sequencing

All five IMPLEMENTATION PLANNED, 06B.1 next. Q-11 resolved; entry design available. Cases assigned in entry document; .1–.4 may be merged with scoped local/isolated evidence and explicit deferred target cases, never silently waive prerequisites or mark G-DEPLOY. If prerequisite capability absent (e.g. real recovery point for rollback), affected dependent cases blocked until available. .5 cannot close without actual target host/offsite provider evidence. No standing staging server required. Owner controls provisioning, spend, live credentials and final go-live.

## Expected implementation locations (proposed)

- src/MyWHMS.Web/Initialization and Modules/Common/AppServices for runtime configuration, migration/startup/schema and health; native Serenity extension points before new infrastructure.
- scripts/deploy/ for install/switch/provision/migrate/rollback, systemd and Caddy templates, Bash with safe target checks and no secrets; scripts/backup/ for SQL backup/restore/retention; scripts/ops/ for monitoring/diagnose; docs/operations/ for operator runbooks. Names may be adapted with rationale.
- tests/production/ for Linux fixtures, isolated restore/migration/resource checks; reuse tests/inventory-core, tests/masterdata, tests/warehouse-security and existing build/provenance; never require production DB. Add test adapters for native SQL instead of replacing SQL oracle or silently skipping LocalDB-only checks.
- docs/acceptance/WHMS-06B.1.md through .5 and evidence/ closeout receipts on actual completion, preserve previous historical files. Update roadmap/acceptance after authorized merge only.

No unrelated dependencies, business model changes or vendor patch. [Codex guide](../engineering/WHMS-06B-IMPLEMENTATION.md).