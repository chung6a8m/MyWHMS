# WHMS-05B reports and dashboard acceptance

**CLOSED (LOCAL VERIFIED) — 2026-12-07.** [Source mapping and entry cases](WHMS-05B-ENTRY.md)

The increment provides scoped stock, movement, transaction, purchasing and sales reports, with filter-aware XLSX and a localized browser-print document. The home dashboard shows the authorized warehouses and their current valuation, stock positions, open orders and posted activity. Stock effects remain visible to authorized warehouses. Source details for transfers require both route grants. Source details for other multi-warehouse operations require scope over every affected warehouse.

## Local verification

Exact candidate `e4853082c30ae82293109528b882a7d6b2413c4a` passed locked restore, Release build, TypeScript, the Sergen generated-source check and a qualified publish of 514 files. SQL Server Express LocalDB `15.0.4382.1` passed fresh, populated master-data upgrade, repeat and cleanup. The schema remains at migration 2000.

- The foundation runner recorded 936 passing grouped HTTP, SQL and Chrome checks, including 198 report HTTP/SQL assertions and four report Chrome groups. An independent SQL oracle checked signed availability, movement and compensation, settlement, unknown historical valuation, order currency and dashboard totals. HTTP checks covered View and Export independently, grant revocation, source redaction, and exact text cells in localized XLSX output.
- Chrome `158.0.8127.108` verified the dashboard and report filters, Vietnamese and English number display, drill-down, and scoped printing. Report groups recorded zero console or page errors.
- Independent read-path review found a partial-scope disclosure of source metadata for a multi-warehouse adjustment. The candidate redacts that metadata before search and output. Debug and Release fixtures verified both the original and compensation with one grant and with both grants.
- Foundation Practice, acceptance-provenance regressions, source inventory, and pinned vendor/build isolation checks also passed.

| Receipt | SHA-256 |
|---|---|
| Application DLL | `39B6D244F44D247F32F62C8A8A0EB3C5B2E44FCB6C4B4DD39438C254278E38F8` |
| Publish provenance | `9571860467CD36DD81D1E6070CFD0E6A039D7B665ACE39EA3A82CCEE95FA08BE` |
| Foundation HTTP/Chrome acceptance | `D0F2D61BFE7D37F7F4A4DED98ED2B036980E4C9C905BCAC7442F81BAF44AB947` |
| Local raw archive | `0EED2BC9B974F2ED341ACCC3C0F5283BA9EEFCD819AAB4F84670DD81D9E61FFC` |

All 61 raw manifest entries were rehashed from `%LOCALAPPDATA%/MyWHMS/Evidence/05B-local/WHMS-05B-e485308-raw-evidence.zip`. Hosted CI completion is outside the Owner-approved laptop closeout basis. Full parity remains due in WHMS-06A.
