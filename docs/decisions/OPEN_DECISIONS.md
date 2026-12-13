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
| Q-08 | [Owner approved](OWNER_DECISIONS.md#whms-02c-valuation-dates-and-precision-approved-2026-12-07) valuation amounts and rounding and the tax-exclusive PO/SO rule. Workflow evidence is recorded for [03A](../acceptance/WHMS-03A.md) and [03B](../acceptance/WHMS-03B.md). | 02C, 03A/03B |
| Q-09 | [Owner approved](OWNER_DECISIONS.md#whms-04a-transfer-approved-2026-12-07) two-stage dispatch and full receipt, exact in-transit quantity/value, both-warehouse scopes and destination deficit rejection. | 04A |
| Q-10 | [Owner approved](OWNER_DECISIONS.md#whms-02d-shared-reversal-approved-2026-12-07) whole-operation compensation, dependency order, latest-effective valuation, deficit and delivery-reservation safeguards, plus [receipt-before-dispatch reversal](OWNER_DECISIONS.md#whms-04a-transfer-approved-2026-12-07), [stock-count snapshot, stale posting, valuation and audit rules](OWNER_DECISIONS.md#whms-04c-stock-count-approved-2026-12-07) and [commercial return dependencies](OWNER_DECISIONS.md#whms-05a-commercial-returns-approved-2026-12-07). | 02D shared contract, 03A–05A workflow extensions |
| Q-11 | **APPROVED (12/12), 2026-12-08** — [production readiness ADR](Q-11-PRODUCTION-READINESS.md). Environment inputs ENV-01–05 (host/edition, DNS, offsite provider/key custody, alerts/mail, workload/replacement access) remain due before dependent qualification. No G-DEPLOY PASS or production activation implied. | 06B.1–5 |
| Q-12 | **APPROVED — B, Cumulative Line Allocation (2026-12-07).** No short-close true-up. Reverse receipts newest-effective-first for each PO line with all Q-10 guards retained. [Owner decision](OWNER_DECISIONS.md#whms-03a-purchase-receipt-allocation-approved-2026-12-07) · [Decision record](Q-12-PURCHASE-RECEIPT-ROUNDING.md) · [03A LOCAL VERIFIED](../acceptance/WHMS-03A.md) | 03A |

See the [parity register](../porting/FEATURE_PARITY_MATRIX.md#decision-boundaries-from-the-source) for evidence supporting the WHMS-01A disposition. Remaining decisions require owner approval before their dependent features.

## DEV-02 decision boundary — 2026-12-09

[OWN-WHMS-DEV02-01](DEV-02-SINGLE-TOOLCHAIN.md) is **APPROVED**: one current exact .NET 10 toolchain for preproduction builds, including selected historical-source rebuilds with explicit provenance. Historical per-source SDK/runtime preservation is no longer an open requirement for DEV-02. The cache-format and trial recovery transition is CLOSED (LOCAL VERIFIED / PR CI VERIFIED / OWNER ACCEPTED) through PR #32. [DEV-02B closeout](../acceptance/evidence/WHMS-DEV-02B-CLOSEOUT.md) Production deployment/recovery compatibility remains subject to Q-11 and the actual WHMS-06B qualification set.

## PostgreSQL decision and qualification boundary — 2026-12-13

[OWN-WHMS-PG-01](PG-01-POSTGRESQL-CI-FIRST.md) is **APPROVED** for CI-first PostgreSQL implementation on `v2`, including the PG-00–PG-06 roadmap and continued SQL Server support. The choice to start this workstream, use a fresh PostgreSQL stream and deliver purchasing after transaction/core work is resolved; do not request the same approval again. [Contract](../engineering/WHMS-PG.md) · [Roadmap](../roadmap/WHMS-PG-ROADMAP.md).

PG-00 documentation/static review is LOCAL_VERIFIED. The [foundation evidence](../acceptance/evidence/WHMS-PG-01-IMPLEMENTATION.md) records PG-01 IMPLEMENTED_CANDIDATE / LOCAL_VERIFIED / CI_VERIFIED with 96/96 local and hosted assertions and five successful jobs; independent Task 4 documentation review is Approved; whole-branch review remains PENDING. Owner implementation acceptance is NOT_RECORDED and business equivalence remains a later qualification obligation. PG-02–PG-06 remain PLANNED. Production-provider selection or changes to Q-11, SQL Server-to-PostgreSQL data conversion, changed business policies and merging into `main` require separate explicit decisions/authorization when proposed. Existing ENV-01–05 production inputs remain open; no PostgreSQL foundation result changes G-DEPLOY.

**PG02-STRING-01 — catalog-name equality:** a nonblocking preference question was raised for PG-02; no answer or policy selection is recorded. Case, accent, Unicode normalization and trimming behavior for catalog uniqueness must not be inferred from foundation username/permission rules or the local CI collation. Resolve the dependent equality contract before implementation; the authorized roadmap itself is not awaiting reapproval.
