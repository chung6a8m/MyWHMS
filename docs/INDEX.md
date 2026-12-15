# Documentation index

- [Charter](PROJECT_CHARTER.md)
- [Owner decisions](decisions/OWNER_DECISIONS.md), [open decisions](decisions/OPEN_DECISIONS.md)
- [Application](architecture/APPLICATION_ARCHITECTURE.md), [database](architecture/DATABASE_ARCHITECTURE.md), [security](architecture/SECURITY_ARCHITECTURE.md), [deployment](architecture/DEPLOYMENT_ARCHITECTURE.md)
- [Domain overview](domain/DOMAIN_OVERVIEW.md), [ledger](domain/STOCK_LEDGER.md), [reservation](domain/STOCK_RESERVATION.md), [negative stock](domain/NEGATIVE_STOCK.md), [costing](domain/INVENTORY_COSTING.md), [lifecycle](domain/DOCUMENT_LIFECYCLE.md), [UOM and localization](domain/UOM_CURRENCY_LOCALIZATION.md)
- [Porting strategy](porting/PORTING_STRATEGY.md), [feature parity matrix](porting/FEATURE_PARITY_MATRIX.md)
- [Serenity conventions](engineering/SERENITY_CONVENTIONS.md), [vendor policy](engineering/VENDOR_POLICY.md), [skills policy](engineering/CODEX_SKILLS_POLICY.md), [workflow](engineering/DEVELOPMENT_WORKFLOW.md), [testing/CI](engineering/TESTING_CI_POLICY.md), [impact-based incremental requalification](engineering/INCREMENTAL_REQUALIFICATION.md)
- [Roadmap](roadmap/ROADMAP.md), [increment contracts](roadmap/INCREMENTS.md)
- [Acceptance gates](acceptance/ACCEPTANCE_GATES.md), [matrix](acceptance/ACCEPTANCE_MATRIX.md), [golden scenario](acceptance/GOLDEN_BUSINESS_SCENARIO.md)
- [WHMS-00C foundation skill evidence](acceptance/WHMS-00C.md)
- [WHMS-01A source mapping evidence](acceptance/WHMS-01A.md)
- [WHMS-01B master data evidence](acceptance/WHMS-01B.md)
- [WHMS-01C warehouse security evidence](acceptance/WHMS-01C.md)
- [WHMS-01R foundation hardening evidence](acceptance/WHMS-01R.md) and [Owner-accepted closeout](acceptance/evidence/WHMS-01R-CLOSEOUT.md)
- [WHMS-02A quantity ledger evidence](acceptance/WHMS-02A.md)
- [WHMS-02B reservations and negative stock evidence](acceptance/WHMS-02B.md)
- [WHMS-02C valuation evidence](acceptance/WHMS-02C.md)
- [WHMS-02D posting lifecycle evidence](acceptance/WHMS-02D.md)
- [WHMS-02R inventory hardening evidence](acceptance/WHMS-02R.md) and [Owner-accepted closeout](acceptance/evidence/WHMS-02R-CLOSEOUT.md)
- [WHMS-03A local acceptance](acceptance/WHMS-03A.md), [source mapping and design](acceptance/WHMS-03A-DESIGN.md), [entry cases](acceptance/WHMS-03A-ENTRY.md), [purchase receipt contract](domain/PURCHASE_RECEIPT_ENTRY.md) and [Q-12 decision](decisions/Q-12-PURCHASE-RECEIPT-ROUNDING.md)
- [WHMS-03B local acceptance](acceptance/WHMS-03B.md) and [source mapping and design](acceptance/WHMS-03B-DESIGN.md)
- [WHMS-03R acceptance and evidence](acceptance/WHMS-03R.md), [finding dispositions](acceptance/WHMS-03R-DESIGN.md), [committed remediation receipts](acceptance/evidence/WHMS-03R-REVIEW-1.json) and [Owner-accepted closeout](acceptance/evidence/WHMS-03R-CLOSEOUT.md)
- [WHMS-04A local acceptance](acceptance/WHMS-04A.md) and [source mapping, design and entry cases](acceptance/WHMS-04A-ENTRY.md)
- [WHMS-04B local acceptance](acceptance/WHMS-04B.md) and [source mapping, design and entry cases](acceptance/WHMS-04B-ENTRY.md)
- [WHMS-04C local acceptance](acceptance/WHMS-04C.md) and [source mapping, design and entry cases](acceptance/WHMS-04C-ENTRY.md)
- [WHMS-04R warehouse operations hardening](acceptance/WHMS-04R.md), [initial evidence](acceptance/evidence/WHMS-04R-REVIEW.json), [PR #20 follow-up](acceptance/evidence/WHMS-04R-PR20-REVIEW.json) and [Owner-accepted closeout](acceptance/evidence/WHMS-04R-CLOSEOUT.md)
- [WHMS-05A local verification and closeout](acceptance/WHMS-05A.md) and [returns source mapping, workflow and entry cases](acceptance/WHMS-05A-ENTRY.md)
- [WHMS-05B local verification and closeout](acceptance/WHMS-05B.md) and [reports source mapping and entry cases](acceptance/WHMS-05B-ENTRY.md)
- [WHMS-05C local verification and closeout](acceptance/WHMS-05C.md) and [attachments and Todo source mapping and entry cases](acceptance/WHMS-05C-ENTRY.md)
- [WHMS-05R local qualification](acceptance/WHMS-05R.md), [finding dispositions and evidence](acceptance/evidence/WHMS-05R-REVIEW.md) and [Owner-accepted closeout](acceptance/evidence/WHMS-05R-CLOSEOUT.md)
- [WHMS-06A laptop qualification](acceptance/WHMS-06A.md), [entry cases](acceptance/WHMS-06A-ENTRY.md) [source parity trace](acceptance/WHMS-06A-PARITY.md) and [Owner-accepted closeout](acceptance/evidence/WHMS-06A-CLOSEOUT.md)
- [WHMS-DEV-01 laptop guide](guides/LAPTOP-TRIAL-GUIDE.md), [engineering contract](engineering/WHMS-DEV-01.md) and [G-DEV-TRIAL acceptance](acceptance/WHMS-DEV-01.md)
- [WHMS-UX-01 session contract](engineering/WHMS-UX-01-SESSION.md), [acceptance](acceptance/WHMS-UX-01.md), [operator guide](guides/SESSION-RECOVERY-GUIDE.md) and [Owner-accepted closeout](acceptance/evidence/WHMS-UX-01-CLOSEOUT.md)
- [MW-BE-01 Mobile API v1, trial permissions and verification](engineering/MW-BE-01-MOBILE-API.md)

- [WHMS-MAINT-01 .NET servicing update and regression qualification](acceptance/WHMS-MAINT-01.md) — CLOSED (LOCAL VERIFIED / PR CI VERIFIED / OWNER ACCEPTED); [closeout](acceptance/evidence/WHMS-MAINT-01-CLOSEOUT.md) · [evidence index](acceptance/evidence/WHMS-MAINT-01-EVIDENCE.md)

## WHMS-DEV-02 — local build and incremental requalification

- [Single current .NET 10 toolchain Owner decision](decisions/DEV-02-SINGLE-TOOLCHAIN.md)
- [Engineering contract](engineering/WHMS-DEV-02.md) · [Acceptance cases](acceptance/WHMS-DEV-02.md)
- [DEV-02A/B/C roadmap](roadmap/WHMS-DEV-02-ROADMAP.md) · [Implementation plan](superpowers/plans/2026-12-09-whms-dev-02.md) · [DEV-02A laptop closeout](acceptance/evidence/WHMS-DEV-02A-CLOSEOUT.md) · [DEV-02C implementation entry](engineering/WHMS-DEV-02C-ENTRY.md)

DEV-02A is CLOSED (LOCAL VERIFIED / PR CI VERIFIED / OWNER ACCEPTED). [DEV-02B](acceptance/evidence/WHMS-DEV-02B-CLOSEOUT.md) is CLOSED (LOCAL VERIFIED / PR CI VERIFIED / OWNER ACCEPTED). [DEV-02C](acceptance/evidence/WHMS-DEV-02C-CLOSEOUT.md) is CLOSED (LOCAL VERIFIED / PR CI VERIFIED / OWNER ACCEPTED). WHMS-DEV-02 CLOSED (20/20 cases accepted); G-DEV-EFFICIENCY PASS (LOCAL VERIFIED / OWNER ACCEPTED). G-DEPLOY remains NOT_VERIFIED.

## WHMS-06B — production readiness design

- [Q-11 Owner Decisions (12/12)](decisions/Q-11-PRODUCTION-READINESS.md)
- [Deployment architecture](architecture/DEPLOYMENT_ARCHITECTURE.md) · [Runtime and security contract](engineering/WHMS-06B-RUNTIME.md)
- [Backup, restore, migration and rollback contract](engineering/WHMS-06B-RECOVERY.md)
- [Operations, workload and qualification contract](engineering/WHMS-06B-QUALIFICATION.md)
- [Entry and acceptance cases](acceptance/WHMS-06B-ENTRY.md) · [Detailed roadmap](roadmap/WHMS-06B-ROADMAP.md)
- [Codex implementation guide](engineering/WHMS-06B-IMPLEMENTATION.md)

Design approved; implementation PLANNED; G-DEPLOY NOT_VERIFIED.

## WHMS-DEV-03 — laptop workflow

- [Owner decision](decisions/DEV-03-LAPTOP-WORKFLOW.md) · [Operating guide](engineering/LAPTOP_WORKFLOW.md)
- [03A acceptance and Codex laptop prompt](acceptance/WHMS-DEV-03A.md) · [Implementation plan](superpowers/plans/2026-12-10-whms-dev-03a.md)
- [03B current-business/history contract](engineering/WHMS-DEV-03B.md) · [Acceptance and Codex laptop prompt](acceptance/WHMS-DEV-03B.md) · [Implementation plan](superpowers/plans/2026-12-10-whms-dev-03b.md)
- [03B exact implementation and script evidence](acceptance/evidence/WHMS-DEV-03B-IMPLEMENTATION.md) · [Owner-accepted 03B closeout](acceptance/evidence/WHMS-DEV-03B-LAPTOP.md#owner-accepted-closeout)

DEV-03A is CLOSED (LOCAL VERIFIED / PR CI VERIFIED / MAIN CI VERIFIED / OWNER ACCEPTED) on 2026-12-10. Windows/LocalDB reuse and storage evidence retain their original tested SHA. PR and main CI passed separately. [Owner-accepted closeout](acceptance/evidence/WHMS-DEV-03A-LAPTOP.md#owner-accepted-closeout). DEV-03B is CLOSED (LOCAL VERIFIED / PR CI VERIFIED / MAIN CI VERIFIED / OWNER ACCEPTED) on 2026-12-10, with DEV03-B01–B06 accepted, candidate-only current-business routes and preserved full historical replay. Its native execution, final PR CI and merge/main CI retain separate SHAs.

- [03C laptop Release decision](decisions/DEV-03C-LAPTOP-RELEASE-PROFILE.md) · [Engineering contract](engineering/WHMS-DEV-03C.md) · [Acceptance](acceptance/WHMS-DEV-03C.md) · [Implementation plan](superpowers/plans/2026-12-12-whms-dev-03c.md) · [Laptop evidence](acceptance/evidence/WHMS-DEV-03C-LAPTOP.md)

**DEV-03C: CLOSED (LOCAL VERIFIED / PR CI VERIFIED / MAIN CI VERIFIED / OWNER ACCEPTED) (2026-12-12, UTC+07).** Explicit LaptopWinX64 Release publication, source-specific locked restore, profile-bound cache and v2 evidence, and shared migration-runner removal. The laptop output was 76.67% smaller than the same-source Default output. The laptop record identifies Windows execution, trial and recovery, review and PR CI. DEV03-C01–C09 accepted; main CI PASS 4/4 at `225d2ad2`. [Owner-accepted closeout](acceptance/evidence/WHMS-DEV-03C-LAPTOP.md#owner-accepted-closeout)

## WHMS-PG — PostgreSQL workstream

- [CI-first Owner decision](decisions/PG-01-POSTGRESQL-CI-FIRST.md) · [Engineering contract](engineering/WHMS-PG.md) · [Audited source map](engineering/WHMS-PG-SOURCE-MAP.md)
- [PG-00–PG-06 roadmap](roadmap/WHMS-PG-ROADMAP.md) · [PG-00 contracts/inventory](acceptance/WHMS-PG-00.md) · [PG-01 foundation acceptance](acceptance/WHMS-PG-01.md) · [Foundation implementation plan](superpowers/plans/2026-12-13-whms-pg-foundation.md)
- [Foundation implementation evidence](acceptance/evidence/WHMS-PG-01-IMPLEMENTATION.md) · [Composite receipt](acceptance/evidence/WHMS-PG-01-COMPOSITE.json) · [Portable raw evidence](acceptance/evidence/WHMS-PG-01-RAW-EVIDENCE.tar.gz)
- [PG-03A engineering entry](engineering/WHMS-PG-03A.md) · [Acceptance contract](acceptance/WHMS-PG-03A.md) · [Implementation plan](superpowers/plans/2026-12-15-whms-pg03a-transactions.md)
- [PG-02 engineering specification](engineering/WHMS-PG-02.md) · [Catalog/scope acceptance](acceptance/WHMS-PG-02.md) · [PG-02 impact and fixture evidence boundary](acceptance/evidence/WHMS-PG-02-IMPACT.md)

Approved 2026-12-13 (UTC+07) for implementation on `v2` with continued SQL Server support. PG-00 documentation/static review is LOCAL_VERIFIED. PG-01 is IMPLEMENTED_CANDIDATE / LOCAL_VERIFIED / CI_VERIFIED with 140/140 local and hosted assertions, both SQL Server runtimes 84/84 and five successful hosted jobs and Task 1–3 independent reviews Approved. Task 4 documentation review remains Approved for `93b46ae..779c5fa`; the integrated review is resolved by the Approved scoped FR-I1 fix review at `befccda`. [PG-02](acceptance/evidence/WHMS-PG-02-IMPLEMENTATION.md) is [CLOSED / OWNER_ACCEPTED](acceptance/evidence/WHMS-PG-02-CLOSEOUT.md) (CI_VERIFIED at `40d41f9d`). PG-03A entry IN_PROGRESS / NOT_VERIFIED; PG-03B/C and PG-04–PG-06 remain PLANNED; [PG02-STRING-01 catalog-name equality](decisions/PG02-STRING-01-CATALOG-NAMES.md) is Owner approved and verified within PG-02. See the [browser decision](decisions/PG02-11-B-NATIVE-CONSOLE.md), [Task 8 closeout](acceptance/evidence/WHMS-PG-02-TASK8-CLOSEOUT-20261215.md), [external assertions](acceptance/evidence/WHMS-PG-02-COMPOSITE.json) and [raw evidence](acceptance/evidence/WHMS-PG-02-RAW-EVIDENCE-MANIFEST.json). Purchasing PO-to-receipt is the first business milestone after master data and transaction/core inventory. Owner implementation acceptance of PG-00/01 is NOT_RECORDED; foundation verification does not establish business parity, merge into `main` or production qualification.
