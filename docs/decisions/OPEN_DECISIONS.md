# Open decisions and qualification gates

Not approved by implication. Resolve before the dependent implementation; use a dated ADR with options, evidence, consequences and owner approval for materially different business policies.

| ID | Question / recommended starting point | Due |
|---|---|---|
| Q-01 | Owner-approved local-only pinned Serenity Docs reference on 2026-12-07. Public redistribution remains blocked. See the [vendor runbook](../../scripts/vendor/README.md#serenity-docs-local-only-reference). | 00A |
| Q-02 | Exact NuGet template availability; no silent downgrade; verify template options/output and SDK/Node compatibility | 00B |
| Q-03 | WHMS-02A qualifies SQL Server 2019 at compatibility level 150, exact `decimal(19,6)` quantities and transaction-owned locks on the laptop. Application migration and race receipts are part of the [02A acceptance](../acceptance/WHMS-02A.md). Production deployment qualification remains due in WHMS-06B. | 00B/02A |
| Q-04 | Negative stock precedence (default deny; warehouse/product override), authorization and protected reservations; zero/negative available semantics | 02B |
| Q-05 | Insufficient stock on Confirm: reject, partial allocation/backorder, or deferred fulfillment; reallocation and cancellation | 02B |
| Q-06 | Negative provisional cost source, deficit settlement order, partial cover, transfer/return/reversal cost treatment | 02C |
| Q-07 | Backdated posting, business date closure, valuation ordering and correction rules; recommend prohibit retroactive valuation without explicit policy | 02C |
| Q-08 | WHMS-01A mapped the source tax calculation and identified the missing decimal contract. WHMS-01B can store rates, factors and display settings independently. Owner decision on tax basis, rounding and valuation bounds remains due before the first dependent calculation. | 02C before valuation, 03A/03B before document totals |
| Q-09 | Direct versus two-stage transfer, in-transit quantity/value, permissions and partial receipt | 04A |
| Q-10 | WHMS-01A mapped source statuses and the approved target lifecycle. Owner decisions on per-document dependency/reversal order and stock count freeze/concurrency remain due before their implementation. | 02D and each dependent workflow, especially 04C |
| Q-11 | Production RPO/RTO, retention, actual host resources, reverse proxy and operational security | 06B |

See the [parity register](../porting/FEATURE_PARITY_MATRIX.md#decision-boundaries-from-the-source) for evidence supporting the WHMS-01A disposition. Remaining decisions require owner approval before their dependent features.
