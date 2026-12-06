# Open decisions and qualification gates

Not approved by implication. Resolve before the dependent implementation; use a dated ADR with options, evidence, consequences and owner approval for materially different business policies.

| ID | Question / recommended starting point | Due |
|---|---|---|
| Q-01 | Owner-approved local-only pinned Serenity Docs reference on 2026-12-07. Public redistribution remains blocked. See the [vendor runbook](../../scripts/vendor/README.md#serenity-docs-local-only-reference). | 00A |
| Q-02 | Exact NuGet template availability; no silent downgrade; verify template options/output and SDK/Node compatibility | 00B |
| Q-03 | Minimum SQL Server version, migration compatibility, numeric limits and lock strategy | 00B/02A |
| Q-04 | Negative stock precedence (default deny; warehouse/product override), authorization and protected reservations; zero/negative available semantics | 02B |
| Q-05 | Insufficient stock on Confirm: reject, partial allocation/backorder, or deferred fulfillment; reallocation and cancellation | 02B |
| Q-06 | Negative provisional cost source, deficit settlement order, partial cover, transfer/return/reversal cost treatment | 02C |
| Q-07 | Backdated posting, business date closure, valuation ordering and correction rules; recommend prohibit retroactive valuation without explicit policy | 02C |
| Q-08 | Tax-inclusive/exclusive calculations, rounding and precision bounds, JavaScript decimal transport | 01A/02C |
| Q-09 | Direct versus two-stage transfer, in-transit quantity/value, permissions and partial receipt | 04A |
| Q-10 | Source workflow/status mapping, stock count freeze/concurrency, document dependency/reversal rules | 01A and relevant increment |
| Q-11 | Production RPO/RTO, retention, actual host resources, reverse proxy and operational security | 06B |

No implementation evidence exists at documentation baseline. Open decisions are not acceptance passes.
