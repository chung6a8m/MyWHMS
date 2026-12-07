# WHMS-05R findings and review evidence

The independent review baseline is `dd1b9a84f9a83145a61de42b29552b1f60d0cfe9`. It matched fetched `origin/main` at branch creation. The WHMS-05C qualified application revision `4785f8ca2d2fb6867b29680bb3688e3b7273b831` differs from the reviewed merge only in documentation. It is the populated 05C migration baseline. [Qualification instructions](../WHMS-05R.md)

| Finding | Severity | Proposed disposition after local qualification |
|---|---|---|
| F05-01 Commercial Return historical integrity | P2 | Fixed in the candidate oracle. Five historical mutations were rejected and the enabled metadata guard rejected the direct deletion. |
| F05-02 Printable return documents | P2 | Fixed in the candidate. Both return types passed localized HTML, current authorization and Chrome PDF checks. |
| F05-03 Attachment content validation | P2 | Fixed in the candidate. All five supported formats passed exact-byte round trips and malformed inputs left storage unchanged. |
| F05-04 XLSX currency completeness | P3 | Fixed in the candidate. Inventory value headers identify base currency and commercial exports retain recorded order currency. |

All dispositions are proposed for independent review. Owner acceptance is pending.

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

Seven named fingerprints matched before and after each focused probe. The integrated runner repeated all six probes and matched the full historical fingerprint set across rollback. The forced mutation establishes a verification gap. The enabled guard blocked the direct deletion, so this remediation changes the oracle and leaves the applied migrations intact. Ledger sequence establishes compensation order for posted returns. Cancellation order is covered by enabled lifecycle guards and runtime contracts because cancelled returns have no separate cancellation timestamp.

## F05-02 Printable return documents

The source mapping is the local-only Indotalent pin `10d2fb5782cc1a371040a88f02de265c455dd643`, with `Presentation/ASPNET/FrontEnd/Pages/PurchaseReturns/PurchaseReturnPdf.cshtml[.js]` and `Presentation/ASPNET/FrontEnd/Pages/SalesReturns/SalesReturnPdf.cshtml[.js]`. The mapped pages include return number and date, the linked receipt or delivery, warehouse, items and movements. The 05A entry assigned these prints to 05B, whose report reader implements report and order printing. The scoped View+Export baseline request for a saved return returned HTTP 404.

WHMS-05R adds the return-specific document at the saved dialog and applies View plus Export, current warehouse scope, uncached responses and Razor text encoding. It shows the original recorded posting values with a visible lifecycle state and identifies reversed values as historical. The final candidate passed 14 return-print HTTP assertions and 13 return-print Chrome groups. These include draft, posted and reversed return pages for both types and languages and direct anonymous denial. Chrome invoked the print handler and wrote eight PDF files through its print engine. Independent extraction checked the saved identifiers, quantities, amounts, localized status and dates, and page bounds. Physical printing and the interactive OS dialog are NOT_VERIFIED. [05A mapping](../WHMS-05A-ENTRY.md) · [05B print convention](../WHMS-05B-ENTRY.md)

## F05-03 Attachment content validation

The qualified baseline returned HTTP 200 for a 15-byte header-only PDF. SQL found the stored BLOB with SHA-256 `14BCD090BAF31EDBA64E9CBD8CDFC15F943344AA72CB3675AD8E91BFCBCE03AD`. A separate invocation of the verified baseline validator also accepted a PNG with a bad CRC, a marker-only JPEG and DOCX/XLSX packages with malformed XML. Those four additional probes exercised content validation directly. The baseline boundary checks did not establish a document structure.

The new validation runs before persistence and keeps the 10 MiB upload limit. The final candidate passed 70 new HTTP/SQL assertions, including 21 separate rejected inputs and exact-byte round trips for every supported format. The suite exercised all eight owner categories, with separate cases for multi-warehouse adjustment and scrap, and verified transfer and adjustment revocation. Chrome opened the scoped attachment page from each of the nine saved dialogs. Structural validation establishes format conformance within the supported bounds. Malware detection would require different controls. [05C attachment contract](../WHMS-05C-ENTRY.md)

