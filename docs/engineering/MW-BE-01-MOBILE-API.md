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
