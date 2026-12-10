import assert from "node:assert/strict";
import { confirmMessage, observeMessageDialogs } from "./message-dialog.mjs";
import { documentLineWorkbook, documentListWorkbook } from "./document-excel.mjs";
import { commercialHardening } from "./commercial-hardening.mjs";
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
const report = join(process.env.MYWHMS_BROWSER_REPORT, "purchasing");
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
const po = "Purchasing/PurchaseOrder";
const receipt = "Purchasing/PurchaseReceipt";
const local = { orderDate: "Ngày đặt hàng", po: "Đơn mua hàng", orderLine: "Dòng đơn mua", warehouse: "Kho", vendor: "Nhà cung cấp",
    product: "Sản phẩm", unit: "Đơn vị tính", quantity: "Số lượng", unitPrice: "Đơn giá chưa thuế", tax: "Thuế", save: "Lưu nháp",
    confirm: "Xác nhận", post: "Ghi sổ", posted: "Đã ghi sổ", reverse: "Đảo giao dịch", reversed: "Đã đảo giao dịch",
    retry: "Thử lại ghi sổ", reason: "Lý do đảo giao dịch", close: "Đóng đơn mua", goodsReceipt: "Phiếu nhận hàng", closed: "Đã đóng" };
const labels = { base: "03A browser each", alternate: "03A browser case", warehouse: "03A browser warehouse", product: "03A browser product",
    group: "03A product group", vendorGroup: "03A vendor group", vendorCategory: "03A vendor category", vendor: "03A browser vendor", tax: "03A browser tax" };

