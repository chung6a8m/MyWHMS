# PG02-T8B-R1 — hosted raw closeout / Task 8C release

2026-12-15 (UTC+07). **FIXED / HOSTED VERIFIED (scoped); Task 8B lookup parents PASS 2/2, independent lookup observations PASS 14/14.** Owner explicitly authorized closing R1 and proceeding to Task 8C only if these counts were verified. Task 8C released for implementation; Task 8 IN_PROGRESS, Task 9 HELD, PG02 NOT_QUALIFIED. No increment Owner acceptance, main merge or production activation.

## Source and raw evidence

Tested source, fixture and Default publication: `9bda599cd8458d6b5cb1891c64b52454a4e22f44`. [Run 49364762753 attempt 1](https://github.com/chung6a8m/MyWHMS/actions/runs/49364762753), job 151921284775. Vendor run 49364762874 and foundation run 49364762835 succeeded. Qualified publish, Http and hosted reconciliation, locked browser install and syntax checks succeeded. Browser diagnostic intentionally remains FAIL/INCOMPLETE; raw primary failure is System.NotSupportedException: "Task 8 decimal and lookup slices finished; native scope, XLSX and whole-suite browser health remain mandatory and unimplemented." Upload succeeded.

[Original artifact 16797841700](https://github.com/chung6a8m/MyWHMS/actions/runs/49364762753/artifacts/16797841700), 3499175 bytes; independently downloaded ZIP SHA-256 `7592166e1565d09b2ca9012ee132240a99dee97f78864398c469fc8b8f1bca3e` matches GitHub. Retention expires 2026-12-28; preserve original external bytes. Manifest 563 files; assembly SHA-256 `b477a947581cf9219f1c1928d0f438a876d78822aff264edca71a0c3f020abcd`; manifest SHA-256 `9a430f0cf59c1a24d2b0060b4398e18c9f6a675c2f2381d66df2e0a57cb61d97`. Both fixtures bound to the same publication on distinct fresh owned databases. PostgreSQL 18.7 observed healthy image digest sha256:e742a2668255221388004f3a42b6150a2103f5054ab3a4a93ae9e4f01e551c35; Chrome 158.0.8127.88, Playwright 1.65.1, Node 24.23.0, npm 11.21.3.

| Raw file | SHA-256 |
|---|---|
| runtime/pg02-task7-hosted-reconciliation.json | 5977d3d2bf9e6c4cb2c78d153e9db466bfe48f6721b394e11ca17591a365ea83 |
| runtime-browser/fixture.json | 016e8d1f00a6b52124f0c43a8df477ddc637bb42e02050915bab07787227392a |
| runtime-browser/postgres-smoke.json | 29082a630a14925661b4152dea1fea4774e75c8e02db9637452cc6dfe0acca0b |
| runtime-browser/browser-decimal/exact-decimal-browser.json | 225817bd5fb128e4122fd0d3c45ee09448c9bc4c47ee8e6bfef05ac0a5379835 |
| runtime-browser/browser-decimal/sql-decimal-observations.jsonl | cdfbb4c682aa8ae6f20ee696adcda694850ef636ded7e7b0f68f914155cb2f42 |
| runtime-browser/browser-lookup/accent-lookup-browser.json | 1f48bca658d2df76ca2a03cf15b026631b9bf063841141589c5f075285853de7 |
| runtime-browser/browser-lookup/sql-lookup-observations.jsonl | 982af4ccd51b5d85da028e00ba99a6ec2b0557a4c0fb534c908e3e1c1402d879 |

Independent Python ZIP audit verified raw fixture and plan digests, manifest digest, both execution/source identities, currentArtifact agreement, all fixture/adapter log hashes (Http 8/10; Browser 10/12), five Http reconciliation digests and 1991 distinct original indexed response bytes/hashes. Exact multiset of 1546 observations for 301 ledger children matched; all passed, 128/128 Http parents FOCUSED_PASS. Adapter JSON may reserialize decimal numbers and timestamp precision; raw hashes and exact original observations are authoritative, not JSON byte equality of the adapter's nested projection.

All 39 native decimal checks and fixed 55-observation SQL value/count multiset passed, six decimal parents PASS. Lookup receipt has 16 passing checks including native sign-in and scoped runtime health. Independent exact seven-slot/two-variant vector, fourteen SQL JSONL rows, each matched its browser observation: paired distinct IDs, both complete labels, variant identity, selected/posted/retrieved/reopened/persisted FK, preserved spelling, successful Create/Retrieve and eight distinct per-table created records. Both conversion ProductId selections preserve the exact prefix pair "01R browser price"/"01R browser price English", and select/POST/retrieve/reopen product ID 1 with exact plain label; independently observed base UOM ID 1 differs from selected conversion UOMs 3 and 4. Both conversion records persisted. No selector ambiguity recurred. Both lookup parents passed.

Both browser drivers exit 0, browserClosed=true, empty page/console errors in their executed slices, streams drained, no cleanup failures. Decimal cleanup 0.0175 ms, lookup 0.0183 ms against 10000 ms. Migration exits 0; browser server deliberately stopped (137), cleanup 33.1003 ms; both isolated databases removed and adapter scratch REMOVED. Ten of 26 Browser rows passed; sixteen absent. No whole-suite health claim. No actionable new finding in the reviewed Task 8B scope.

## Task 8C boundary

Implement the three unchanged PG02-11 scope parents following the [native UI addendum](../../superpowers/plans/2026-12-14-whms-pg02-browser-native-ui-addendum.md) and [Task 8 entry](WHMS-PG-02-TASK8-ENTRY-20261214.md). Actual admin and ordinary browser contexts, native navigation/grid and retained stale-dialog Save after revoke/delete/deactivate, native functional-permission changes, bound status supplement, independent SQL, exact account/cookie/request observations without credential retention. Capture all actual console/page errors; if expected native denial causes an error, do not filter it or qualify the whole suite. No fabricated picker or API substitution. Workbook and whole-suite finalization remain separate. Keep original R1 RED at 562a012a8d4f895f17faa8f8f309bb5d4fb51b06 in [prior review](WHMS-PG-02-TASK8B-HOSTED-REVIEW-20261215.md). All new runtime results require new source-bound execution; this closeout does not relabel earlier evidence.
