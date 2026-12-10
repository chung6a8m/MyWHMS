import assert from "node:assert/strict";
import { documentLineWorkbook, documentListWorkbook } from "./document-excel.mjs";
import { randomUUID } from "node:crypto";
import { mkdir, writeFile } from "node:fs/promises";
import { join } from "node:path";
import { pathToFileURL } from "node:url";

let input = "";
for await (const chunk of process.stdin) input += chunk;
const { address, password } = JSON.parse(input);
const url = new URL(address);
assert.equal(url.hostname, "127.0.0.1");
assert.equal(url.protocol, "http:");
assert.match(password, /^[a-f0-9]{32}$/);

const { chromium } = await import(pathToFileURL(process.env.MYWHMS_BROWSER_PLAYWRIGHT));
const report = join(process.env.MYWHMS_BROWSER_REPORT, "transfers");
const evidence = { status: "failed", viewport: { width: 1440, height: 900 }, checks: [], consoleErrors: [], pageErrors: [] };
await mkdir(report, { recursive: true });
const browser = await chromium.launch({ channel: "chrome", headless: true });
evidence.chrome = browser.version();
const context = await browser.newContext({ viewport: evidence.viewport });
const page = await context.newPage();
page.setDefaultTimeout(10000);
await page.addInitScript(() => {
    document.addEventListener("shown.bs.modal", event => {
        if (event.target.matches(".modal.s-ConfirmDialog"))
            event.target.dataset.confirmationShown = "true";
    });
});
page.on("console", message => {
    if (message.type() === "error" && message.text() !== "Failed to load resource: net::ERR_FAILED")
        evidence.consoleErrors.push(message.text());
});
page.on("pageerror", error => evidence.pageErrors.push(error.message));

const path = "Transfers/WarehouseTransfer";
const dispatchDate = "2026-12-06";
const receiptDate = "2026-12-07";
const receiptDateLabel = "Ngày nhập kho (mặc định là ngày nghiệp vụ)";

