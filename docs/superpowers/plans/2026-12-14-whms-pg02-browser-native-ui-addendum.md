# PG-02 Task8 — native UI versus bound HTTP addendum

**2026-12-14 · source-only design · HELD · NOT IMPLEMENTED / NOT EXECUTED / NOT VERIFIED**

Fixed reading base: **`66c2a96377ac9893a6124f8f19e7eb83986713c9`**. All repository observations below used `git show <base>:<path>`; Task7's mutable worktree is not authority. This narrowly supplements the preserved Browser/Full preflight and its tracked recovery draft. It corrects the implication that a browser APIRequestContext denial could replace a required native UI action. Task7 is the sole active implementer; Task8 still awaits reviewed Task7, final BASE and coordinator release.

**2026-12-15 amendment.** [Owner decision PG02-11-B](../../decisions/PG02-11-B-NATIVE-CONSOLE.md) supersedes the historical literal console criterion and section 5 for new runs. Keep all native actions, previous failures, zero page errors and complete event capture. The new seventeenth parent is console-error-accounting.

## 1. Exact17 parent mapping

The IDs below are the unchanged **PG02-11** vector in [CatalogContract][C]. “API support” means fixture preparation, a complementary native service observation or independent readback; it never supplies the UI interaction named in the middle column. The required real-browser/zero-error contract is [engineering §5][S], [acceptance PG02-11][A] and [Task8 steps226–228][P].

| Exact parent suffix | Minimum actual page/control and observations | Permitted API support / boundary |
|---|---|---|
| `vi-product-decimal` | vi-VN `MasterData/Product`: native Add/edit dialog, UnitPriceText input, Save, grid edit link/reopen; exact localized entry, posted invariant string, bounds and invalid input with no Save request. | Setup/retrieve plus separate typed SQL; cannot POST the product instead of clicking Save. |
| `en-product-decimal` | Same real Product controls in en-US, including create and min/max/exact save/reopen and retained exact value after display-precision changes. | Same boundary. |
| `vi-factor-decimal` | vi-VN `MasterData/ProductUnitConversion`: native product/UOM selections, FactorText, Save/reopen and nine-place values/client rejection. | API may prepare referenced records; factor writes asserted here come from the dialog. |
| `en-factor-decimal` | The corresponding en-US native conversion flow and exact boundary/reopen observations. | Same boundary. |
| `vi-tax-decimal` | vi-VN `Settings/Tax`: native dialog PercentageText, Save/reopen, six-place exact values, bounds and invalid-input no-dispatch. | Independent SQL/retrieve only complements the UI. |
| `en-tax-decimal` | Corresponding en-US native Tax flow. | Same boundary. |
| `lookup-accent-distinct-selection` | Open the real lookup control in **each of the seven slots below**; show both distinct options, select each exact label, capture selected/posted FK, Save through the dialog, reopen. | An API lookup payload or setting a hidden input is insufficient. Seed pairs and read actual saved FK separately. |
| `lookup-preserved-spelling` | In those same native selections, compare visible option/selected/reopened labels to the independent stored spelling; match the corresponding IDs without accent-pair substitution. | SQL Name/FK observations complement the UI. No extra parent or replacement editor. |
| `scope-bootstrap` | Real login, actual bounded landing and Warehouse navigation/grid. Admin without an explicit grant and an ordinary permitted actor without grants show no readable Warehouse rows; capture actual bootstrap UserData/capability and native List response. | A matching-account `SessionStatus?refreshWarehouseScope=true` read may establish exact server scope. It does **not** establish that a browser widget refreshed. |
| `scope-existing-cookie-revalidation` | Keep the actual actor context/login. Native Warehouse grid/navigation reflects grant/revoke changes. Open a real Warehouse dialog before revocation/deletion/deactivation, retain its unsaved edit, and attempt native Save afterward; observe native UI response/block, exact network outcome and independent nonmutation/absence. See §3. | Admin-context native grant/permission/account mutations are setup. APIRequestContext Update on behalf of the actor cannot replace stale-dialog Save. |
| `scope-navigation` | Click actual permitted sidebar/catalog/Warehouse links, observe actual page/grid, and verify unported links absent. After native permission changes, use real navigation/reload to inspect the regenerated navigation/toolbar; observe actual session lock if one occurs. | Direct service probes do not prove navigation. Do not activate closed operational documents to obtain a warehouse picker. |
| `workbook-independent-rows` | Use native quick search/parent Select2 filters and the visible `.export-xlsx-button` on the existing16 module grids in vi/en; capture actual request/download and independently parse exact rows/columns. | API-prepared fixtures/SQL oracles are allowed; HTTP-download bytes cannot stand in for the toolbar download. |
| `workbook-exact-decimals` | Reuse those actual browser downloads; independently inspect Product/Factor/Tax exact cell text/types. | No additional UI action is required beyond the download; rounded adapter numbers are not an oracle. |
| `workbook-warehouse-scope` | Real Warehouse toolbar downloads for permitted specific/all/empty scope; exact allowed rows, with an empty-scope workbook genuinely empty. Fresh navigation/grid construction with missing Export shows no export button; missing View removes the permitted Warehouse page/navigation. | Bound native ListExcel permission negatives can complement these UI observations because the denied UI action is absent. They do not replace an available toolbar click or a claimed stale-control denial. |
| `workbook-name-spelling` | The same real toolbar files preserve independent stored names, literal formula-looking strings and localized headers. | XLSX/SQL comparison is the oracle; no redundant UI case is added. |
| `zero-page-errors` | Capture all actual pageerror events throughout the required browser journeys, including any newly opened page; require the vector empty. | A handled service Error object is classified separately; do not discard an actual pageerror because its triggering business action was expected to fail. |
| `zero-console-errors` | Capture every actual console event of type error throughout those journeys; require the vector empty. Warnings remain separately labeled. | No status/URL/error-text allowlist, delayed listener or API substitution to manufacture zero. |

