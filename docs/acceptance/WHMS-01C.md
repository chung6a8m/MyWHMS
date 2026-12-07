# WHMS-01C warehouse access acceptance

**CLOSED (LOCAL VERIFIED) — 2026-12-07.** The Owner authorized laptop evidence for closeout and merge. The PR records the tested HEAD and replay results.

The [upstream mapping](../porting/FEATURE_PARITY_MATRIX.md) identifies authenticated source services, page roles and live identity checks. MyWHMS uses native Serenity permissions and an independent warehouse grant. The migration adds an indexed grant for a user and one warehouse or an explicit all-warehouses grant. It creates no grants. Scope managers use the dedicated administration module. Its selection lists require the scope-management permission.

After upgrade, a scope manager must grant access explicitly before an account can use warehouse records. The warehouse catalog uses the new `Warehouse:*` action permissions. An existing master data permission continues to govern the shared masters.

## Server security matrix

| Test | Request or condition | Expected |
|---|---|---|
| `01C-SEC-01` | Signed-in user or super admin has no grant | Warehouse list, lookup and summary are empty. A direct warehouse ID yields the same result as a missing ID. |
| `01C-SEC-02` | Actor has functional View and a grant for one warehouse | Scoped list, lookup, retrieve and summary show only the allowed warehouse. Forged criteria or IDs cannot expand the result. |
| `01C-SEC-03` | Actor has all-warehouses scope but lacks a functional permission | That operation is denied. Export requires View and Export. Shared masters remain controlled by their own functional permissions. |
| `01C-SEC-04` | Actor attempts direct insert, update or delete | Insert requires functional Create and all-warehouses scope. Update and delete require their respective permission and scope for the target, checked inside the transaction. |
| `01C-SEC-05` | Scope or a native user permission is revoked while the actor is signed in | The next request sees the revocation with the existing sign-in cookie. |
| `01C-SEC-06` | Actor requests a spreadsheet or a custom summary | The server derives both from the scoped query. An out-of-scope row or count stays absent when a request supplies filters. |
| `01C-SEC-07` | A server operation requires two warehouse IDs | The guard requires functional permission and applies scope to each ID. Missing IDs, wrong warehouses and empty intents fail. Confirmation, posting, cancellation, closing and reversal permissions are available to the later workflows. |
| `01C-MIG-01` | Fresh, upgrade from WHMS-01B and repeat | Grants table, uniqueness, required indexes and FK/check invariants are present. Existing state survives upgrade and repeat. No user gains scope via migration. |

The Windows laptop run on SQL Server Express LocalDB `15.0.4382.1` passed 59 warehouse HTTP checks and 20 warehouse SQL contract checks, plus the 194 HTTP and 19 SQL contract checks from WHMS-01B. The SQL oracle rejected the real WHMS-01B baseline with error `51020` before the migration. Fresh, upgrade and repeat recorded seven versions through `20261207020000`. Both SQL sentinels persisted and the acceptance runner deleted its temporary instance. An independent review checked endpoint permissions, scope predicates, grant constraints, the export authorization override and the transaction/revocation behavior.

The live suite checked scoped spreadsheet content, the summary count, denied grant catalog access and next-request scope and permission revocation using the same cookie. The SQL contract also checked scope on each of two warehouses, rejected empty or missing targets and verified that a concurrent grant revocation waits for an authorized transaction. The warehouse FK requires specific grants to be removed before a warehouse can be deleted.

Relevant runtime sources were verified against the installed Serenity `10.12.1` release `1ff34a2e903ae8c06a76a7d2699fe62137633873`. Native operational lookups use the scoped List endpoint in lookup mode. Grant administration uses separate permission-protected selection lists. The grant filter reads the database on every request. Forthcoming document, stock, dashboard, attachment and report modules will apply the same guard to their own server-side data and action entry points. Their functional checks are due in the increments that introduce those endpoints.

## Reproduce

The commands below are the historical recipe for the WHMS-01C merge revision `1895730b2871fe2f5acf100dbc4c08e8c034fd17`. Use [WHMS-01R qualification](WHMS-01R.md#local-replay) from the current revision.

Use the pinned .NET and Node versions, PowerShell 7 and an isolated SQL Server Express LocalDB instance. The runner verifies both the previous master-data gates and the warehouse access matrix.

```powershell
$report = Join-Path ([IO.Path]::GetTempPath()) ('mywhms-01c-' + [guid]::NewGuid().ToString('N'))
./scripts/build/Invoke-BuildSmoke.ps1 -ReportDirectory (Join-Path $report 'build')
./tests/masterdata/Invoke-MasterDataAcceptance.ps1 -WarehouseSecurity `
    -ApplicationDirectory (Join-Path $report 'build/published') `
    -ReportDirectory (Join-Path $report 'acceptance')
```
