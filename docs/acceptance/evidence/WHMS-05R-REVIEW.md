# WHMS-05R findings and review evidence

The independent review baseline is `dd1b9a84f9a83145a61de42b29552b1f60d0cfe9`. It matched fetched `origin/main` at branch creation. The WHMS-05C qualified application revision `4785f8ca2d2fb6867b29680bb3688e3b7273b831` differs from the reviewed merge only in documentation. It is the populated 05C migration baseline. [Qualification instructions](../WHMS-05R.md)

| Finding | Severity | Proposed disposition after local qualification |
|---|---|---|
| F05-01 Commercial Return historical integrity | P2 | Fixed in the candidate oracle. Five historical mutations were rejected and the enabled metadata guard rejected the direct deletion. |
| F05-02 Printable return documents | P2 | Fixed in the candidate. Both return types passed localized HTML, current authorization and Chrome PDF checks. |
| F05-03 Attachment content validation | P2 | Remediated after round 1. The candidate isolates PDF parsing and validates XLSX sheet identity. Independent re-review is pending. |
| F05-04 XLSX currency completeness | P3 | Fixed in the candidate. Inventory value headers identify base currency and commercial exports retain recorded order currency. |

The table above records the historical proposed dispositions. Subsequent independent reviews and Owner acceptance supersede those proposals; see the final disposition below and the [Owner-accepted closeout](WHMS-05R-CLOSEOUT.md).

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

The initial integrated run passed at `9d3ec913f13a910f4befaff0f512ab8f0a148a4a`. Raw receipts are in `%LOCALAPPDATA%/MyWHMS/Evidence/05R-local/WHMS-05R-9d3ec91-raw-evidence.zip`. The archive includes both reviewed-baseline reproductions and candidate output with SQL messages and named fingerprints, HTTP and browser receipts, exact migration versions, and cleanup. All 2,015 evidence entries were reread from the finished ZIP and matched against `sha256-manifest.tsv`.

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

The initial evidence update at `41d934c1e6febe7503d983a28f4c5771ee2b37d2` changed four documentation files. That revision is the review-round-1 baseline.

## Independent review round 1

