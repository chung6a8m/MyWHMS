# Vendor baselines

Serenity has a source-only snapshot and a [complete upstream tree manifest](manifests/serenity.json). Serenity Docs and Indotalent WHMS use Owner-approved [local-only checkouts](../scripts/vendor/README.md#serenity-docs-local-only-reference). The [baseline lock](baselines.lock.json) records the pins. G-VENDOR still requires build-exclusion and final-HEAD evidence.

Do not build or execute upstream code. See [policy](../docs/engineering/VENDOR_POLICY.md), [import runbook](../scripts/vendor/README.md), [notices and rights review](THIRD-PARTY-NOTICES.md), and [acceptance evidence](../docs/acceptance/WHMS-00A.md).
