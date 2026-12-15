import assert from "node:assert/strict";
import { createHash } from "node:crypto";
import { mkdir, readFile, writeFile } from "node:fs/promises";
import { join } from "node:path";
import { pathToFileURL } from "node:url";

let input = "";
for await (const chunk of process.stdin) input += chunk;
const { address, password, fixture } = JSON.parse(input);
const base = new URL(address);
const pg = process.env.MYWHMS_PG02_BROWSER === "1";
assert.equal(base.hostname, "127.0.0.1");
assert.equal(base.protocol, "http:");
assert.ok(/^[a-f0-9]{32}$/.test(password), "Synthetic browser password shape");
const directory = join(process.env.MYWHMS_BROWSER_REPORT, "master-grid-excel");
const receipt = { status: "failed", node: process.version, checks: [], observations: [],
    pageErrors: [], consoleErrors: [], consoleWarnings: [] };
let browser, current, title = "startup";
const warehouse = "MasterData/Warehouse";
const cultures = ["vi-VN", "en-US"];
const redact = value => String(value).replaceAll(password, "[redacted]");
await mkdir(directory, { recursive: true });

try {
    const driver = pathToFileURL(process.env.MYWHMS_BROWSER_PLAYWRIGHT);
    const { chromium } = await import(driver);
    receipt.playwright = JSON.parse(await readFile(new URL("./package.json", driver), "utf8")).version;
    browser = await chromium.launch({ channel: "chrome", headless: true });
    receipt.chrome = browser.version();
    // Keep the existing SQL Server launcher, descriptor casing and file names.
    const actors = pg ? fixture : [{ Role: "admin", Username: "admin", Grids: fixture }];
    for (const actor of actors) {
        title = actor.Role + " login";
        const context = await browser.newContext({ viewport: { width: 1440, height: 900 } });
        // Includes the service target=_blank pages. Keep the listeners until close.
        context.on("page", page => {
            page.on("pageerror", error => receipt.pageErrors.push(redact(error.message)));
            page.on("console", message => {
                if (message.type() === "error") receipt.consoleErrors.push(redact(message.text()));
                if (message.type() === "warning") receipt.consoleWarnings.push(redact(message.text()));
            });
        });
        const page = current = await context.newPage();
        page.setDefaultTimeout(15000);
        await page.goto(new URL("Account/Login", base).href);
        await page.locator('input[name="Username"]').fill(actor.Username);
        await page.locator('input[name="Password"]').fill(password);
        await Promise.all([page.waitForURL(url => url.pathname === "/"), page.locator('#LoginPanel button[type="submit"]').click()]);
        await page.locator("#s-sidebar").waitFor();
        if (pg) await verifyActor(page, actor);
        const initialCookie = await authCookie(context);
        if (pg) assert.ok(initialCookie, "Native account cookie required");
        for (const culture of cultures) {
            await context.addCookies([{ name: "LanguagePreference", value: culture, url: base.href }]);
            for (const grid of actor.Grids) {
                title = (actor.Role === "admin" ? "" : actor.Role + " ") + culture + " " + grid.Path;
                const observation = await inspectGrid(actor, context, page, culture, grid);
                if (pg) {
                    assert.ok(initialCookie === await authCookie(context), "The original login changed");
                    receipt.observations.push({ role: actor.Role, account: actor.Id, culture, path: grid.Path,
                        sameLogin: true, ...observation });
                }
                receipt.checks.push(title);
                console.log("PASS 06A-MASTER-XLSX-01 Chrome " + title);
            }
        }
        await context.close();
    }
    await browser.close();
    receipt.browserClosed = true;
    assert.deepEqual(receipt.pageErrors, []);
    if (pg) assert.deepEqual(receipt.consoleErrors, []);
    receipt.status = "passed";
} catch (error) {
    receipt.error = title + " " + redact(error.stack ?? error);
    if (current && !current.isClosed() && !title.endsWith(" login"))
        await current.screenshot({ path: join(directory, "failure.png") }).catch(() => {});
    console.error(receipt.error);
    process.exitCode = 1;
} finally {
    try {
        if (browser && !receipt.browserClosed) {
            await browser.close();
            receipt.browserClosed = true;
        }
    } finally {
        await writeFile(join(directory, "browser.json"), JSON.stringify(receipt, null, 2) + "\n");
    }
}

async function authCookie(context) {
    return (await context.cookies(base.href)).find(x => x.name === ".AspNetAuth")?.value;
}

async function verifyActor(page, actor) {
    assert.equal(await page.locator('meta[name="whms-account"]').getAttribute("content"), String(actor.Id));
    assert.equal(await page.locator('meta[name="username"]').getAttribute("content"), actor.Username);
}

async function denied(actor, context) {
    // The action is absent. This bound probe supplements the fresh UI observation.
    const token = (await context.cookies(base.href)).find(x => x.name === "CSRF-TOKEN");
    assert.ok(token);
    const route = "/Services/" + warehouse + "/ListExcel";
    const response = await context.request.post(new URL(route, base).href, {
        headers: { "X-MyWHMS-Account": String(actor.Id), "X-CSRF-TOKEN": decodeURIComponent(token.value) },
        data: { ExportColumns: ["Id", "Name", "Description"], Skip: 0, Take: 0 }, timeout: 10000
    });
    const code = (await response.json()).Error?.Code;
    assert.equal(response.status(), 400, title);
    assert.equal(code, "AccessDenied", title);
    return { route, status: response.status(), code };
}

