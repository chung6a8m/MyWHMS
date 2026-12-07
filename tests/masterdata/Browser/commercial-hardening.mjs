import assert from "node:assert/strict";
import { randomUUID } from "node:crypto";

export async function commercialHardening(fixture) {
    const { page, modal, confirm, open, reopen, picker, service, orderPath, stockPath, local, pass,
        warehouseId, partnerField, partnerId, parentField, lineField, parentLabel, base, product, otherProduct } = fixture;
    const baseline = process.env.MYWHMS_COMMERCIAL_HARDENING_BASELINE === "1";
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
        await page.locator(".modal.show").waitFor({ state: "hidden" });
    };
    const createOrder = async productId => {
        const draft = await service(orderPath, "Create", orderDraft(productId));
        return service(orderPath, "Confirm", { Id: draft.Id, Revision: draft.Revision });
    };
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
            assert.equal(observed.submitted, undefined, `sent Confirm for an unsaved draft: ${JSON.stringify(observed)}`);
            assert.equal(await qty.inputValue(), "15,000000");
            const after = await service(path, "Retrieve", { Id });
            assert.equal(after.Entity.Revision, before.Entity.Revision);
            assert.equal(after.Lines[0].Quantity, before.Lines[0].Quantity);
            await discard();
            // Release the persisted draft so it cannot affect another case.
            await service(path, "Cancel", { Id, Revision: before.Entity.Revision });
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
            if (!wrongSource.length) assert.equal(await button(local.save).isDisabled(), true);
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
    await run(`03R REC-03/05/06 ${stockPath}`, "conflicted retry remained in storage", async () => {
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
        await service(stockPath, "Post", { Id: ready.Id, Revision: ready.Revision, OperationId: operationId });
        await reopenDocument(stockPath, ready.Id);
        const retried = response(stockPath, "Post");
        await button(local.retry).click();
        await confirm();
        const retry = await retried;
        assert.deepEqual(retry.request().postDataJSON(), lostRequest);
        assert.equal((await retry.json()).Error?.Code, "InventoryReplayConflict");
        if (!baseline) await page.getByText("Thao tác đã được thay thế bởi thay đổi khác.", { exact: true }).waitFor();
        const currentStorage = await page.evaluate(uuid => Object.values(sessionStorage).filter(value => value.includes(uuid)), lostRequest.OperationId);
        assert.deepEqual(currentStorage, [], "conflicted retry remained in storage");
        const current = await service(stockPath, "Retrieve", { Id: ready.Id });
        assert.equal(current.Entity.Revision, String(BigInt(ready.Revision) + 1n));
        return { attempted: lostRequest, winningOperation: operationId, revision: current.Entity.Revision };
    });
}
