---
name: whms-production-qualification
description: Qualify MyWHMS on disposable native Linux and target VPS with bounded resource workload, security, monitoring and recovery evidence.
---

Status: DRAFT. Read Q-11 and WHMS-06B-QUALIFICATION/ENTRY. Pre-register dataset, expected users, workload mix, exact artifact/host/config, metrics and acceptance thresholds; use synthetic isolated DB. Reuse independent real-SQL golden and regressions; do not replace with mocks. Measure all application/support cgroups and descendants incl native/PDF/backup/Caddy, aggregate <=2 GiB, whole-host SQL/OS pressure, failures and exact p95 denominator. Verify live/ready, external alerts and redacted diagnostic bundle, backup chain and actual timed recovery, restart/replay and reconciliation. Distinguish LOCAL, LINUX, TARGET_HOST verified; no target/offsite drill => blocked G-DEPLOY. Retain raw sanitized receipts with hashes, failing attempts and cleanup, review actual evidence at exact candidate; Owner approval separate from go-live. No new infrastructure spend, live data, secret disclosure, auto-merge or activation.
