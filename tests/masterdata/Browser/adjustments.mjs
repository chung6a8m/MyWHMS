import assert from "node:assert/strict";
import { confirmMessage, observeMessageDialogs } from "./message-dialog.mjs";
import { documentLineWorkbook, documentListWorkbook } from "./document-excel.mjs";
import { mkdir, writeFile } from "node:fs/promises";
import { join } from "node:path";
import { pathToFileURL } from "node:url";

let input = "";
for await (const chunk of process.stdin) input += chunk;
const { address, password, accountId } = JSON.parse(input);
const url = new URL(address);
assert.equal(url.hostname, "127.0.0.1");
assert.equal(url.protocol, "http:");
assert.match(password, /^[a-f0-9]{32}$/);

const { chromium } = await import(pathToFileURL(process.env.MYWHMS_BROWSER_PLAYWRIGHT));
const report = join(process.env.MYWHMS_BROWSER_REPORT, "adjustments");
const evidence = { status: "failed", viewport: { width: 1440, height: 900 }, checks: [], consoleErrors: [], pageErrors: [] };
await mkdir(report, { recursive: true });
const browser = await chromium.launch({ channel: "chrome", headless: true });
evidence.chrome = browser.version();
const context = await browser.newContext({ viewport: evidence.viewport });
const page = await context.newPage();
page.setDefaultTimeout(10000);
await observeMessageDialogs(page);
page.on("console", message => {
    if (message.type() === "error" && message.text() !== "Failed to load resource: net::ERR_FAILED")
        evidence.consoleErrors.push(message.text());
});
page.on("pageerror", error => evidence.pageErrors.push(error.message));

const path = "Adjustments/StockAdjustment";
const date = "2026-12-07";
const vi = { kind: "Loại phiếu", warehouse: "Kho", product: "Sản phẩm", unit: "Đơn vị tính", quantity: "Số lượng",
    cost: "Đơn giá theo đơn vị cơ sở", date: "Ngày lập phiếu", save: "Lưu bản nháp", confirm: "Xác nhận", post: "Ghi sổ" };