The six decimal parents reuse the real actions already implemented by [exact-decimal.mjs][D], including client validation and observed Save requests. The workbook parents reuse [master-grid-excel.mjs][X], which actually clicks the toolbar and observes downloads; its missing console capture remains a Task8 implementation obligation.

## 2. Seven actual lookup slots

| Native page/dialog | Required field(s) | Minimal selection constraint |
|---|---|---|
| `MasterData/Product` | `BaseUnitMeasureId`, `ProductGroupId` | Click the native Select2 choice, type the common search text, inspect both labels/IDs, select the exact label, Save/reopen. [ProductRow][PR] |
| `MasterData/ProductUnitConversion` | `UnitMeasureId` | Select on **Create** for each accent variant. This pair field is Updatable(false); do not mutate a disabled existing editor. Use a distinct base UOM so the native base-one rule does not confound the case. [ConversionRow][UR] |
| `MasterData/Customer` | `CustomerGroupId`, `CustomerCategoryId` | Same actual choice/save/reopen observations with valid required party fields. [CustomerRow][CR] |
| `MasterData/Vendor` | `VendorGroupId`, `VendorCategoryId` | Same actual choice/save/reopen observations with valid required party fields. [VendorRow][VR] |

Both variants in all seven slots are the already-proposed14 nested selection observations, shared by the two lookup parents. They are not fourteen new top-level cases. Native accent-tolerant matching may show both options; it must preserve exact selected identity and spelling. Do not replace the editor attributes, manipulate widget internals or normalize the option IDs. [S]

## 3. Scope journey and stale Save ownership

**Warehouse has no inactive state.** Its source fields are only Id, Name and Description. Inactivity belongs to Users.IsActive; a revoked grant, an inactive account and a deleted Warehouse must be recorded as different transitions. [WarehouseRow][W] [WarehouseScope][WS]

The minimal ordered journey below stays under the existing `scope-bootstrap`, `scope-existing-cookie-revalidation` and `scope-navigation` parents; toolbar files remain under `workbook-warehouse-scope`.

1. **No scope → specific grant.** Give the ordinary actor the required functional permissions but no grant; real login and Warehouse grid show zero rows. Create a specific grant through the privileged context's native endpoint. In the unchanged actor context, perform an actual grid query through its native quick search or actual page reload/navigation; the real List response and grid now contain only the expected Warehouse. A bound SessionStatus scope read supplements this observation. Never call it a refreshed picker.
2. **Grant revocation while a dialog is open.** Retrieve/open the Warehouse using its actual grid edit link while authorized; enter a unique unsaved Description. Commit grant deletion in the separate privileged context. Do **not** reload, close/recreate the dialog or relogin before the actor's normal Save attempt. Capture the attempted Update, exact native error and visible native error UI; the Warehouse row still exists and its persisted Description is unchanged. The scoped native save query makes the expected missing-row denial `EntityNotFound`, not automatically `WarehouseScopeDenied`. Existing scope fixture expectations support that distinction. Refresh the actual grid afterward and observe the revoked row disappear. [WarehouseDialog][WD] [WarehouseSaveHandler][WH] [ScopeCases][WC]
3. **All scope and actual deletion.** Restore the required grant and observe the native grid again; add all scope and observe the actual expected rows. For the deletion variant, open a real dialog on a Warehouse without a specific-grant FK dependency, delete that Warehouse through the privileged native endpoint, then try the still-open dialog's Save. Expect the native missing-entity outcome and prove the row remains absent; do not call this revocation or inactivity. All-grant setup avoids accidentally testing FK-restricted deletion instead.
4. **Functional permission change.** A native Export permission removal is observed through fresh actual navigation/grid construction: the button is absent, while permitted reads remain. Restore only through native administration. View removal is separately reflected by navigation/page authorization. Do not assert that an already-created Export button hot-disappears: [ExcelExportGrid.getButtons][EG] checks permission when constructing the button, and supplies no additional permission predicate to it.
5. **Account deactivation is terminal for the old session.** Open a native Warehouse dialog while active/authorized, retain an unsaved edit, deactivate the actor through native administration, then attempt Save using the existing actor context. Capture the actual native session rejection/lock and no durable edit. A server-reached request carries HTTP401, body `NotLoggedIn` and the `AccountInactive` session header; the real session manager opens its lock dialog. If its native preflight blocks dispatch first, retain that **different actual UI path** and zero-dispatch observation; do not relabel it as an observed server Update denial. Account reactivation does not revive the signed-out original cookie. Any later new login is a separately identified control, not proof of same-cookie recovery. [SessionFilter][SF] [SessionManager][SM] [HTTP binding addendum][H]

