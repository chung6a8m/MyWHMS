# WHMS-PG-02 · Catalogs and warehouse scope

**Task 8 CLOSED · Task 9 CLOSED · IMPLEMENTED_CANDIDATE / CI_VERIFIED** on [`40d41f9da5cedc38451eb6f4f3d3ffebab248494`](https://github.com/chung6a8m/MyWHMS/commit/40d41f9da5cedc38451eb6f4f3d3ffebab248494), tree `39272be29f61e58950d1b6aee7c8ea3fea77c2f7`, 2026-12-15 (UTC+07). Owner result acceptance is **OWNER_ACCEPTED** and the increment is [CLOSED](WHMS-PG-02-CLOSEOUT.md) on 2026-12-15 (UTC+07). The execution results below retain their original identities. No main merge or production activation. PG03–PG06 remain separate.

The [23-row composite](WHMS-PG-02-COMPOSITE.json) reconciles PG02-12 **6/6**, PG02-13 **9/9** and the external part of PG02-14 **8/8** with six actual jobs on this SHA. [Original IDs, hashes, sizes and retention](WHMS-PG-02-RAW-EVIDENCE-MANIFEST.json) cover 10 candidate ZIPs (18,233,758 bytes), six job logs and 5,373 file hashes including the two nested current-business archives. Keep the evidence bundle beyond Actions retention. The original fixture's composite flag is false. The Windows runner's requiredCi remains NOT_VERIFIED because it does not receive cross-workflow results. This coordinator reconciliation is a separate observation.

## Reviewed delta

Use the [reviewed selection](../../../tests/qualification/pg02-impact.json) with the actual checked-out SHA in the three source identity slots. The full reviewed base is hosted PG01 `65cc659bf12c3a7572edf8b119c77ca340890e1e`. Its delta includes the recovery entry `0b872b75e8d50dd764d50d8e6e594d0b9c97543a` and the entire recreated implementation. Retain exact status, path, blob identities and both dispositions per path. Unknown paths require review. This supersedes the earlier partial recovery proposal. The original [Task 1 local identities](WHMS-PG-02-IMPACT.md) and [recovery evidence](WHMS-PG-02-REIMPLEMENTATION-20261214.md) retain their own limits.

The new [shared listener](../../../tests/masterdata/Browser/browser-errors.mjs) covers all four journeys and all popup pages. New assertion-control tests and the Windows selection changed executed inputs. Both selected suites, both matrices, Http, Browser and Full executed again on the tested source. The materialized impact plan covers 166 paths with no reused result, skipped suite or exclusion. Input JSON SHA-256 `e5a15649e3b6a2b07c9686e0345d394507d11f899a9aacf42058da71fe7dee19`. Embedded compressed plan SHA-256 `e7ac6799b5f9375b10830041a28fb9678dccd839001eef9a8f7b1f3a63792e98`. The separate source record binds the template blob, checkout bytes, Git trees and each changed object.

## Hosted jobs

| Job | Run · attempt | Job ID | Result |
|---|---|---|---|
| Build and runtime (ubuntu-24.04) | [49455099863](https://github.com/chung6a8m/MyWHMS/actions/runs/49455099863) · 1 | [152238010498](https://github.com/chung6a8m/MyWHMS/actions/runs/49455099863/job/152238010498) | SUCCESS |
| Build and runtime (windows-2025) | [49455099863](https://github.com/chung6a8m/MyWHMS/actions/runs/49455099863) · 1 | [152238010101](https://github.com/chung6a8m/MyWHMS/actions/runs/49455099863/job/152238010101) | SUCCESS |
| PG02 SQL Server current business (windows-2025) | [49455099891](https://github.com/chung6a8m/MyWHMS/actions/runs/49455099891) · 1 | [152242025682](https://github.com/chung6a8m/MyWHMS/actions/runs/49455099891/job/152242025682) | SUCCESS |
| PostgreSQL PG02/Http, Browser and Full diagnostics (ubuntu-24.04) | [49455099891](https://github.com/chung6a8m/MyWHMS/actions/runs/49455099891) · 1 | [152238010969](https://github.com/chung6a8m/MyWHMS/actions/runs/49455099891/job/152238010969) | SUCCESS |
| Verify source (ubuntu-latest) | [49455099900](https://github.com/chung6a8m/MyWHMS/actions/runs/49455099900) · 1 | [152238010016](https://github.com/chung6a8m/MyWHMS/actions/runs/49455099900/job/152238010016) | SUCCESS |
| Verify source (windows-latest) | [49455099900](https://github.com/chung6a8m/MyWHMS/actions/runs/49455099900) · 1 | [152238009686](https://github.com/chung6a8m/MyWHMS/actions/runs/49455099900/job/152238009686) | SUCCESS |

All six jobs completed on a v2 push. No failed, cancelled or skipped job. The four Windows-only routing and scaffold steps were inapplicable on Ubuntu and executed on Windows. Both vendor logs verify the committed revision. The delivery bundle retains complete decoded job logs with SHA-256, action and step metadata, and byte-identical original ZIPs. The hosted Default Release jobs used SDK 10.0.405 and runtime 10.0.16. No laptop profile was requested.

## PostgreSQL

The healthy loopback service ran PostgreSQL 18.7 with the pinned image digest. Separate sibling checkouts supplied the candidate and exact PG01. Each publication had 563 files. The independent adapter plans, toolchain and copy inventories agree with the actual publication receipts.

| Role | Source | Web assembly SHA-256 | Manifest SHA-256 |
|---|---|---|---|
| Current Linux | `40d41f9da5cedc38451eb6f4f3d3ffebab248494` | `3dca1c93881a13f9930539caab7aeab70d28d179a572f57fba9398afe2c44c88` | `f8946924e0c88c1ca81fcc41d3821af86ac00910f7825a080819dd2206053594` |
| Rebuilt PG01 | `65cc659bf12c3a7572edf8b119c77ca340890e1e` | `04e9694b1cd2871138ac7c5e4c186d7b1bd0eaad086a31df51ece5a063aa90f4` | `734aeea100669b636e608650495ae823affcafed895f8d9ba55834bcba829da3` |
| Selected Windows | `40d41f9da5cedc38451eb6f4f3d3ffebab248494` | `e97e51dcea1ee39e952b5372f2e139de68a56015e984269dc9076ad24462d8eb` | `d2cf5ab2cea4e155da161f0505afa1173370ff091f26a7503c5b0b8727acc981` |

[PG archive 16838694678](https://github.com/chung6a8m/MyWHMS/actions/runs/49455099891/artifacts/16838694678) passed **128/128** focused Http, **26/26** focused Browser and **591/591** independent Full. The **171** pure checks include 26 console probes. No skipped, failed, duplicate, unexpected or missing required row. Full alone is fixture-eligible. It ran fresh, upgrade, scope, names, UOM, catalog, HTTP and browser with eight owned parent databases. The baseline and current migration processes were bound to separate verified publications. All 16 PG02-02 checks passed, including six upgrade-specific checks. The upgrade preserved the foundation rows, metadata, identity and VersionInfo while advancing to the seven-version schema.

Http and Full each reconciled 301 children, 1,546 observations and 1,991 original HTTP bodies with matching names, sizes and digests. Raw empty-list criteria retain the expected native error behavior. Projection comparisons preserve decimal tokens. Catalog uniqueness is case-insensitive, accent-sensitive, NFC-equivalent and trims outer whitespace. Display spelling is preserved. Native accent-tolerant search may return multiple distinct IDs. The historical SQL Server comparison rules are unchanged.

### PG02-11-B

[Owner decision](../../decisions/PG02-11-B-NATIVE-CONSOLE.md) · [Original Task 8 closeout and prior failures](WHMS-PG-02-TASK8-CLOSEOUT-20261215.md). Chrome 158.0.8127.88, Playwright 1.65.1, Node v24.23.0 and npm 11.21.3. Verified all seven browser inputs. Both runs passed 17/17 native PG02-11 parents. Each covered vi/en decimal edits and persisted values, 14/14 lookup observations with 2/2 parents, 14/14 scope observations with 3/3 parents, 42 parsed workbooks across 16 SQL grids and four denied cases.

| One ordinary Warehouse Update per click | Browser request ID | Full request ID | Result |
|---|---|---|---|
| Grant revoked | 11873.235 | 23069.235 | 400 EntityNotFound, description preserved and row removed from grid |
| Warehouse deleted | 11873.490 | 23069.490 | 400 EntityNotFound, no row recreated |
| Account disabled | 11873.934 | 23069.934 | 401 NotLoggedIn with AccountInactive, unchanged SQL, visible lock, no cookie after reactivation |

Each execution retains three raw network errors. Literal zero-console is **false**. The original event text, type, actor, page, row, POST, service route, response, Chromium request identity, measured click interval, rendered error and SQL observations matched. Zero unaccounted errors, zero page and JS runtime errors. No ignored error pattern or replacement UI request.

## SQL Server

- Ubuntu 24.04.5 LTS, SQL Server 16.0.4305.5, [archive 16838713650](https://github.com/chung6a8m/MyWHMS/actions/runs/49455099863/artifacts/16838713650). **84/84** assertions with four lifecycle cases.
- Microsoft Windows 10.0.26100, SQL Server 17.0.4025.3, [archive 16838794894](https://github.com/chung6a8m/MyWHMS/actions/runs/49455099863/artifacts/16838794894). **84/84** assertions with four lifecycle cases.

Both ordinary jobs bound the actual checkout, build settings, pins and observed DLL. Their ordinary runtime field artifactSourceSha is null. They do not issue qualified publication manifests. Exact 28-version fresh and repeat rows match including timestamps. The four legacy rows and upgrade fixture survive the 28-version upgrade. The synchronous and asynchronous commit/dispose paths rejected stale ownership while preserving successor results. The independent source comparison reproduced all 28 original blobs, modes and tree `d6b19ae4e774507d45ff42e23ef34c48fa9e624a`.

[Selected archive 16841046396](https://github.com/chung6a8m/MyWHMS/actions/runs/49455099891/artifacts/16841046396) used one verified Default preparation, build key `61fc22c31ec51499a81c20581a4dada7ad636f3430521bb72f046291df142a8a`. The two registered suites ran sequentially on LocalDB 17.0.4025.3. Both copied provenance files match, both raw indexes and nested ZIPs rehash completely. The runner validates evidence and references. Its publishedPayloadRehashed flag remains false. Qualified publication verification occurs during preparation and copy.

- **Inventory** passed 19/19 named groups. Checked 35 deliberate corruption cases, their SQL error numbers and 91 before/after fingerprint pairs. Seven process logs contain 1,236 PASS lines. The 64 source-matched history observations include independent master/poster sessions, 18 BaseCurrency checks and 19 each for Physical and BaseUnitMeasureId, with timezone and valuation assertions. Both lock orders produced 1222. Rollback, retry, stale posting, first durable post and depletion to zero exercised the real handlers. The domain locks, direct SQL 547 and 51051, allowed unchanged fields and unrelated edits match the original logs.
- **Master data** passed 6/6 groups and 207 named Chrome checks across 12 reports (158.0.8127.108). The native HTTP log has 2,026 PASS lines. Reviewed numbering, UOM, tax, role Update/Retrieve, all role-binding tuples, single login, original cookie and immediate scoped List and durable Update. The independent archive check reopened 59 XLSX files and verified 10 PDF envelopes. These log and file counts do not inflate normalized suite totals.
- **Error accounting** found zero SQL browser page errors. Existing purchasing and sales negative journeys each preserved eight 400 and one 503 diagnostic checked against the original response-derived vectors. The other nine console-reporting drivers had empty arrays. The historical SQL profile driver reports page errors only. These SQL checks are outside the four PG drivers. The disposable HTTP host also logged its existing Data Protection and HTTPS redirect warnings. All original logs remain unchanged.

## Ownership and limits

All 12 PostgreSQL databases, including the negative child probes across the three invocations, and three adapter scratch scopes were retired. Full retained all 23 parent process completions, the intentional SQLSTATE 42703 failures, two drain failures and their two partial stream digests. The job log records service and network retirement. Linux runtime removed its disposable SQL container. Windows runtime removed its owned databases and LocalDB. Both selected suites recorded cleanup, the scratch scope was absent, the exact cache entry was removed after lease release, and its final inventory was absent. The native SQL harness does not emit a PG-style process census.

Selected execution covers current business only. Historical application replay was NOT_EXECUTED. The four-version runtime upgrade and the history created inside the fresh current inventory fixture remain distinct proofs. No full WHMS-06A or local runtime claim. The earlier local PG01 d66789de record stays historical. Current Schema and Full require a separately verified 65cc659b rebuild.

## Independent review and closing delta

The Task 8 review covered edb78a28 through 21fe07a4, including SQL-bound UI and XLSX evidence. It found missing failed-assertion capture on non-scope pages and a misleading cookie description. The shared listener, main and popup regression tests and same-text assertion rejection resolved the first finding. The original context had no authentication cookie after reactivation. The Task 9 review covered 21fe07a4 through e8d4248f and the correction. It requested explicit handling of future paths. The reviewed inventory now includes all 166 paths, including the three closeout records. Both scoped follow-up reviews approved the corrections in 40d41f9d.

The independent whole-branch review covered 65cc659b through 40d41f9d. It approved provider boundaries, Name equality, transaction ownership, lock order, the native browser gate and the impact inventory. It checked both 40d41f9d runtime archives and the preceding e8d4248f PG and selected Windows evidence. The coordinator separately reconciled the final PG and selected Windows archives. The remaining documentation finding was the historical d667 baseline wording. The fixture README, acceptance and engineering guidance now specify the recovered 65cc659b baseline.

The evidence commit updates existing Markdown, agent guidance and two evidence inventories. The fixture README correction describes actual baseline admission. It changes no executable or test input. Preserve the original tested implementation SHA and any automatic follow-up run as distinct observations. Owner result acceptance, production authorization and main merge remain separate.
