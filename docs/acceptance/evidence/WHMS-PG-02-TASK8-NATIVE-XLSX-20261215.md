# PG02 Task 8 — Native XLSX and browser health

2026-12-15 (UTC+07). [Task 8C closeout](WHMS-PG-02-TASK8C-CLOSEOUT-20261215.md) released native workbook implementation. The [native UI contract](../../superpowers/plans/2026-12-14-whms-pg02-browser-native-ui-addendum.md) remains binding.

## Fixed workbook coverage

| Account | Per language | Both languages |
|---|---|---|
| Administrator | 16 real grids with search, Select2 contact parent or full fixed set | 32 toolbar files |
| Ordinary empty / specific / all | Warehouse with zero, one or both SQL rows | 6 toolbar files |
| View without Export | Fresh Warehouse grid without button, bound 400 AccessDenied. Product and Tax still have working buttons | 2 denials and 4 toolbar files |
| Export without View | Fresh Product page without Warehouse navigation, bound 400 AccessDenied | 2 denials |

The four original workbook parents require 42 owned files and four complementary permission negatives in vi-VN and en-US. Each original file binds the actual POST, account, List IDs, language, exact filter and columns, byte count and hash. The C# fixture uses fixed source expectations, typed SQL and the shared ZIP/XML reader. Product, factor and tax are literal exact strings. The two contact filters exclude a real sibling on another parent. Both spellings in all six paired catalogs and literal =1+1 are checked. Separate accounts have native grants verified by SQL. Credentials and cookie values stay out of evidence.

Retain browser-workbook/setup.json, sql.json, workbooks.jsonl, master-grid-excel/browser.json, actual files and failure records under runtime-browser. The final health check reads every post-close event vector from all four drivers without exclusions. Only a complete successful set may enter the Browser 26-row finalizer. An HTTP business denial can pass its scope parent while the associated real Chrome error fails the suite.

## Candidate history

[475c960d9c4a7900ce398c111231cdde93f1cca0](https://github.com/chung6a8m/MyWHMS/commit/475c960d9c4a7900ce398c111231cdde93f1cca0) · [run 49440448425](https://github.com/chung6a8m/MyWHMS/actions/runs/49440448425/job/152188229092) · [ZIP 16833670382](https://github.com/chung6a8m/MyWHMS/actions/runs/49440448425/artifacts/16833670382) SHA-256 443d3b6c2141a2ae308fc7206526547c2d2b6fbc30f36f42743ba6d716e7810d matched GitHub. The Default publish succeeded. Fixture compilation failed with CS0103 at four JsonSerializer references. Compile stdout SHA-256 3aeb26f06b576e7b22315a3a3fc59569cfdf2ba3b4d7db8388ad8829b02a8b46 matched the adapter. Scratch REMOVED. No HTTP or Browser runtime evidence.

The correction imports System.Text.Json in CatalogBrowserWorkbookData.cs and adds this record. Reapply the full impact plan from the Task 8C closeout on a fresh source-bound v2 run. Verify both native browser and SQL projections, exact request/file identities, all console/page events and owned cleanup. No rerun credit from this build failure. Full, SQL Server business and historical qualification, Task 9 and PG02 acceptance stay open.
