# MW-BE-01 Mobile API v1

The reviewed MyWHMS checkout and remote main both matched the MobileWeb survey SHA `4609ccafcf424718c17a11169769c552f1392ed1` at entry. The baseline delta was empty. The companion adds a versioned bootstrap and specifies requests against the existing Sales and MasterData endpoints. [MobileWeb decisions](https://github.com/chung6a8m/MyWHMS.MobileWeb/blob/3b30b82aade43846b66d9e814c60adfd0cf2820b/docs/decisions/OWNER_DECISIONS.md) · [MobileWeb API contract](https://github.com/chung6a8m/MyWHMS.MobileWeb/blob/3b30b82aade43846b66d9e814c60adfd0cf2820b/docs/engineering/API_CONTRACT.md).

## Bootstrap and version selection

`GET /Services/Mobile/V1/Bootstrap` returns PascalCase JSON with `SchemaVersion: 1`, `ApiContractVersion: "mobile-v1"`, string `UserId`, `Username`, `DisplayName`, effective permission names in `Permissions`, `Capabilities`, `Warehouses` (integer `Id` and string `Name`), and the ticket's `IssuedUtc` and `ExpiresUtc` timestamps (ISO 8601 or null).

Clients select the contract through the URL and validate both version fields before using the context. An unsupported version path returns 404. A client must keep writes locked on an unsupported path, an unexpected version or a malformed response.

Bootstrap uses the active MyWHMS cookie principal. Initial bootstrap can omit `X-MyWHMS-Account`. After the client knows the account, send its exact string ID on subsequent protection checks and service calls. A mismatch returns HTTP 409 with `AccountChanged`. Anonymous or expired sessions return HTTP 401 with `NotLoggedIn`. For an inactive account the header `X-MyWHMS-Session-Error` reports `AccountInactive` and the JSON error code is `NotLoggedIn`. These responses are JSON and exclude account context. Success and session errors use `Cache-Control: no-store`. A successful check issues the current `CSRF-TOKEN` cookie using the existing antiforgery service and leaves the authentication ticket unchanged. For POST services send the request token as `X-CSRF-TOKEN`, including for read-only List and Retrieve.

The capabilities `CanReadSalesDrafts`, `CanCreateSalesDraft` and `CanUpdateSalesDraft` reflect `Warehouse:View`, `Warehouse:Create` and `Warehouse:Update` respectively. The warehouse list requires View and contains only warehouses in the active user's scope. Each service still enforces its permissions, warehouse scope and applicable business rules. [Bootstrap](../../src/MyWHMS.Web/Modules/Mobile/MobileBootstrapController.cs) · [Session filter](../../src/MyWHMS.Web/Modules/Common/Authentication/SessionRequestFilter.cs) · [Shared session context](../../src/MyWHMS.Web/Modules/Common/Authentication/SessionContext.cs) · [Cookie setup](../../src/MyWHMS.Web/Initialization/Startup.cs).

## Lookup requests for the trial client

Use `POST /Services/MasterData/Customer/List` and `POST /Services/MasterData/Product/List`. Both use Serenity `ListRequest`, with `ContainsText` searching number and name, `Sort: ["Name", "Id"]` for stable page ordering, `Skip` and positive `Take` for pagination, and `ColumnSelection: 3` (None) with explicit `IncludeColumns`. Read rows from `Entities` and the matching count from `TotalCount`.

| Entity | IncludeColumns | Criteria |
|---|---|---|
| Customer | `Id`, `Number`, `Name` | None |
| Product | `Id`, `Number`, `Name`, `BaseUnitMeasureId`, `BaseUnitMeasureName`, `UnitPriceText` | `[["Physical"], "=", true]` |

Product selection uses the base unit and retains `UnitPriceText` as a decimal string. The filter matches physical-product eligibility without changing catalog or order rules. The existing List services satisfy the fields, search and paging needed by the trial, so the client sends the above field lists directly. A principal with `MasterData:Read` can also invoke the full existing read services, including fields omitted by these requests. [Customer row](../../src/MyWHMS.Web/Modules/MasterData/Customer/CustomerRow.cs) · [Product row](../../src/MyWHMS.Web/Modules/MasterData/Product/ProductRow.cs) · [Sales validation](../../src/MyWHMS.Web/Modules/Sales/Services/SalesOrders.cs).

## Effective permissions for the synthetic trial account

Grant the test principal `MasterData:Read`, `Warehouse:View`, `Warehouse:Create`, `Warehouse:Update` and explicit scope to a synthetic warehouse. The example assumes a regular user with no administrator role, other roles or permissions.

| Service surface | Effective result |
|---|---|
| Bootstrap | Active account receives its own effective permissions and readable warehouses. |
| Sales Order List / Retrieve | Read within grant scope, including non-Drafts. Unavailable or out-of-scope IDs use `DocumentUnavailable`. |
| Sales Order Create / Update | Scope enforced for the requested warehouse and the existing order on Update. Out-of-scope writes fail with `WarehouseScopeDenied`. Business validation and the Draft/Revision guards still apply. |
| Customer / Product / UnitMeasure reads | Global catalog read rights apply. Additional MasterData read surfaces such as full catalog lists and exports are available according to their existing permissions. |
| Other scoped Warehouse services | Shared View/Create/Update also reach eligible actions outside mobile, including Sales Delivery and Purchase Order. Their own scope and business validation apply. |
| Catalog changes, Warehouse scope administration, explicit Confirm/Cancel/Close, Post/Reverse, Delete and warehouse Export | The fixture has none of the corresponding permissions. |

The MobileWeb rollout to real Sales users needs a separate Owner decision and backend qualification for service permissions and data visibility. The table covers a synthetic account on a controlled fixture. [Sales routes](../../src/MyWHMS.Web/Modules/Sales/SalesEndpoints.cs) · [Warehouse permissions](../../src/MyWHMS.Web/Modules/WarehouseSecurity/Services/WarehousePermissionKeys.cs) · [Warehouse scope](../../src/MyWHMS.Web/Modules/WarehouseSecurity/Services/WarehouseScope.cs) · [MasterData permissions](../../src/MyWHMS.Web/Modules/MasterData/MasterDataPermissionKeys.cs).

## Verification scope

Run one candidate qualification publish using `scripts/build/Invoke-BuildSmoke.ps1 -Qualification`. Use that artifact with `tests/session/Invoke-SessionHttp.ps1` in its default and `-Browser` profiles. The fixture starts native MVC with disposable LocalDB, applies the committed schema, and exercises anonymous/expired/inactive sessions, authenticated CSRF issuance, account mismatch, timestamp and passive-check behavior, lookup projection/search/paging and scoped/denied native services. The browser profile also exercises native session recovery around existing commercial and inventory operations. The candidate changes startup only to reference the shared passive marker and extracts CSRF and warehouse lookup from SessionStatus, so the native session matrix is selected. The other changes are companion code, fixture extensions and documentation. Schema, dependencies, build and deploy inputs, native UI and domain code are unchanged. No prior execution is attributed to this candidate, and no historical publish is needed.

Qualification uses HTTP loopback and an isolated fixture. MW-01B must verify same-origin login returns, cookies, Caddy routing and forwarded HTTPS with the frontend. The host supports `UseForwardedHeaders=True` and configured trusted forwarders. Set trust at the host for the actual Caddy hop and check that the application sees HTTPS before evaluating secure cookie behavior. [Startup](../../src/MyWHMS.Web/Initialization/Startup.cs) · [Dev environment filtering](../../scripts/dev/DevRuntime.ps1) · [ASP.NET Core antiforgery](https://learn.microsoft.com/aspnet/core/security/anti-request-forgery?view=aspnetcore-10.0).

## Local verification on 2026-12-12

MyWHMS runtime and fixture source SHA `1940a1e12ce4689be72039897e8f76838dc3e082`. The subsequent receipt commit changes documentation only. MobileWeb SHA `3b30b82aade43846b66d9e814c60adfd0cf2820b` supplied the contract; no client artifact was executed.

Windows build 26300, .NET SDK 10.0.405 and runtime 10.0.16, Node 24.23.0 and npm 11.21.3. The test host used HTTP loopback and disposable SQL Server LocalDB 15.0.4382.1 with synthetic customers/products, an administrator and a scoped non-admin account. The browser profile used Playwright 1.65.1 and headless Chrome 158.0.8127.108. Both SQL fixture instances were cleaned up by the runner. The published candidate and raw receipts are retained locally under `MyWHMS/Evidence/MW-BE-01-1940a1e`.

| Check | Actual result |
|---|---|
| `scripts/build/Invoke-BuildSmoke.ps1 -Qualification -RecordPhaseTimings` | PASS. Release build had 0 warnings and 0 errors. TypeScript, generated source and lock drift, and vendor input audits passed. The qualification publish contained 567 files. |
| `tests/session/Invoke-SessionHttp.ps1` (default, using the candidate publish and exact SHA) | PASS. Anonymous and expired bootstrap returned uncached JSON 401, the other-account request returned 409, and the unsupported route returned 404. Success issued CSRF, returned the original ticket times and did not renew auth; native active requests still renewed it. Native CSRF rejection, explicit save following reauthentication and the default login limiter passed. |
| Same runner with `-Browser` | PASS, 21 recorded Chrome checks and no page errors. The scoped account received only granted warehouses and current capabilities. Revocation, inactive-account rejection, direct endpoint denial, and native MVC regressions passed. The two product pages excluded the nonphysical fixture and returned `9999999999999.999999` as text. Sales reads kept large order IDs and precise quantities/prices as strings. |
| `node --test tests/session/session-state.test.mjs` | 5 passed. |

The publish manifest SHA-256 is `04cff45d6b8e5c347ea2d2cb29002174afd6c3980fea1d5a7e97026ebace9975`. The MyWHMS.Web.dll hash is `417aa03de8b78b57343cdd03264a6c5c8001c860bae10de9b68a4200e77beebd` and the Chrome receipt hash is `d0a47f5095412d96414484e01e250d925f60bea5615b10bb2004e5d0f3d5f67b`. Backend npm lock hash `b5e9d8cc53c5eec278e59ffeca74cee58bb9ccb18aab92b620aaaea03e28981f`, NuGet lock hash `fa16cb4973d24bd1858163d4ff0b719bccd144781074df6f499c2820a8e4ff3a`.

Backend portions of MW-G03/G04/G05 have local evidence. The full client gates still require live MobileWeb, Caddy/HTTPS and account cache verification. Hosted CI, Owner acceptance, real devices and production rollout are tracked separately.

## Owner acceptance and merge — 2026-12-12

**CLOSED (LOCAL VERIFIED / PR CI VERIFIED / MAIN CI VERIFIED / OWNER ACCEPTED)** for the backend companion and synthetic trial scope. The Owner explicitly approved [PR #37](https://github.com/chung6a8m/MyWHMS/pull/37) at HEAD `cb902cd407144ff17666e4404b65ea8908c8bf04`; [Owner acceptance record](https://github.com/chung6a8m/MyWHMS/pull/37#issuecomment-7648658988). No blocking findings; E37-01 resolved. The PR was merged with the expected-head guard at `a4e97dcfbf9cece6e669bac209683628fe7c45a2`.

| Evidence identity | Result |
|---|---|
| Laptop runtime and fixture tested SHA | `1940a1e12ce4689be72039897e8f76838dc3e082` |
| Reviewed and approved PR HEAD | `cb902cd407144ff17666e4404b65ea8908c8bf04` |
| Merge commit | `a4e97dcfbf9cece6e669bac209683628fe7c45a2` |
| PR CI | [G-VENDOR](https://github.com/chung6a8m/MyWHMS/actions/runs/48951657989) and [Foundation](https://github.com/chung6a8m/MyWHMS/actions/runs/48951658089), 4/4 jobs PASS at approved HEAD |
| Main CI at merge commit | [G-VENDOR](https://github.com/chung6a8m/MyWHMS/actions/runs/48954532436) PASS 2/2; [Foundation](https://github.com/chung6a8m/MyWHMS/actions/runs/48954532473) PASS 2/2. All four jobs completed successfully at the merge SHA. |

Tested SHA to approved HEAD: only `docs/architecture/APPLICATION_ARCHITECTURE.md`, `docs/engineering/MW-BE-01-MOBILE-API.md` and `docs/roadmap/ROADMAP.md`. No runtime, harness, schema or toolchain changes. Approved HEAD to merge commit: no file delta. Preserve the original tested SHA; equivalent trees do not establish a new execution.

Independent evidence review used the Owner-supplied `MW-BE-01-1940a1e.zip`, SHA-256 `ea4aa4679f25b7515c5877e3d541612570ecbf4a297ac37c337208d6c429d132`. ZIP integrity, publish manifest hash and Chrome receipt hash verified directly; DLL hash matches both qualification receipts and manifest, but the DLL bytes were not supplied and were not independently rehashed. Raw evidence recorded 13/13 passing build phases, passed native HTTP session qualification, 21 Chrome checks with no page errors, 5/5 session-state tests and successful SQL cleanup. The reviewer did not rerun the laptop tests. Raw logs remain with the Owner; do not commit secrets or unsanitized logs.

MobileWeb [companion acceptance receipt](https://github.com/chung6a8m/MyWHMS.MobileWeb/blob/main/docs/acceptance/MW-BE-01.md) records backend-local portions of MW-G03/G04/G05 and evidence provenance without promoting full client gates. MW-01B is the next planned client increment; the backend companion dependency is closed. Live session, Caddy/HTTPS, account cache, real Sales authorization, real-device and production qualification remain NOT_VERIFIED. No approval to deploy or extend business scope.

The post-merge closeout changes documentation only; it is not an additional runtime qualification. Main CI above refers to the implementation merge, not this documentation commit.
