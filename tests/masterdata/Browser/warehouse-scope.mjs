import assert from "node:assert/strict";
import { mkdir, readFile, writeFile } from "node:fs/promises";
import { join } from "node:path";
import { pathToFileURL } from "node:url";
import { createInterface } from "node:readline";

// PG02 only: actual native navigation, grid and stale Save; privileged native
// services are setup, not substitutes for actor UI. No cookie/credential bytes
// are written to receipts. Whole-suite error parents belong to finalization.
assert.equal(process.env.MYWHMS_PG02_SQL_OBSERVE, "1");
const reader = createInterface({ input: process.stdin, crlfDelay: Infinity });
const lines = reader[Symbol.asyncIterator]();
const first = await lines.next();
assert.equal(first.done, false);
const { address, password } = JSON.parse(first.value);
const base = new URL(address);
assert.equal(base.hostname, "127.0.0.1");
assert.equal(base.protocol, "http:");
assert.ok(/^[a-f0-9]{32}$/.test(password), "Synthetic password shape");
const directory = process.env.MYWHMS_BROWSER_REPORT;
const playwrightPath = pathToFileURL(process.env.MYWHMS_BROWSER_PLAYWRIGHT);
const { chromium } = await import(playwrightPath);
const { version: playwright } = JSON.parse(await readFile(new URL("./package.json", playwrightPath), "utf8"));
const receipt = { status: "failed", node: process.version, playwright, viewport: { width: 1440, height: 900 },
    consoleErrors: [], consoleWarnings: [], pageErrors: [], checks: [],
    chromiumErrors: [], runtimeErrors: [], updates: [] };
const names = ["PG02 Browser Scope A", "PG02 Browser Scope B"];
const original = "PG02 browser scope original";
const username = "pg02browserscope";
const permissions = ["MasterData:Read", "Warehouse:View", "Warehouse:Create", "Warehouse:Update", "Warehouse:Delete", "Warehouse:Export"];
const warehouse = "/MasterData/Warehouse";
const product = "/MasterData/Product";
const warehouseService = "/Services/MasterData/Warehouse/";
const grantService = "WarehouseSecurity/UserWarehouseGrant";
let browser, admin, actor, currentCheck = "startup";
await mkdir(directory, { recursive: true });

