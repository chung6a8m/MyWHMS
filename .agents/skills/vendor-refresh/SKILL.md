---
name: vendor-refresh
description: Inventory, import and verify pinned read-only upstream snapshots.
---

# Workflow

Read docs/engineering/VENDOR_POLICY.md and scripts/vendor/README.md. Resolve upstream HEADs; inspect rights and all tracked entries. Use vendor.py inventory, review, import and verify; never clear legal status without evidence. Preserve included raw bytes and applicable notices; record every exclusion, Git tree and SHA-256. No vendor runtime references, scripts execution or secrets. Initial import only; refresh replacement needs separate reviewed implementation. Run fixture tests, strict verify and clean-checkout mode/hash checks; report missing sources as BLOCKED. Use independent PR, update acceptance, do not merge automatically.

Status: DRAFT; synthetic tooling tested, actual upstream import/skill qualification pending.