try {
    await page.goto(new URL("Account/Login", url).href);
    await page.locator('input[name="Username"]').fill("admin");
    await page.locator('input[name="Password"]').fill(password);
    await Promise.all([page.waitForURL(candidate => candidate.pathname === "/"), page.locator('#LoginPanel button[type="submit"]').click()]);

    const sourceId = await create("MasterData/Warehouse", { Name: "04A browser source" });
    const destinationId = await create("MasterData/Warehouse", { Name: "04A browser destination" });
    const base = await create("MasterData/UnitMeasure", { Name: "04A browser each" });
    const alternate = await create("MasterData/UnitMeasure", { Name: "04A browser case" });
    const group = await create("MasterData/ProductGroup", { Name: "04A browser group" });
    const productId = await create("MasterData/Product", { Name: "04A browser product", Physical: true, UnitPriceText: "0.000000",
        BaseUnitMeasureId: base, ProductGroupId: group });
    const conversion = "MasterData/ProductUnitConversion";
    const conversionId = await create(conversion, { ProductId: productId, UnitMeasureId: alternate, FactorText: "3.000000000" });
    await seedStock(sourceId, productId, alternate);

    await open("vi-VN");
    await page.getByText("Chuyển kho", { exact: true }).waitFor();
    await page.locator(".add-button:visible").click();
    await pick("Kho xuất", sourceId);
    await pick("Kho nhận", destinationId);
    await modal().getByLabel("Ngày chuyển kho", { exact: true }).fill(dispatchDate);
    await pick("Sản phẩm", productId);
    await pick("Đơn vị tính", alternate);
    await modal().getByLabel("Số lượng", { exact: true }).fill("1,000000");
    const [draftRequest, draft] = await action("Create", "Lưu bản nháp");
    assert.equal(draftRequest.Lines[0].Quantity, "1.000000");
    assert.equal(draftRequest.SourceWarehouseId, sourceId);
    assert.equal(draftRequest.DestinationWarehouseId, destinationId);

    await action("Confirm", "Xác nhận");
    await status(2, "Đã xác nhận");
    const confirmed = await service(path, "Retrieve", { Id: draft.Id });
    assert.deepEqual([confirmed.Lines[0].Quantity, confirmed.Lines[0].BaseQuantity, confirmed.Lines[0].ConversionFactor],
        ["1.000000", "3.000000", "3.000000000"]);
    await service(conversion, "Update", { EntityId: conversionId, Entity: { FactorText: "4.000000000" } });
    pass("04A browser Vietnamese exact entry and frozen UOM", { request: draftRequest, frozen: confirmed.Lines[0] });

    const [dispatchRequest, dispatch] = await action("Dispatch", "Xuất kho", true);
    await status(3, "Đang vận chuyển");
    await modal().getByRole("columnheader", { name: "Giá trị đang vận chuyển", exact: true }).waitFor();
    await modal().getByText(/^100,000000 [A-Z]{3}$/).waitFor();
    const inTransit = await service(path, "Retrieve", { Id: draft.Id });
    assert.equal(inTransit.Lines[0].TransitQuantity, "3.000000");
    assert.equal(inTransit.Lines[0].TransitValue, "100.000000");
    assert.equal(inTransit.Lines[0].ReceivedValue ?? null, null);
    await page.screenshot({ path: join(report, "vi-in-transit.png"), animations: "disabled" });
    pass("04A browser dispatch carries exact source quantity and value in transit", { transit: inTransit.Lines[0] });

    await modal().getByLabel(receiptDateLabel, { exact: true }).fill(receiptDate);
    let lostRequest;
    let committed;
    await page.route(`**/Services/${path}/Receive`, async route => {
        lostRequest = route.request().postDataJSON();
        committed = await (await route.fetch()).json();
        await route.abort();
    }, { times: 1 });
    const lost = page.waitForEvent("requestfailed", { predicate: request => request.url().endsWith(`/${path}/Receive`) });
    await button("Nhập kho").click();
    await confirm();
    await lost;
    assert.equal(lostRequest.Revision, dispatch.Revision);
    assert.equal(lostRequest.ReceiptDate, receiptDate);
    assert.equal(committed?.OperationId, lostRequest.OperationId);

    await open("vi-VN");
    await reopen(confirmed.Entity.Number);
    await status(4, "Đã nhập kho");
    const originalDate = modal().getByLabel(receiptDateLabel, { exact: true });
    assert.equal(await originalDate.inputValue(), receiptDate);
    assert.equal(await originalDate.getAttribute("readonly"), "");
    const [retryRequest, replay] = await action("Receive", "Thử lại nhập kho", true);
    assert.deepEqual(retryRequest, lostRequest);
    assert.equal(replay.Replayed, true);
    assert.equal(replay.OperationId, lostRequest.OperationId);
    assert.equal(replay.Revision, committed.Revision);
    await modal().getByRole("columnheader", { name: "Giá trị đã nhập kho", exact: true }).waitFor();
    await modal().getByText(/^100,000000 [A-Z]{3}$/).waitFor();
    await originalDate.waitFor({ state: "detached" });
    assert.deepEqual(await page.evaluate(operation => Object.values(sessionStorage).filter(value => value.includes(operation)),
        lostRequest.OperationId), []);
    const received = await service(path, "Retrieve", { Id: draft.Id });
    assert.equal(received.Entity.ReceiptDate.slice(0, 10), receiptDate);
    assert.equal(received.Lines[0].TransitValue ?? null, null);
    assert.equal(received.Lines[0].ReceivedQuantity, "3.000000");
    assert.equal(received.Lines[0].ReceivedValue, "100.000000");
    await modal().getByRole("region", { name: "Lịch sử nhập kho" }).getByRole("link", {
        name: `In phiếu nhận, phiên bản ${replay.Revision}`, exact: true
    }).waitFor();
    await page.screenshot({ path: join(report, "vi-received.png"), animations: "disabled" });
    pass("04A browser lost receipt acknowledgment reuses revision, operation ID and date", { request: retryRequest, replay });

    await open("en-US");
    await reopen(confirmed.Entity.Number);
    await status(4, "Received");
    await modal().getByRole("columnheader", { name: "Received value", exact: true }).waitFor();
    const [receiptPrint] = await Promise.all([
        page.waitForEvent("popup"),
        modal().getByRole("link", { name: "Print receipt", exact: true }).click()
    ]);
    try {
        await receiptPrint.getByRole("heading", { name: /^Transfer receipt / }).waitFor();
        assert.equal(await receiptPrint.locator("html").getAttribute("lang"), "en-US");
        assert.equal(new URL(receiptPrint.url()).searchParams.get("revision"), received.Entity.Revision);
        await receiptPrint.getByRole("cell", { name: /^100\.000000 [A-Z]{3}$/ }).waitFor();
        await receiptPrint.emulateMedia({ media: "print" });
        await receiptPrint.getByRole("button", { name: "Print or save as PDF" }).waitFor({ state: "hidden" });
        const pdf = await receiptPrint.pdf({ path: join(report, "en-transfer-receipt.pdf"), preferCSSPageSize: true });
        assert.equal(pdf.subarray(0, 5).toString(), "%PDF-");
        pass("06A-PRINT Chromium opens the transfer receipt with its exact value and saves an English PDF", { bytes: pdf.length });
    } finally {
        await receiptPrint.close();
    }
    assert.equal(await button("Reverse dispatch").count(), 0);
    await modal().getByLabel("Receipt reversal reason", { exact: true }).fill("  Reverse browser receipt  ");
    const [reverseReceiptRequest, reverseReceipt] = await action("ReverseReceipt", "Reverse receipt", true);
    assert.equal(reverseReceiptRequest.Reason, "Reverse browser receipt");
    await status(3, "In transit");
    await modal().getByRole("columnheader", { name: "In-transit value", exact: true }).waitFor();
    await modal().getByRole("link", { name: "Print receipt", exact: true }).waitFor({ state: "hidden" });
    await modal().getByText(/^100\.000000 [A-Z]{3}$/).waitFor();
    const restored = await service(path, "Retrieve", { Id: draft.Id });
    assert.equal(restored.Lines[0].TransitValue, "100.000000");
    assert.equal(restored.Lines[0].ReceivedValue ?? null, null);
    await modal().getByRole("region", { name: "Receipt history" }).getByRole("link", {
        name: `Print receipt, revision ${replay.Revision}`, exact: true
    }).waitFor();
    await page.screenshot({ path: join(report, "en-restored-transit.png"), animations: "disabled" });

    await modal().getByLabel("Receipt date (defaults to the business date)", { exact: true }).fill(receiptDate);
    const [, replacement] = await action("Receive", "Receive", true);
    await status(4, "Received");
    await modal().getByLabel("Receipt reversal reason", { exact: true }).fill("Reverse the replacement browser receipt");
    await action("ReverseReceipt", "Reverse receipt", true);
    await status(3, "In transit");
    await verifyReceiptHistory(confirmed.Entity.Number, [replacement.Revision, replay.Revision]);

    await modal().getByLabel("Dispatch reversal reason", { exact: true }).fill("Reverse browser dispatch");
    const [, reverseDispatch] = await action("ReverseDispatch", "Reverse dispatch", true);
    await status(6, "Reversed");
    const reversed = await service(path, "Retrieve", { Id: draft.Id });
    assert.equal(reversed.Lines[0].DispatchedValue, "100.000000");
    assert.equal(reversed.Lines[0].TransitValue ?? null, null);
    assert.equal((await service(path, "InspectDispatch", dispatchRequest)).Outcome, "Committed");
    assert.equal((await service(path, "InspectReceive", lostRequest)).Outcome, "Committed");
    await page.screenshot({ path: join(report, "en-reversed.png"), animations: "disabled" });
    pass("04A browser English reversal restores transit before reversing dispatch", { restored: restored.Lines[0], reversed: reversed.Lines[0] });
    await documentLineWorkbook(page, "TransferDispatch", draft.Id, report);
    await documentLineWorkbook(page, "TransferReceipt", draft.Id, report, "historical-receipt", replay.Revision);
    await documentListWorkbook(page, path, "WarehouseTransfer", confirmed.Entity.Number, report);
    pass("06A-DOCUMENT-XLSX Chrome exports the filtered transfer and both dispatch and historical receipt lines");

    const cancelled = await service(path, "Create", draftRequest);
    const cancelView = await service(path, "Retrieve", { Id: cancelled.Id });
    await open("en-US");
    await page.route("**/Services/MasterData/Product/List", route => route.abort(), { times: 1 });
    await reopen(cancelView.Entity.Number);
    await modal().getByRole("status").filter({ hasText: "Could not load the draft fields." }).waitFor();
    await modal().getByText("04A browser product", { exact: true }).waitFor();
    assert.equal(await button("Save draft").count(), 0);
    await button("Confirm").waitFor();
    await action("Cancel", "Cancel transfer", true);
    await status(5, "Cancelled");
    pass("04A browser keeps draft lifecycle actions available when lookup fails", { id: cancelled.Id });

    evidence.sql = { transferId: draft.Id, sourceId, destinationId, productId, dispatchId: dispatch.OperationId,
        receiptId: replay.OperationId, reverseReceiptId: reverseReceipt.OperationId, reverseDispatchId: reverseDispatch.OperationId };
    assert.deepEqual(evidence.pageErrors, []);
    assert.deepEqual(evidence.consoleErrors, []);
    evidence.status = "passed";
} catch (error) {
    evidence.error = error.stack;
    await page.screenshot({ path: join(report, "failure.png") }).catch(() => {});
    throw error;
} finally {
    await writeFile(join(report, "browser.json"), JSON.stringify(evidence, null, 2));
    await browser.close();
}

