import assert from "node:assert/strict";
import { randomUUID } from "node:crypto";
import { commercialReview } from "./commercial-review.mjs";
import { commercialLegacyCollision } from "./commercial-legacy-collision.mjs";
import { clickMessageButton, dismissAlert } from "./message-dialog.mjs";

export async function commercialHardening(fixture) {
    const { page, modal, confirm, open, reopen, picker, service, orderPath, stockPath, local, pass,
        warehouseId, partnerField, partnerId, parentField, lineField, parentLabel, base, alternate, tax, product, otherProduct, accountId } = fixture;
    const baseline = process.env.MYWHMS_COMMERCIAL_HARDENING_BASELINE === "1";
    const expectedConsole = [];
    const sql = { drafts: [], operations: [], emptyParents: [] };
    const orderDraft = (productId, quantity = "2") => ({
        WarehouseId: warehouseId, [partnerField]: partnerId, OrderDate: "2026-12-07",
        Lines: [{ LineId: "1", ProductId: productId, UnitMeasureId: base, Quantity: quantity, UnitPrice: "8" }]
    });
    const stockDraft = id => ({
        [parentField]: id, DocumentDate: "2026-12-07",
        Lines: [{ LineId: "1", [lineField]: "1", UnitMeasureId: base, Quantity: "1" }]
    });
    const run = async (name, counterexample, test) => {
        try {
            const trace = await test();
            assert.ok(!baseline || !counterexample, `${name} did not reproduce on baseline`);
            pass(name, trace);
        } catch (error) {
            if (!baseline || !counterexample || !error.message.includes(counterexample)) throw error;
            pass(`${name} baseline counterexample`, { assertion: error.message });
        }
    };
    const response = (path, action) => page.waitForResponse(item => item.url().endsWith(`/Services/${path}/${action}`));
    async function rejected(item, code, statuses = [400, 403]) {
        assert.ok(statuses.includes(item.status()));
        expectedConsole.push(`Failed to load resource: the server responded with a status of ${item.status()} (${item.statusText()})`);
        const error = (await item.json()).Error;
        if (code) assert.equal(error?.Code, code);
        else assert.ok(error?.Code, "Expected a structured scope rejection");
        return error;
    }
    const button = name => modal().getByRole("button", { name, exact: true });
    const reopenDocument = async (path, id) => {
        const saved = await service(path, "Retrieve", { Id: id });
        await open(path, "vi-VN");
        await reopen(saved.Entity.Number);
        return saved;
    };
    const discard = async () => {
        await modal().locator(".modal-header .btn-close").click();
        await confirm();
        await page.locator(".modal.show").last().waitFor({ state: "hidden" });
    };
    const createOrder = async productId => {
        const draft = await service(orderPath, "Create", orderDraft(productId));
        return service(orderPath, "Confirm", { Id: draft.Id, Revision: draft.Revision });
    };
    const review = () => commercialReview({ page, modal, confirm, open, reopenDocument, reopen, service, stockPath,
        orderPath, stockDraft, createOrder, otherProduct, button, response, rejected, sql, pass, local });
    if (process.env.MYWHMS_COMMERCIAL_REVIEW_BASELINE === "1") {
        await review();
        return { expectedConsole, sql };
    }
    const orderA = await createOrder(product);
    const orderB = await createOrder(otherProduct);
    for (const [path, create] of [[orderPath, () => orderDraft(otherProduct, "10")], [stockPath, () => stockDraft(orderA.Id)]]) {
        await run(`03R DIRTY-01 ${path}`, "sent Confirm for an unsaved draft", async () => {
            const { Id } = await service(path, "Create", create());
            const before = await reopenDocument(path, Id);
            const qty = modal().getByLabel(local.quantity, { exact: true });
            await qty.fill("15,000000");
            const result = Promise.race([
                response(path, "Confirm").then(async item => ({ submitted: item.request().postDataJSON() })),
                page.getByText("Hãy lưu bản nháp hoặc tiếp tục chỉnh sửa.", { exact: true }).waitFor().then(() => ({ blocked: true }))
            ]);
            await button(local.confirm).click();
            const observed = await result;
            if (observed.submitted) {
                const stored = await service(path, "Retrieve", { Id });
                assert.fail(`sent Confirm for an unsaved draft: ${JSON.stringify({ ...observed,
                    persistedQuantity: stored.Lines[0].Quantity, resultingRevision: stored.Entity.Revision,
                    documentState: stored.Entity.State })}`);
            }
            assert.equal(await qty.inputValue(), "15,000000");
            const after = await service(path, "Retrieve", { Id });
            assert.equal(after.Entity.Revision, before.Entity.Revision);
            assert.equal(after.Lines[0].Quantity, before.Lines[0].Quantity);
            await discard();
            // Release the persisted draft so it cannot affect another case.
            await service(path, "Cancel", { Id, Revision: before.Entity.Revision });
            sql.drafts.push({ path, id: Id, quantity: after.Lines[0].Quantity, revision: String(BigInt(after.Entity.Revision) + 1n) });
            return { revision: after.Entity.Revision, persistedQuantity: after.Lines[0].Quantity, enteredQuantity: "15,000000" };
        });
    }
    await run(`03R LOOKUP-01/02 ${stockPath}`, "previous source options were reused", async () => {
        await open(stockPath, "vi-VN");
        await page.locator(".add-button:visible").click();
        await picker(parentLabel, orderA.Id);
        const source = modal().getByLabel(local.orderLine, { exact: true });
        await source.locator('option[value="1"]').waitFor({ state: "attached" });
        const original = await source.locator('option[value="1"]').textContent();
        let requestArrived;
        let unblock;
        const arrived = new Promise(resolve => { requestArrived = resolve; });
        const barrier = new Promise(resolve => { unblock = resolve; });
        await page.route(`**/Services/${orderPath}/Retrieve`, async route => {
            assert.equal(route.request().postDataJSON().Id, orderB.Id);
            requestArrived();
            await barrier;
            await route.continue();
        }, { times: 1 });
        const refreshed = response(orderPath, "Retrieve");
        await picker(parentLabel, orderB.Id);
        await arrived;
        let wrongSource;
        try {
            await button("Thêm dòng").evaluate(item => item.click());
            wrongSource = await source.locator('option[value="1"]').allTextContents();
            if (!wrongSource.length) {
                assert.equal(await button(local.save).isDisabled(), true);
                await button(local.save).evaluate(item => item.click());
            }
        } finally {
            unblock();
            await refreshed;
        }
        assert.deepEqual(wrongSource, [], `previous source options were reused: ${original}`);
        await source.locator('option[value="1"]').waitFor({ state: "attached" });
        const current = await source.locator('option[value="1"]').textContent();
        assert.notEqual(current, original);
        await discard();
        return { parentA: orderA.Id, parentB: orderB.Id, original, current };
    });
    let firstPost;
    await run(`03R REC-05/06 ${stockPath}`, "conflicted retry remained in storage", async () => {
        const draft = await service(stockPath, "Create", stockDraft(orderA.Id));
        const ready = await service(stockPath, "Confirm", { Id: draft.Id, Revision: draft.Revision });
        await reopenDocument(stockPath, ready.Id);
        let lostRequest;
        await page.route(`**/Services/${stockPath}/Post`, async route => {
            lostRequest = route.request().postDataJSON();
            await route.abort();
        }, { times: 1 });
        const lost = page.waitForEvent("requestfailed", { predicate: req => req.url().endsWith(`/${stockPath}/Post`) });
        await button(local.post).click();
        await confirm();
        await lost;
        const operationId = randomUUID();
        firstPost = await service(stockPath, "Post", { Id: ready.Id, Revision: ready.Revision, OperationId: operationId });
        await reopenDocument(stockPath, ready.Id);
        const retried = response(stockPath, "Post");
        await button(local.retry).click();
        await confirm();
        const retry = await retried;
        assert.deepEqual(retry.request().postDataJSON(), lostRequest);
        await rejected(retry, "InventoryReplayConflict");
        if (!baseline) await page.getByText("Thao tác đã được thay thế bởi thay đổi khác.", { exact: true }).waitFor();
        const currentStorage = await page.evaluate(uuid => Object.values(sessionStorage).filter(value => value.includes(uuid)), lostRequest.OperationId);
        assert.deepEqual(currentStorage, [], "conflicted retry remained in storage");
        const current = await service(stockPath, "Retrieve", { Id: ready.Id });
        assert.equal(current.Entity.Revision, String(BigInt(ready.Revision) + 1n));
        sql.operations.push({ id: ready.Id, post: operationId, losing: [lostRequest.OperationId], parent: orderA.Id });
        return { attempted: lostRequest, winningOperation: operationId, revision: current.Entity.Revision };
    });
    if (baseline) return { expectedConsole, sql };

    const busy = value => modal().locator(`[aria-busy="${value}"]`).waitFor();
    const qty = () => modal().getByLabel(local.quantity, { exact: true }).first();
    const dirtyMessage = () => page.getByText("Hãy lưu bản nháp hoặc tiếp tục chỉnh sửa.", { exact: true }).last();
    const dismissTransportError = async () => {
        await page.locator('.modal [aria-busy="false"]').waitFor();
        if (await page.locator(".s-AlertDialog.show").count()) await dismissAlert(page);
    };
    const otherWarehouse = (await service("MasterData/Warehouse", "Create", {
        Entity: { Name: `03R alternate draft warehouse ${orderPath}` }
    })).EntityId;
    const draftPayloads = [[orderPath, orderDraft(otherProduct)], [stockPath, stockDraft(orderA.Id)]];
    for (const [path, payload] of draftPayloads) {
        const draft = await service(path, "Create", payload);
        await reopenDocument(path, draft.Id);
        await qty().fill(path === orderPath ? "02,00" : "01,00");
        const confirmed = response(path, "Confirm");
        await button(local.confirm).click();
        const result = await confirmed;
        assert.equal(result.status(), 200);
        const command = await result.json();
        assert.equal(command.Revision, "2");
        await busy(false);
        await service(path, "Cancel", { Id: draft.Id, Revision: command.Revision });
        pass(`03R DIRTY-02 canonical locale formatting ${path}`, { request: result.request().postDataJSON(), revision: command.Revision });

        const editable = await service(path, "Create", payload);
        await reopenDocument(path, editable.Id);
        const lineUnit = modal().getByLabel(local.unit, { exact: true });
        const fields = [[local.unit, () => lineUnit.selectOption(String(alternate)), () => lineUnit.selectOption(String(base))]];
        if (path === orderPath) {
            const price = modal().getByLabel(local.unitPrice, { exact: true });
            fields.push(
                [local.warehouse, () => picker(local.warehouse, otherWarehouse), () => picker(local.warehouse, warehouseId)],
                [local.tax, () => picker(local.tax, tax), () => picker(local.tax, "")],
                [local.unitPrice, () => price.fill("8,123456"), () => price.fill("8,000000")]
            );
        } else {
            fields.push([local.orderLine, () => picker(local.orderLine, ""), () => picker(local.orderLine, "1")]);
        }
        fields.push(["add row", () => button("Thêm dòng").click(), () => button("Xóa dòng").last().click()]);
        fields.push(["remove saved row", () => button("Xóa dòng").first().click(), async () => {
            await discard();
            await reopenDocument(path, editable.Id);
        }]);
        const unexpected = [];
        const monitorConfirm = request => {
            if (request.url().endsWith(`/Services/${path}/Confirm`)) unexpected.push(request.postDataJSON());
        };
        page.on("request", monitorConfirm);
        try {
            for (const [name, change, restore] of fields) {
                await change();
                await button(local.confirm).click();
                await dirtyMessage().waitFor();
                const unchanged = await service(path, "Retrieve", { Id: editable.Id });
                assert.equal(unchanged.Entity.Revision, "1", name);
                assert.deepEqual(unexpected, [], name);
                await restore();
            }
        } finally {
            page.off("request", monitorConfirm);
        }
        pass(`03R DIRTY-02 individual changes block Confirm ${path}`, { fields: fields.map(([name]) => name), confirmRequests: unexpected });
        await qty().fill("0,500000");
        if (path === orderPath) {
            await picker(local.tax, tax);
            await modal().getByLabel(local.unitPrice, { exact: true }).fill("8,123456");
        }
        await picker(local.unit, alternate);
        await button("Thêm dòng").click();
        await button("Xóa dòng").last().click();
        await button(local.confirm).click();
        await dirtyMessage().waitFor();
        assert.equal(await page.evaluate(() => !window.dispatchEvent(new Event("beforeunload", { cancelable: true }))), true);
        await button("Hủy chứng từ").click();
        await confirm();
        assert.equal((await service(path, "Retrieve", { Id: editable.Id })).Entity.Revision, "1");
        await modal().locator(".modal-header .btn-close").click();
        await clickMessageButton(page, "s-ConfirmDialog", "button:not(.btn-primary)");
        assert.equal(await qty().inputValue(), "0,500000");
        await picker(local.unit, base);

        const missedSave = page.waitForEvent("requestfailed", { predicate: request => request.url().endsWith(`/Services/${path}/Update`) });
        await page.route(`**/Services/${path}/Update`, route => route.abort(), { times: 1 });
        await button(local.save).click();
        const lostSave = await missedSave;
        await dismissTransportError();
        const salesOrder = path === "Sales/SalesOrder";
        const successToasts = page.locator(".toast-success .toast-message");
        if (salesOrder) assert.equal(await successToasts.count(), 0);
        assert.equal(lostSave.postDataJSON().Lines[0].Quantity, "0.500000");
        assert.equal(await qty().inputValue(), "0,500000");
        assert.equal((await service(path, "Retrieve", { Id: editable.Id })).Entity.Revision, "1");
        pass(`03R DIRTY-03 network failure retains the draft ${path}`, { request: lostSave.postDataJSON(), revision: "1" });

        let releaseSave;
        let serverSaved;
        const saveBarrier = new Promise(resolve => { releaseSave = resolve; });
        const savedAtServer = new Promise(resolve => { serverSaved = resolve; });
        await page.route(`**/Services/${path}/Update`, async route => {
            const committed = await route.fetch();
            serverSaved({ status: committed.status(), request: route.request().postDataJSON() });
            await saveBarrier;
            await route.fulfill({ response: committed });
        }, { times: 1 });
        await button(local.save).click();
        const saved = await savedAtServer;
        try {
            assert.equal(saved.status, 200);
            assert.equal(saved.request.Lines[0].Quantity, "0.500000");
            if (salesOrder) assert.equal(await successToasts.count(), 0);
            assert.equal(await qty().evaluate(input => !!input.closest("[inert]")), true);
            await qty().evaluate(input => input.focus());
            await page.keyboard.insertText("9");
            assert.equal(await qty().inputValue(), "0,500000");
        } finally {
            releaseSave();
        }
        await busy(false);
        if (salesOrder) {
            await successToasts.first().waitFor();
            assert.deepEqual(await successToasts.allTextContents(), ["Đã lưu chứng từ nháp thành công."]);
            await successToasts.first().waitFor({ state: "hidden" });
        }
        const persisted = await service(path, "Retrieve", { Id: editable.Id });
        assert.equal(persisted.Lines[0].Quantity, "0.500000");
        assert.equal(persisted.Entity.Revision, "2");
        if (path === orderPath) {
            assert.equal(persisted.Lines[0].UnitPrice, "8.123456");
            assert.equal(persisted.Entity.TaxId, tax);
        }
        pass(`03R DIRTY-02/04/05 delayed Save preserves the submitted snapshot ${path}`, { request: saved.request, revision: persisted.Entity.Revision });

        const external = { ...saved.request, Revision: persisted.Entity.Revision, Lines: [{ ...saved.request.Lines[0], Quantity: "0.75" }] };
        await service(path, "Update", external);
        await qty().fill("1,125000");
        const stale = response(path, "Update");
        await button(local.save).click();
        const staleResponse = await stale;
        await rejected(staleResponse, path === orderPath
            ? (path.startsWith("Sales") ? "SalesOrderRevisionConflict" : "PurchaseOrderRevisionConflict")
            : "InventoryDocumentRevisionConflict");
        await dismissAlert(page);
        if (salesOrder) {
            assert.equal(await successToasts.count(), 0);
            pass("UX-11 network failure and service rejection retain input and show no success toast");
        }
        assert.equal(await qty().inputValue(), "1,125000");
        const winning = await service(path, "Retrieve", { Id: editable.Id });
        assert.equal(winning.Entity.Revision, "3");
        assert.equal(winning.Lines[0].Quantity, "0.750000");
        await discard();
        sql.drafts.push({ path, id: editable.Id, quantity: "0.750000", revision: "3" });
        pass(`03R DIRTY-03/06 rejected stale Save retains entered values ${path}`, {
            request: staleResponse.request().postDataJSON(), winner: winning.Entity.Revision, storedQuantity: winning.Lines[0].Quantity
        });
    }
    const grantsPath = "WarehouseSecurity/UserWarehouseGrant";
    const withoutScope = async run => {
        const grants = await service(grantsPath, "List", {});
        const grant = grants.Entities.find(row => row.UserId === accountId && row.AllWarehouses);
        assert.ok(grant, "Expected the explicit admin warehouse grant");
        await service(grantsPath, "Delete", { EntityId: grant.Id });
        try {
            return await run();
        } finally {
            await service(grantsPath, "Create", { Entity: { UserId: grant.UserId, AllWarehouses: true } });
        }
    };
    const orderC = await createOrder(product);
    await open(stockPath, "vi-VN");
    await page.locator(".add-button:visible").click();
    const sourceOption = () => modal().getByLabel(local.orderLine, { exact: true }).first().locator('option[value="1"]');
    await picker(parentLabel, orderA.Id);
    await sourceOption().waitFor({ state: "attached" });
    await qty().fill("1,25");
    await picker(parentLabel, orderB.Id);
    await clickMessageButton(page, "s-ConfirmDialog", "button:not(.btn-primary)");
    assert.equal(await modal().getByLabel(parentLabel, { exact: true }).inputValue(), orderA.Id);
    assert.equal(await qty().inputValue(), "1,25");
    await qty().fill("");

    let releaseB;
    let enteredB;
    const barrierB = new Promise(resolve => { releaseB = resolve; });
    const arrivedB = new Promise(resolve => { enteredB = resolve; });
    await page.route(`**/Services/${orderPath}/Retrieve`, async route => {
        assert.equal(route.request().postDataJSON().Id, orderB.Id);
        const retrieved = await route.fetch();
        enteredB();
        await barrierB;
        await route.fulfill({ response: retrieved });
    }, { times: 1 });
    await picker(parentLabel, orderB.Id);
    await arrivedB;
    const responseFor = id => page.waitForResponse(item => item.url().endsWith(`/Services/${orderPath}/Retrieve`) &&
        item.request().postDataJSON().Id === id);
    const c = responseFor(orderC.Id);
    await picker(parentLabel, orderC.Id);
    assert.equal((await c).status(), 200);
    await sourceOption().waitFor({ state: "attached" });
    const currentCaption = await sourceOption().textContent();
    await picker(local.orderLine, "1");
    await qty().fill("1,25");
    const b = responseFor(orderB.Id);
    releaseB();
    assert.equal((await b).status(), 200);
    await (await b).finished();
    await page.evaluate(() => new Promise(resolve => requestAnimationFrame(resolve)));
    assert.equal(await qty().inputValue(), "1,25");
    assert.equal(await modal().getByLabel(parentLabel, { exact: true }).inputValue(), orderC.Id);
    assert.equal(await sourceOption().textContent(), currentCaption);
    await picker(parentLabel, "");
    await confirm();
    assert.equal(await sourceOption().count(), 0);
    assert.equal(await button(local.save).isDisabled(), true);
    pass(`03R LOOKUP-03/05 generation, empty selection and discard ${stockPath}`,
        { delayed: orderB.Id, retained: orderC.Id, preservedDraft: "1,25" });

    let releaseScoped;
    let scopedArrived;
    const scopedBarrier = new Promise(resolve => { releaseScoped = resolve; });
    const scopedRequest = new Promise(resolve => { scopedArrived = resolve; });
    await page.route(`**/Services/${orderPath}/Retrieve`, async route => {
        scopedArrived();
        await scopedBarrier;
        await route.continue();
    }, { times: 1 });
    await picker(parentLabel, orderB.Id);
    await scopedRequest;
    try {
        await withoutScope(async () => {
            const pendingResponse = responseFor(orderB.Id);
            releaseScoped();
            const denial = await rejected(await pendingResponse);
            await page.getByText("Không tải được đơn nguồn.", { exact: true }).waitFor();
            assert.equal(await sourceOption().count(), 0);
            assert.equal(await button("Thêm dòng").isDisabled(), true);
            assert.equal(await button(local.save).isDisabled(), true);
            pass(`03R LOOKUP-04/06 same-session scope denial clears the source choices ${stockPath}`, { code: denial.Code });
        });
    } finally {
        releaseScoped();
    }
    const restored = responseFor(orderB.Id);
    await button("Tải lại đơn nguồn").click();
    assert.equal((await restored).status(), 200);
    await sourceOption().waitFor({ state: "attached" });
    await discard();
    sql.emptyParents.push(orderC.Id);

    const stockReady = async id => {
        const draft = await service(stockPath, "Create", stockDraft(id));
        return service(stockPath, "Confirm", { Id: draft.Id, Revision: draft.Revision });
    };
    const legacyParent = await createOrder(otherProduct);
    const legacy = await stockReady(legacyParent.Id);
    const legacyPath = stockPath.split("/")[1];
    const legacyKey = `MyWHMS.${legacyPath}.${legacy.Id}.Post`;
    const legacyTuple = { Id: legacy.Id, Revision: legacy.Revision, OperationId: randomUUID() };
    await page.evaluate(([key, tuple]) => sessionStorage.setItem(key, JSON.stringify(tuple)), [legacyKey, legacyTuple]);
    await reopenDocument(stockPath, legacy.Id);
    assert.equal(await button(local.post).isVisible(), false);
    assert.equal(await button(local.retry).isVisible(), false);
    const legacyInspection = response(stockPath, "InspectPost");
    await button("Kiểm tra kết quả").click();
    assert.equal((await (await legacyInspection).json()).Outcome, "Unknown");
    assert.equal(await page.evaluate(key => sessionStorage.getItem(key), legacyKey), JSON.stringify(legacyTuple));
    await service(stockPath, "Post", legacyTuple);
    const legacySettled = response(stockPath, "InspectPost");
    await button("Kiểm tra kết quả").click();
    assert.equal((await (await legacySettled).json()).Outcome, "Committed");
    await busy(false);
    assert.equal(await page.evaluate(key => sessionStorage.getItem(key), legacyKey), null);
    sql.operations.push({ id: legacy.Id, post: legacyTuple.OperationId, parent: legacyParent.Id, losing: [] });
    pass(`03R REC-08 legacy pending tuple permits inspection without cross-account retry ${stockPath}`,
        { attempted: legacyTuple, outcomes: ["Unknown", "Committed"] });

    const other = await stockReady(orderB.Id);
    await reopenDocument(stockPath, other.Id);
    let notReceived;
    await page.route(`**/Services/${stockPath}/Post`, async route => {
        notReceived = route.request().postDataJSON();
        await route.abort();
    }, { times: 1 });
    const lostAtNetwork = page.waitForEvent("requestfailed", { predicate: request => request.url().endsWith(`/${stockPath}/Post`) });
    await button(local.post).click();
    await confirm();
    await lostAtNetwork;
    await dismissTransportError();
    const pendingEntry = await page.evaluate(uuid => Object.entries(sessionStorage).find(([, value]) => value.includes(uuid)), notReceived.OperationId);
    assert.ok(pendingEntry);
    await withoutScope(async () => {
        const deniedInspection = response(stockPath, "InspectPost");
        await button("Kiểm tra kết quả").click();
        await rejected(await deniedInspection, "WarehouseScopeDenied");
        await dismissAlert(page);
        const list = response(stockPath, "List");
        await open(stockPath, "vi-VN");
        assert.deepEqual((await (await list).json()).Entities, []);
        assert.equal(await page.evaluate(key => sessionStorage.getItem(key), pendingEntry[0]), pendingEntry[1]);
        assert.equal(await page.locator(".s-EditLink:visible").count(), 0);
    });
    await reopenDocument(stockPath, other.Id);
    const inspected = response(stockPath, "InspectPost");
    await button("Kiểm tra kết quả").click();
    assert.equal((await (await inspected).json()).Outcome, "Unknown");
    await page.route(`**/Services/${stockPath}/Post`, route => route.fulfill({
        status: 503, json: { Error: { Code: "InventoryReplayConflict", Arguments: "MyWHMS.StockOperationRejected.v1" } }
    }), { times: 1 });
    const unavailable = response(stockPath, "Post");
    await button(local.retry).click();
    await confirm();
    const unavailableResponse = await unavailable;
    await rejected(unavailableResponse, "InventoryReplayConflict", [503]);
    assert.deepEqual(unavailableResponse.request().postDataJSON(), notReceived);
    await dismissAlert(page);
    await busy(false);
    assert.equal(await page.evaluate(key => sessionStorage.getItem(key), pendingEntry[0]), pendingEntry[1]);
    const [exact] = await Promise.all([response(stockPath, "Post"), (async () => {
        await button(local.retry).click();
        await confirm();
    })()]);
    assert.deepEqual(exact.request().postDataJSON(), notReceived);
    assert.equal((await exact.json()).OperationId, notReceived.OperationId);
    await busy(false);
    sql.operations.push({ id: other.Id, post: notReceived.OperationId, parent: orderB.Id, losing: [] });
    pass(`03R REC-03/07 unreachable request, reload with revoked scope and exact retry ${stockPath}`, {
        attempted: notReceived, outcomeBeforeRetry: "Unknown"
    });

    const later = await stockReady(orderA.Id);
    const laterPost = await service(stockPath, "Post", { Id: later.Id, Revision: later.Revision, OperationId: randomUUID() });
    const current = await reopenDocument(stockPath, firstPost.Id);
    const key = pendingEntry[0].replace(`.${other.Id}.Post`, `.${firstPost.Id}.Reverse`);
    const reason = () => modal().getByLabel(local.reason, { exact: true });
    await page.evaluate(key => sessionStorage.setItem(key, "{bad json"), key);
    await reopenDocument(stockPath, firstPost.Id);
    await reason().waitFor();
    assert.equal(await page.evaluate(key => sessionStorage.getItem(key), key), null);
    const entry = JSON.parse(pendingEntry[1]);
    entry.account++;
    entry.action = "Reverse";
    entry.request = { Id: firstPost.Id, Revision: current.Entity.Revision, OperationId: randomUUID(), Reason: "Other account" };
    await page.evaluate(([key, entry]) => sessionStorage.setItem(key, JSON.stringify(entry)), [key, entry]);
    await reopenDocument(stockPath, firstPost.Id);
    await reason().waitFor();
    assert.equal(await page.evaluate(key => sessionStorage.getItem(key), key), null);
    await reason().fill("Blocked by later movement");
    const failedReverse = response(stockPath, "Reverse");
    await button(local.reverse).click();
    await confirm();
    const failed = await failedReverse;
    const validation = await rejected(failed, stockPath.startsWith("Sales") ? "InventoryReversalNotLatest" : "PurchaseReceiptReversalOrder");
    assert.equal(validation.Arguments, "MyWHMS.StockOperationRejected.v1");
    await busy(false);
    assert.equal(await reason().isEditable(), true);
    assert.equal(await page.evaluate(key => sessionStorage.getItem(key), key), null);
    assert.equal((await service(stockPath, "Retrieve", { Id: firstPost.Id })).Entity.Revision, current.Entity.Revision);
    sql.operations[0].losing.push(failed.request().postDataJSON().OperationId);
    pass(`03R REC-04/08 definitive rollback and malformed pending storage ${stockPath}`, { code: validation.Code, revision: current.Entity.Revision });

    await service(stockPath, "Reverse", { Id: later.Id, Revision: laterPost.Revision, OperationId: randomUUID(), Reason: "Reverse the later movement" });
    await reason().fill("  Corrected reason after rejection  ");
    let committedReverse;
    let lostReverse;
    await page.route(`**/Services/${stockPath}/Reverse`, async route => {
        lostReverse = route.request().postDataJSON();
        const committed = await route.fetch();
        committedReverse = await committed.json();
        await route.abort();
    }, { times: 1 });
    const reverseFailed = page.waitForEvent("requestfailed", { predicate: request => request.url().endsWith(`/${stockPath}/Reverse`) });
    await button(local.reverse).click();
    await confirm();
    await reverseFailed;
    assert.equal(lostReverse.Reason, "Corrected reason after rejection");
    assert.equal(committedReverse.OperationId, lostReverse.OperationId);
    await reopenDocument(stockPath, firstPost.Id);
    assert.equal(await reason().inputValue(), lostReverse.Reason);
    assert.equal(await reason().isEditable(), false);
    assert.equal((await service(stockPath, "InspectReverse", lostReverse)).Outcome, "Committed");
    assert.equal((await service(stockPath, "InspectReverse", { ...lostReverse, Reason: "A different reason" })).Outcome, "Conflicted");
    const replayedReverse = response(stockPath, "Reverse");
    await button("Thử lại đảo giao dịch").click();
    await confirm();
    const replay = await replayedReverse;
    assert.deepEqual(replay.request().postDataJSON(), lostReverse);
    assert.equal((await replay.json()).Replayed, true);
    await busy(false);
    sql.operations[0].reverse = lostReverse.OperationId;
    sql.operations[0].reason = lostReverse.Reason;
    pass(`03R REC-02/09 lost Reverse acknowledgement preserves the replacement reason ${stockPath}`,
        { attempted: lostReverse, revision: committedReverse.Revision, replayed: true });
    if (process.env.MYWHMS_COUNTS === "1") {
        await commercialLegacyCollision({ page, confirm, reopenDocument, service, stockPath, stockDraft, createOrder,
            otherProduct, button, response, pass, base, accountId });
    }
    await review();
    return { expectedConsole, sql };
}
