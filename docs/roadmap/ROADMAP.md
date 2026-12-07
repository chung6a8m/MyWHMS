# Roadmap

WHMS-00A and WHMS-00B were merged in [PR #1](https://github.com/chung6a8m/MyWHMS/pull/1) and [PR #2](https://github.com/chung6a8m/MyWHMS/pull/2). Serenity is the public snapshot. Serenity Docs and Indotalent WHMS use Owner-approved local-only checkouts. WHMS-00C was merged in [PR #3](https://github.com/chung6a8m/MyWHMS/pull/3) at `e1cff3527896942b06347a5fb3f6cfd848c056c6` (reviewed PR HEAD `7b72b1b`). Status: **CI_VERIFIED — merged, post-merge main verification pending**. Do not mark it CLOSED or treat WHMS-01A's foundation dependency as closed until the main-run receipts are independently verified. See the [increment contracts](INCREMENTS.md) and [WHMS-00C foundation evidence](../acceptance/WHMS-00C.md).

| Increment | Outcome | Depends |
|---|---|---|
| WHMS-00A | Vendor snapshots, legal/provenance gate and integrity | Docs baseline |
| WHMS-00B | Exact Serene bootstrap, root slnx, dev SQL, CI smoke | 00A or explicit approved partial vendor exception |
| WHMS-00C | Foundation skills validated against generated app | 00B |
| WHMS-01A | Full source inventory, rule mapping, domain decisions | 00A–C |
| WHMS-01B | Master data, UOM/settings/numbering/localization | 01A |
| WHMS-01C | Warehouse scope and security matrix | 01B |
| WHMS-02A | Immutable quantity ledger, transactional balance, concurrency | 01C |
| WHMS-02B | Reservation + configurable negative quantity policy | 02A |
| WHMS-02C | Warehouse moving average + deficit cost settlement | 02B |
| WHMS-02D | Posting lifecycle, correction/reversal/recovery contract | 02C |
| WHMS-03A | Purchase Order -> Goods Receive | 02D |
| WHMS-03B | Sales Order -> Delivery | 03A |
| WHMS-04A | Transfer | 03B |
| WHMS-04B | Adjustment + Scrapping | 04A |
| WHMS-04C | Stock Count | 04B |
| WHMS-05A | Sales/Purchase Returns | 04C |
| WHMS-05B | Reports + dashboard | 05A |
| WHMS-05C | Attachments, remaining baseline utilities | 05B |
| WHMS-06A | Full parity and cross-module assurance | 05C |
| WHMS-06B | Linux production readiness and restore drill | 06A |

See the [WHMS-00A vendor evidence](../acceptance/WHMS-00A.md) and [WHMS-00B application foundation evidence](../acceptance/WHMS-00B.md) for the earlier qualification records.
