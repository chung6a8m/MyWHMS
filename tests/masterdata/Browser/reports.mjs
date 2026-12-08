import assert from "node:assert/strict";
import { mkdir, writeFile } from "node:fs/promises";
import { join } from "node:path";
import { pathToFileURL } from "node:url";

let input = "";
for await (const chunk of process.stdin) input += chunk;
const { address, password, fixture } = JSON.parse(input);
const base = new URL(address);
assert.equal(base.hostname, "127.0.0.1");
assert.equal(base.protocol, "http:");
assert.match(password, /^[a-f0-9]{32}$/);

const { chromium } = await import(pathToFileURL(process.env.MYWHMS_BROWSER_PLAYWRIGHT));
const directory = join(process.env.MYWHMS_BROWSER_REPORT, "reports");
const evidence = { status: "failed", viewport: { width: 1440, height: 900 }, checks: [], consoleErrors: [], pageErrors: [] };
await mkdir(directory, { recursive: true });
const browser = await chromium.launch({ channel: "chrome", headless: true });
evidence.chrome = browser.version();
const context = await browser.newContext({ viewport: evidence.viewport });
const page = await context.newPage();
page.setDefaultTimeout(10000);
page.on("console", message => {
    if (message.type() === "error") evidence.consoleErrors.push(message.text());
});
page.on("pageerror", error => evidence.pageErrors.push(error.message));

const dashboard = page.locator("#WarehouseDashboardTable");
const table = page.locator("#WarehouseReportTable");
const warehouse = page.locator("#WarehouseReportWarehouse");

try {
    await culture("vi-VN");
    await page.goto(new URL("Account/Login", base).href);
    await page.locator('input[name="Username"]').fill("masterdataviewer");
    await page.locator('input[name="Password"]').fill(password);
    await Promise.all([page.waitForURL(url => url.pathname === "/"), page.locator('#LoginPanel button[type="submit"]').click()]);

    const firstRow = dashboard.locator(`tr[data-warehouse-id="${fixture.First}"]`);
    const secondRow = dashboard.locator(`tr[data-warehouse-id="${fixture.Second}"]`);
    await firstRow.getByText(fixture.FirstName).waitFor();
    await secondRow.getByText(fixture.SecondName).waitFor();
    assert.equal(await dashboard.locator("tbody tr").count(), 2);
    assert.equal(await dashboard.getByText(fixture.HiddenName).count(), 0);
    assert.equal(await page.locator('[data-metric="Warehouses"]').textContent(), "2");
    assert.equal(await secondRow.locator('[data-column="UnvaluedItems"]').textContent(), "1");
    const classifications = page.getByRole("table", { name: "Số lượng đặt hàng theo phân loại đối tác" });
    const caseOrder = classifications.getByRole("row").filter({ hasText: "Nhóm nhà cung cấp" }).filter({ hasText: "06A reporting case" });
    await caseOrder.getByRole("cell", { name: "0,250001", exact: true }).waitFor();
    const customerCategory = classifications.getByRole("row")
        .filter({ has: page.getByRole("rowheader", { name: "05B Customer category", exact: true }) })
        .filter({ has: page.getByRole("cell", { name: "Đã xác nhận", exact: true }) })
        .filter({ has: page.getByRole("cell", { name: "05B reporting each", exact: true }) });
    assert.equal(await customerCategory.count(), 1);
    await customerCategory.getByRole("cell", { name: "6,543182", exact: true }).waitFor();
    pass("06A browser dashboard localizes the classification table and preserves the exact order-unit quantity");
    await verifyRecentOrderLinks("vi-VN", [
        "Các dòng đơn mua đã xác nhận gần đây", "Các dòng đơn bán đã xác nhận gần đây"
    ], "1.234.567.890.123,123456", "1,234567");
    await page.screenshot({ path: join(directory, "dashboard-vi.png"), animations: "disabled" });
    pass("05B browser Vietnamese dashboard shows only the scoped warehouse rows and the unvalued stock count");

    await firstRow.getByRole("link", { name: fixture.FirstName }).click();
    await page.waitForURL(url => url.pathname === "/Reports/Warehouse" && url.searchParams.get("WarehouseId") === String(fixture.First));
    const exact = table.locator("tbody tr").filter({ hasText: fixture.ExactProduct });
    await exact.waitFor();
    assert.equal(await warehouse.inputValue(), String(fixture.First));
    assert.equal(await warehouse.locator(`option[value="${fixture.Hidden}"]`).count(), 0);
    const viQuantity = await exact.locator('[data-column="Available"]').textContent();
    assert.equal(viQuantity, "1.234.567.890.120,777778");
    await page.screenshot({ path: join(directory, "stock-vi.png"), animations: "disabled" });
    pass("05B browser dashboard drill-down preselects the authorized warehouse and preserves exact Vietnamese quantity", { viQuantity });

    await culture("en-US");
    await page.reload();
    await exact.waitFor();
    assert.equal(await page.locator("html").getAttribute("lang"), "en-US");
    const enQuantity = await exact.locator('[data-column="Available"]').textContent();
    assert.equal(enQuantity, "1,234,567,890,120.777778");
    assert.equal(await table.getByRole("columnheader", { name: "Warehouse", exact: true }).count(), 1);
    pass("05B browser English stock keeps every reported digit and changes number separators and captions", { enQuantity });

    await page.locator("#WarehouseReportType").selectOption("Transactions");
    await warehouse.selectOption(String(fixture.Second));
    await page.locator("#WarehouseReportFromDate").fill(fixture.LegacyDate);
    await page.locator("#WarehouseReportToDate").fill(fixture.LegacyDate);
    const response = page.waitForResponse(reply => reply.url().endsWith("/Services/Reports/WarehouseReport/List"));
    await page.locator("#WarehouseReportApply").click();
    const filtered = await response;
    assert.equal(filtered.status(), 200);
    const request = filtered.request().postDataJSON();
    assert.deepEqual([request.Report, request.WarehouseId, request.FromDate, request.ToDate],
        ["Transactions", fixture.Second, fixture.LegacyDate, fixture.LegacyDate]);
    const historical = table.locator("tbody tr").filter({ hasText: fixture.LegacyProduct });
    await historical.waitFor();
    assert.equal(await table.locator("tbody tr").count(), 1);
    assert.equal(await historical.locator('[data-column="Quantity"]').textContent(), "4.123456");
    assert.equal(await historical.locator('[data-column="Value"]').textContent(), "—");
    assert.match(await historical.locator('[data-column="PostedAtUtc"]').textContent(), /UTC$/);
    const print = page.locator("#WarehouseReportPrint");
    await print.waitFor();
    const printTarget = new URL(await print.getAttribute("href"));
    assert.equal(printTarget.pathname, "/Reports/Warehouse/Print");
    assert.equal(printTarget.searchParams.get("FromDate"), fixture.LegacyDate);
    assert.equal(printTarget.searchParams.get("WarehouseId"), String(fixture.Second));
    const [printed] = await Promise.all([context.waitForEvent("page"), print.click()]);
    await printed.getByText(fixture.LegacyProduct, { exact: true }).waitFor();
    assert.equal(await printed.getByText(fixture.HiddenName, { exact: true }).count(), 0);
    await printed.close();
    await page.screenshot({ path: join(directory, "historical-transactions-en.png"), animations: "disabled" });
    pass("05B browser report filters load the unvalued historical transaction and print uses the applied scope and dates", { request });

    await page.goto(base.href);
    await verifyRecentOrderLinks("en-US", [
        "Recent confirmed purchase order lines", "Recent confirmed sales order lines"
    ], "1,234,567,890,123.123456", "1.234567");

    assert.deepEqual(evidence.pageErrors, []);
    assert.deepEqual(evidence.consoleErrors, []);
    evidence.status = "passed";
} catch (error) {
    evidence.error = error.stack;
    await page.screenshot({ path: join(directory, "failure.png"), animations: "disabled" }).catch(() => {});
    throw error;
} finally {
    await writeFile(join(directory, "browser.json"), JSON.stringify(evidence, null, 2));
    await browser.close();
}