For every transition record the actual actor/login-call count, in-memory auth-cookie identity/renewal/sign-out booleans, requested UI action, request path/response or genuine predispatch block, visible result and independent SQL state. Do not retain cookie/token/password values or hashes. Keep the actor and privileged account in separate contexts; an API call using the privileged context does not advance the actor UI.

At this base, scoped missing rows and ordinary service authorization errors use native HTTP400 semantics; a blanket expected403 is wrong. Freeze the precise final Task7 response expectations before implementation, including the distinction between `EntityNotFound`, `AccessDenied` and account401. Do not accept “any non-200” or silently widen an expected branch. [WC] [H] [HTTP draft][HD]

## 4. Real refresh/navigation boundary

The allowed Warehouse page is a plain native EntityDialog/ExcelExportGrid. It does not register `data-session-warehouse` or `data-session-warehouse-ids`. SessionManager only adds refreshWarehouseScope to its authorization refresh when such **real existing** controls are present; its choice replacement and inaccessible-selection lock are conditional on them. Native operational-document pickers are not evidence available from this PG02 page. Do not inject attributes, a select, document events, ScriptData changes or a fake scope service to make that branch run. [WD] [WG] [SM]

There is also no universal “refresh session” button: [SessionDialog][SD] exposes VerifySession only for PageUnverified. Use the actual grid/search/page-navigation actions available, actual naturally triggered session checks/locks, and real controls when visible. A separately bound `GET /Account/SessionStatus?refreshWarehouseScope=true` with the actor's actual expected-account header is a legitimate server-scope observation; it does not call the page's refreshAuthorization function or update its toolbar/selects. [SS] Native navigation is server-built using current permissions and capability admission. [N]

## 5. Expected service failure versus browser errors

The exact unresolved interaction is **native stale-dialog Save after revocation/deletion (normally HTTP400/EntityNotFound) or deactivation (HTTP401/session rejection)** versus **PG02-11/zero-console-errors**. The contract literally requires zero page/console errors; it does not say zero unexpected errors. [S] [A] [P] [C]

Expected native service failures belong in a named business observation: action, status/code, rendered error/lock and unchanged SQL state. A handled response is not by itself an uncaught JavaScript exception. Nevertheless, if actual Chrome emits a console error for that request or the native client emits pageerror/unhandled rejection, the corresponding zero-error parent is false even when the business denial is correct. Do not remove it from raw events, intercept/fulfill the response, suppress error handlers, force hidden controls, move the action to APIRequestContext, or omit the affected page to obtain a PASS.

**Still needed on the real hosted Chrome target:** perform the frozen native stale-Save actions with event capture already attached; retain exact request/response and all page/console events through their UI outcome and cleanup. This source-only check does not establish that Chrome emitted any error. If it does, retain the concrete failing parent and source-bound observation for the coordinator's implementation/contract ruling; do not preemptively change the zero-error rule.

This addendum adds no framework, source changes or new parent IDs. No browser, network page, runtime, build, test, SQL or CI work was performed. **Task8 remains held; Task7 and PG02 remain incomplete.**

