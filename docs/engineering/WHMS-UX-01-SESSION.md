# WHMS-UX-01 authentication and session recovery

The implementation uses ASP.NET Core 10 and Serenity 10.12.1. The increment starts from `f5d4e8a55e888a1eee55fad20a582a969c022942`. See the [acceptance contract](../acceptance/WHMS-UX-01.md) and the [operator guide](../guides/SESSION-RECOVERY-GUIDE.md).

## HTTP contract

The runtime uses `.AspNetAuth`, a 30-minute authentication ticket and sliding expiration. ASP.NET Core validates the ticket and MyWHMS verifies that the principal is active. A global MVC filter recognizes effective protected Serenity action metadata and runs before antiforgery. Serenity still authorizes the action. Transaction-bound business services authorize the requested warehouses, revisions and operation identities.

| Condition | Response and handling |
|---|---|
| Missing or expired authentication on a protected service | HTTP 401 with Serenity `NotLoggedIn`. The browser retains the editor and opens the recovery dialog. |
| Inactive account with a previously issued ticket | HTTP 401 with `NotLoggedIn` for existing service consumers and `AccountInactive` in the session response header. Native account deactivation clears the cookie. |
| Active ticket owned by another account | HTTP 409 with `AccountChanged` before the action when the originating page supplied its expected identity. The browser isolates the old page. |
| Valid ticket and missing or rejected antiforgery | HTTP 400 with `AntiforgeryRejected` on protected services. The browser reports a token error. |
| Functional or warehouse denial | Native `AccessDenied`, `WarehouseScopeDenied` or the operation's existing not-found semantics. |
| Validation or stale revision | Native service error and existing command and revision handling. |
| Dispatch followed by connection loss or an unexpected acknowledgement | The outcome is unknown. Resolve the recorded result before retrying. |

`GET /Account/SessionStatus` returns the current stable identifier and available issue and expiry timestamps. The cookie handler suppresses sliding renewal for this passive endpoint via `OnCheckSlidingExpiration`. Responses use `no-store`. Context refresh can issue the native `CSRF-TOKEN` cookie for the current principal, return the user's fresh Serenity definition and return the IDs and names of currently readable warehouses when an open document needs them. User definition and warehouse choices require a matching expected identity and a live ticket. Subsequent protected calls still validate antiforgery.

Modal recovery submits to native `/Account/Login` with the existing password validator, claim creation, rate limiter and cookie issuance. The expected account is compared with the validated principal before issuance. The next session response must confirm the same identity and refresh CSRF and authorization context. The browser updates Serenity's `RemoteData.UserData` with `setScriptData` and asks native toolbars to update their controls. An action rejected by the fresh effective service permissions is blocked locally before dispatch. Registered warehouse editors, documents and selected attachment owners are compared to current grants. Warehouse pickers replace their choices from the refreshed grants and retain an authorized selection and its draft lines. Stock Adjustments scope-check the warehouses used by the current adjustment kind. Purchase and sales return drafts track the warehouse of the current source, clear it when the source is cleared, and reload the source choices from the scoped list after recovery. An inaccessible warehouse locks the old content. Requests are still checked by the server.

## Browser behavior

The Razor page captures the server-confirmed user and ticket timing. A mutation preflights when the snapshot is 60 seconds old, the known ticket elapsed, or a check is outstanding. Known locks block protected requests. A failed connection check is reported separately. Visibility, authentication failures and cross-tab notices can trigger a check. Concurrent checks share a promise. Browser account binding is a consistency condition. The authenticated principal comes from the server cookie.

The dialog keeps the underlying form and editor instance in tab memory. If the account changes or permission is revoked, the dialog obscures old content until the original account and current grants are confirmed. Successful recovery restores focus to the connected element that previously held it. Tabs receive an account-context change signal through BroadcastChannel and confirm the shared context independently. A notice during an earlier status check invalidates that check and queues a fresh one. Application downloads use a bound URL and retain native link or form submission. A stale download launch verifies the session before a second explicit click opens the browser window.

The client does not replay mutations. Stock actions guard before allocating an operation identity. Existing account-bound operation storage and durable receipts support **Check outcome** after dispatch and a lost acknowledgement. Ordinary saves without operation identity require checking the recorded state before another attempt. Tab close, reload and browser failure end in-memory draft preservation. A changed username can prevent the older page from re-authenticating in place with its original username.

## Call-path inventory

| Surface | Disposition | Integration |
|---|---|---|
| Generated services, native grids, entity dialogs, Administration, Todo and profile JSON | COVERED_BY_SHARED_ADAPTER and COVERED_BY_NATIVE_HANDLER | Native service calls, application fetch adapter, and Serenity's not-logged-in hook. |
| Commercial and stock document dialogs | REQUIRES_EXPLICIT_INTEGRATION | Account and scope context, stock guard and existing operation recovery. |
| Lookup, autocomplete, form metadata and remote data | COVERED_BY_SHARED_ADAPTER | Async dynamic fetches and Serenity's supported synchronous JSON script-data hook. Script-tag assets retain normal checks. |
| Dashboard and warehouse reports | COVERED_BY_SHARED_ADAPTER | JSON requests use the shared transport. Export and print integrate bound navigation separately. |
| Excel, print, PDF and downloads | REQUIRES_EXPLICIT_INTEGRATION | Bound form or link and existing server permissions. |
| Warehouse attachments and profile avatar upload | COVERED_BY_SHARED_ADAPTER | Same-origin multipart requests use the shared fetch adapter. The avatar image URL is bound separately. |
| Native login, signout and public assets | NOT_APPLICABLE | Existing account routes and page navigation. |

## Source mapping

- Startup, SessionRequestFilter and AccountPage.Session handle cookie events, filter ordering, binding and context refresh.
- AccountPage and UserDataScript reuse native authentication and build current Serenity permissions.
- ScriptInit, SessionManager and SessionDialog handle transport, modal, focus and tabs.
- CommercialDialog and the document editors preserve stock operation identity and declare visible warehouse context.
- Tests/session uses the published runtime, real HTTP, installed Chrome and independent LocalDB reads. The clock override is composed inside the test host.
