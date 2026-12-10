import assert from "node:assert/strict";
import { confirmMessage, observeMessageDialogs } from "./message-dialog.mjs";
import { documentLineWorkbook, documentListWorkbook } from "./document-excel.mjs";
import { randomUUID } from "node:crypto";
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
const report = join(process.env.MYWHMS_BROWSER_REPORT, "counts");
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

const path = "StockCounts/StockCount";
const date = "2026-12-07";
const vi = { warehouse: "Kho", product: "Sản phẩm", unit: "Đơn vị tính", quantity: "Số lượng kiểm kê",
    cost: "Đơn giá theo đơn vị cơ sở", date: "Ngày kiểm kê", save: "Lưu bản nháp", confirm: "Xác nhận", post: "Ghi sổ",
    retry: "Thử lại ghi sổ" };

try {
    await page.goto(new URL("Account/Login", url).href);
    await page.locator('input[name="Username"]').fill("admin");
    await page.locator('input[name="Password"]').fill(password);
    await Promise.all([page.waitForURL(candidate => candidate.pathname === "/"), page.locator('#LoginPanel button[type="submit"]').click()]);

    const warehouse = await create("MasterData/Warehouse", { Name: "04C browser warehouse" });
    const base = await create("MasterData/UnitMeasure", { Name: "04C browser each" });
    const alternate = await create("MasterData/UnitMeasure", { Name: "04C browser case" });
    const group = await create("MasterData/ProductGroup", { Name: "04C browser group" });
    const createProduct = name => create("MasterData/Product", { Name: name, Physical: true, UnitPriceText: "0.000000",
        BaseUnitMeasureId: base, ProductGroupId: group });
    const stocked = await createProduct("04C browser counted zero");
    const empty = await createProduct("04C browser unchanged empty");
    const found = await createProduct("04C browser found stock");
    const conversion = "MasterData/ProductUnitConversion";
    const conversionId = await create(conversion, { ProductId: stocked, UnitMeasureId: alternate, FactorText: "3.000000000" });
    await seedStock(warehouse, stocked, base);

    await open("vi-VN");
    await page.locator(".add-button:visible").click();
    await pick(vi.warehouse, warehouse);
    await control(vi.date).fill(date);
    await pick(vi.product, stocked);
    await pick(vi.unit, alternate);
    await control(vi.quantity).fill("0,000000");
    await button("Thêm dòng").click();
    await pick(vi.product, empty, 1);
    await pick(vi.unit, base, 1);
    await control(vi.quantity, 1).fill("0,000000");
    await button("Thêm dòng").click();
    await pick(vi.product, found, 2);
    await pick(vi.unit, base, 2);
    await control(vi.quantity, 2).fill("1,000000");
    await control(vi.cost, 2).fill("0,000000");
    await control(vi.cost, 2).locator("xpath=..").getByText("04C browser each", { exact: true }).waitFor();
    const [request, draft] = await action("Create", vi.save);
    assert.equal(request.WarehouseId, warehouse);
    assert.deepEqual(request.Lines.map(line => [line.ProductId, line.CountedQuantity, line.BaseUnitCost]),
        [[stocked, "0.000000", undefined], [empty, "0.000000", undefined], [found, "1.000000", "0.000000"]]);
    await action("Confirm", vi.confirm);
    await status(2, "Đã xác nhận");
    const confirmed = await service(path, "Retrieve", { Id: draft.Id });
    assert.deepEqual(confirmed.Lines.map(line => [line.CountedBaseQuantity, line.SystemQuantity, line.VarianceQuantity, line.ConversionFactor]),
        [["0.000000", "3.000000", "-3.000000", "3.000000000"], ["0.000000", "0.000000", "0.000000", "1.000000000"],
            ["1.000000", "0.000000", "1.000000", "1.000000000"]]);
    assert.equal(confirmed.Lines[0].SystemValue, "99.999999");
    assert.equal(confirmed.Lines[2].AcquisitionAmount, "0.000000");
    await service(conversion, "Update", { EntityId: conversionId, Entity: { FactorText: "4.000000000" } });
    pass("04C browser Vietnamese entry freezes explicit zero and exact mixed count measurements", { lines: confirmed.Lines });

    const { tuple, committed } = await lostPost(vi.post);
    assert.equal(tuple.Revision, confirmed.Entity.Revision);
    await open("vi-VN");
    await reopen(confirmed.Entity.Number);
    await status(3, "Đã ghi sổ");
    const replay = await retryPost(vi.retry, tuple, committed);
    await modal().getByRole("heading", { name: "Lịch sử kiểm kê", exact: true }).waitFor();
    await modal().getByText(replay.OperationId, { exact: true }).waitFor();
    await modal().getByText(/^-99,999999 [A-Z]{3}$/).waitFor();
    const posted = await service(path, "Retrieve", { Id: draft.Id });
    assert.equal(posted.Entity.HasVariance, true);
    assert.deepEqual(posted.Lines.map(line => [line.PostedQuantity ?? null, line.PostedValue ?? null]),
        [["-3.000000", "-99.999999"], [null, null], ["1.000000", "0.000000"]]);
    assert.deepEqual(posted.Audit.map(item => item.Action), ["Create", "Confirm", "Post"]);
    assert.equal(posted.Audit[2].ActorUserId, accountId);
    assert.equal(posted.Audit[2].OperationId, replay.OperationId);
    await page.screenshot({ path: join(report, "vi-count-posted.png"), animations: "disabled" });
    pass("04C browser lost Post response replays exactly and keeps unchanged lines out of stock", { replay, audit: posted.Audit });

    await open("en-US");
    await reopen(confirmed.Entity.Number);
    await status(3, "Posted");
    await control("Reversal reason").fill("  Correct counted stock  ");
    const [reverse, reversal] = await action("Reverse", "Reverse", true);
    await status(5, "Reversed");
    assert.equal(reverse.Reason, "Correct counted stock");
    const reversed = await service(path, "Retrieve", { Id: draft.Id });
    assert.deepEqual(reversed.Lines.map(line => [line.ReversedQuantity ?? null, line.ReversedValue ?? null]),
        [["3.000000", "99.999999"], [null, null], ["-1.000000", "0.000000"]]);
    assert.equal(reversed.Audit.at(-1).ReversalReason, reverse.Reason);
    await page.screenshot({ path: join(report, "en-count-reversed.png"), animations: "disabled" });
    pass("04C browser English reversal compensates both signs of exact posted variance", { lines: reversed.Lines, audit: reversed.Audit });

    await open("en-US");
    await page.locator(".add-button:visible").click();
    await pick("Warehouse", warehouse);
    await control("Count date").fill(date);
    await pick("Product", stocked);
    await pick("Unit", base);
    await control("Counted quantity").fill("3.000000");
    const [, equal] = await action("Create", "Save draft");
    await action("Confirm", "Confirm");
    await status(2, "Confirmed");
    const equalDetails = await service(path, "Retrieve", { Id: equal.Id });
    assert.equal(equalDetails.Lines[0].VarianceQuantity, "0.000000");
    const equalPost = await lostPost("Post");
    await open("en-US");
    await reopen(equalDetails.Entity.Number);
    await status(3, "Posted");
    const equalReplay = await retryPost("Retry posting", equalPost.tuple, equalPost.committed);
    await modal().getByText("This count posted with no stock movement.", { exact: true }).waitFor();
    assert.equal(await button("Reverse").count(), 0);
    const equalPosted = await service(path, "Retrieve", { Id: equal.Id });
    assert.equal(equalPosted.Entity.HasVariance, false);
    assert.equal(equalPosted.Lines[0].PostedQuantity ?? null, null);
    assert.deepEqual(equalPosted.Audit.map(item => item.Action), ["Create", "Confirm", "Post"]);
    assert.equal(equalPosted.Audit[2].OperationId, equalReplay.OperationId);
    assert.match(equalPosted.Audit[2].BusinessDate, /^\d{4}-\d{2}-\d{2}$/);
    assert.equal((await service(path, "InspectPost", equalPost.tuple)).Outcome, "Committed");
    await page.screenshot({ path: join(report, "en-count-no-variance.png"), animations: "disabled" });
    pass("04C browser no-variance post remains auditable and exactly replayable without a reverse action", { audit: equalPosted.Audit });
    await documentLineWorkbook(page, "StockCount", equal.Id, report);
    await documentListWorkbook(page, path, "StockCount", equalDetails.Entity.Number, report);
    pass("06A-DOCUMENT-XLSX Chrome exports a filtered count and saved no-variance lines");

    const collisionDraft = await service(path, "Create", { WarehouseId: warehouse, DocumentDate: date,
        Lines: [{ ProductId: stocked, UnitMeasureId: base, CountedQuantity: "3.000000" }] });
    const collisionCount = await service(path, "Confirm", { Id: collisionDraft.Id, Revision: collisionDraft.Revision });
    const collisionDetails = await service(path, "Retrieve", { Id: collisionCount.Id });
    await open("en-US");
    await reopen(collisionDetails.Entity.Number);
    await status(2, "Confirmed");
    await page.evaluate(operation => {
        const generate = crypto.randomUUID.bind(crypto);
        crypto.randomUUID = () => { crypto.randomUUID = generate; return operation; };
    }, equalReplay.OperationId);
    const collision = await lostPost("Post", "InventoryReplayConflict");
    assert.equal(collision.tuple.OperationId, equalReplay.OperationId);
    assert.equal(collision.committed.Error.Arguments, "MyWHMS.StockOperationRejected.v1");
    await open("en-US");
    await reopen(collisionDetails.Entity.Number);
    await button("Retry posting").waitFor();
    const [inspected, inspection] = await action("InspectPost", "Check outcome");
    assert.deepEqual(inspected, collision.tuple);
    assert.equal(inspection.Outcome, "Conflicted");
    await button("Retry posting").waitFor({ state: "hidden" });
    await status(2, "Confirmed");
    const rejected = await service(path, "Retrieve", { Id: collisionCount.Id });
    assert.equal(rejected.Entity.Revision, collisionCount.Revision);
    assert.deepEqual(rejected.Audit.map(entry => entry.Action), ["Create", "Confirm"]);
    const [replacement, replacementResult] = await action("Post", "Post", true);
    assert.equal(replacement.Revision, collision.tuple.Revision);
    assert.notEqual(replacement.OperationId, collision.tuple.OperationId);
    assert.equal(replacementResult.OperationId, replacement.OperationId);
    await status(3, "Posted");
    pass("04R browser retires the collided pending tuple and posts the same revision with a new GUID",
        { rejectedCommand: collision.tuple, rejection: collision.committed.Error, inspection, replacement, replacementResult });

    evidence.sql = { countId: draft.Id, postId: replay.OperationId, reverseId: reversal.OperationId,
        equalCountId: equal.Id, equalPostId: equalReplay.OperationId, warehouse, stocked, empty, found };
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
async function status(value, label) { await modal().locator(`[data-stock-count-status="${value}"]:text-is("${label}")`).waitFor(); }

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

async function lostPost(label, expectedRejection) {
    let tuple;
    let committed;
    await page.route(`**/Services/${path}/Post`, async route => {
        tuple = route.request().postDataJSON();
        committed = await (await route.fetch()).json();
        await route.abort();
    }, { times: 1 });
    const lost = page.waitForEvent("requestfailed", { predicate: request => request.url().endsWith(`/${path}/Post`) });
    await button(label).click();
    await confirm();
    await lost;
    if (expectedRejection) {
        assert.equal(committed?.Error?.Code, expectedRejection);
    } else {
        assert.equal(committed?.Error ?? null, null, JSON.stringify(committed?.Error));
        assert.equal(committed.OperationId, tuple.OperationId);
    }
    return { tuple, committed };
}

async function retryPost(label, tuple, committed) {
    const [retry, replay] = await action("Post", label, true);
    assert.deepEqual(retry, tuple);
    assert.equal(replay.Replayed, true);
    assert.equal(replay.OperationId, tuple.OperationId);
    assert.equal(replay.Revision, committed.Revision);
    await button(label).waitFor({ state: "hidden" });
    return replay;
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
    const adjustments = "Adjustments/StockAdjustment";
    const draft = await service(adjustments, "Create", { Kind: 1,
        DocumentDate: date, Lines: [{ WarehouseId: warehouseId, ProductId: productId, UnitMeasureId: unitMeasureId,
            Quantity: "3.000000", BaseUnitCost: "33.333333" }] });
    const confirmed = await service(adjustments, "Confirm", { Id: draft.Id, Revision: draft.Revision });
    await service(adjustments, "Post", { Id: confirmed.Id, Revision: confirmed.Revision, OperationId: randomUUID() });
}