function modal() { return page.locator(".modal.show").last(); }
function button(label) { return modal().getByRole("button", { name: label, exact: true }); }
async function pick(label, value) { await modal().getByLabel(label, { exact: true }).selectOption(String(value)); }
async function confirm() {
    const confirmation = page.locator(".modal.s-ConfirmDialog");
    // Bootstrap can close the confirmation once its opening transition finishes.
    await page.locator('.modal.s-ConfirmDialog[data-confirmation-shown="true"] .modal-footer .btn-primary').click();
    await confirmation.waitFor({ state: "hidden" });
}
async function reopen(number) { await page.locator(".s-EditLink").filter({ hasText: number }).click(); }
async function status(value, label) { await modal().locator(`[data-transfer-status="${value}"]:text-is("${label}")`).waitFor(); }

async function open(language) {
    await context.addCookies([{ name: "LanguagePreference", value: language, url: url.href }]);
    await page.goto(new URL(path, url).href);
    assert.equal(new URL(page.url()).pathname, `/${path}`);
    assert.equal(await page.locator("html").getAttribute("lang"), language);
    await page.locator(".slick-header-column").first().waitFor();
}

async function verifyReceiptHistory(number, revisions) {
    const audit = await browser.newContext({ viewport: evidence.viewport });
    try {
        await audit.addCookies([{ name: "LanguagePreference", value: "en-US", url: url.href }]);
        const auditPage = await audit.newPage();
        auditPage.setDefaultTimeout(10000);
        await auditPage.goto(new URL("Account/Login", url).href);
        await auditPage.locator('input[name="Username"]').fill("admin");
        await auditPage.locator('input[name="Password"]').fill(password);
        await Promise.all([auditPage.waitForURL(candidate => candidate.pathname === "/"), auditPage.locator('#LoginPanel button[type="submit"]').click()]);
        await auditPage.goto(new URL(path, url).href);
        await auditPage.locator(".s-EditLink").filter({ hasText: number }).click();
        const history = auditPage.getByRole("region", { name: "Receipt history" });
        await history.waitFor();
        assert.equal(await history.getByRole("link").count(), 2);
        assert.equal(await auditPage.getByRole("link", { name: "Print receipt", exact: true }).count(), 0);
        await auditPage.screenshot({ path: join(report, "en-historical-receipts.png"), animations: "disabled" });
        for (const revision of revisions) {
            const link = history.getByRole("link", { name: `Print receipt, revision ${revision}`, exact: true });
            const [print] = await Promise.all([auditPage.waitForEvent("popup"), link.click()]);
            try {
                await print.getByRole("heading", { name: `Transfer receipt ${number}` }).waitFor();
                assert.equal(new URL(print.url()).searchParams.get("revision"), revision);
                const fact = label => print.locator("dt").filter({ hasText: label }).locator("xpath=following-sibling::dd[1]");
                assert.equal(await fact(/^Receipt revision$/).textContent(), revision);
                assert.equal(await fact(/^Receipt date$/).textContent(), "12/7/2026");
                assert.equal(await fact(/^Status$/).textContent(), "Reversed");
                await print.getByRole("cell", { name: /^100\.000000 [A-Z]{3}$/ }).waitFor();
            } finally {
                await print.close();
            }
        }
        pass("F25-01 fresh browser session discovers two distinct reversed same-day receipt prints", { revisions });
    } finally {
        await audit.close();
    }
}

