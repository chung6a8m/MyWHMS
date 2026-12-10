# WHMS-DEV-03B — current business and historical upgrade execution

## Scope and entry

The Owner requested DEV-03B on 2026-12-10 after accepting DEV-03A. The entry revision is `89d606168bbe0862fe8f83c6a29bbad529fd0602`. This increment separates the existing current-business branches of the inventory and master-data/browser runners from their old-application upgrade branches. It changes qualification orchestration, not application, migration, SQL oracle or browser business behavior.

Two selected suites prepare only the qualified `candidate` artifact:

| Suite | Existing runner and current coverage |
| --- | --- |
| `selected-inventory-current` | Inventory runner at feature level WHMS-06A: fresh schema, posting/history immutability, valuation, reservations, document lifecycle, purchasing, sales, transfer, adjustment, count, returns, golden scenario/replay, negative mutation oracles, restart and populated-data migration repeat. |
| `selected-masterdata-current-browser` | Master-data runner with warehouse security, all commercial/warehouse features, reports, attachments, Todo and parity completion enabled: fresh/repeat SQL, HTTP, contracts, warehouse security and every corresponding Chrome receipt. |

Both may share one candidate preparation with `selected-runtime-candidate`. A successful selected receipt proves its named current scope only. It does not execute or waive historical upgrade obligations, qualify the full WHMS-06A suite, accept an increment, or authorize production deployment.

## Separation contract

The runners expose `-Scope current-business`; the default remains `full`. Current inventory is deliberately bounded to `-Increment WHMS-06A`. Current master-data/browser requires the complete current feature switch set and the explicit migrations 0300–2300. Conflicting baseline inputs/probe switches are rejected before preparation. The independent expected migration sequence is the five foundation migrations plus all 23 committed WHMS migrations; it is not read from the database or candidate assembly to manufacture its own expectation. A future migration change must review this contract along with the existing runtime migration oracle.

The unchanged fresh/current execution branches are shared by current and full routes. Current inventory still uses fixture mode `fresh`; `HistoricalInventoryContracts` is current-runtime immutability coverage and remains enabled. Current migration repeat, retry/replay and restart checks remain enabled. No historical application binary is replaced by current code pretending to be an earlier version.

Native qualification required two bounded fixture corrections: rejected current SQL writes now open the transaction required by existing transaction-lock triggers, and Chrome message-dialog actions wait for Bootstrap's shown event and closure. The original SQL statements, expected errors, persisted-state checks and browser business assertions remain. The historical SQL branches are unchanged; optional historical commercial browser probes share only the dialog synchronization. The [laptop evidence and independent review](../acceptance/evidence/WHMS-DEV-03B-LAPTOP.md) retain all failed attempts, the passing fixture SHA and this impact analysis.

The existing full inventory path preserves sequential old-binary transitions, direct upgrade, legacy return history and collaboration history states. The master-data full path preserves its baseline counterexample, sentinel upgrade and existing baseline probes. `Invoke-Whms05R.ps1` still requests all 15 distinct identities (candidate, 13 inventory baselines and warehouse SQL baseline). Existing selected suites retain their prior contracts.

## Evidence and resources

Raw current receipts identify `scope = current-business`, `historicalUpgrade = NOT_EXECUTED`, original source/publish provenance, the exact migration sequence, required named check groups and cleanup. The selected adapter rejects missing/failed checks, incorrect scope, wrong source/manifest/assembly, incomplete browser receipts, incompatible feature flags and cleanup failure. It validates every required log, then saves `raw-files.json` (original paths and SHA-256) and a `current-business-raw.zip` containing all child diagnostics. The normalized receipt binds both the child receipt and archive hashes. Identical SQL output and empty stderr are retained without treating them as separate assertions or relaxing the general duplicate-evidence guard. Aggregate counts describe check groups and browser assertions, not an invented count of SQL assertions. Browser coverage depends on the unchanged fixture sequence plus all twelve required receipts; the adapter does not independently enumerate every browser case.

One coordinator uses the shared DEV-03A cache and scratch roots. Current-only plans reject unselected historical artifacts; cache hits still copy the candidate and build fixtures. Retention, all-root inventory and protected trial/backup/database rules continue to apply. Avoided historical preparation is structurally verifiable; disk-space saving, peak allocation and SSD writes require separate measurements. Do not recreate `C:\MyData\wd2c` or `C:\MyData\wd2r`.

## Impact and qualification boundary

Execute the small contract/routing regressions and required hosted CI for this harness change. Native Windows/LocalDB/Chrome must then execute both current suites and retain the actual receipts. Compare the shared fresh/current source blocks and map preserved full-path assertions; synthetic routing alone does not establish SQL or browser PASS. Historical evidence can be reused only through the complete tested-SHA delta and original provenance under [incremental requalification](INCREMENTAL_REQUALIFICATION.md). If the split cannot preserve a historical branch or its semantics, execute the affected historical route before acceptance; never silently remove it from supported scope.

[Acceptance and laptop handoff](../acceptance/WHMS-DEV-03B.md) · [Implementation plan](../superpowers/plans/2026-12-10-whms-dev-03b.md) · [Laptop workflow](LAPTOP_WORKFLOW.md)

## Preserved historical states

| Full-run state | Preserved proof |
| --- | --- |
| WHMS-02C → 02D → 02R | Real old document collisions, namespace migration, binding/seal and Post/Reverse receipt replay. |
| Purchasing/sales → commercial hardening | Historical purchase and sales receipts, terminal-release counterexamples and rejection before partial migration. |
| Transfer → adjustment → count → warehouse hardening | Old transfer dates/receipts, adjustment facts, count/audit facts and posting-watermark transition. |
| Direct 02C → candidate | Direct-upgrade sentinels, namespaces and preservation without intermediate application stages. |
| 05B → 05C → candidate | Real return history, attachment/Todo state, fingerprints and durable replay. |
| Master-data/warehouse baseline → candidate | Expected baseline SQL failure, language/warehouse/profile-account upgrade sentinels and no implicit grants. |

These routes remain in `-Scope full` and the unchanged full orchestrator. They are not executed by either new current suite. Prior accepted evidence retains its original status; unavailable old raw archives contribute no new inherited PASS to DEV-03B. The source review and synthetic full-routing regression demonstrate preservation of code paths, not a new historical SQL execution.
