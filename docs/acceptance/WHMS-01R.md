# WHMS-01R foundation hardening

**CLOSED (LOCAL VERIFIED / OWNER ACCEPTED) — 2026-12-07.** [Closeout receipt](evidence/WHMS-01R-CLOSEOUT.md) · [Evidence manifest](evidence/WHMS-01R.md). Owner-authorized merge of PR #8 at the reviewed/tested HEAD `91cddea0586fb561904cc2cefbc332cd89deb8bd`; merge commit `59194b1b4b594e358f561d52966466f6bb764c5c` has an identical Git tree.

The reviewed baseline is `1895730b2871fe2f5acf100dbc4c08e8c034fd17` on `main`, after [WHMS-01A](WHMS-01A.md), [WHMS-01B](WHMS-01B.md) and [WHMS-01C](WHMS-01C.md). The [source mapping](../porting/FEATURE_PARITY_MATRIX.md) covers the shared masters and warehouse security. This increment hardens their Serenity implementations and defines mandatory criteria for Inventory Core and document increments.

The scope and session changes follow `01C-SEC-01` from the mapping. Product, units and alternate conversions follow `01B-UOM-01`. Tax, sequence allocation and currency display follow `01B-NUMBER-01` and `01B-SETTINGS-01`. Historical protections attach to the mapped inventory, costing and document increments through their own acceptance criteria.

## Findings and regression contracts

| Finding | Original behavior and reproduction | Expected candidate behavior and test IDs |
|---|---|---|
| F01-01, P1 | SQL accepted a transactionless invocation of the internal warehouse write guard. The API took a connection, so its locks could expire at the end of the statement. | The write API and allocator require an active Serenity unit of work. Scope checks deny invalid or missing intents and functional permissions, authorize every target in ID order, and preserve target and grant locks until commit or rollback. Test both grant types and `Warehouse/Update` with competing SQL transactions. Read queries retain server-side filtering. `01R-SCOPE-01`–`07`, `01R-TXN-01`, `01C-SEC-01`–`07`. |
| F01-02, P1 | A connection with `@@TRANCOUNT = 0` returned a capture and a second SQL session could change the factor immediately. | Preview and capture have separate interfaces. Capture requires the caller's active transaction. Capture and setup writes lock the product before the conversion. A confirmed snapshot retains the original values. Real SQL tests verify conversion update, delete and base-unit versus conversion-create races, bounds and exact arithmetic. `01R-UOM-01`–`07`. |
| F01-03, P2 | The existing masters are editable. Historical eligibility, unit and currency protections require the corresponding persisted history and dependent policies. | The roadmap requires the historical invariants as entry and exit criteria at their first dependent increment. |
| F01-04, P2 | The existing suite exercised direct user permissions. An account deactivated with the native administration endpoint still had an authenticated session in the lifecycle regression. | Native role and user-role changes, grant restoration and administration lookups are replayed with the existing session. Cookie validation sees account deactivation. The tests assert persisted warehouse state after denied writes. `01R-SEC-01`–`05` and `01R-SCOPE-04`–`07`. |
| F01-05, P2 | In Chrome, the plain price editor sent a Vietnamese decimal string directly to the invariant service field and the save returned `InvalidDecimal`. Tax and factor list columns displayed invariant strings. | The shared editor and list formatter use request-culture separators and preserve digits. HTTP retains exact invariant strings. Price display uses configured precision and currency, independent of edits and storage. UOM validation uses LocalText. Browser tests interact with price, tax and factor screens in both cultures. `01R-I18N-01`–`07`, `01R-UOM-07`. |
| F01-06, P3 | The review called for durable test provenance across the findings and prior-increment regressions. | Record the tested Git revision, assembly hash, environment, raw receipt hashes and cleanup with specific limitations. |

## Historical master data