[C]: https://github.com/chung6a8m/MyWHMS/blob/66c2a96377ac9893a6124f8f19e7eb83986713c9/tests/postgres/CatalogContract.cs
[S]: https://github.com/chung6a8m/MyWHMS/blob/66c2a96377ac9893a6124f8f19e7eb83986713c9/docs/engineering/WHMS-PG-02.md
[A]: https://github.com/chung6a8m/MyWHMS/blob/66c2a96377ac9893a6124f8f19e7eb83986713c9/docs/acceptance/WHMS-PG-02.md
[P]: https://github.com/chung6a8m/MyWHMS/blob/66c2a96377ac9893a6124f8f19e7eb83986713c9/docs/superpowers/plans/2026-12-13-whms-pg02-catalogs.md
[D]: https://github.com/chung6a8m/MyWHMS/blob/66c2a96377ac9893a6124f8f19e7eb83986713c9/tests/masterdata/Browser/exact-decimal.mjs
[X]: https://github.com/chung6a8m/MyWHMS/blob/66c2a96377ac9893a6124f8f19e7eb83986713c9/tests/masterdata/Browser/master-grid-excel.mjs
[PR]: https://github.com/chung6a8m/MyWHMS/blob/66c2a96377ac9893a6124f8f19e7eb83986713c9/src/MyWHMS.Web/Modules/MasterData/Product/ProductRow.cs
[UR]: https://github.com/chung6a8m/MyWHMS/blob/66c2a96377ac9893a6124f8f19e7eb83986713c9/src/MyWHMS.Web/Modules/MasterData/ProductUnitConversion/ProductUnitConversionRow.cs
[CR]: https://github.com/chung6a8m/MyWHMS/blob/66c2a96377ac9893a6124f8f19e7eb83986713c9/src/MyWHMS.Web/Modules/MasterData/Customer/CustomerRow.cs
[VR]: https://github.com/chung6a8m/MyWHMS/blob/66c2a96377ac9893a6124f8f19e7eb83986713c9/src/MyWHMS.Web/Modules/MasterData/Vendor/VendorRow.cs
[W]: https://github.com/chung6a8m/MyWHMS/blob/66c2a96377ac9893a6124f8f19e7eb83986713c9/src/MyWHMS.Web/Modules/MasterData/Warehouse/WarehouseRow.cs
[WS]: https://github.com/chung6a8m/MyWHMS/blob/66c2a96377ac9893a6124f8f19e7eb83986713c9/src/MyWHMS.Web/Modules/WarehouseSecurity/Services/WarehouseScope.cs
[WD]: https://github.com/chung6a8m/MyWHMS/blob/66c2a96377ac9893a6124f8f19e7eb83986713c9/src/MyWHMS.Web/Modules/MasterData/Warehouse/WarehouseDialog.tsx
[WG]: https://github.com/chung6a8m/MyWHMS/blob/66c2a96377ac9893a6124f8f19e7eb83986713c9/src/MyWHMS.Web/Modules/MasterData/Warehouse/WarehouseGrid.tsx
[WH]: https://github.com/chung6a8m/MyWHMS/blob/66c2a96377ac9893a6124f8f19e7eb83986713c9/src/MyWHMS.Web/Modules/MasterData/Warehouse/RequestHandlers/WarehouseSaveHandler.cs
[WC]: https://github.com/chung6a8m/MyWHMS/blob/66c2a96377ac9893a6124f8f19e7eb83986713c9/tests/postgres/WarehouseScopeCases.cs
[EG]: https://github.com/chung6a8m/MyWHMS/blob/66c2a96377ac9893a6124f8f19e7eb83986713c9/src/MyWHMS.Web/Modules/Common/ExcelExportGrid.ts
[SM]: https://github.com/chung6a8m/MyWHMS/blob/66c2a96377ac9893a6124f8f19e7eb83986713c9/src/MyWHMS.Web/Modules/Common/Authentication/SessionManager.ts
[SD]: https://github.com/chung6a8m/MyWHMS/blob/66c2a96377ac9893a6124f8f19e7eb83986713c9/src/MyWHMS.Web/Modules/Common/Authentication/SessionDialog.ts
[SF]: https://github.com/chung6a8m/MyWHMS/blob/66c2a96377ac9893a6124f8f19e7eb83986713c9/src/MyWHMS.Web/Modules/Common/Authentication/SessionRequestFilter.cs
[SS]: https://github.com/chung6a8m/MyWHMS/blob/66c2a96377ac9893a6124f8f19e7eb83986713c9/src/MyWHMS.Web/Modules/Membership/Account/AccountPage.Session.cs
[N]: https://github.com/chung6a8m/MyWHMS/blob/66c2a96377ac9893a6124f8f19e7eb83986713c9/src/MyWHMS.Web/Modules/Common/Navigation/NavigationModelFactory.cs
[H]: https://github.com/chung6a8m/MyWHMS/blob/66c2a96377ac9893a6124f8f19e7eb83986713c9/docs/superpowers/plans/2026-12-14-whms-pg02-http-native-binding-addendum.md
[HD]: https://github.com/chung6a8m/MyWHMS/blob/66c2a96377ac9893a6124f8f19e7eb83986713c9/docs/superpowers/plans/2026-12-14-whms-pg02-http-recovery-ledger-draft.md
