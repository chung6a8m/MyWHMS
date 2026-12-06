---
name: vendor-refresh
description: Inventory, import and verify pinned read-only upstream snapshots.
---

# Workflow

Read root AGENTS.md, vendor policy, the increment acceptance requirements and scripts/vendor/README.md. Resolve the upstream HEAD and fetch the exact commit into a temporary Git clone outside MyWHMS. Inspect Git blobs without running upstream code. Review root and nested terms, credentials, generated files, third-party assets and size. Record all included and excluded paths and preserve the selected Git blob bytes and applicable notices. If terms conflict or remain unclear, record the blocker and withhold public redistribution. Follow the runbook for any Owner-approved local-only checkout.

Use `scripts/vendor/vendor.py` per the runbook. Check the full upstream tree, the committed blob IDs and modes, and SHA-256 from a clean clone. Run regression tests and record the raw results. Verify application build exclusion when a build exists. Keep the refresh on an independent PR and report any incomplete gate to the Owner.

WHMS-00A exercised initial import on Windows against the pinned Serenity source and withheld two sources after license review. See [acceptance evidence](../../../docs/acceptance/WHMS-00A.md). Atomic replacement of an existing snapshot requires a future dedicated refresh.
