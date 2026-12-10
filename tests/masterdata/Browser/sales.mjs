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
const report = join(process.env.MYWHMS_BROWSER_REPORT, "sales");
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
const currentUx = process.env.MYWHMS_COMMERCIAL_HARDENING_BASELINE !== "1" &&
    process.env.MYWHMS_COMMERCIAL_REVIEW_BASELINE !== "1";
const so = "Sales/SalesOrder";
const delivery = "Sales/SalesDelivery";
const local = { order: "Đơn bán hàng", orderLine: "Dòng đơn bán", warehouse: "Kho", customer: "Khách hàng", product: "Sản phẩm",
    unit: "Đơn vị tính", quantity: "Số lượng", unitPrice: "Đơn giá chưa thuế", tax: "Thuế", save: "Lưu nháp", confirm: "Xác nhận",
    post: "Ghi sổ", posted: "Đã ghi sổ", reverse: "Đảo giao dịch", reversed: "Đã đảo giao dịch", retry: "Thử lại ghi sổ",
    reason: "Lý do đảo giao dịch", close: "Đóng đơn bán", delivery: "Phiếu giao hàng", closed: "Đã đóng" };

try {
    await page.goto(new URL("Account/Login", url).href);
    await page.locator('input[name="Username"]').fill("admin");
    await page.locator('input[name="Password"]').fill(password);
    await Promise.all([page.waitForURL(candidate => candidate.pathname === "/"), page.locator('#LoginPanel button[type="submit"]').click()]);
    const warehouseName = currentUx ? "Kho tổng" : "03B browser warehouse";
    const otherWarehouseName = "Kho hàng dự phòng";
    const warehouseId = await create("MasterData/Warehouse", { Name: warehouseName });
    const otherWarehouseId = currentUx ? await create("MasterData/Warehouse", { Name: otherWarehouseName }) : undefined;
    const base = await create("MasterData/UnitMeasure", { Name: "03B browser each" });
    const alternate = await create("MasterData/UnitMeasure", { Name: "03B browser case" });
    const group = await create("MasterData/ProductGroup", { Name: "03B browser group" });
    const customerGroup = await create("MasterData/CustomerGroup", { Name: "03B browser customers" });
    const customerCategory = await create("MasterData/CustomerCategory", { Name: "03B browser customer category" });
    const vendorGroup = await create("MasterData/VendorGroup", { Name: "03B browser vendors" });
    const vendorCategory = await create("MasterData/VendorCategory", { Name: "03B browser vendor category" });
    const contact = { Street: "Fixture street", City: "Fixture city", State: "Fixture state", ZipCode: "10000", PhoneNumber: "5550100" };
    const customerId = await create("MasterData/Customer", { ...contact, Name: "03B browser customer", EmailAddress: "03b-customer@example.test",
        CustomerGroupId: customerGroup, CustomerCategoryId: customerCategory });
    const vendorId = await create("MasterData/Vendor", { ...contact, Name: "03B browser vendor", EmailAddress: "03b-vendor@example.test",
        VendorGroupId: vendorGroup, VendorCategoryId: vendorCategory });
    const product = await create("MasterData/Product", { Name: "03B browser product", UnitPriceText: "0.000000", BaseUnitMeasureId: base, ProductGroupId: group });
    const tax = await create("Settings/Tax", { Name: "03B browser tax", PercentageText: "10.000000" });
    await create("MasterData/ProductUnitConversion", { ProductId: product, UnitMeasureId: alternate, FactorText: "3.000000000" });
    await seedStock(warehouseId, vendorId, product, base);

    await culture("vi-VN");
    await open(so, "vi-VN");
    await page.locator(".add-button:visible").click();
    await picker(local.warehouse, warehouseId);
    await picker(local.customer, customerId);
    await picker(local.tax, tax);
    await picker(local.product, product);
    await picker(local.unit, alternate);
    await modal().getByLabel(local.quantity, { exact: true }).fill("2,000000");
    await modal().getByLabel(local.unitPrice, { exact: true }).fill("100,000000");
    const [saved, order] = await action(so, "Create", local.save);
    assert.equal(saved.Lines[0].Quantity, "2.000000");
    assert.equal(saved.Lines[0].UnitPrice, "100.000000");
    if (currentUx) await verifyDraftUx(order, warehouseId, warehouseName, otherWarehouseId, otherWarehouseName);
    await action(so, "Confirm", local.confirm);
    await status("order", "Đã xác nhận");
    const initial = await service(so, "Retrieve", { Id: order.Id });
    assert.equal(initial.Entity.Subtotal, "200.000000");
    assert.equal(initial.Entity.TaxAmount, "20.000000");
    assert.equal(initial.Entity.Total, "220.000000");
    assert.equal(initial.Lines[0].ReservedQuantity, "6.000000");
    if (currentUx) pass("UX-14 saved order confirms using its latest revision and reserves stock");
    pass("03B-UI-01 Vietnamese confirmation freezes exact tax and reserves six base units", { tax: initial.Entity.TaxAmount });
    await documentLineWorkbook(page, "SalesOrder", order.Id, report);

    await Promise.all([page.waitForURL(candidate => candidate.pathname === `/${delivery}`),
        modal().getByRole("link", { name: local.delivery }).click()]);
    const first = await deliveryDraft(base, "2");
    await action(delivery, "Confirm", local.confirm);
    await status("delivery", "Đã xác nhận");
    await action(delivery, "Post", local.post, true);
    await status("delivery", local.posted);
    const firstPost = await service(delivery, "Retrieve", { Id: first.Id });
    assert.equal(firstPost.Lines[0].StockValue, "-16.000000");
    assert.equal(firstPost.Lines[0].UnitCost, "8.000000");
    await modal().getByText(/^-16,000000 /).waitFor();
    await page.screenshot({ path: join(report, "vi-delivery-posted.png") });
    pass("03B-UI-01 partial delivery costs eight per base unit despite the selling price", { value: firstPost.Lines[0].StockValue });
    await documentLineWorkbook(page, "SalesDelivery", first.Id, report);

    await open(delivery, "vi-VN");
    await page.locator(".add-button:visible").click();
    await picker(local.order, order.Id);
    const second = await deliveryDraft(base, "1");
    await action(delivery, "Confirm", local.confirm);
    await status("delivery", "Đã xác nhận");
    let committed;
    let lostRequest;
    await page.route(`**/Services/${delivery}/Post`, async route => {
        lostRequest = route.request().postDataJSON();
        committed = await (await route.fetch()).json();
        await route.abort();
    }, { times: 1 });
    const failedPost = page.waitForEvent("requestfailed", { predicate: req => req.url().endsWith(`/${delivery}/Post`) });
    await modal().getByRole("button", { name: local.post, exact: true }).click();
    await confirm();
    await failedPost;
    assert.equal(committed.OperationId, lostRequest.OperationId);
    const posted = await service(delivery, "Retrieve", { Id: second.Id });
    await open(delivery, "vi-VN");
    await reopen(posted.Entity.Number);
    const [retry, replay] = await action(delivery, "Post", local.retry, true);
    assert.deepEqual(retry, lostRequest);
    assert.equal(replay.Replayed, true);
    assert.equal(replay.OperationId, committed.OperationId);
    pass("03B-UI-01 delivery retry after losing the response and reloading uses the original command", { revision: replay.Revision });

    await modal().getByLabel(local.reason, { exact: true }).fill("03B browser reversal");
    await action(delivery, "Reverse", local.reverse, true);
    await status("delivery", local.reversed);
    await open(so, "vi-VN");
    await reopen(initial.Entity.Number);
    await status("order", "Đã giao một phần");
    const afterReverse = await service(so, "Retrieve", { Id: order.Id });
    assert.equal(afterReverse.Lines[0].ReservedQuantity, "4.000000");
    assert.equal(afterReverse.Lines[0].DeliveredQuantity, "2.000000");
    await action(so, "Close", local.close, true);
    await status("order", local.closed);
    const closed = await service(so, "Retrieve", { Id: order.Id });
    assert.equal(closed.Lines[0].DeliveredQuantity, "2.000000");
    assert.equal(closed.Lines[0].ReservedQuantity, "0.000000");
    assert.equal(closed.Lines[0].ReleasedQuantity, "4.000000");
    await culture("en-US");
    await open(so, "en-US");
    await reopen(initial.Entity.Number);
    await status("order", "Closed");
    await modal().getByRole("columnheader", { name: "Released quantity" }).waitFor();
    await page.screenshot({ path: join(report, "en-sales-order-closed.png") });
    pass("03B-UI-01 reverse restores allocation and short close releases four units while preserving two delivered",
        { delivered: closed.Lines[0].DeliveredQuantity, released: closed.Lines[0].ReleasedQuantity });
    await documentListWorkbook(page, so, "SalesOrder", initial.Entity.Number, report);
    await documentListWorkbook(page, delivery, "SalesDelivery", firstPost.Entity.Number, report);
    pass("06A-DOCUMENT-XLSX Chrome uses the filtered sales and delivery grids and both saved Vietnamese editors");
    assert.deepEqual(evidence.pageErrors, []);
    assert.deepEqual(evidence.consoleErrors, []);
    const otherProduct = await create("MasterData/Product", { Name: "03R browser alternate delivery product",
        UnitPriceText: "0.000000", BaseUnitMeasureId: base, ProductGroupId: group });
    await seedStock(warehouseId, vendorId, otherProduct, base);
    await seedStock(warehouseId, vendorId, otherProduct, base);
    await culture("vi-VN");
    const hardening = await commercialHardening({ page, modal, confirm, open, reopen, picker, service, local, pass, orderPath: so, stockPath: delivery,
        partnerField: "CustomerId", partnerId: customerId, parentField: "SalesOrderId", lineField: "SalesOrderLineId",
        parentLabel: local.order, warehouseId, base, alternate, tax, product, otherProduct, accountId });
    evidence.sql = hardening.sql;
    if (currentUx) await verifyScopedWarehouse(warehouseId, warehouseName);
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
async function status(kind, expected) { await modal().locator(`[data-sales-status="${kind}"]:text-is("${expected}")`).waitFor(); }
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

async function verifyDraftUx(order, warehouseId, warehouseName, otherWarehouseId, otherWarehouseName) {
    const success = page.locator(".toast-success .toast-message");
    const viToast = "Đã lưu chứng từ nháp thành công.";
    const createToastVisible = await success.first().waitFor({ timeout: 2000 }).then(() => true, () => false);
    const createToasts = await success.allTextContents();
    if (createToastVisible) await page.screenshot({ path: join(report, "draft-save-toast.png") });

    await closeSavedDraft();
    const draft = await service(so, "Retrieve", { Id: order.Id });
    assert.equal(draft.Entity.WarehouseId, warehouseId);
    assert.equal(draft.Entity.WarehouseName, warehouseName);
    await open(so, "vi-VN");
    const lookupResponse = page.waitForResponse(response => response.url().endsWith("/Services/MasterData/Warehouse/List"));
    await reopen(draft.Entity.Number);
    const warehouse = modal().getByLabel(local.warehouse, { exact: true });
    await warehouse.waitFor();
    const lookup = await lookupResponse;
    const labels = await warehouse.evaluate(select => {
        const style = getComputedStyle(select);
        const canvas = document.createElement("canvas").getContext("2d");
        canvas.font = `${style.fontSize} ${style.fontFamily}`;
        const longestCaption = Math.max(...[...select.options].map(option => canvas.measureText(option.text).width));
        const textWidth = select.clientWidth - parseFloat(style.paddingLeft) - parseFloat(style.paddingRight);
        return { longestCaption, textWidth, selected: select.selectedOptions[0]?.text, value: select.value, width: select.clientWidth,
            color: style.color, background: style.backgroundColor, fontSize: style.fontSize,
            options: [...select.options].filter(option => option.value).map(option => [option.value, option.text]) };
    });
    const projection = (await lookup.json()).Entities.map(row => [String(row.Id), row.Name ?? null]);
    pass("Sales Order draft lookup and Save Draft observations", {
        labels, projection, columnSelection: lookup.request().postDataJSON().ColumnSelection,
        createToastVisible, createToasts, storedWarehouse: draft.Entity.WarehouseName
    });
    await page.screenshot({ path: join(report, "draft-selected-warehouse.png") });
    assert.deepEqual({ selected: labels.selected, createToasts }, { selected: warehouseName, createToasts: [viToast] });
    assert.equal(createToastVisible, true);
    assert.equal(labels.value, String(warehouseId));
    assert.deepEqual(labels.options, projection);
    assert.ok(projection.every(([, name]) => name?.trim()));
    assert.ok(labels.width > 0 && parseFloat(labels.fontSize) > 0 && labels.color !== labels.background);
    assert.ok(labels.textWidth + 1 >= labels.longestCaption, "Warehouse captions must fit the visible editor");
    await warehouse.click();
    await page.screenshot({ path: join(report, "draft-warehouse-dropdown.png") });
    await warehouse.press("Escape");
    // Chrome screenshots can omit the OS popup. Capture the same native options expanded in-page as well.
    await warehouse.evaluate(select => select.size = select.options.length);
    try {
        await warehouse.screenshot({ path: join(report, "draft-warehouse-options.png") });
    } finally {
        await warehouse.evaluate(select => select.removeAttribute("size"));
    }
    for (const [label, expected] of [[local.customer, "03B browser customer"], [local.product, "03B browser product"],
        [local.unit, "03B browser case"]]) {
        const editor = modal().getByLabel(label, { exact: true });
        assert.equal(await editor.isVisible(), true);
        assert.equal(await editor.locator("option:checked").textContent(), expected);
    }
    pass("UX-01/02/05/07/12/13 Vietnamese labels, rendered create toast, and unchanged order editors");

    const otherIndex = await warehouse.evaluate((select, value) =>
        [...select.options].findIndex(option => option.value === value), String(otherWarehouseId));
    assert.ok(otherIndex > 0);
    await warehouse.press("Home");
    for (let index = 0; index < otherIndex; index++) await warehouse.press("ArrowDown");
    assert.equal(await warehouse.inputValue(), String(otherWarehouseId));
    assert.equal(await warehouse.locator("option:checked").textContent(), otherWarehouseName);
    const [, moved] = await action(so, "Update", local.save);
    await success.first().waitFor();
    assert.deepEqual(await success.allTextContents(), [viToast]);
    const stored = await service(so, "Retrieve", { Id: order.Id });
    assert.equal(stored.Entity.Revision, moved.Revision);
    assert.equal(stored.Entity.WarehouseId, otherWarehouseId);
    assert.equal(stored.Entity.WarehouseName, otherWarehouseName);
    await closeSavedDraft();
    await open(so, "vi-VN");
    await reopen(stored.Entity.Number);
    assert.equal(await warehouse.inputValue(), String(otherWarehouseId));
    assert.equal(await warehouse.locator("option:checked").textContent(), otherWarehouseName);
    pass("UX-03/04/08 warehouse change saves, reopens, and produces one Update toast", { warehouseId: otherWarehouseId });

    await culture("en-US");
    await open(so, "en-US");
    await reopen(stored.Entity.Number);
    const englishWarehouse = modal().getByLabel("Warehouse", { exact: true });
    const englishSave = modal().getByRole("button", { name: "Save draft", exact: true });
    const quantity = modal().getByLabel("Quantity", { exact: true });
    await quantity.fill("0");
    await englishSave.click();
    assert.equal(await quantity.evaluate(input => input.validity.customError), true);
    assert.equal(await success.count(), 0);
    assert.equal(await quantity.inputValue(), "0");
    assert.equal((await service(so, "Retrieve", { Id: order.Id })).Entity.Revision, moved.Revision);
    pass("UX-10 invalid quantity leaves the draft unchanged and produces no success toast");
    await quantity.fill("2");
    await englishWarehouse.selectOption(String(warehouseId));
    const englishToast = "Draft saved successfully.";
    await action(so, "Update", "Save draft");
    await success.first().waitFor();
    assert.deepEqual(await success.allTextContents(), [englishToast]);
    await englishSave.waitFor();
    await action(so, "Update", "Save draft");
    await success.nth(1).waitFor();
    assert.deepEqual(await success.allTextContents(), [englishToast, englishToast]);
    await success.first().waitFor({ state: "hidden", timeout: 10000 });
    pass("UX-09/12 two successive saves show one English toast each and the toasts dismiss automatically");

    await culture("vi-VN");
    await open(so, "vi-VN");
    await reopen(stored.Entity.Number);
}

async function closeSavedDraft() {
    await modal().locator('[aria-busy="false"]').waitFor();
    await modal().locator(".modal-header .btn-close").click();
    await modal().waitFor({ state: "hidden" });
}

async function verifyScopedWarehouse(warehouseId, warehouseName) {
    const grantsPath = "WarehouseSecurity/UserWarehouseGrant";
    const grants = (await service(grantsPath, "List", {})).Entities;
    const allWarehouses = grants.find(row => row.UserId === accountId && row.AllWarehouses);
    assert.ok(allWarehouses);
    const assignedGrant = await create(grantsPath, { UserId: accountId, WarehouseId: warehouseId, AllWarehouses: false });
    try {
        await service(grantsPath, "Delete", { EntityId: allWarehouses.Id });
        await open(so, "vi-VN");
        await page.locator(".add-button:visible").click();
        const warehouse = modal().getByLabel(local.warehouse, { exact: true });
        await warehouse.waitFor();
        const scopedOptions = await warehouse.evaluate(select =>
            [...select.options].filter(option => option.value).map(option => [option.value, option.text]));
        assert.deepEqual(scopedOptions, [[String(warehouseId), warehouseName]]);
        pass("UX-06 the Sales Order picker displays only the assigned warehouse", { scopedOptions });
    } finally {
        const currentGrants = (await service(grantsPath, "List", {})).Entities;
        if (!currentGrants.some(row => row.UserId === accountId && row.AllWarehouses))
            await create(grantsPath, { UserId: accountId, AllWarehouses: true });
        await service(grantsPath, "Delete", { EntityId: assignedGrant });
    }
}

async function deliveryDraft(base, quantity) {
    await picker(local.orderLine, "1");
    await picker(local.unit, base);
    await modal().getByLabel(local.quantity, { exact: true }).fill(`${quantity},000000`);
    const [request, response] = await action(delivery, "Create", local.save);
    assert.equal(request.Lines[0].Quantity, `${quantity}.000000`);
    return response;
}

async function seedStock(warehouseId, vendorId, product, unit) {
    const po = "Purchasing/PurchaseOrder";
    const receipt = "Purchasing/PurchaseReceipt";
    const date = "2026-12-07";
    const order = await service(po, "Create", { WarehouseId: warehouseId, VendorId: vendorId, OrderDate: date,
        Lines: [{ LineId: "1", ProductId: product, UnitMeasureId: unit, Quantity: "10", UnitPrice: "8" }] });
    await service(po, "Confirm", { Id: order.Id, Revision: order.Revision });
    const draft = await service(receipt, "Create", { PurchaseOrderId: order.Id, DocumentDate: date,
        Lines: [{ LineId: "1", PurchaseOrderLineId: "1", UnitMeasureId: unit, Quantity: "10" }] });
    const confirmed = await service(receipt, "Confirm", { Id: draft.Id, Revision: draft.Revision });
    const { randomUUID } = await import("node:crypto");
    await service(receipt, "Post", { Id: confirmed.Id, Revision: confirmed.Revision, OperationId: randomUUID() });
}

async function create(path, entity) { return (await service(path, "Create", { Entity: entity })).EntityId; }
async function service(path, endpoint, data, expectedError) {
    const csrf = (await context.cookies(url.href)).find(cookie => cookie.name === "CSRF-TOKEN");
    const response = await page.request.post(new URL(`Services/${path}/${endpoint}`, url).href, {
        headers: { "X-CSRF-TOKEN": decodeURIComponent(csrf.value) }, data
    });
    const body = await response.json();
    assert.equal(body.Error?.Code, expectedError, `${path}/${endpoint} ${JSON.stringify(body.Error)}`);
    assert.equal(response.status(), expectedError ? 400 : 200);
    return body;
}
