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

## Hosted raw review — workbook parents 4/4, Browser FAIL

[Tested 7c9348f0397a1353465b217d52681ff0959af120](https://github.com/chung6a8m/MyWHMS/commit/7c9348f0397a1353465b217d52681ff0959af120) · [run 49441259186, attempt 1](https://github.com/chung6a8m/MyWHMS/actions/runs/49441259186) · [original ZIP 16833019079](https://github.com/chung6a8m/MyWHMS/actions/runs/49441259186/artifacts/16833019079) · 4,956,307 bytes · 2,153 entries.

| Evidence | SHA-256 |
|---|---|
| Original ZIP | 238b21efbbe6e6b85b5e47aadaadf30e0ef1490abbbe3adfee35d13ef8e7f8d4 |
| Default publication assembly in manifest | c558f8efaadeeb13da1fe16cdec7726889bc184cdf5884b909e80e5738388605 |
| build/publish-provenance.json | 09dab9ca27f74c1c1dcce575405aa03e9965d18327b09132dd1c049a648e43da |
| runtime/pg02-task7-hosted-reconciliation.json | edde58c35736687fea8a948431f9404fd1c427cfa201fb71be8774107dac6270 |
| runtime-browser/fixture.json | 1428e0a8fb5e2665030b83f680b5bc8a137ca7b0badf754dae157420a0bba783 |
| runtime-browser/postgres-smoke.json | a3e74322857cca7abbf195b79d7f3b7330a825592b5e4c0edd7e1303b5e92f9a |
| runtime-browser/browser-decimal/exact-decimal-browser.json | 225817bd5fb128e4122fd0d3c45ee09448c9bc4c47ee8e6bfef05ac0a5379835 |
| runtime-browser/browser-decimal/sql-decimal-observations.jsonl | cdfbb4c682aa8ae6f20ee696adcda694850ef636ded7e7b0f68f914155cb2f42 |
| runtime-browser/browser-lookup/accent-lookup-browser.json | 1f48bca658d2df76ca2a03cf15b026631b9bf063841141589c5f075285853de7 |
| runtime-browser/browser-lookup/sql-lookup-observations.jsonl | 982af4ccd51b5d85da028e00ba99a6ec2b0557a4c0fb534c908e3e1c1402d879 |
| runtime-browser/browser-scope/sql-scope-observations.jsonl | 55703da7e0e03bcecad372636a31a9febdb2692a579a6470c8081a46e1a959f2 |
| runtime-browser/browser-scope/warehouse-scope-browser.json | b48f4dfba8a16e22d80bf495b4f57635437b08d9a78fd6b83b60d4e29ccee770 |
| runtime-browser/browser-workbook/master-grid-excel/browser.json | 17bd8b256eccf40a57f0cda51ab95996ce237eb6a7bb17efc1642df6246f1370 |
| runtime-browser/browser-workbook/sql.json | 03908ec664522dc025b6c30b549be7279f08f25de465df38ce373a4999760ad1 |
| runtime-browser/browser-workbook/setup.json | e1297313e353240673c6f21c656eccb30cda28e0b5189e46aedfc36787885e7a |
| runtime-browser/browser-workbook/workbooks.jsonl | cd68829f2d80a92b120befbe50c4de4085f14511e7a77111db108fe19395c34a |

The original archive digest matches GitHub. Retention ends 2026-12-29. [PostgreSQL job 152190980236](https://github.com/chung6a8m/MyWHMS/actions/runs/49441259186/job/152190980236) ran on Ubuntu with a healthy PostgreSQL 18.7 service, Default Release, SDK 10.0.405, runtime 10.0.16, Node 24.23.0, npm 11.21.3, Playwright 1.65.1 and Chrome 158.0.8127.88. Both fixture builds succeeded without warnings. [Foundation](https://github.com/chung6a8m/MyWHMS/actions/runs/49441259252) and [vendor](https://github.com/chung6a8m/MyWHMS/actions/runs/49441259231) succeeded.

- Independent ZIP review verified tested source, adapter, both plans, fixture digests, all 38 fixture inputs and six browser inputs, publication metadata, all log hashes, both isolated databases and cleanup. All four browser drivers closed naturally, exit 0, streams drained. Both adapter scratch paths removed. Http FOCUSED_PASS 128/128. Matched five reconciliation hashes, 301 child IDs, 1,546 passing observation triples and all 1,991 indexed original response lengths and hashes. The HTTP adapter projection still rounds httpNumberCounterSetup[4].holderRow.UnitPrice. No numeric change in the Browser projection. Original decimal text, typed SQL and files control the precision result.
- Decimal 39 checks and 55 exact SQL rows, lookup 14/14 and 2/2, scope 14/14 and 3/3 were exercised again. The two ordered sets of fourteen were independently matched against SQL, driver and parent projections, including title, ID, grant and retained-session checks.
- The native workbook driver completed all 46 observations, with no page or console errors. All 42 downloaded byte lengths and SHA-256 values match. The independent archive review also opened each original file, compared cell types and coordinates, captions, exact row sets, request filters and literals with the declared and SQL values, and verified the index against every native observation. No formulas or external workbook links. Both languages retained the literal =1+1, the six Ca/Cá pairs, 9999999999999.123456, 9999999999.123456789 and 7.125001. Both parent filters excluded the other contact. Real empty-scope files contained only headers, specific scope only A, all scope both warehouses. Both denial pairs and shared-read controls passed.
- PG02-11 passed 16/17, including zero-page-errors. PG02-14 recorded both cleanup rows. The prior failure prevented its seven remaining finalization rows. **Browser 18 passed, 1 failed and 7 missing out of 26.** No focused Browser PASS, Full or composite eligibility.

### Open finding — PG02-11/zero-console-errors

The four final health vectors agree exactly with the original driver receipts. All page-error and warning arrays were empty. Chrome emitted three error-level resource messages, all on the original ordinary actor's retained Warehouse Update. The native responses, visible UI and SQL outcomes match the [Task 8C evidence](WHMS-PG-02-TASK8C-CLOSEOUT-20261215.md).

| Scope observation | Native result | Chrome error |
|---|---|---|
| actor-revoked-save | 400 EntityNotFound | 400 Bad Request |
| actor-deleted-save | 400 EntityNotFound | 400 Bad Request |
| actor-inactive-save | 401 NotLoggedIn, AccountInactive | 401 Unauthorized |

Retain all three. Changing HTTP status, skipping the native Save, substituting API calls, suppressing browser output or excluding expected messages would invalidate the proof. No such change was made. These exact outcomes block Task 8 on the tested Chrome target. Native XLSX has scoped hosted proof. Task 9 is held. Full, SQL Server business/browser and history and local pinned runtime remain unverified here.

The next delta is this record alone. No application, browser, fixture, workflow, toolchain, vendor or acceptance changes. Preserve the tested SHA above. The existing v2 push matrices and focused Http/Browser job run again with their own identity and raw evidence. No status from this review qualifies another SHA.
