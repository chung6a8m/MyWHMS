import assert from "node:assert/strict";
import { mkdir, writeFile } from "node:fs/promises";
import { join } from "node:path";
import { pathToFileURL } from "node:url";

const { chromium } = await import(pathToFileURL(process.env.MYWHMS_BROWSER_PLAYWRIGHT));

let input = "";
for await (const chunk of process.stdin) input += chunk;
const { url, username, password, output, phase, draftNumber } = JSON.parse(input);
const address = new URL(url);
assert.equal(address.hostname, "localhost");
assert.equal(address.protocol, "http:");
assert.match(phase, /^(before-resume|after-resume)$/);

await mkdir(output, { recursive: true });
const browser = await chromium.launch({ channel: "chrome", headless: true });
const evidence = { chrome: browser.version(), phase, screenshots: [], consoleErrorCount: 0, pageErrorCount: 0 };
const context = await browser.newContext({ viewport: { width: 1440, height: 900 } });
const page = await context.newPage();
page.setDefaultTimeout(12000);
page.on("console", message => { if (message.type() === "error") evidence.consoleErrorCount++; });
page.on("pageerror", () => evidence.pageErrorCount++);
async function capture(name) {
    const filename = phase + "-" + name + ".png";
    await page.screenshot({ path: join(output, filename) });
    evidence.screenshots.push(filename);
}

try {
    await context.addCookies([{ name: "LanguagePreference", value: "en", url }]);
    await page.goto(new URL("/Account/Login", url).href);
    const login = page.locator('#LoginPanel button[type="submit"]');
    await login.waitFor();
    if (phase === "before-resume") await capture("login");
    await page.locator('input[name="Username"]').fill(username);
    await page.locator('input[name="Password"]').fill(password);
    await Promise.all([page.waitForURL(location => location.pathname === "/"), login.click()]);
    await page.locator("#WarehouseDashboardTable tbody tr").first().waitFor();
    if (phase === "before-resume") {
        await capture("dashboard");
        const grids = [
            ["MasterData/Product", "products"],
            ["Purchasing/PurchaseOrder", "purchase-orders"],
            ["Purchasing/PurchaseReceipt", "goods-receipts"],
            ["Sales/SalesOrder", "sales-orders"],
            ["Sales/SalesDelivery", "deliveries"],
            ["Transfers/WarehouseTransfer", "transfers"]
        ];
        for (const [route, name] of grids) {
            await page.goto(new URL(route, url).href);
            await page.locator(".slick-header-column").first().waitFor();
            await page.locator(".s-EditLink").first().waitFor();
            await capture(name);
        }
        await page.goto(new URL("Reports/Warehouse", url).href);
        await page.locator("#WarehouseReportTable").waitFor();
        await capture("warehouse-reports");
    }
    await page.goto(new URL("Sales/SalesOrder", url).href);
    await page.locator(".s-EditLink").filter({ hasText: draftNumber }).click();
    await page.locator('[data-sales-status="order"]:text-is("Draft")').waitFor();
    await capture("draft");
    assert.equal(evidence.consoleErrorCount, 0);
    assert.equal(evidence.pageErrorCount, 0);
    evidence.status = "PASS";
} finally {
    await browser.close();
    await writeFile(join(output, phase + ".json"), JSON.stringify(evidence, null, 2));
}
