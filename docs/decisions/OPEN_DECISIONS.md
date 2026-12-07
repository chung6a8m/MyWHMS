# Open decisions and qualification gates

Not approved by implication. Resolve before the dependent implementation; use a dated ADR with options, evidence, consequences and owner approval for materially different business policies.

| ID | Question / recommended starting point | Due |
|---|---|---|
| Q-01 | Owner-approved local-only pinned Serenity Docs reference on 2026-12-07. Public redistribution remains blocked. See the [vendor runbook](../../scripts/vendor/README.md#serenity-docs-local-only-reference). | 00A |
| Q-02 | Exact NuGet template availability; no silent downgrade; verify template options/output and SDK/Node compatibility | 00B |
| Q-03 | WHMS-02A qualifies SQL Server 2019 at compatibility level 150, exact `decimal(19,6)` quantities and transaction-owned locks on the laptop. Application migration and race receipts are part of the [02A acceptance](../acceptance/WHMS-02A.md). Production deployment qualification remains due in WHMS-06B. | 00B/02A |
| Q-04 | [Owner approved](OWNER_DECISIONS.md#whms-02b-negative-stock-and-reservation-approved-2026-12-07) default deny, warehouse/product precedence and negative-adjustment eligibility with reservation protection. Keep signed availability. | 02B |
| Q-05 | [Owner approved](OWNER_DECISIONS.md#whms-02b-negative-stock-and-reservation-approved-2026-12-07) all-or-nothing reservation at confirmation, consumption by origin line and release of the unfulfilled remainder. | 02B |
| Q-06 | [Owner approved](OWNER_DECISIONS.md#whms-02c-valuation-dates-and-precision-approved-2026-12-07) warehouse average basis, oldest-first deficit settlement and original-cost returns. Apply the transfer and reversal gates separately in their dependent increments. | 02C |
| Q-07 | [Owner approved](OWNER_DECISIONS.md#whms-02c-valuation-dates-and-precision-approved-2026-12-07) trusted current business date, serialized valuation, and locking the company time zone after history. | 02C |
| Q-08 | [Owner approved](OWNER_DECISIONS.md#whms-02c-valuation-dates-and-precision-approved-2026-12-07) valuation amounts and rounding and the tax-exclusive PO/SO rule. PO/SO workflow evidence remains due in 03A/03B. | 02C, 03A/03B |
| Q-09 | Direct versus two-stage transfer, in-transit quantity/value, permissions and partial receipt | 04A |
| Q-10 | [Owner approved](OWNER_DECISIONS.md#whms-02d-shared-reversal-approved-2026-12-07) single whole-operation compensation, dependency order, latest-effective valuation, deficit and delivery-reservation safeguards for 02D. Workflow-specific dependency and count freeze decisions remain due before their own implementation. | 02D shared contract, then 03A–05A as applicable, especially 04C |
| Q-11 | Production RPO/RTO, retention, actual host resources, reverse proxy and operational security | 06B |
| Q-12 | **APPROVED — B, Cumulative Line Allocation (2026-12-07).** No short-close true-up; newest-effective-first receipt reversal for each PO line with all Q-10 guards retained. See [Owner decision](OWNER_DECISIONS.md#whms-03a-purchase-receipt-allocation-approved-2026-12-07), [decision record](Q-12-PURCHASE-RECEIPT-ROUNDING.md) and [03A entry acceptance](../acceptance/WHMS-03A-ENTRY.md). Policy resolved; runtime implementation and acceptance NOT_VERIFIED. | 03A |

See the [parity register](../porting/FEATURE_PARITY_MATRIX.md#decision-boundaries-from-the-source) for evidence supporting the WHMS-01A disposition. Remaining decisions require owner approval before their dependent features.