async function inspectGrid(actor, context, page, culture, grid) {
    const noView = actor.Role === "no-view" && grid.Path === warehouse;
    const noExport = actor.Role === "no-export" && grid.Path === warehouse;
    const path = noView ? "MasterData/Product" : grid.Path;
    const key = "/Services/" + path;
    const list = r => new URL(r.url()).pathname === key + "/List" && r.request().method() === "POST";
    const [initial, navigation] = await Promise.all([
        page.waitForResponse(list), page.goto(new URL(path, base).href)
    ]);
    assert.equal(navigation.status(), 200, title);
    assert.equal(initial.status(), 200, title);
    assert.equal(new URL(page.url()).pathname, "/" + path, title);
    assert.equal(await page.locator("html").getAttribute("lang"), culture, title);
    await page.locator(".slick-header-columns .slick-header-column").first().waitFor();
    if (pg) await verifyActor(page, actor);
    const button = page.locator(".s-Toolbar .export-xlsx-button");
    const warehouseLinks = await page.locator('#s-sidebar a.s-sidebar-link[href$="/MasterData/Warehouse"], ' +
        '#s-sidebar a.s-sidebar-link[href$="/MasterData/Warehouse/"]').count();
    if (pg && grid.Path === warehouse) assert.equal(warehouseLinks, noView ? 0 : 1, title);
    let response = initial;
    if (grid.ParentId) {
        await page.locator('[data-qffield="' + grid.ParentField + '"] .select2-choice:visible').click();
        const options = page.locator(".select2-drop:visible");
        await options.locator(".select2-input").fill(grid.ParentName);
        [response] = await Promise.all([
            page.waitForResponse(r => list(r) &&
                String(r.request().postDataJSON().EqualityFilter?.[grid.ParentField]) === String(grid.ParentId)),
            options.getByText(grid.ParentName, { exact: true }).click()
        ]);
    } else if (grid.Search) {
        [response] = await Promise.all([
            page.waitForResponse(r => list(r) && r.request().postDataJSON().ContainsText === grid.Search),
            page.locator("input.s-QuickSearchInput").fill(grid.Search)
        ]);
    }
    assert.equal(response.status(), 200, title);
    const evidence = { pagePath: "/" + path, warehouseLinks };
    if (pg) {
        const headers = await response.request().allHeaders();
        assert.equal(headers["x-mywhms-account"], String(actor.Id), title);
        const result = await response.json();
        assert.equal(result.Error, undefined, title);
        const ids = result.Entities.map(row => row.Id);
        assert.ok(ids.every(id => Number.isSafeInteger(id) && id > 0), title);
        Object.assign(evidence, { listRoute: key + "/List", listStatus: response.status(), ids,
            accountHeader: headers["x-mywhms-account"], initialIds: (await initial.json()).Entities.map(row => row.Id) });
        if (grid.Path === warehouse && !noView) {
            const actual = result.Entities.map(row => [String(row.Id), row.Name]);
            await page.waitForFunction(expected => {
                const rows = Array.from(document.querySelectorAll(".slick-row"), row =>
                    Array.from(row.querySelectorAll(".s-EditLink"), el => el.getClientRects().length ? el.innerText.trim() : null));
                return rows.length === expected.length && expected.every(([id, name]) =>
                    rows.some(cells => cells.length === 2 && cells[0] === id && cells[1] === name));
            }, actual);
            evidence.warehouseRows = actual;
        }
    }
    if (noView || noExport) {
        if (noExport) assert.equal(await button.count(), 0, title);
        await page.screenshot({ path: join(directory, actor.Role + "-" + culture + ".png") });
        return { ...evidence, absent: noView ? "Warehouse navigation" : "Export button",
            denial: await denied(actor, context) };
    }

    await button.waitFor({ state: "visible" });
    const [request, download] = await Promise.all([
        context.waitForEvent("request", req => new URL(req.url()).pathname === key + "/ListExcel"),
        page.waitForEvent("download"), button.click()
    ]);
    const url = new URL(request.url());
    assert.equal(request.method(), "POST", title);
    assert.equal(url.origin, base.origin, title);
    const payload = JSON.parse(new URLSearchParams(request.postData()).get("request"));
    assert.equal(payload.Skip, 0, title);
    assert.equal(payload.Take, 0, title);
    assert.ok(payload.ExportColumns.includes(grid.Column), title);
    if (grid.Search) assert.equal(payload.ContainsText, grid.Search, title);
    if (grid.ParentId) assert.equal(String(payload.EqualityFilter[grid.ParentField]), String(grid.ParentId), title);
    if (pg) {
        assert.equal(url.searchParams.get("whmsAccount"), String(actor.Id), title);
        assert.equal(download.url(), request.url(), title);
    }
    assert.match(download.suggestedFilename(), /\.xlsx$/, title);
    assert.equal(await download.failure(), null, title);
    const file = (actor.Role === "admin" ? "" : actor.Role + "-") + culture + "-" + grid.Path.replace("/", "-") + ".xlsx";
    await download.saveAs(join(directory, file));
    const bytes = await readFile(join(directory, file));
    return { ...evidence, file, route: url.pathname, method: request.method(), exportAccount: url.searchParams.get("whmsAccount"),
        skip: payload.Skip, take: payload.Take, columns: payload.ExportColumns,
        search: payload.ContainsText ?? null, equality: payload.EqualityFilter ?? {},
        byteCount: bytes.length, sha256: createHash("sha256").update(bytes).digest("hex") };
}