`F01-03` (P2) is **DEFERRED_WITH_MANDATORY_GATE** for enforcement against historical records. WHMS-01R can protect current product and conversion setup and capture exact quantities and factors in an active transaction. WHMS-02A must establish stable base UOM, historical eligibility, and base currency protection when it creates durable transaction history. WHMS-02C must verify base currency and amount protection for valued history. WHMS-02D and the document increments must write and consume frozen line snapshots. See the [domain contract](../domain/UOM_CURRENCY_LOCALIZATION.md#master-data-invariants-and-dependent-gates) and [increment criteria](../roadmap/INCREMENTS.md).

Owner decisions due in dependent increments include the effect of `Physical` edits for products with history if the flag governs inventory eligibility, and Q-08 tax basis, rounding and valuation bounds. Any migration that changes the meaning of historical base UOM or currency requires separate Owner approval.

## Observed results

The clean implementation revision `c9f301cce13c4ac582b75d1cb7449d5b9e5a9a9b` passed 433 runtime checks with zero failures and zero skipped runtime checks. This total counts 194 master-data HTTP, 59 historical and 59 additional warehouse HTTP, 45 UOM and numbering SQL, 37 scope SQL, and 39 grouped Chrome checks. Browser checks included 30 invalid entries and six browser-created records. Changing display precision from three places to zero preserved the exact price through save and reopen. Chrome recorded zero console errors and zero page errors.

| Finding | Disposition | Actual result and remaining limit |
|---|---|---|
| F01-01 | FIXED | The internal guard rejected transactionless and completed units of work. Independent SQL sessions observed grant revocation wait for the actual Warehouse Update handler through commit for specific scope and rollback for all scope. The SQL fixture supplies functional permissions to the handler. HTTP verifies native permissions in separate requests. The helper relies on the [native request connection lifetime](../architecture/SECURITY_ARCHITECTURE.md). |
| F01-02 | FIXED | The SQL fixture verified factor one, the quantity and factor bounds, exact multiplication and rejection, lock release on commit and rollback, and both setup race orderings. Document persistence is a dependent gate. |
| F01-03 | DEFERRED_WITH_MANDATORY_GATE | Future enforcement is assigned to Inventory Core and document increments. |
| F01-04 | FIXED | Native role permission and membership changes, administration scope and lookup revocations, restoration, deactivation and SQL state after denied writes passed. The inactive user's existing cookie lost authentication on the next check. The next-request contract governs the server and cannot recall data already returned to the client. |
| F01-05 | FIXED | Chrome exercised the actual price, tax and factor forms and grids using both supported cultures. Request payloads and service retrieval preserved the exact decimal strings through culture and display changes. |
| F01-06 | FIXED | The evidence manifest associates the tested Git and assembly revisions with tool versions, baseline reproductions, raw receipt hashes and verified cleanup. |

Locked restore, Release compilation, Sergen MVC and modular ServerTypes generation, TypeScript verification, publish, generated-source and lockfile drift checks, and `git diff --check` passed. The build and artifact audit excluded repository vendor files and machine-local settings. Vendor integrity verified 4,858 committed Serenity files and both local-only pins. Four vendor regressions and the WHMS-01A source inventory comparison passed.

WHMS-01R carries no migration. Replay verified the prior WHMS-01A and WHMS-01B baseline oracles rejected the expected missing tables with SQL errors 51010 and 51020 respectively. The candidate fresh, WHMS-01B upgrade and repeat runs recorded seven versions through `20261207020000` and preserved both upgrade and repeat sentinels. Cleanup dropped the temporary databases and confirmed removal of the LocalDB registrations and scratch directories.

Hosted CI remediation is **OUT OF SCOPE**. G-PARITY functional, production readiness and the unimplemented business gates remain **NOT_VERIFIED**.

## PR #8 review follow-up

Both findings passed the reported local qualification replay. The [follow-up evidence](evidence/WHMS-01R-REVIEW.md) records observed results, tested revisions and raw receipt fingerprints. [Independent static review round 2](https://github.com/chung6a8m/MyWHMS/pull/8#pullrequestreview-6215594189) at `91cddea` accepted both fixes and found no new actionable findings. The final-head local replay reported 450/450 runtime checks (312 HTTP, 99 real SQL and 39 grouped Chrome), 10/10 provenance cases and 490 qualified publish files. The [closeout receipt](evidence/WHMS-01R-CLOSEOUT.md) records final replay fingerprints, owner authorization, merge provenance and limits. The 433-check results above remain historical, not the final-head totals. No independent raw laptop receipt inspection, main runtime replay or hosted CI verification is claimed.

- **F8-TXN-OWN** checks that a completed unit of work cannot authorize a warehouse write, take a UOM snapshot or allocate a number under a later transaction on the same connection. The regression exercises commit and rollback, proves that the live successor works, and checks the sequence and snapshot state. Native endpoint handlers receive the same transaction through the business adapter. Non-HTTP writes start through `BusinessUnitOfWork.Begin`.
- **F8-EVIDENCE** requires qualification to build and test from committed sources at the same SHA. Before starting .NET or LocalDB, acceptance checks the build manifest and fingerprints every file, including browser modules and resources, in the actual staged publish directory. The provenance regression exercises missing, changed and extra files, stale HEAD, dirty app and test inputs, and a valid copy.

## Local replay

Use the pinned .NET SDK, Node and npm, PowerShell 7, SQL Server Express LocalDB, SQLCMD and installed Google Chrome. The browser runner installs the pinned Playwright test dependencies into its disposable directory.

```powershell
$report = Join-Path ([IO.Path]::GetTempPath()) ('mywhms-01r-' + [guid]::NewGuid().ToString('N'))
./scripts/build/Invoke-BuildSmoke.ps1 -Qualification -ReportDirectory (Join-Path $report 'build')
./tests/masterdata/Invoke-MasterDataAcceptance.ps1 -WarehouseSecurity -Browser `
    -ApplicationDirectory (Join-Path $report 'build/published') `
    -ReportDirectory (Join-Path $report 'acceptance')
./tests/masterdata/Invoke-MasterDataAcceptance.ps1 -BaselineOnly `
    -ReportDirectory (Join-Path $report 'baseline-01a')
./tests/masterdata/Test-AcceptanceProvenance.ps1
python tests/porting/Test-SourceInventory.py
python scripts/vendor/vendor.py verify --ref HEAD
python -m unittest discover -s scripts/vendor -p test_vendor.py
git diff --check origin/main...HEAD
```