try {
    browser = await chromium.launch({ channel: "chrome", headless: true });
    receipt.chrome = browser.version();
    admin = await createClient("admin", "admin");
    currentCheck = "native fixture setup";
    const adminGrant = await grant(1, null, true);
    const a = asId((await native(admin, "MasterData/Warehouse/Create", { Entity: { Name: names[0], Description: original } })).EntityId);
    const b = asId((await native(admin, "MasterData/Warehouse/Create", { Entity: { Name: names[1], Description: original } })).EntityId);
    assert.notEqual(a, b);
    const actorId = asId((await native(admin, "Administration/User/Create", { Entity: {
        Username: username, DisplayName: "PG02 browser scope actor", Email: username + "@example.invalid",
        Password: password, PasswordConfirm: password
    } })).EntityId);
    await setPermissions(actorId, permissions);
    await native(admin, grantService + "/Delete", { EntityId: adminGrant });
    await observeGrid("admin-empty", admin, [], [], "navigate");
    await grant(1, null, true);

    actor = await createClient("ordinary", username);
    assert.equal(actor.id, actorId);
    assert.ok(actor.initialCookie !== admin.initialCookie, "Distinct browser authentication contexts");
    await observeGrid("actor-empty", actor, [], [], "navigate");
    let specific = await grant(actorId, a, false);
    await observeGrid("actor-specific", actor, [a], [names[0]], "reload");

    currentCheck = "actor-revoked-save";
    const revokedEdit = await openEdit(actor, a, names[0], "PG02 stale revoke must not persist");
    await native(admin, grantService + "/Delete", { EntityId: specific });
    await observe(currentCheck, actor, { staleSave: await staleSave(actor, revokedEdit, "revoked") });
    await returnToGrid("actor-revoked-grid", actor, [], []);

    specific = await grant(actorId, a, false);
    await observeGrid("actor-restored", actor, [a], [names[0]], "reload");
    await grant(actorId, null, true);
    await observeGrid("actor-all", actor, [a, b], names, "reload");

    currentCheck = "actor-deleted-save";
    const deletedEdit = await openEdit(actor, b, names[1], "PG02 stale deletion must not persist");
    await native(admin, "MasterData/Warehouse/Delete", { EntityId: b });
    await observe(currentCheck, actor, { staleSave: await staleSave(actor, deletedEdit, "deleted") });
    await returnToGrid("actor-deleted-grid", actor, [a], [names[0]]);

    currentCheck = "actor-no-export";
    await setPermissions(actorId, permissions.filter(x => x !== "Warehouse:Export"));
    await observeGrid(currentCheck, actor, [a], [names[0]], "reload", false);

    // Fresh Product navigation uses a real sidebar link. View removal is checked
    // on a freshly constructed permitted page; no assertion of hot button removal.
    await navigate(actor, product);
    await setPermissions(actorId, permissions.filter(x => x !== "Warehouse:View"));
    currentCheck = "actor-no-view";
    await actor.page.reload();
    await actor.page.locator(".slick-header-columns .slick-header-column").first().waitFor();
    const noView = await navigation(actor);
    assert.equal(noView.warehouse, false);
    assert.equal(noView.product, true);
    const deniedStatus = await scopeStatus(actor, [], []);
    await observe(currentCheck, actor, { navigation: noView, scopeStatus: deniedStatus,
        pagePath: new URL(actor.page.url()).pathname, userData: await userData(actor) });
    await setPermissions(actorId, permissions);
    await actor.page.reload();
    await observeGrid("actor-permissions-restored", actor, [a], [names[0]], "navigate");

    currentCheck = "actor-inactive-save";
    const inactiveEdit = await openEdit(actor, a, names[0], "PG02 stale inactive must not persist");
    await native(admin, "Administration/User/Update", { EntityId: actorId, Entity: { IsActive: 0 } });
    const inactive = await staleSave(actor, inactiveEdit, "inactive");
    await observe(currentCheck, actor, { staleSave: inactive });

    currentCheck = "actor-reactivated-old-cookie";
    await native(admin, "Administration/User/Update", { EntityId: actorId, Entity: { IsActive: 1 } });
    const oldStatus = await actor.context.request.get(new URL("Account/SessionStatus?refreshWarehouseScope=true", base).href,
        { headers: { "X-MyWHMS-Account": String(actorId) }, timeout: 10000 });
    assert.equal(oldStatus.status(), 200);
    const oldData = await oldStatus.json();
    assert.equal(oldData.UserId, "", "Account reactivation must not revive the original signed-out session");
    assert.ok((await authCookie(actor)) === undefined, "Old actor auth cookie must be absent");
    assert.equal(actor.loginCalls, 1);
    const lock = await sessionLock(actor);
    await observe(currentCheck, actor, { oldSession: { status: oldStatus.status(), userId: oldData.UserId,
        accountInactive: oldData.AccountInactive, lock, hasAuthCookie: false } });
    receipt.status = "passed";
} catch (error) {
    receipt.failure = { check: currentCheck, detail: redact(String(error)) };
    for (const c of [admin, actor]) if (c)
        await c.page.screenshot({ path: join(directory, "failure-" + c.key + ".png") }).catch(() => {});
    console.error("FAIL " + currentCheck + ": " + receipt.failure.detail);
    process.exitCode = 1;
} finally {
    try {
        if (browser) {
            await browser.close();
            receipt.browserClosed = true;
        }
    } finally {
        await writeFile(join(directory, "warehouse-scope-browser.json"), JSON.stringify(receipt, null, 2) + "\n");
        reader.close();
        process.stdin.destroy();
    }
}

