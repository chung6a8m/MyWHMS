# PG02-11-B · Native browser error accounting

**Owner approved option B on 2026-12-15 (UTC+07) for v2.** The Owner authorized implementation and Task 8 technical closeout once verified, followed by Task 9. This decision changes the PG02-11 console criterion prospectively. PG02 result acceptance, merge and deployment remain separate.

> Tôi phê duyệt phương án B, cho phép điều chỉnh tiêu chí nghiệm thu PG02-11 theo đề xuất trên. Giữ nguyên native UI contract và toàn bộ raw evidence. Triển khai trên nhánh v2, closeout Task 8 nếu đạt và tiếp tục Task 9.

## Binding rule

Require zero page errors, zero JavaScript runtime errors and zero console errors outside the three native Warehouse Save actions below. Require each real denial, the original authenticated actor and session, exact attempted edit, rendered outcome and independent durable SQL observations. Only an actual server response can supply this proof. A pre-dispatch lock remains distinguishable and cannot count as a 401.

| Ordinary actor action on the still-open dialog | Single POST to /Services/MasterData/Warehouse/Update | Required evidence |
|---|---|---|
| Specific grant revoked | 400 EntityNotFound | Visible matching error, unchanged persisted description, grid refresh excludes row |
| Warehouse deleted | 400 EntityNotFound | Visible matching error, row remains absent |
| Account disabled | 401 NotLoggedIn, AccountInactive | Isolated lock, unchanged data, original signed-out session stays signed out after reactivation |

Keep the complete post-close Playwright event vectors and counts for every page and driver, including the literal zero-console result. Preserve screenshots, requests, native UI observations, SQL and original logs with existing secret redaction. No response rewriting, event suppression, alternate API calls for UI actions, client changes, browser flags or hidden controls.

Replace the former literal `zero-console-errors` parent with `console-error-accounting`. Keep `zero-page-errors` and all 15 other parents. The vector remains 17 for PG02-11, 26 for Browser and 591 for Full. Each resource message, if emitted, must match exactly one observed Save on its original actor page, within the click-to-outcome counters, and match an independent Chromium network log and request ID, POST, route, row, response status and exact diagnostic. At most one such event per action. An extra, duplicate, missing counterpart, script-generated message, unknown source, different page, actor, route, response or time window fails. Validate against the bound native receipt and its SQL evidence. A successful business denial alone cannot establish this assertion.

## Impact and evidence boundary

[Prior candidate edb78a28](https://github.com/chung6a8m/MyWHMS/actions/runs/49447777327) failed Browser 24/26 and Full 589/591 under the original rule. Archive 16836489741 SHA-256 `b0ceb3ec267cac6b172ff9e5f9d5163e1fba2418d5df6e331d427c64bf2c3409` showed the three Update errors on the actual actor page in both executions. Counters advanced 0 → 1 → 2 → 3. Zero page errors. Retain that FAIL and the [first Full run](../acceptance/evidence/WHMS-PG-02-TASK8-FULL-20261215.md) unchanged.

The affected scope is the PG-only Warehouse driver, browser finalizer, contract and negative tests. Replay Http, Browser and independent Full in one pinned Ubuntu job with both Default publications. Review raw archives against both source identities, input and body hashes, the real SQL transitions, all four browser drivers, files, regression probes and cleanup. Require exact vectors, no skipped checks and successful existing CI. No application, vendor, lock, migration or SQL Server selection changes in this decision. No local runtime claim.