try {
    await page.goto(new URL("Account/Login", url).href);
    await page.locator('input[name="Username"]').fill("admin");
    await page.locator('input[name="Password"]').fill(password);
    await Promise.all([page.waitForURL(candidate => candidate.pathname === "/"), page.locator('#LoginPanel button[type="submit"]').click()]);
    const warehouseId = await create("MasterData/Warehouse", { Name: labels.warehouse });
    const base = await create("MasterData/UnitMeasure", { Name: labels.base });
    const alternate = await create("MasterData/UnitMeasure", { Name: labels.alternate });
    const group = await create("MasterData/ProductGroup", { Name: labels.group });
    const vendorGroup = await create("MasterData/VendorGroup", { Name: labels.vendorGroup });
    const vendorCategory = await create("MasterData/VendorCategory", { Name: labels.vendorCategory });
    const vendorId = await create("MasterData/Vendor", { Name: labels.vendor, Street: "Fixture street", City: "Fixture city",
        State: "Fixture state", ZipCode: "10000", PhoneNumber: "5550100", EmailAddress: "03a@example.test",
        VendorGroupId: vendorGroup, VendorCategoryId: vendorCategory });
    const product = await create("MasterData/Product", { Name: labels.product, UnitPriceText: "0.000000", BaseUnitMeasureId: base, ProductGroupId: group });
    const tax = await create("Settings/Tax", { Name: labels.tax, PercentageText: "10.000000" });
    await create("MasterData/ProductUnitConversion", { ProductId: product, UnitMeasureId: alternate, FactorText: "3.000000000" });
    await culture("vi-VN");
    await open(po, "vi-VN");
    await page.locator(".add-button:visible").click();
    await picker(local.warehouse, warehouseId);
    if (process.env.MYWHMS_COMMERCIAL_HARDENING_BASELINE !== "1" && process.env.MYWHMS_COMMERCIAL_REVIEW_BASELINE !== "1") {
        const warehouse = modal().getByLabel(local.warehouse, { exact: true });
        assert.equal(await warehouse.isVisible(), true);
        assert.equal(await warehouse.locator("option:checked").textContent(), labels.warehouse);
        pass("Purchase Order warehouse picker displays the selected warehouse name");
    }
    await picker(local.vendor, vendorId);
    await picker(local.tax, tax);
    await picker(local.product, product);
    await picker(local.unit, alternate);
    await modal().getByLabel(local.quantity, { exact: true }).fill("1,000000");
    await modal().getByLabel(local.unitPrice, { exact: true }).fill("100,000000");
    const [save, order] = await action(po, "Create", local.save);
    assert.equal(save.Quantity, undefined);
    assert.equal(save.Lines[0].Quantity, "1.000000");
    assert.equal(save.Lines[0].UnitPrice, "100.000000");
    assert.equal(typeof order.Id, "string");
    await action(po, "Confirm", local.confirm);
    await status("order", "Đã xác nhận");
    const initial = await service(po, "Retrieve", { Id: order.Id });
    assert.equal(initial.Entity.Subtotal, "100.000000");
    assert.equal(initial.Entity.TaxAmount, "10.000000");
    assert.equal(initial.Entity.Total, "110.000000");
    pass("03A-UI-01 Vietnamese draft/confirm and invariant Q-08 tax", { subtotal: initial.Entity.Subtotal, tax: initial.Entity.TaxAmount });

    await Promise.all([page.waitForURL(candidate => candidate.pathname === `/${receipt}`),
        modal().getByRole("link", { name: local.goodsReceipt }).click()]);
    const first = await receiptDraft(base);
    await action(receipt, "Confirm", local.confirm);
    await status("receipt", "Đã xác nhận");
    const [, firstPost] = await action(receipt, "Post", local.post, true);
    assert.equal(firstPost.Amounts[0].Amount, "33.333333");
    await status("receipt", local.posted);
    await modal().getByText(/^33,333333 /).waitFor();
    await page.screenshot({ path: join(report, "vi-receipt-posted.png") });
    pass("03A-UI-01 first partial receipt displays the committed acquisition amount", { amount: firstPost.Amounts[0].Amount });
    const firstSaved = await service(receipt, "Retrieve", { Id: first.Id });
    await documentLineWorkbook(page, "PurchaseReceipt", first.Id, report);
    const [receiptPrint] = await Promise.all([
        page.waitForEvent("popup"),
        modal().getByRole("link", { name: "In", exact: true }).click()
    ]);
    try {
        await receiptPrint.getByRole("heading", { name: /^Phiếu nhận hàng /i }).waitFor();
        assert.equal(await receiptPrint.locator("html").getAttribute("lang"), "vi-VN");
        await receiptPrint.getByRole("cell", { name: /^33,333333 / }).waitFor();
        await receiptPrint.emulateMedia({ media: "print" });
        await receiptPrint.getByRole("button", { name: "In hoặc lưu thành PDF" }).waitFor({ state: "hidden" });
        const pdf = await receiptPrint.pdf({ path: join(report, "vi-purchase-receipt.pdf"), preferCSSPageSize: true });
        assert.equal(pdf.subarray(0, 5).toString(), "%PDF-");
        pass("06A-PRINT Chromium opens the posted receipt from its dialog and saves a Vietnamese PDF", { bytes: pdf.length });
    } finally {
        await receiptPrint.close();
    }

    await open(receipt, "vi-VN");
    await page.locator(".add-button:visible").click();
    await picker(local.po, order.Id);
    const second = await receiptDraft(base);
    await action(receipt, "Confirm", local.confirm);
    await status("receipt", "Đã xác nhận");
    let committed;
    let lostRequest;
    await page.route(`**/Services/${receipt}/Post`, async route => {
        lostRequest = route.request().postDataJSON();
        const response = await route.fetch();
        committed = await response.json();
        await route.abort();
    }, { times: 1 });
    const failedPost = page.waitForEvent("requestfailed", { predicate: req => req.url().endsWith(`/${receipt}/Post`) });
    await modal().getByRole("button", { name: local.post, exact: true }).click();
    await confirm();
    await failedPost;
    assert.equal(committed.Amounts[0].Amount, "33.333334");
    const receiptList = await service(receipt, "Retrieve", { Id: second.Id });
    await open(receipt, "vi-VN");
    await reopen(receiptList.Entity.Number);
    const [retry, replay] = await action(receipt, "Post", local.retry, true);
    assert.deepEqual(retry, lostRequest);
    assert.equal(replay.Replayed, true);
    assert.equal(replay.Amounts[0].Amount, "33.333334");
    pass("03A-UI-01 lost acknowledgement survives browser reload and repeats the exact command", { amount: replay.Amounts[0].Amount });

    await modal().getByLabel(local.reason, { exact: true }).fill("03A browser reversal");
    const [, reversed] = await action(receipt, "Reverse", local.reverse, true);
    assert.equal(reversed.Amounts[0].Amount, "-33.333334");
    await status("receipt", local.reversed);
    await open(po, "vi-VN");
    await reopen(initial.Entity.Number);
    await status("order", "Đã nhận một phần");
    await action(po, "Close", local.close, true);
    await status("order", local.closed);
    const closed = await service(po, "Retrieve", { Id: order.Id });
    assert.equal(closed.Lines[0].ReceivedAmount, "33.333333");
    assert.equal(closed.Lines[0].UnfulfilledAmount, "66.666667");
    await culture("en-US");
    await open(po, "en-US");
    await reopen(initial.Entity.Number);
    await status("order", "Closed");
    await modal().getByText("66.666667", { exact: true }).waitFor();
    await page.screenshot({ path: join(report, "en-order-closed.png") });
    const priorReceipt = await service(receipt, "Retrieve", { Id: first.Id });
    assert.equal(priorReceipt.Lines[0].AcquisitionAmount, "33.333333");
    pass("03A-UI-01 reverse, short close and English reopen preserve the original amount and residual",
        { received: closed.Lines[0].ReceivedAmount, residual: closed.Lines[0].UnfulfilledAmount });
    await documentLineWorkbook(page, "PurchaseOrder", order.Id, report);
    await documentListWorkbook(page, po, "PurchaseOrder", initial.Entity.Number, report);
    await documentListWorkbook(page, receipt, "PurchaseReceipt", firstSaved.Entity.Number, report);
    pass("06A-DOCUMENT-XLSX Chrome uses the filtered purchasing grids and the Vietnamese receipt and English order editors");
    assert.deepEqual(evidence.pageErrors, []);
    assert.deepEqual(evidence.consoleErrors, []);
    const otherProduct = await create("MasterData/Product", { Name: "03R browser alternate receipt product",
        UnitPriceText: "0.000000", BaseUnitMeasureId: base, ProductGroupId: group });
    await culture("vi-VN");
    const hardening = await commercialHardening({ page, modal, confirm, open, reopen, picker, service, local, pass, orderPath: po, stockPath: receipt,
        partnerField: "VendorId", partnerId: vendorId, parentField: "PurchaseOrderId", lineField: "PurchaseOrderLineId",
        parentLabel: local.po, warehouseId, base, alternate, tax, product, otherProduct, accountId });
    evidence.sql = hardening.sql;
    assert.deepEqual(evidence.pageErrors, []);
    assert.deepEqual([...evidence.consoleErrors].sort(), hardening.expectedConsole.sort());
    evidence.status = "passed";
} catch (error) {
    evidence.error = error.stack;
    await page.screenshot({ path: join(report, "failure.png") }).catch(() => {});
    throw error;
} finally {
    await writeFile(join(report, "browser.json"), JSON.stringify(evidence, null, 2));
    await browser.close();
}

