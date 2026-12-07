# Roadmap

WHMS-00A and WHMS-00B were merged in [PR #1](https://github.com/chung6a8m/MyWHMS/pull/1) and [PR #2](https://github.com/chung6a8m/MyWHMS/pull/2). Serenity is the public snapshot. Serenity Docs and Indotalent WHMS use Owner-approved local-only checkouts. WHMS-00C was merged in [PR #3](https://github.com/chung6a8m/MyWHMS/pull/3) at `e1cff3527896942b06347a5fb3f6cfd848c056c6` (reviewed PR HEAD `7b72b1b`). Main CI trigger follow-up [PR #4](https://github.com/chung6a8m/MyWHMS/pull/4) was merged at `e167784e782948ee49aaa2e533c777655d5f03a8`. **WHMS-00C: CLOSED (2026-12-07)**, owner accepted after independent main CI 4/4 and raw evidence verification. See the [main closeout receipt](../acceptance/evidence/WHMS-00C-MAIN.md). WHMS-01A source mapping is closed on the Owner-approved local evidence. See the [mapping receipt](../acceptance/WHMS-01A.md). See the [increment contracts](INCREMENTS.md) and [WHMS-00C foundation evidence](../acceptance/WHMS-00C.md).

| Increment | Outcome | Depends |
|---|---|---|
| WHMS-00A | Vendor snapshots, legal/provenance gate and integrity | Docs baseline |
| WHMS-00B | Exact Serene bootstrap, root slnx, dev SQL, CI smoke | 00A or explicit approved partial vendor exception |
| WHMS-00C | Foundation skills validated against generated app — **CLOSED** | 00B |
| WHMS-01A | Full source inventory, rule mapping and decision boundaries — **CLOSED (LOCAL VERIFIED)** | 00A–C |
| WHMS-01B | Master data, UOM/settings/numbering/localization — **CLOSED (LOCAL VERIFIED)** | 01A |
| WHMS-01C | Warehouse scope and security matrix — **CLOSED (LOCAL VERIFIED)** | 01B |
| WHMS-01R | Transaction-bound scope and UOM, native security regressions, exact decimal UX, historical master-data gates — **CLOSED (LOCAL VERIFIED / OWNER ACCEPTED)** | 01A–C |
| WHMS-02A | Immutable quantity ledger, transactional balance, concurrency and historical master-data protection — **CLOSED (LOCAL VERIFIED)** | 01R |
| WHMS-02B | Reservation and configurable negative quantity policy — **CLOSED (LOCAL VERIFIED)** | 02A |
| WHMS-02C | Warehouse moving average and deficit cost settlement — **CLOSED (LOCAL VERIFIED)** | 02B |
| WHMS-02D | Posting lifecycle, correction, reversal and recovery — **CLOSED (LOCAL VERIFIED)** | 02C |
| WHMS-02R | Posting identity, exact command replay, historical integrity and dependency authorization — **CLOSED (LOCAL VERIFIED / OWNER ACCEPTED)** | 02D |
| WHMS-03A | Purchase Order -> Goods Receive — **PLANNED; Q-12 APPROVED, entry design required** | 02R (closed) and [03A entry acceptance](../acceptance/WHMS-03A-ENTRY.md) |
| WHMS-03B | Sales Order -> Delivery | 03A |
| WHMS-04A | Transfer | 03B |
| WHMS-04B | Adjustment + Scrapping | 04A |
| WHMS-04C | Stock Count | 04B |
| WHMS-05A | Sales/Purchase Returns | 04C |
| WHMS-05B | Reports + dashboard | 05A |
| WHMS-05C | Attachments, remaining baseline utilities | 05B |
| WHMS-06A | Full parity and cross-module assurance | 05C |
| WHMS-06B | Linux production readiness and restore drill | 06A |

WHMS-01R was merged in [PR #8](https://github.com/chung6a8m/MyWHMS/pull/8) and closed on 2026-12-07 on the Owner-approved local verification and independent static review basis. The tested HEAD `91cddea` and merge commit `59194b1` have identical Git trees. See the [closeout receipt](../acceptance/evidence/WHMS-01R-CLOSEOUT.md) and [acceptance record](../acceptance/WHMS-01R.md). Hosted CI is outside this closeout basis and no main CI PASS is claimed.

WHMS-02A through WHMS-02D closed on Owner-authorized laptop evidence. WHMS-02R was merged in [PR #13](https://github.com/chung6a8m/MyWHMS/pull/13) at `5d5f93d85acde78ff4b111c149cdc321e544addd` and **CLOSED (LOCAL VERIFIED / OWNER ACCEPTED)** on 2026-12-07. All four original findings and F13-01 were accepted as fixed in independent review round 2. The reviewed HEAD `cfd4fac80c63aafc930bf64a0f6a1bf448289436` has the same Git tree as the merge commit; the tested revision `849860f4602958d8c486ca19fc401db8cd1ff901` differs only in three documentation files. Hosted CI and main runtime are outside this closeout basis. [Owner-accepted closeout](../acceptance/evidence/WHMS-02R-CLOSEOUT.md) · [Inventory hardening](../acceptance/WHMS-02R.md)

WHMS-03A is next. The Owner [approved Q-12 B](../decisions/Q-12-PURCHASE-RECEIPT-ROUNDING.md) on 2026-12-07, including no short-close true-up and reverse-posting-order PO-line receipt reversal with Q-10 guards. The Q-12 policy gate is resolved. Complete the [entry design and acceptance checklist](../acceptance/WHMS-03A-ENTRY.md), including applicable workflow-specific decisions, before implementation. The [purchase receipt entry contract](../domain/PURCHASE_RECEIPT_ENTRY.md) requires authoritative acquisition amounts, frozen UOM and atomic PO fulfillment/posting; none is accepted as implemented by closing 02R.

See the [WHMS-00A vendor evidence](../acceptance/WHMS-00A.md) and [WHMS-00B application foundation evidence](../acceptance/WHMS-00B.md) for the earlier qualification records.