async function verifyRecentOrderLinks(cultureName, captions, quantity, price) {
    const routes = ["/Purchasing/PurchaseOrder", "/Sales/SalesOrder"];
    const orders = [fixture.RecentPurchase, fixture.RecentSale];
    for (const [index, caption] of captions.entries()) {
        const recent = page.getByRole("table", { name: caption });
        await recent.waitFor();
        assert.equal(await recent.locator("tbody tr").count(), 30);
        assert.equal(await recent.getByRole("cell", { name: fixture.HiddenName, exact: true }).count(), 0);
        const order = orders[index];
        const row = recent.locator(`tr[data-order-id="${order.Id}"][data-line-id="1"]`);
        await row.getByRole("cell", { name: quantity, exact: true }).waitFor();
        assert.equal(await row.getByRole("cell", { name: "06A reporting case", exact: true }).count(), 1);
        assert.match(await row.locator("td").last().textContent(), new RegExp("^" + price.replace(".", "\\.") + " [A-Z]{3}$"));
        const link = row.getByRole("link", { name: order.Number, exact: true });
        await Promise.all([
            page.waitForURL(url => url.pathname === routes[index] && url.hash === "#edit/" + order.Id),
            link.click()
        ]);
        await page.locator(".modal.show").last().getByText(order.Number, { exact: true }).waitFor();
        await page.goto(base.href);
    }
    pass(`06A-RECENT-LINES-01 browser ${cultureName} renders both scoped feeds and opens exact source orders`);
}

async function culture(language) {
    await context.addCookies([{ name: "LanguagePreference", value: language, url: base.href }]);
}

function pass(name, observed) {
    evidence.checks.push({ name, observed });
    console.log(`PASS ${name}`);
}