- PDF validation uses PdfPig 0.1.16 in strict mode for cross-references and the page tree. It accepts unencrypted PDF with classic tables or supported structural streams, with limits on structural expansion and page, entry and revision counts. The validator does not interpret every page's drawing instructions. [PdfPig 0.1.16, Apache-2.0](https://www.nuget.org/packages/PdfPig/0.1.16)
- Static PNG and JPEG validation checks the input structure and uses a format-specific decoder that rejects warnings. The limits are 16,384 pixels per dimension and 20 million pixels total. PNG decoder metadata is limited to 64 cached chunks and 1 MiB per chunk. JPEG validation accepts baseline, extended sequential and progressive frames. [Magick.NET-Q8-AnyCPU 15.1.1, Apache-2.0](https://www.nuget.org/packages/Magick.NET-Q8-AnyCPU/15.1.1)
- Office validation verifies ZIP lengths and CRC, XML and OPC relationship integrity, and the required Word or Excel main part. It rejects macros, ActiveX, embedded packages and external data relationships. Ordinary HTTP, HTTPS and mailto hyperlinks are accepted as references. It caps expanded ZIP data at 64 MiB, entries at 2,048, and relationships at 8,192. [Office attachment contract](../WHMS-05C-ENTRY.md)

## F05-04 XLSX currency

The new XML assertion failed against the qualified baseline on `vi-VN Stock XLSX uses the SQL base currency in its localized value header`. The query returned base currency for the report and print response. The XLSX endpoint passed only the table columns and values to Serenity's exporter, leaving that context outside the workbook. The localized inventory value header now includes the base currency in Stock, Movements and Transactions, including an empty scoped export. Commercial exports retain the recorded per-order currency column. The final candidate passed 288 report HTTP/SQL assertions including actual XLSX XML checks in both cultures for text cell types, exact large decimals, known zero and unknown values, scope and active filters, and formula absence. The date-filter test reads actual posting business dates from SQL. To model historical orders in another currency, the read-only HTTP probe temporarily changes the company currency in a disposable database with the stock currency foreign key relaxed, then restores the setting and revalidates the foreign key. [05B export contract](../WHMS-05B-ENTRY.md)

## Raw local evidence

The final integrated run passed at `9d3ec913f13a910f4befaff0f512ab8f0a148a4a`. Raw receipts are in `%LOCALAPPDATA%/MyWHMS/Evidence/05R-local/WHMS-05R-9d3ec91-raw-evidence.zip`. The archive includes both reviewed-baseline reproductions and candidate output with SQL messages and named fingerprints, HTTP and browser receipts, exact migration versions, and cleanup. All 2,015 evidence entries were reread from the finished ZIP and matched against `sha256-manifest.tsv`.

| Receipt or artifact | SHA-256 |
|---|---|
| `MyWHMS.Web.dll` | `CB24EA1EE6A18E9502ACA0666927623D7022122ABB59A59A21449AD2BC7E3512` |
| `publish-provenance.json` | `8C299B717F81ED46709DB4C401698CC38C42B755ADE94255B27F4D94E452DD97` |
| `qualification.json` | `7A67CC4181E037783B2AE8461B2F59FA54BA34796C231C54A36A434E722C0EC0` |
| `inventory-acceptance.json` | `0D328BEB9CE1767D30F53FC0D6E2BAD2F8B9210B9F4F8613A58C55F55C27F0EB` |
| `master-data-acceptance.json` | `CC5E5C88FA9BF51B8E1B2936960FB91F1C773023924266D8029FCC3AB05CE3CC` |
| `foundation-practice.json` | `54F7A22CD0A5945A2FDC9F59EAA8DC236F972A690DBD72F830F89C760CA7C708` |
| `acceptance-counts.json` | `557DCFFC25FA885B6621E7181061C1A4C2DF73F3F5D5F80457C1C9957562F688` |
| `pdf-verification.json` | `75FE965F610717575946207D03E8CD0AF6B2A2C474073F754B058BB5BAEF70E0` |
| Raw ZIP | `2A0211F13C22B71244222DAE84E3802C7A8E0D8D5B3BAB66E5554FF33E272EF4` |
| `sha256-manifest.tsv` inside the ZIP | `33E00E725DA16F50F9359EAA43529B01D0266339B590B8617BFE68F403373281` |

The retained predecessor run at `cab9b8ddf104202986e9e27733c4d35235eee15c` passed Inventory Core but failed the HTTP/Chrome stage at a purchase receipt retry after an injected HTTP 503. The test was synchronized with native dialog dismissal and given an awaited response-and-actions sequence. The same exact request and replay assertions passed for purchasing and sales before the integrated rerun. The earlier `e231f90` run was superseded by a browser-fixture permission adjustment and rejected by the provenance check. Its logs are retained separately from the final run.

The evidence update after the tested revision changes four documentation files: `docs/acceptance/WHMS-05R.md`, `docs/acceptance/evidence/WHMS-05R-REVIEW.md`, `docs/acceptance/ACCEPTANCE_MATRIX.md` and `docs/roadmap/ROADMAP.md`. The draft PR records the tested revision, final PR head and exact comparison.