function pass(name, observed) {
    evidence.checks.push({ name, observed });
    console.log(`PASS ${name}`);
}

async function action(endpoint, label, confirmation = false) {
    const [response] = await Promise.all([
        page.waitForResponse(response => response.url().endsWith(`/Services/${path}/${endpoint}`)),
        (async () => {
            await button(label).click();
            if (confirmation) await confirm();
        })()
    ]);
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

async function seedStock(warehouseId, productId, unitMeasureId) {
    const vendorGroup = await create("MasterData/VendorGroup", { Name: "04A browser vendors" });
    const vendorCategory = await create("MasterData/VendorCategory", { Name: "04A browser vendor category" });
    const vendorId = await create("MasterData/Vendor", { Name: "04A browser vendor", VendorGroupId: vendorGroup,
        VendorCategoryId: vendorCategory, Street: "Fixture street", City: "Fixture city", State: "Fixture state", ZipCode: "10000",
        PhoneNumber: "5550100", EmailAddress: "04a-vendor@example.test" });
    const po = "Purchasing/PurchaseOrder";
    const receipt = "Purchasing/PurchaseReceipt";
    const order = await service(po, "Create", { WarehouseId: warehouseId, VendorId: vendorId, OrderDate: dispatchDate,
        Lines: [{ LineId: "1", ProductId: productId, UnitMeasureId: unitMeasureId, Quantity: "1", UnitPrice: "100" }] });
    await service(po, "Confirm", { Id: order.Id, Revision: order.Revision });
    const draft = await service(receipt, "Create", { PurchaseOrderId: order.Id, DocumentDate: dispatchDate,
        Lines: [{ LineId: "1", PurchaseOrderLineId: "1", UnitMeasureId: unitMeasureId, Quantity: "1" }] });
    const confirmed = await service(receipt, "Confirm", { Id: draft.Id, Revision: draft.Revision });
    await service(receipt, "Post", { Id: confirmed.Id, Revision: confirmed.Revision, OperationId: randomUUID() });
}