function redact(value) {
    let safe = String(value).replaceAll(password, "[redacted]");
    for (const c of [admin, actor]) if (c?.initialCookie) safe = safe.replaceAll(c.initialCookie, "[redacted-cookie]");
    return safe;
}
function asId(value) {
    assert.ok(typeof value === "number" || (typeof value === "string" && /^[1-9]\d*$/.test(value)));
    const id = Number(value);
    assert.ok(Number.isSafeInteger(id) && id > 0 && id <= 2147483647);
    return id;
}
function sorted(values) { return [...values].sort((a, b) => a - b); }
async function authCookie(c) {
    return (await c.context.cookies(base.href)).find(x => x.name === ".AspNetAuth")?.value;
}
// Observe the original network and logging channels without altering requests,
// responses or the Playwright listeners. Never store raw payloads or headers.
async function observeChromium(c) {
    const session = await c.context.newCDPSession(c.page);
    const pathOf = value => {
        const url = URL.parse(value);
        return url?.origin === base.origin ? redact(url.pathname) : null;
    };
    session.on("Network.requestWillBeSent", ({ requestId, request }) => {
        if (pathOf(request.url) !== warehouseService + "Update") return;
        let postedId = null;
        try { postedId = Number(JSON.parse(request.postData).EntityId); }
        catch { /* Missing or malformed POST evidence cannot satisfy the validator. */ }
        receipt.updates.push({ requestId, actor: c.key, check: currentCheck, method: request.method,
            path: pathOf(request.url), postedId, responses: 0 });
    });
    session.on("Network.responseReceived", ({ requestId, response }) => {
        const target = receipt.updates.find(x => x.actor === c.key && x.requestId === requestId);
        if (target) {
            target.responses++;
            target.status = response.status;
            target.responsePath = pathOf(response.url);
            target.responseCheck = currentCheck;
        }
    });
    session.on("Log.entryAdded", ({ entry }) => {
        if (entry.level === "error")
            receipt.chromiumErrors.push({ actor: c.key, check: currentCheck, source: entry.source,
                requestId: entry.networkRequestId ?? null, resourcePath: pathOf(entry.url), text: redact(entry.text) });
    });
    session.on("Runtime.consoleAPICalled", ({ type }) => {
        if (type === "error" || type === "assert")
            receipt.runtimeErrors.push({ actor: c.key, check: currentCheck, type });
    });
    session.on("Runtime.exceptionThrown", () =>
        receipt.runtimeErrors.push({ actor: c.key, check: currentCheck, type: "exception" }));
    await session.send("Network.enable");
    await session.send("Log.enable");
    await session.send("Runtime.enable");
}
async function createClient(key, name) {
    const context = await browser.newContext({ viewport: receipt.viewport });
    const c = { key, context, username: name, loginCalls: 0, nativeUserData: [] };
    context.on("page", p => {
        p.on("pageerror", e => receipt.pageErrors.push({ actor: key, check: currentCheck, text: redact(e.message) }));
        p.on("console", m => {
            if (m.type() === "error") {
                // Always append the event. Attribute the resource independently from the active check.
                const event = { actor: key, check: currentCheck, text: redact(m.text()), actorPage: p === c.page };
                receipt.consoleErrors.push(event);
                const url = URL.parse(m.location().url);
                // Keep query strings, fragments, credentials and non-application URLs out of the receipt.
                event.resourcePath = url?.origin === base.origin ? redact(url.pathname) : null;
            }
            if (m.type() === "warning") receipt.consoleWarnings.push({ actor: key, text: redact(m.text()) });
        });
        p.on("response", r => {
            const path = new URL(r.url()).pathname;
            if (/\/DynamicData\/RemoteData\.UserData$/i.test(path)) {
                // Retain only the safe authorization projection from actual page traffic.
                c.nativeUserData.push((async () => {
                    const headers = await r.request().allHeaders();
                    return { path, status: r.status(), accountHeader: headers["x-mywhms-account"] ?? null,
                        data: r.status() === 200 ? projectUserData(await r.json()) : null };
                })().catch(error => ({ path, status: r.status(), captureError: error.name ?? "CaptureError" })));
            }
        });
    });
    await context.addCookies([{ name: "LanguagePreference", value: "vi-VN", url: base.href }]);
    c.page = await context.newPage();
    await observeChromium(c);
    c.page.setDefaultTimeout(10000);
    await c.page.goto(new URL("Account/Login", base).href);
    await c.page.locator('input[name="Username"]:visible').fill(name);
    await c.page.locator('input[name="Password"]:visible').fill(password);
    c.loginCalls++;
    await Promise.all([c.page.waitForURL(u => u.pathname === "/"),
        c.page.locator('#LoginPanel button[type="submit"]').click()]);
    await c.page.locator("#s-sidebar").waitFor();
    c.id = asId(await c.page.locator('meta[name="whms-account"]').getAttribute("content"));
    assert.equal(await c.page.locator('meta[name="username"]').getAttribute("content"), name);
    c.initialCookie = await authCookie(c);
    assert.ok(c.initialCookie, "Real browser authentication cookie is required");
    return c;
}
async function native(c, route, body) {
    const token = (await c.context.cookies(base.href)).find(x => x.name === "CSRF-TOKEN");
    assert.ok(token);
    const response = await c.context.request.post(new URL("Services/" + route, base).href, {
        headers: { "X-CSRF-TOKEN": decodeURIComponent(token.value), "X-MyWHMS-Account": String(c.id) },
        data: body, timeout: 10000
    });
    const result = await response.json();
    assert.equal(response.status(), 200, "Native setup " + route);
    assert.equal(result.Error?.Code, undefined, "Native setup " + route);
    return result;
}
async function grant(user, id, all) {
    return asId((await native(admin, grantService + "/Create", {
        Entity: { UserId: user, WarehouseId: id, AllWarehouses: all }
    })).EntityId);
}
async function setPermissions(user, keys) {
    await native(admin, "Administration/UserPermission/Update", {
        UserID: user, Permissions: keys.map(PermissionKey => ({ PermissionKey, Granted: true }))
    });
}
function routeLink(c, route) {
    return c.page.locator('#s-sidebar a.s-sidebar-link[href$="' + route + '"], #s-sidebar a.s-sidebar-link[href$="' + route + '/"]');
}
async function navigate(c, route) {
    const link = routeLink(c, route);
    assert.equal(await link.count(), 1, "Exactly one actual sidebar link: " + route);
    if (!await link.isVisible()) {
        const parent = link.locator("xpath=../../..").locator(":scope > a.s-sidebar-link[data-bs-toggle='collapse']");
        await parent.click();
    }
    await link.waitFor();
    await Promise.all([c.page.waitForURL(u => u.pathname.replace(/\/$/, "") === route), link.click()]);
}
async function navigation(c) {
    const paths = await c.page.locator("#s-sidebar a.s-sidebar-link").evaluateAll(links =>
        links.map(a => a.getAttribute("href")).filter(h => h && !h.startsWith("#"))
            .map(h => new URL(h, document.baseURI).pathname.replace(/\/$/, "")));
    const unported = paths.filter(p => /\/(Purchasing|Sales|Inventory|Reports|WarehouseOperations)\//i.test(p));
    assert.deepEqual(unported, [], "Unported navigation must be absent");
    return { paths, warehouse: paths.includes(warehouse), product: paths.includes(product), unported };
}
function projectUserData(body) {
    return { userId: asId(body.UserId), username: body.Username, isAdmin: body.IsAdmin === true,
        permissions: Object.keys(body.Permissions ?? {}).filter(k => body.Permissions[k] === true).sort() };
}
async function userData(c) {
    // Explicit bound server supplement, not a synthetic page bootstrap or a
    // substitute for the actual navigation and native grid observations.
    const response = await c.context.request.get(new URL("DynamicData/RemoteData.UserData", base).href,
        { headers: { "X-MyWHMS-Account": String(c.id) }, timeout: 10000 });
    assert.equal(response.status(), 200);
    const body = await response.json();
    assert.equal(asId(body.UserId), c.id);
    assert.equal(body.Username, c.username);
    const projected = projectUserData(body);
    assert.equal(projected.isAdmin, false, "Restricted PostgreSQL uses explicit capability keys, even for admin");
    const nativeRequests = await Promise.all([...c.nativeUserData]);
    return { ...projected, source: "bound-dynamic-data-supplement", nativeRequests };
}
async function scopeStatus(c, ids, expectedNames) {
    const response = await c.context.request.get(new URL("Account/SessionStatus?refreshWarehouseScope=true", base).href,
        { headers: { "X-MyWHMS-Account": String(c.id) }, timeout: 10000 });
    assert.equal(response.status(), 200);
    const data = await response.json();
    assert.equal(data.UserId, String(c.id));
    assert.equal(data.AccountInactive, false);
    assert.deepEqual(data.Warehouses.map(x => asId(x.Id)), ids);
    assert.deepEqual(data.Warehouses.map(x => x.Name), expectedNames);
    return { status: response.status(), userId: data.UserId, accountInactive: data.AccountInactive,
        rows: data.Warehouses.map(x => ({ id: asId(x.Id), name: x.Name })) };
}
// Only after the stale Save, visible error, screenshot and SQL acknowledgement.
// Reloading the edit route reopens the panel and can trigger another Retrieve.
async function returnToGrid(check, c, ids, expectedNames) {
    currentCheck = check;
    await c.page.getByText("OK", { exact: true }).filter({ visible: true }).click();
    await navigate(c, product);
    await c.page.locator(".slick-header-columns .slick-header-column").first().waitFor();
    await observeGrid(check, c, ids, expectedNames, "navigate");
}
async function observeGrid(check, c, ids, expectedNames, method, exportVisible = true) {
    currentCheck = check;
    const [response] = await Promise.all([
        c.page.waitForResponse(r => new URL(r.url()).pathname === warehouseService + "List" && r.request().method() === "POST"),
        method === "navigate" ? navigate(c, warehouse) : c.page.reload()
    ]);
    const body = await response.json();
    assert.equal(response.status(), 200);
    assert.equal(body.Error?.Code, undefined);
    assert.deepEqual(sorted(body.Entities.map(x => asId(x.Id))), sorted(ids));
    assert.deepEqual(body.Entities.map(x => x.Name).sort(), [...expectedNames].sort());
    await c.page.locator(".slick-header-columns .slick-header-column").first().waitFor();
    assert.equal(await saveButton(c).count(), 0, "The edit panel must not cover the real Warehouse grid");
    // WarehouseColumns renders two edit links per row (Id, Name). Compare
    // both cells together, including cardinality, before accepting the grid.
    const expectedRows = ids.map((id, i) => ({ id, name: expectedNames[i] }));
    const rendered = await c.page.waitForFunction(expected => {
        const rows = Array.from(document.querySelectorAll(".slick-row"), row =>
            Array.from(row.querySelectorAll(".s-EditLink"), link =>
                link.getClientRects().length ? link.innerText.trim() : null));
        if (rows.length !== expected.length || !expected.every(({ id, name }) =>
            rows.some(cells => cells.length === 2 && cells[0] === String(id) && cells[1] === name)))
            return false;
        return rows.map(([id, name]) => ({ id: Number(id), name }));
    }, expectedRows);
    let renderedRows;
    try { renderedRows = await rendered.jsonValue(); }
    finally { await rendered.dispose(); }
    assert.deepEqual(renderedRows.slice().sort((a, b) => a.id - b.id), expectedRows.slice().sort((a, b) => a.id - b.id));
    const toolbar = c.page.locator(".s-Toolbar .export-xlsx-button:visible");
    if (exportVisible) await toolbar.waitFor();
    else assert.equal(await toolbar.count(), 0);
    const nav = await navigation(c);
    assert.equal(nav.warehouse, true);
    const cookie = await authCookie(c);
    assert.ok(cookie === c.initialCookie, "Do not replace the existing login");
    const headers = await response.request().allHeaders();
    assert.equal(headers["x-mywhms-account"], String(c.id));
    assert.ok(requestUsedCookie(headers.cookie, c.initialCookie));
    const scope = await scopeStatus(c, ids, expectedNames);
    await observe(check, c, { pagePath: new URL(c.page.url()).pathname, method, navigation: nav,
        grid: { status: response.status(), route: warehouseService + "List",
            rows: body.Entities.map(x => ({ id: asId(x.Id), name: x.Name })), renderedRows,
            renderedNames: renderedRows.map(x => x.name),
            exportVisible: await toolbar.count() === 1, accountHeader: headers["x-mywhms-account"], sameInitialRequestCookie: true },
        scopeStatus: scope, userData: await userData(c) });
}
function requestUsedCookie(header, value) {
    return typeof header === "string" && header.split(/;\s*/).some(x => x === ".AspNetAuth=" + value);
}
function saveButton(c) { return c.page.locator(".save-and-close-button:visible"); }
function description(c) { return c.page.locator('input[name="Description"]:visible, textarea[name="Description"]:visible'); }
async function openEdit(c, id, name, unsaved) {
    const row = c.page.locator(".slick-row").filter({ has: c.page.getByText(name, { exact: true }) });
    await row.waitFor();
    const [response] = await Promise.all([
        c.page.waitForResponse(r => new URL(r.url()).pathname === warehouseService + "Retrieve" && r.request().method() === "POST"),
        row.locator(".s-EditLink:visible").and(c.page.getByText(name, { exact: true })).click()
    ]);
    const result = await response.json();
    assert.equal(response.status(), 200);
    assert.equal(asId(result.Entity.Id), id);
    assert.equal(result.Entity.Name, name);
    assert.equal(result.Entity.Description, original);
    await saveButton(c).waitFor();
    await description(c).fill(unsaved);
    assert.equal(await description(c).inputValue(), unsaved);
    await c.page.screenshot({ path: join(directory, currentCheck + "-before.png") });
    return { id, name, unsaved, original };
}
async function sessionLock(c) {
    const lock = c.page.locator(".whms-session-dialog.whms-session-isolated[open]");
    await lock.waitFor();
    const title = await lock.locator("#WhmsSessionTitle").innerText();
    const detail = await lock.locator("#WhmsSessionDetail").innerText();
    assert.ok(title && detail);
    return { title, detail, isolated: true };
}
async function staleSave(c, edit, kind) {
    assert.equal(await description(c).inputValue(), edit.unsaved, "Retain the actual unsaved edit");
    const before = await authCookie(c);
    assert.ok(before === c.initialCookie, "Retain original actor login before stale Save");
    const attempts = [];
    const listener = request => {
        if (new URL(request.url()).pathname === warehouseService + "Update" && request.method() === "POST")
            attempts.push(request);
    };
    c.page.on("request", listener);
    const errorCounts = () => ({ console: receipt.consoleErrors.length, page: receipt.pageErrors.length,
        chromium: receipt.chromiumErrors.length, runtime: receipt.runtimeErrors.length, updates: receipt.updates.length });
    const beforeClick = errorCounts();
    try {
        let response, lock, visibleError;
        if (kind === "inactive") {
            await saveButton(c).click();
            lock = await sessionLock(c);
            if (attempts.length) response = await attempts[0].response();
        } else {
            [response] = await Promise.all([
                c.page.waitForResponse(r => new URL(r.url()).pathname === warehouseService + "Update" && r.request().method() === "POST"),
                saveButton(c).click()
            ]);
        }
        let network = null;
        if (response) {
            assert.equal(attempts.length, 1);
            const body = await response.json();
            const request = response.request();
            assert.equal(request, attempts[0], "The response belongs to this dialog's only native Update");
            const headers = await request.allHeaders();
            const payload = request.postDataJSON();
            assert.equal(asId(payload.EntityId), edit.id);
            assert.equal(payload.Entity.Description, edit.unsaved);
            assert.equal(headers["x-mywhms-account"], String(c.id));
            assert.ok(requestUsedCookie(headers.cookie, c.initialCookie));
            const code = kind === "inactive" ? "NotLoggedIn" : "EntityNotFound";
            assert.equal(response.status(), kind === "inactive" ? 401 : 400);
            assert.equal(body.Error?.Code, code);
            const sessionError = await response.headerValue("x-mywhms-session-error");
            if (kind === "inactive") assert.equal(sessionError, "AccountInactive");
            else {
                assert.equal(sessionError, null);
                const message = body.Error.Message;
                assert.ok(message);
                const shown = c.page.getByText(message, { exact: true }).filter({ visible: true });
                await shown.waitFor();
                visibleError = redact(await shown.innerText());
                assert.equal(visibleError, redact(message));
            }
            network = { status: response.status(), code, sessionError, route: warehouseService + "Update",
                postedId: asId(payload.EntityId), postedDescription: payload.Entity.Description,
                accountHeader: headers["x-mywhms-account"], sameInitialRequestCookie: true };
        } else {
            assert.equal(kind, "inactive");
            assert.equal(attempts.length, 0, "Native lock predispatch must not be relabeled as a server Update");
            assert.ok(lock?.isolated);
        }
        await c.page.screenshot({ path: join(directory, currentCheck + "-after.png") });
        const after = await authCookie(c);
        return { kind, edit, action: "native-save-and-close-click", requestCount: attempts.length, network,
            errors: { beforeClick, afterOutcome: errorCounts() },
            visibleError: visibleError ?? null, lock: lock ?? null, cookieBeforeInitial: before === c.initialCookie,
            cookieAfterPresent: after !== undefined, cookieChanged: before !== after };
    } finally { c.page.off("request", listener); }
}
async function observe(check, c, facts) {
    const current = await authCookie(c);
    const observation = { check, actor: c.key, actorId: c.id, username: c.username, loginCalls: c.loginCalls,
        cookiePresent: current !== undefined, sameInitialCookie: current === c.initialCookie, ...facts };
    await c.page.screenshot({ path: join(directory, check + ".png") });
    console.log("PG02-SQL " + JSON.stringify(observation));
    const reply = await lines.next();
    assert.equal(reply.done, false);
    assert.equal(JSON.parse(reply.value).ok, true, "Independent scope SQL observation failed");
    receipt.checks.push({ check, status: "passed", observation });
    console.log("PASS " + check);
}