function modal() { return page.locator('.modal.show').last(); }
async function picker(name, value) { await modal().getByLabel(name, { exact: true }).selectOption(String(value)); }
async function status(kind, expected) { await modal().locator(`[data-purchase-status="${kind}"]:text-is("${expected}")`).waitFor(); }
function confirm(options) { return confirmMessage(page, options); }
async function reopen(number) { await page.locator(".s-EditLink").filter({ hasText: number }).click(); }
async function culture(value) { await context.addCookies([{ name: "LanguagePreference", value, url: url.href }]); }
function pass(name, observed) { evidence.checks.push({ name, observed }); console.log(`PASS ${name}`); }

async function open(route, language) {
    await page.goto(new URL(route, url).href);
    assert.equal(new URL(page.url()).pathname, "/" + route);
    assert.equal(await page.locator("html").getAttribute("lang"), language);
    assert.match(await page.title(), /\S/);
    await page.locator(".slick-header-column").first().waitFor();
}

async function action(path, endpoint, label, confirmation = false) {
    const responseTask = page.waitForResponse(response => response.url().endsWith(`/Services/${path}/${endpoint}`));
    await modal().getByRole("button", { name: label, exact: true }).click();
    if (confirmation) await confirm();
    const response = await responseTask;
    const body = await response.json();
    assert.equal(body.Error?.Code, undefined, `${path}/${endpoint} ${JSON.stringify(body.Error)}`);
    assert.equal(response.status(), 200);
    return [response.request().postDataJSON(), body];
}

async function receiptDraft(base) {
    await picker(local.orderLine, "1");
    await picker(local.unit, base);
    await modal().getByLabel(local.quantity, { exact: true }).fill("1,000000");
    const [request, response] = await action(receipt, "Create", local.save);
    assert.equal(request.Lines[0].Quantity, "1.000000");
    return response;
}

async function create(path, entity) { return (await service(path, "Create", { Entity: entity })).EntityId; }
async function service(path, actionName, data, expectedError) {
    const csrf = (await context.cookies(url.href)).find(cookie => cookie.name === "CSRF-TOKEN");
    const response = await page.request.post(new URL(`Services/${path}/${actionName}`, url).href, {
        headers: { "X-CSRF-TOKEN": decodeURIComponent(csrf.value) }, data
    });
    const body = await response.json();
    assert.equal(body.Error?.Code, expectedError, `${path}/${actionName} ${JSON.stringify(body.Error)}`);
    assert.equal(response.status(), expectedError ? 400 : 200);
    return body;
}
