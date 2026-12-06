# Roadmap

WHMS-00A remains BLOCKED on draft PR #1. The Serenity source snapshot is imported. Serenity Docs and Indotalent WHMS are awaiting redistribution clearance. All subsequent increments are PLANNED. Owner decisions were approved 2026-12-06. See [increment contracts](INCREMENTS.md).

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

Resolve both redistribution blockers on draft PR #1. Keep G-VENDOR blocked until the gate requirements are met. 00B may be prepared independently under its existing dependency and exception rules. See [WHMS-00A evidence](../acceptance/WHMS-00A.md).
