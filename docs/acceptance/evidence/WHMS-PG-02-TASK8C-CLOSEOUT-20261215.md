# PG02 Task 8C closeout and Native XLSX entry

2026-12-15 (UTC+07) · **PG02-T8C-R1 CLOSED, R2 and R3 FIXED. Task 8C CLOSED for its three business parents.** The Owner's four thresholds were met in the same fresh run. Native XLSX is released. Task 8 remains IN_PROGRESS, Task 9 HELD and PG02 NOT_QUALIFIED.

## Hosted evidence

[Tested dd212b9faaf3715d83dd62c73716c26965a75277](https://github.com/chung6a8m/MyWHMS/commit/dd212b9faaf3715d83dd62c73716c26965a75277) · [run 49438634322, attempt 1](https://github.com/chung6a8m/MyWHMS/actions/runs/49438634322) · [original ZIP 16832093541](https://github.com/chung6a8m/MyWHMS/actions/runs/49438634322/artifacts/16832093541) · 4,414,240 bytes · 2,101 entries.

| Evidence | SHA-256 |
|---|---|
| Original ZIP | df73c73ba0667b46df42e21af63d2c6942f7a13e88a46be6a37c1a2b83c3bb53 |
| Default publication assembly in manifest | b8f44021f6bbed579630be91c7c7187d2930403054706c22776f9afe82925b60 |
| build/publish-provenance.json | b07e1bd95e0d38f7484befd885c8c617c0a896528c50aa425a036286b75ce717 |
| runtime/pg02-task7-hosted-reconciliation.json | 16edd3b679b47ac999d754d0bb54c3c14aeadeeaa40d8ef9dd8f5b18209fa18b |
| runtime-browser/fixture.json | b467853009e9977676016154476be4f17b7ecce3d6d692867ec2bdff9bb1ad34 |
| runtime-browser/postgres-smoke.json | 1500c5ccd41cfbb13e169717c01d37735952000000bd781612e471036053f7e9 |
| runtime-browser/browser-decimal/exact-decimal-browser.json | 225817bd5fb128e4122fd0d3c45ee09448c9bc4c47ee8e6bfef05ac0a5379835 |
| runtime-browser/browser-decimal/sql-decimal-observations.jsonl | cdfbb4c682aa8ae6f20ee696adcda694850ef636ded7e7b0f68f914155cb2f42 |
| runtime-browser/browser-lookup/accent-lookup-browser.json | 1f48bca658d2df76ca2a03cf15b026631b9bf063841141589c5f075285853de7 |
| runtime-browser/browser-lookup/sql-lookup-observations.jsonl | 982af4ccd51b5d85da028e00ba99a6ec2b0557a4c0fb534c908e3e1c1402d879 |
| runtime-browser/browser-scope/warehouse-scope-browser.json | b48f4dfba8a16e22d80bf495b4f57635437b08d9a78fd6b83b60d4e29ccee770 |
| runtime-browser/browser-scope/sql-scope-observations.jsonl | 55703da7e0e03bcecad372636a31a9febdb2692a579a6470c8081a46e1a959f2 |

[Job 152182061026](https://github.com/chung6a8m/MyWHMS/actions/runs/49438634322/job/152182061026) published one Default Release candidate. The PostgreSQL 18.7 service was healthy. Chrome 158.0.8127.88, Playwright 1.65.1, Node 24.23.0 and npm 11.21.3 ran on Ubuntu. [Vendor](https://github.com/chung6a8m/MyWHMS/actions/runs/49438634260) and [foundation](https://github.com/chung6a8m/MyWHMS/actions/runs/49438634289) succeeded. ZIP SHA-256 matches GitHub. Original retention expires 2026-12-29.

Independent raw audit checked ZIP integrity, execution and source identities, both plan and receipt digests, all 36 fixture and six browser input hashes, adapter, manifest, process and log hashes. Publication identity agrees across the two owned databases. All drivers exited 0, closed Chrome and drained both streams within the cleanup budget. Both databases and both scratch directories were removed. The archive records the assembly hash in the publication manifest.

- Http FOCUSED_PASS with 128/128 parents. All five reconciliation digests, the complete triple multiset for 301 children and 1,546 passing observations, and 1,991 distinct indexed bodies with exact lengths and hashes were verified. In each of the three reviewed runs starting at d1c1b4b3, HTTP adapter reserialization rounded holderRow.UnitPrice in httpNumberCounterSetup[4] from 9999999999999.123456 to 9999999999999.123. The raw fixture and original bodies remain authoritative. No numeric discrepancy in the corresponding Browser projections.
- Decimal passed six parents, 39 named checks and the exact 55-observation invariant SQL multiset.
- Lookup passed **14/14 observations and 2/2 parents**. Both spellings for all seven native lookup slots matched independent distinct SQL IDs, options, selected, posted, retrieved, reopened and persisted FK and spelling. Both conversion selections kept the precise Product prefix-pair identity. Eight distinct table/variant rows. This closes [R1](WHMS-PG-02-TASK8C-R1-HOSTED-REVIEW-20261215.md).
- Scope passed **14/14 ordered observations and 3/3 parents**. The independent audit matched the raw driver, SQL JSONL and exact bootstrap, existing-cookie and navigation parent projections. Both ungranted actors saw zero rows. Specific, revoked, restored and all grants, the real edit links and rendered ID/name pairs, deletion, missing Export, missing View and restored permission paths matched SQL. One login per context. [Earlier failures and fixes](WHMS-PG-02-TASK8C-R2-20261215.md) retain their original SHA and evidence.

| Stale native Save | Actual response and UI | Independent result |
|---|---|---|
| Grant revoked | 400 EntityNotFound, visible missing-record error | A unchanged, original cookie retained, fresh grid empty |
| Warehouse deleted | 400 EntityNotFound, visible missing-record error | B absent, A unchanged, original cookie retained |
| Account inactive | 401 NotLoggedIn, AccountInactive header and isolated native lock | A unchanged, actor signed out, old cookie absent after reactivation |

Each Save posted its retained unsaved Description once from the original account. All three produced actual console errors. Page errors were empty. **PG02-11/zero-console-errors remains blocked** under the [native addendum](../../superpowers/plans/2026-12-14-whms-pg02-browser-native-ui-addendum.md). Keep all events, including browser resource messages. The tested Browser run failed after 13/26 passes at the explicit unimplemented workbook/health boundary. No suite PASS, Full, composite, Owner acceptance, main merge or production activation follows.

## Impact plan for the next candidate

Starting at dd212b9f, change only this record, the shared master-grid-excel.mjs, CatalogBrowserCases.cs, its new workbook partial(s) and the Browser 26-row admission in FocusedHarnessCases.cs. Preserve SQL Server stdin/fixture/file conventions. No changes to application, vendor, lock, migration, toolchain, workflow or acceptance vector. Native setup uses separate synthetic credentials in the existing disposable database after the other three journeys. Check the 16 existing descriptors in both cultures, actual toolbar downloads, filters, permission negatives and independent SQL/original ZIP/XML. Count all page and console errors from launch through close. Run one new v2 hosted Default publication, Http/reconciliation and Browser with retained raw evidence, vendor and foundation checks. Reverify all three earlier journeys on the actual candidate. Local pinned runtime NOT_EXECUTED. SQL Server shared browser regression, Full and external history remain separate obligations. No earlier credit is relabeled.
