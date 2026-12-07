---
name: serenity-review
description: Use when reviewing a Serenity increment for correctness, server authorization, generated artifacts, and acceptance evidence.
---

# Workflow

1. Read `AGENTS.md`, the increment contract, the owner decisions, and the PR's exact base and HEAD. Trace source mapping and confirm that the diff stays within scope.
2. Review the migration, generated code, server-side permissions, and relevant handler or service paths. For business changes, follow the applicable warehouse, transaction, idempotency, quantity, cost, UOM, and localization contracts.
3. Inspect raw test and CI receipts for the reviewed revision. Confirm what the assertions exercise and record missing evidence separately. Report actionable findings with paths and severity. Verify fixes and rerun affected checks before acceptance. Merge only with owner authorization.

Status **VERIFIED** for the independent foundation fixture and evidence review in [WHMS-00C](../../../docs/acceptance/WHMS-00C.md).
