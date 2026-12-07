# WHMS-05R findings and review evidence

The independent review baseline is `dd1b9a84f9a83145a61de42b29552b1f60d0cfe9`. It matched fetched `origin/main` at branch creation. The WHMS-05C qualified application revision `4785f8ca2d2fb6867b29680bb3688e3b7273b831` differs from the reviewed merge only in documentation. It is the populated 05C migration baseline. [Qualification instructions](../WHMS-05R.md)

| Finding | Severity | Proposed disposition pending qualification and review |
|---|---|---|
| F05-01 Commercial Return historical integrity | P2 | Reconcile managed return documents and metadata in both directions, and detect independently injected history drift. |
| F05-02 Printable return documents | P2 | Fill the mapped Purchase Return and Sales Return print gap with a localized warehouse-scoped document. |
| F05-03 Attachment content validation | P2 | Check the structure of all supported formats before storing an upload. |
| F05-04 XLSX currency completeness | P3 | Put base currency in the localized inventory value header and retain recorded commercial currency per order. |

## F05-01 Commercial Return reconciliation

The 05A return oracle starts from return metadata. In `baseline-missing-metadata.log`, the reviewed oracle printed `05A-ORACLE-01 PASS` after metadata for return 57, from receipt 56, was removed in a disposable transaction and all targeted guards were restored. The reverse-direction oracle uses independently registered source receipts and deliveries plus return ledger references, preserving the pre-05A internal fixture boundary. It checks source identity, frozen UOM, cumulative effective quantity and authoritative value, matched operations and exact compensation.

| Focused SQL probe | Observed result |
|---|---|
| Missing return metadata | 51986, managed return history requires a matching inventory document and metadata row |
| Incorrect source identity | 51983, source identity or frozen unit facts disagree |
| Frozen UOM drift | 51983, source identity or frozen unit facts disagree |
| Coordinated quantity and value drift | 51985, cumulative original-value allocation disagrees |
| Incorrect compensation | 51984, posting or compensation disagrees with the original ledger line |
| Attempted metadata deletion with the guard enabled | 51820, commercial return binding is immutable |

Seven named fingerprints matched before and after each focused probe. The forced mutation establishes a verification gap. The enabled guard blocked the direct deletion, so this remediation changes the oracle and leaves the applied migrations intact. Ledger sequence establishes compensation order for posted returns. Cancellation order is covered by enabled lifecycle guards and runtime contracts because cancelled returns have no separate cancellation timestamp.

## F05-02 Printable return documents

The source mapping is the local-only Indotalent pin `10d2fb5782cc1a371040a88f02de265c455dd643`, with `Presentation/ASPNET/FrontEnd/Pages/PurchaseReturns/PurchaseReturnPdf.cshtml[.js]` and `Presentation/ASPNET/FrontEnd/Pages/SalesReturns/SalesReturnPdf.cshtml[.js]`. The mapped pages include return number and date, the linked receipt or delivery, warehouse, items and movements. The 05A entry assigned these prints to 05B, whose report reader implements report and order printing. The scoped View+Export baseline request for a saved return returned HTTP 404.

WHMS-05R adds the return-specific document at the saved dialog and applies View plus Export, current warehouse scope, uncached responses and Razor text encoding. It shows the original recorded posting values with a visible lifecycle state and identifies reversed values as historical. The focused run passed 14 HTTP assertions and 13 Chrome groups, including eight generated PDFs whose extracted text and print layout were checked. Chrome invoked the page's print handler and generated the PDF through its print engine. Physical printing and the interactive OS dialog are NOT_VERIFIED. [05A mapping](../WHMS-05A-ENTRY.md) · [05B print convention](../WHMS-05B-ENTRY.md)

## F05-03 Attachment content validation

The qualified baseline returned HTTP 200 for a 15-byte header-only PDF. SQL found the stored BLOB with SHA-256 `14BCD090BAF31EDBA64E9CBD8CDFC15F943344AA72CB3675AD8E91BFCBCE03AD`. The baseline boundary checks did not establish a document structure. The new validation runs before persistence and keeps the 10 MiB upload limit. Regression fixtures exercise valid PDF, PNG, JPEG, DOCX and XLSX, malformed containers and resource bounds, and durable absence of rejected files. Structural validation establishes format conformance within the supported bounds. Malware detection would require different controls. [05C attachment contract](../WHMS-05C-ENTRY.md)

- PDF validation uses PdfPig 0.1.16 in strict mode for cross-references and the page tree. It accepts unencrypted PDF with classic tables or supported structural streams, with limits on structural expansion and page, entry and revision counts. The validator does not interpret every page's drawing instructions. [PdfPig 0.1.16, Apache-2.0](https://www.nuget.org/packages/PdfPig/0.1.16)
- Static PNG and JPEG validation checks the input structure and uses a format-specific decoder that rejects warnings. The limits are 16,384 pixels per dimension and 20 million pixels total. PNG decoder metadata is limited to 64 cached chunks and 1 MiB per chunk. JPEG validation accepts baseline, extended sequential and progressive frames. [Magick.NET-Q8-AnyCPU 15.1.1, Apache-2.0](https://www.nuget.org/packages/Magick.NET-Q8-AnyCPU/15.1.1)
- Office validation verifies ZIP lengths and CRC, XML and OPC relationship integrity, and the required Word or Excel main part. It rejects macros, ActiveX, embedded packages and external data relationships. Ordinary HTTP, HTTPS and mailto hyperlinks are accepted as references. It caps expanded ZIP data at 64 MiB, entries at 2,048, and relationships at 8,192. [Office attachment contract](../WHMS-05C-ENTRY.md)

## F05-04 XLSX currency

The new XML assertion failed against the qualified baseline on `vi-VN Stock XLSX uses the SQL base currency in its localized value header`. The query returned base currency for the report and print response. The XLSX endpoint passed only the table columns and values to Serenity's exporter, leaving that context outside the workbook. The localized inventory value header now includes the base currency in Stock, Movements and Transactions, including an empty scoped export. Commercial exports retain the recorded per-order currency column. The focused run passed 282 report assertions, including actual XLSX XML checks in both cultures for text cell types, exact large decimals, known zero and unknown values, scope and active filters, and formula absence. To model historical orders in another currency, the read-only HTTP probe temporarily changes the company currency in a disposable database with the stock currency foreign key relaxed, then restores the setting and revalidates the foreign key. [05B export contract](../WHMS-05B-ENTRY.md)

## Raw local evidence

Baseline evidence and qualification receipts use `%LOCALAPPDATA%/MyWHMS/Evidence/05R-local`. Final candidate SHA, application and provenance hashes, test totals, manifest and cleanup receipts are pending integrated qualification.