The reviewer supported F05-01, F05-02 and F05-04 and left F05-03 open with two findings. Both findings were addressed in `d6045161451975e23b377a350b53efd7f7584233`. They await independent re-review and Owner acceptance. [Review submission](https://github.com/chung6a8m/MyWHMS/pull/24#pullrequestreview-6225976252)

### F24-PDF-BUDGET (P2)

PdfPig performs the first cross-reference pass and builds the page catalog before `PdfDocument.Open` returns. The reviewed code applied classic cross-reference and page-count checks after that work in the web process. The verified reviewed publish accepted and persisted an 11,306-byte ordinary classic-table PDF when the HTTP fixture specified a lower entry limit. Its original implementation had no setting for that lower limit. The source inspection establishes the work-before-check gap. The local probe exercised ordinary PDFs with lowered thresholds. [Reviewer finding](https://github.com/chung6a8m/MyWHMS/pull/24#discussion_r4829079040) · [Pinned PdfPig open path](https://github.com/UglyToad/PdfPig/blob/v0.1.16/src/UglyToad.PdfPig/Parser/PdfDocumentFactory.cs)

The web process supervises up to two parser processes at a time. Each child verifies its 128 MiB managed GC heap cap before reading any input. The parent applies a five-second deadline to input transfer and validation, kills unfinished children on cancellation or timeout, and waits for exit. The queue has a separate five-second admission wait. The GC cap covers the managed heap and GC bookkeeping. Peak working set is observed separately. No application settings or database connection string enter the child environment. The PDF still needs recognized cross-reference structure and a valid page tree. The child enforces the existing document-shape limits, and the bounded Flate decoder checks expanded data while reading structural streams. An owner-scope read precedes parsing. The transaction takes owner and scope locks afterward and repeats authorization before inserting the unchanged bytes. The preliminary read uses ordinary read-committed SQL without the write path's `HOLDLOCK` hints. [GC hard-limit semantics](https://learn.microsoft.com/en-us/dotnet/core/runtime-config/garbage-collector#heap-hard-limit)

The fixture tightens the configured caps to 12 cross-reference entries, two revisions and two pages. All three rejections returned `InvalidAttachment` and preserved the SQL attachment fingerprint. The next authorized upload used a two-page, two-revision PDF, then downloaded and independently checked its exact bytes. Classic-table and Flate cross-reference-stream controls passed. A separate run exercised the Windows apphost and verified all 102 attachment assertions. No parser processes remained after the integrated run.

| Reduced-budget HTTP case | Parser outcome | Elapsed | Observed child peak working set |
|---|---|---:|---:|
| Classic cross-reference entries | `CrossReferenceEntries` | 250 ms | 49,872,896 bytes |
| Incremental cross-reference sections | `CrossReferenceSections` | 268 ms | 50,442,240 bytes |
| Page tree | `Pages` | 271 ms | 50,118,656 bytes |

### F24-XLSX-IDENTITY (P3)

The verified reviewed validator accepted nine workbooks with missing or invalid sheet attributes or duplicate sheet identity. It tracked only relationship IDs and targets. The candidate requires an Excel-compatible sheet name and an integer ID from 1 to 65,534. It validates decoded names and their case-insensitive uniqueness, numeric ID uniqueness, and the existing relationship and target rules separately. HTTP rejected ten invalid identity fixtures, including integer overflow, and matched the original SQL fingerprint after each rejection. Both single-sheet and distinct two-sheet workbooks completed exact-byte round trips. [Reviewer finding](https://github.com/chung6a8m/MyWHMS/pull/24#discussion_r4829079056) · [Microsoft sheet rules](https://learn.microsoft.com/en-us/openspecs/office_standards/ms-oi29500/ebf12ea5-2bb4-4af5-ab26-563f22d3f895)

### Round-1 rerun and archive

The full integrated local run exited 0 at `d6045161451975e23b377a350b53efd7f7584233`. All 22 checks in `qualification.json` passed. LocalDB migration history still ends at `20261207220000`. The populated 2000 → 2200 path preserved 36 fingerprint groups. The populated 05C → candidate path and historical replay preserved 40 groups. The inventories, browser and Foundation Practice runners verified database and instance cleanup. All 1,039 archived entries were independently reread and matched `sha256-manifest.tsv` in `%LOCALAPPDATA%/MyWHMS/Evidence/05R-review1/WHMS-05R-REVIEW1-d604516-raw-evidence.zip`.

| Round-1 receipt or artifact | SHA-256 |
|---|---|
| `MyWHMS.Web.dll` | `01CF30E5995400E22DFA16085DB89CCE790A5FD7E789B51A283B8B57DF3799F6` |
| `publish-provenance.json` | `543133FB70380F3F18F5D44A03C1E82E4C0636105987508F5839A03805064F35` |
| `qualification.json` | `C80660A5273F8B17ECA8F21A8895ED2C7590C9AA7513CA7602309933F0AEBAF9` |
| `inventory-acceptance.json` | `C8B5898822BC09212DB61E5F6261EA33EE0E9AFEA398B25E176E9D48D9FC8997` |
| `master-data-acceptance.json` | `654866BA390E6E5448C54E06DEC521DA66241ACE28A0D449ADD7A48A6A62464C` |
| Raw ZIP | `7D7418869B8E667D0F681BFE1839CBC137D991B23CDEAFE983F6F8425573DC62` |
| `sha256-manifest.tsv` inside the ZIP | `9F363354928CFFB880558AEB4034013AC1DCD8FD3ADF5CE3C489CFD90A880978` |

The draft PR records the exact comparison from the tested revision to the evidence-only update. Hosted CI is outside the scope of this round.

## Independent review round 2

The reviewer supported F24-PDF-BUDGET and F24-XLSX-IDENTITY in the second static review and raised F24-PDF-ADMISSION (P2). The proposed disposition for the new finding is remediated, pending independent re-review and Owner acceptance. [Review submission](https://github.com/chung6a8m/MyWHMS/pull/24#pullrequestreview-6232196350)

### F24-PDF-ADMISSION (P2)

At reviewed HEAD `ac7685cc43b5a67c24077c0269ca9e517f75e72f`, the upload action received an ambient `BusinessUnitOfWork` that opened a pooled SQL connection and started a transaction before the action ran. The preliminary owner read used that connection. Both the semaphore wait and parser execution took place inside the transaction lifetime. The semaphore bounded the two active workers, accepted waiters without a queue limit, and returned a generic timeout when the wait expired. This was verified by source inspection of the exact reviewed revision. [Reviewer finding](https://github.com/chung6a8m/MyWHMS/pull/24#discussion_r4834233110)

The upload now closes its standalone owner-scope read before PDF admission. Each application instance permits two active workers and two FIFO waiters. A full queue or expiration of the five-second admission deadline returns HTTP 503 with `AttachmentValidationBusy` and `Retry-After: 1`. The worker has its own five-second budget and is reaped before its permit is returned. After validation the upload starts a fresh business transaction, locks and rechecks the owner and qualifying warehouse grants, then inserts the metadata and bytes in that same transaction.

The HTTP regression runs the native endpoint and worker supervisor with the same limiter settings and a test-controlled child barrier. A normal PDF occupies the worker slots. The fixture uses a disposable LocalDB database and a distinct SQL pool capped at two connections. With both workers and both waiting positions occupied, a separate database-backed warehouse request succeeded. SQL Server reported zero open transactions across the fixture host's one to two sessions. The fixture verified both 503 paths, queued and active request cancellation, worker timeout, unchanged attachment metadata and BLOB hashes after busy, aborted and timed-out requests and again after grant denial, and same-session denial after grant revocation during validation. A later authorized upload and download matched the original bytes and SQL metadata. The inherited signed-in matrix also passed the inaccessible-owner and invalid-file precedence checks.

The runtime evidence is limited to controlled local execution with a normal PDF, test deadlines, and a two-connection LocalDB pool. The reviewed baseline finding is a static connection-lifetime observation.

### Round-2 rerun and archive

All 22 integrated local qualification checks passed at `62d7c72c77e6a23a4fbda539bed7ffac7c659dd9`. The candidate publish contains 543 verified files. LocalDB migration history has 27 entries and ends at `20261207220000`. The populated 2000 → 2200 path preserved 36 fingerprint groups. The populated 05C → candidate path and its historical replay preserved 40 groups. The Inventory, HTTP and Foundation runners verified LocalDB cleanup. The process check found zero remaining PDF workers.

The integrated HTTP log contains 17 PDF admission assertions, within 1,244 HTTP/SQL assertion lines. Chrome recorded 151 grouped checks. The local archive stores the static reviewed-source trace, build manifests, raw SQL and browser logs, and the fixture receipts. All 1,000 entries in `%LOCALAPPDATA%/MyWHMS/Evidence/05R-review2/WHMS-05R-REVIEW2-62d7c72-raw-evidence.zip` were independently reread and matched `sha256-manifest.tsv`.

| Round-2 receipt or artifact | SHA-256 |
|---|---|
| `MyWHMS.Web.dll` | `74291C9AF7DF889BB0483126CABA6CD003FCDE97978579120D0CF79189165468` |
| `publish-provenance.json` | `4B44B6EB565F5908B0E8FD975DA036EF4B3880B54CD79700061C85BDBF5E1E01` |
| `qualification.json` | `EDA527FD1C840DC881BA6B049C2F5AA511B096ACADB9E5AB67AFBF67BF40C7D4` |
| `inventory-acceptance.json` | `16ECC824385CF9FB40955745F98C86C7C745A1CD809FE8F0CB42C4A192D18DA1` |
| `master-data-acceptance.json` | `400AA2344BE029C6785BF33749E037A716F39E79DBD5C3220CB1C6758E69556E` |
| Raw ZIP | `87A62402D058423C1E7A1FB8F8688A2E74FC6F97E69CCC0429A27EB87D05D845` |
| `sha256-manifest.tsv` inside the ZIP | `1A53DE88D71C8DF2BB4E2F70FB87226BCE6D17F97FCED6CCBFF2BFABB06C701F` |

The draft PR records the exact comparison from the tested revision to the evidence-only update. Hosted CI is outside the scope of this round.

## Independent review round 3 and Owner closeout

[Round 3](https://github.com/chung6a8m/MyWHMS/pull/24#pullrequestreview-6232577683) accepted F24-PDF-ADMISSION as FIXED and found no new actionable findings. F24-PDF-BUDGET, F24-XLSX-IDENTITY and F05-01–04 are also FIXED within the independent static review scope. The Owner explicitly authorized merge and closeout on reported local qualification and independent static review, excluding hosted CI. [PR #24](https://github.com/chung6a8m/MyWHMS/pull/24) merged at `7f7e37aaf982419d365d805dbff93fefc584141a` from reviewed HEAD `1871735640eeca1c20192d7f1cab4ae9046cb906` with identical Git trees. **CLOSED (LOCAL VERIFIED / OWNER ACCEPTED) — 2026-12-08.** See [closeout receipt](WHMS-05R-CLOSEOUT.md) for the provenance and evidence boundary. Historical round-1/round-2 candidate statuses and receipts above are retained as captured. Raw laptop artifacts were not independently rehashed or replayed; no main runtime or hosted CI PASS is claimed.
