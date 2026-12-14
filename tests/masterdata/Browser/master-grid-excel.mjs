import assert from "node:assert/strict";
import { mkdir, writeFile } from "node:fs/promises";
import { join } from "node:path";
import { pathToFileURL } from "node:url";

let input = "";
for await (const chunk of process.stdin) input += chunk;
const { address, password, fixture: grids } = JSON.parse(input);
const base = new URL(address);
assert.equal(base.hostname, "127.0.0.1");
assert.equal(base.protocol, "http:");
assert.match(password, /^[a-f0-9]{32}$/);

const { chromium } = await import(pathToFileURL(process.env.MYWHMS_BROWSER_PLAYWRIGHT));
const directory = join(process.env.MYWHMS_BROWSER_REPORT, "master-grid-excel");
const receipt = { status: "failed", checks: [], pageErrors: [], consoleErrors: [], consoleWarnings: [] };
await mkdir(directory, { recursive: true });
const browser = await chromium.launch({ channel: "chrome", headless: true });
receipt.chrome = browser.version();
const context = await browser.newContext({ viewport: { width: 1440, height: 900 } });
context.on("page", observed => {
    observed.on("pageerror", error => receipt.pageErrors.push(error.message.replaceAll(password, "[redacted]")));
    observed.on("console", message => {
        if (message.type() === "error") receipt.consoleErrors.push(message.text().replaceAll(password, "[redacted]"));
        if (message.type() === "warning") receipt.consoleWarnings.push(message.text().replaceAll(password, "[redacted]"));
    });
});
const page = await context.newPage();
page.setDefaultTimeout(10000);

try {
    await page.goto(new URL("Account/Login", base).href);
    await page.locator('input[name="Username"]').fill("admin");
    await page.locator('input[name="Password"]').fill(password);
    await Promise.all([page.waitForURL(url => url.pathname === "/"), page.locator('#LoginPanel button[type="submit"]').click()]);
    for (const culture of ["vi-VN", "en-US"]) {
        await context.addCookies([{ name: "LanguagePreference", value: culture, url: base.href }]);
        for (const grid of grids) {
            const title = `${culture} ${grid.Path}`;
            const key = `/Services/${grid.Path}`;
            const expectedList = page.waitForResponse(response => response.url().endsWith(`${key}/List`));
            await page.goto(new URL(grid.Path, base).href);
            assert.equal((await expectedList).status(), 200, title);
            assert.equal(await page.locator("html").getAttribute("lang"), culture, title);
            if (grid.ParentId) {
                const filter = page.locator(`[data-qffield="${grid.ParentField}"] .select2-choice:visible`);
                await filter.click();
                const options = page.locator(".select2-drop:visible");
                await options.locator(".select2-input").fill(grid.ParentName);
                await Promise.all([
                    page.waitForResponse(response => response.url().endsWith(`${key}/List`) &&
                        String(response.request().postDataJSON().EqualityFilter?.[grid.ParentField]) === String(grid.ParentId)),
                    options.getByText(grid.ParentName, { exact: true }).click()
                ]);
            } else if (grid.Search) {
                await Promise.all([
                    page.waitForResponse(response => response.url().endsWith(`${key}/List`) &&
                        response.request().postDataJSON().ContainsText === grid.Search),
                    page.locator("input.s-QuickSearchInput").fill(grid.Search)
                ]);
            }

            const [exportRequest, download] = await Promise.all([
                context.waitForEvent("request", request => new URL(request.url()).pathname.endsWith(`${key}/ListExcel`)),
                page.waitForEvent("download"),
                page.locator(".s-Toolbar .export-xlsx-button").click()
            ]);
            const payload = JSON.parse(new URLSearchParams(exportRequest.postData()).get("request"));
            assert.equal(payload.Skip, 0, title);
            assert.equal(payload.Take, 0, title);
            assert.ok(payload.ExportColumns.includes(grid.Column), title);
            if (grid.Search) assert.equal(payload.ContainsText, grid.Search, title);
            if (grid.ParentId) assert.equal(String(payload.EqualityFilter[grid.ParentField]), String(grid.ParentId), title);
            assert.match(download.suggestedFilename(), /\.xlsx$/, title);
            assert.equal(await download.failure(), null, title);
            await download.saveAs(join(directory, `${culture}-${grid.Path.replace("/", "-")}.xlsx`));
            receipt.checks.push(title);
            console.log(`PASS 06A-MASTER-XLSX-01 Chrome ${title} downloads from the normal toolbar`);
        }
    }
    assert.deepEqual(receipt.pageErrors, []);
    if (process.env.MYWHMS_PG02_BROWSER === "1") assert.deepEqual(receipt.consoleErrors, []);
    receipt.status = "passed";
} catch (error) {
    receipt.error = error.stack.replaceAll(password, "[redacted]");
    await page.screenshot({ path: join(directory, "failure.png") }).catch(() => {});
    throw error;
} finally {
    await writeFile(join(directory, "browser.json"), JSON.stringify(receipt, null, 2));
    await browser.close();
}