try {
    await page.goto(new URL("Account/Login", url).href);
    await page.locator('input[name="Username"]').fill("admin");
    await page.locator('input[name="Password"]').fill(password);
    await Promise.all([page.waitForURL(candidate => candidate.pathname === "/"), page.locator('#LoginPanel button[type="submit"]').click()]);

    const warehouse = await create("MasterData/Warehouse", { Name: "04B browser source" });
    const otherWarehouse = await create("MasterData/Warehouse", { Name: "04B browser other warehouse" });
    const base = await create("MasterData/UnitMeasure", { Name: "04B browser each" });
    const alternate = await create("MasterData/UnitMeasure", { Name: "04B browser case" });
    const group = await create("MasterData/ProductGroup", { Name: "04B browser group" });
    const product = await create("MasterData/Product", { Name: "04B browser product", Physical: true, UnitPriceText: "0.000000",
        BaseUnitMeasureId: base, ProductGroupId: group });
    const conversion = "MasterData/ProductUnitConversion";
    const conversionId = await create(conversion, { ProductId: product, UnitMeasureId: alternate, FactorText: "3.000000000" });

    await open("vi-VN");
    await page.locator(".add-button:visible").click();
    await pick(vi.kind, 1);
    await pick(vi.warehouse, warehouse);
    await pick(vi.product, product);
    await pick(vi.unit, alternate);
    await control(vi.date).fill(date);
    await control(vi.quantity).fill("1,000000");
    await control(vi.cost).fill("33,333333");
    await control(vi.cost).locator("xpath=..").getByText("04B browser each", { exact: true }).waitFor();
    await button("Thêm dòng").click();
    await pick(vi.warehouse, otherWarehouse, 1);
    await pick(vi.product, product, 1);
    await pick(vi.unit, base, 1);
    await control(vi.quantity, 1).fill("2,000000");
    await control(vi.cost, 1).fill("0,000000");
    const [draftRequest, draft] = await action("Create", vi.save);
    assert.equal(draftRequest.Kind, 1);
    assert.deepEqual(draftRequest.Lines.map(line => [line.WarehouseId, line.Quantity, line.BaseUnitCost]),
        [[warehouse, "1.000000", "33.333333"], [otherWarehouse, "2.000000", "0.000000"]]);
    await action("Confirm", vi.confirm);
    await status(2, "Đã xác nhận");
    const confirmed = await service(path, "Retrieve", { Id: draft.Id });
    assert.deepEqual(confirmed.Lines.map(line => [line.BaseQuantity, line.ConversionFactor, line.BaseUnitCost]),
        [["3.000000", "3.000000000", "33.333333"], ["2.000000", "1.000000000", "0.000000"]]);
    await service(conversion, "Update", { EntityId: conversionId, Entity: { FactorText: "4.000000000" } });
    pass("04B browser Vietnamese entry freezes alternate UOM and explicit base unit costs", { lines: confirmed.Lines });

    let lostRequest;
    let committed;
    await page.route(`**/Services/${path}/Post`, async route => {
        lostRequest = route.request().postDataJSON();
        committed = await (await route.fetch()).json();
        await route.abort();
    }, { times: 1 });
    const lost = page.waitForEvent("requestfailed", { predicate: request => request.url().endsWith(`/${path}/Post`) });
    await button(vi.post).click();
    await confirm();
    await lost;
    assert.equal(lostRequest.Revision, confirmed.Entity.Revision);
    assert.equal(committed?.OperationId, lostRequest.OperationId);
    await open("vi-VN");
    await reopen(confirmed.Entity.Number);
    await status(3, "Đã ghi sổ");
    const [retryRequest, replay] = await action("Post", "Thử lại ghi sổ", true);
    assert.deepEqual(retryRequest, lostRequest);
    assert.equal(replay.Replayed, true);
    assert.equal(replay.OperationId, lostRequest.OperationId);
    assert.equal(replay.Revision, committed.Revision);
    await button("Thử lại ghi sổ").waitFor({ state: "hidden" });
    await modal().getByRole("heading", { name: "Lịch sử phiếu", exact: true }).waitFor();
    await modal().getByText(replay.OperationId, { exact: true }).waitFor();
    const posted = await service(path, "Retrieve", { Id: draft.Id });
    assert.deepEqual(posted.Lines.map(line => [line.PostedQuantity, line.PostedValue]),
        [["3.000000", "99.999999"], ["2.000000", "0.000000"]]);
    assert.deepEqual(posted.Audit.map(entry => entry.Action), ["Create", "Confirm", "Post"]);
    assert.equal(posted.Audit[2].ActorUserId, accountId);
    assert.equal(posted.Audit[2].OperationId, replay.OperationId);
    assert.match(posted.Audit[2].OccurredAtUtc, /Z$/);
    await modal().getByText(/^99,999999 [A-Z]{3}$/).waitFor();
    await page.screenshot({ path: join(report, "vi-positive-posted.png"), animations: "disabled" });
    pass("04B browser lost positive posting acknowledgment reuses operation and preserves audit", { replay, audit: posted.Audit });
    await documentLineWorkbook(page, "StockAdjustment", draft.Id, report, "positive");

    await open("en-US");
    await page.locator(".add-button:visible").click();
    await pick("Document type", 3);
    await control("Warehouse").waitFor({ state: "hidden" });
    await control("Base unit cost").waitFor({ state: "hidden" });
    await pick("Scrap warehouse", warehouse);
    await pick("Product", product);
    await pick("Unit", base);
    await control("Document date").fill(date);
    await control("Reason").fill("Damaged stock");
    await control("Quantity").fill("2.000000");
    const [scrapRequest, scrap] = await action("Create", "Save draft");
    assert.equal(scrapRequest.Kind, 3);
    assert.equal(scrapRequest.ScrapWarehouseId, warehouse);
    assert.equal(scrapRequest.Lines[0].WarehouseId ?? 0, 0);
    assert.equal(scrapRequest.Lines[0].BaseUnitCost, undefined);
    await action("Confirm", "Confirm");
    await status(2, "Confirmed");
    const [scrapPostRequest, scrapPost] = await action("Post", "Post", true);
    await status(3, "Posted");
    await modal().getByText(/^-66\.666666 [A-Z]{3}$/).waitFor();
    const scrapped = await service(path, "Retrieve", { Id: scrap.Id });
    assert.equal(scrapped.Entity.Reason, "Damaged stock");
    assert.equal(scrapped.Lines[0].WarehouseId, warehouse);
    assert.equal(scrapped.Lines[0].PostedQuantity, "-2.000000");
    assert.equal(scrapped.Lines[0].PostedValue, "-66.666666");
    await page.screenshot({ path: join(report, "en-scrap-posted.png"), animations: "disabled" });
    await control("Reversal reason").fill("  Correct damaged stock entry  ");
    const [reverseRequest, reversal] = await action("Reverse", "Reverse", true);
    await status(5, "Reversed");
    assert.equal(reverseRequest.Reason, "Correct damaged stock entry");
    const reversed = await service(path, "Retrieve", { Id: scrap.Id });
    assert.equal(reversed.Lines[0].ReversedQuantity, "2.000000");
    assert.equal(reversed.Lines[0].ReversedValue, "66.666666");
    assert.equal(reversed.Audit.at(-1).ReversalReason, reverseRequest.Reason);
    assert.equal((await service(path, "InspectPost", scrapPostRequest)).Outcome, "Committed");
    await page.screenshot({ path: join(report, "en-scrap-reversed.png"), animations: "disabled" });
    pass("04B browser English scrap uses one warehouse and reverses exact moving-average value", { lines: reversed.Lines, audit: reversed.Audit });
    await documentLineWorkbook(page, "StockAdjustment", scrap.Id, report, "scrap");
    const negative = await service(path, "Create", { Kind: 2, DocumentDate: date,
        Lines: [{ WarehouseId: warehouse, ProductId: product, UnitMeasureId: base, Quantity: "0.5" }] });
    const negativeSaved = await service(path, "Retrieve", { Id: negative.Id });
    await documentListWorkbook(page, path, "StockAdjustment", negativeSaved.Entity.Number, report, "negative");
    await page.locator(".s-EditLink").filter({ hasText: negativeSaved.Entity.Number }).click();
    await documentLineWorkbook(page, "StockAdjustment", negative.Id, report, "negative");
    await documentListWorkbook(page, path, "StockAdjustment", posted.Entity.Number, report, "positive");
    await documentListWorkbook(page, path, "StockAdjustment", reversed.Entity.Number, report, "scrap");
    pass("06A-DOCUMENT-XLSX Chrome exports filtered positive adjustment, negative adjustment and scrap records and saved lines");

    evidence.sql = { positiveId: draft.Id, positiveOperationId: replay.OperationId, scrapId: scrap.Id,
        scrapOperationId: scrapPost.OperationId, scrapReversalId: reversal.OperationId, warehouse, otherWarehouse, product };
    assert.deepEqual(evidence.pageErrors, []);
    assert.deepEqual(evidence.consoleErrors, []);
    evidence.status = "passed";
} catch (error) {
    evidence.error = error.stack;
    await page.screenshot({ path: join(report, "failure.png"), animations: "disabled" }).catch(() => {});
    throw error;
} finally {
    await writeFile(join(report, "browser.json"), JSON.stringify(evidence, null, 2));
    await browser.close();
}

function modal() { return page.locator(".modal.show").last(); }
function button(label) { return modal().getByRole("button", { name: label, exact: true }); }
function control(label, index = 0) { return modal().getByLabel(label, { exact: true }).nth(index); }
async function pick(label, value, index) { await control(label, index).selectOption(String(value)); }
function confirm(options) { return confirmMessage(page, options); }
async function reopen(number) { await page.locator(".s-EditLink").filter({ hasText: number }).click(); }
async function status(value, label) { await modal().locator(`[data-adjustment-status="${value}"]:text-is("${label}")`).waitFor(); }

async function open(language) {
    await context.addCookies([{ name: "LanguagePreference", value: language, url: url.href }]);
    await page.goto(new URL(path, url).href);
    assert.equal(new URL(page.url()).pathname, `/${path}`);
    assert.equal(await page.locator("html").getAttribute("lang"), language);
    await page.locator(".slick-header-column").first().waitFor();
}

function pass(name, observed) {
    evidence.checks.push({ name, observed });
    console.log(`PASS ${name}`);
}

async function action(endpoint, label, confirmation = false) {
    const responseTask = page.waitForResponse(response => response.url().endsWith(`/Services/${path}/${endpoint}`));
    await button(label).click();
    if (confirmation) await confirm();
    const response = await responseTask;
    const body = await response.json();
    assert.equal(body.Error ?? null, null, `${path}/${endpoint} ${JSON.stringify(body.Error)}`);
    assert.equal(response.status(), 200);
    return [response.request().postDataJSON(), body];
}

async function create(servicePath, entity) {
    return (await service(servicePath, "Create", { Entity: entity })).EntityId;
}

async function service(servicePath, endpoint, data) {
    const csrf = (await context.cookies(url.href)).find(cookie => cookie.name === "CSRF-TOKEN");
    const response = await page.request.post(new URL(`Services/${servicePath}/${endpoint}`, url).href, {
        headers: { "X-CSRF-TOKEN": decodeURIComponent(csrf.value) }, data
    });
    const body = await response.json();
    assert.equal(body.Error ?? null, null, `${servicePath}/${endpoint} ${JSON.stringify(body.Error)}`);
    assert.equal(response.status(), 200);
    return body;
}
