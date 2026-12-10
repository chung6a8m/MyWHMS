import assert from "node:assert/strict";
import { randomUUID } from "node:crypto";
import { dismissAlert } from "./message-dialog.mjs";

export async function commercialReview(fixture) {
    const { page, modal, confirm, open, reopenDocument, reopen, service, stockPath, orderPath, stockDraft, createOrder,
        otherProduct, button, response, rejected, sql, pass, local } = fixture;
    const baseline = process.env.MYWHMS_COMMERCIAL_REVIEW_BASELINE === "1";
    const busy = () => page.locator('.modal [aria-busy="false"]').waitFor();
    const storage = key => page.evaluate(key => sessionStorage.getItem(key), key);
    const dismissError = async () => {
        await busy();
        if (await page.locator(".s-AlertDialog.show").count()) await dismissAlert(page);
    };

    const parent = await createOrder(otherProduct);
    const draft = await service(stockPath, "Create", stockDraft(parent.Id));
    const details = await service(stockPath, "Retrieve", { Id: draft.Id });
    await open(stockPath, "vi-VN");
    let announceSource;
    let releaseSource;
    const sourceHeld = new Promise(resolve => { announceSource = resolve; });
    const sourceBarrier = new Promise(resolve => { releaseSource = resolve; });
    const sourceRoute = `**/Services/${orderPath}/Retrieve`;
    const childRoute = `**/Services/${stockPath}/Retrieve`;
    let failChild = false;
    const delaySource = async route => {
        const pending = await route.fetch();
        announceSource();
        await sourceBarrier;
        await route.fulfill({ response: pending });
    };
    const childRefresh = route => {
        if (!failChild) return route.continue();
        failChild = false;
        return route.abort();
    };
    await page.route(sourceRoute, delaySource);
    await page.route(childRoute, childRefresh);
    await reopen(details.Entity.Number);
    await sourceHeld;
    failChild = true;
    const cancel = response(stockPath, "Cancel");
    const failedRefresh = page.waitForEvent("requestfailed", { predicate: request => request.url().endsWith(`/${stockPath}/Retrieve`) });
    await button("Hủy chứng từ").click();
    await confirm();
    const acknowledged = await cancel;
    assert.equal(acknowledged.status(), 200);
    const committed = await acknowledged.json();
    await failedRefresh;
    await dismissError();
    const reload = button("Tải lại chứng từ");
    await reload.waitFor();
    const parentResponse = response(orderPath, "Retrieve");
    releaseSource();
    const parentReply = await parentResponse;
    assert.equal(parentReply.status(), 200);
    await parentReply.finished();
    await page.unroute(sourceRoute, delaySource);
    await page.unroute(childRoute, childRefresh);
    await page.evaluate(() => new Promise(resolve => requestAnimationFrame(() => requestAnimationFrame(resolve))));
    const stale = [button("Thêm dòng"), button(local.save), button(local.confirm)];
    if (baseline) {
        await page.waitForFunction(button => !button.disabled, await button(local.save).elementHandle());
        assert.deepEqual(await Promise.all(stale.map(action => action.isDisabled())), [false, false, false]);
    } else {
        assert.deepEqual(await Promise.all(stale.map(action => action.isDisabled())), [true, true, true]);
        await stale[0].evaluate(button => button.click());
        assert.equal(await modal().getByLabel(local.quantity, { exact: true }).count(), 1);
        assert.equal(await modal().getByLabel(local.quantity, { exact: true }).isEditable(), false);
        const read = response(stockPath, "Retrieve");
        await reload.click();
        const recovered = await read;
        assert.equal(recovered.request().postDataJSON().Id, draft.Id);
        assert.equal((await recovered.json()).Entity.State, 4);
        await busy();
        assert.equal(await modal().getByRole("button", { name: local.save, exact: true }).count(), 0);
    }
    const persisted = await service(stockPath, "Retrieve", { Id: draft.Id });
    assert.equal(persisted.Entity.State, 4);
    assert.equal(persisted.Entity.Revision, String(BigInt(draft.Revision) + 1n));
    sql.drafts.push({ path: stockPath, id: draft.Id, quantity: "1", revision: persisted.Entity.Revision, state: 4 });
    pass(`03R F16-STALE-UNLOCK ${stockPath}${baseline ? " baseline counterexample" : ""}`,
        { cancel: acknowledged.request().postDataJSON(), revision: committed.Revision, restoredStaleActions: baseline });

    for (const action of ["Post", "Reverse"]) {
        for (const originalWins of baseline ? [false] : [false, true]) {
            const source = await createOrder(otherProduct);
            const child = await service(stockPath, "Create", stockDraft(source.Id));
            const ready = await service(stockPath, "Confirm", { Id: child.Id, Revision: child.Revision });
            const originalPost = action === "Reverse" ? await service(stockPath, "Post",
                { Id: ready.Id, Revision: ready.Revision, OperationId: randomUUID() }) : null;
            const tuple = { Id: child.Id, Revision: (originalPost ?? ready).Revision, OperationId: randomUUID(),
                ...(originalPost && { Reason: "Earlier unscoped reason" }) };
            const legacy = `MyWHMS.${stockPath.split("/")[1]}.${child.Id}.${action}`;
            await page.evaluate(([key, tuple]) => sessionStorage.setItem(key, JSON.stringify(tuple)), [legacy, tuple]);
            await reopenDocument(stockPath, child.Id);
            const replacementAction = button("Thay thế thao tác cũ");
            assert.equal(await replacementAction.isVisible(), false);
            const inspection = response(stockPath, `Inspect${action}`);
            await button("Kiểm tra kết quả").click();
            assert.equal((await (await inspection).json()).Outcome, "Unknown");
            await busy();
            assert.equal(await storage(legacy), JSON.stringify(tuple));
            if (baseline) {
                assert.equal(await replacementAction.isVisible(), false);
                assert.equal(await button(originalPost ? local.reverse : local.post).isVisible(), false);
                pass(`03R F16-LEGACY-REC ${stockPath} ${action} baseline counterexample`, { tuple, outcome: "Unknown" });
                continue;
            }

            if (originalPost) {
                const reason = modal().getByLabel(local.reason, { exact: true });
                assert.equal(await reason.inputValue(), "");
                await reason.fill("  Authorized replacement  ");
            }
            let held;
            let unblock;
            const arrived = new Promise(resolve => { held = resolve; });
            const barrier = new Promise(resolve => { unblock = resolve; });
            await page.route(`**/Services/${stockPath}/${action}`, async route => {
                held(route.request().postDataJSON());
                await barrier;
                await route.continue();
            }, { times: 1 });
            const submission = response(stockPath, action);
            await replacementAction.click();
            // The response is held by the fixture until the competing command is exercised.
            await confirm({ waitForClose: false });
            const replacement = await arrived;
            let reply;
            try {
                assert.equal(replacement.Id, tuple.Id);
                assert.equal(replacement.Revision, tuple.Revision);
                assert.notEqual(replacement.OperationId, tuple.OperationId);
                assert.equal(replacement.Reason, originalPost ? "Authorized replacement" : undefined);
                assert.equal(await storage(legacy), JSON.stringify(tuple));
                if (originalWins) await service(stockPath, action, tuple);
            } finally {
                unblock();
                reply = await submission;
            }
            await page.locator(".modal.s-ConfirmDialog").waitFor({ state: "hidden" });
            if (originalWins) {
                await rejected(reply, "InventoryReplayConflict");
            } else {
                assert.equal(reply.status(), 200);
                assert.equal((await reply.json()).OperationId, replacement.OperationId);
                await service(stockPath, action, tuple, "InventoryReplayConflict");
            }
            await busy();
            assert.equal(await storage(legacy), null);
            const winner = originalWins ? tuple : replacement;
            const loser = originalWins ? replacement : tuple;
            const current = await service(stockPath, "Retrieve", { Id: child.Id });
            assert.equal(current.Entity.Revision, String(BigInt(tuple.Revision) + 1n));
            sql.operations.push({ id: child.Id, parent: source.Id, post: originalPost?.OperationId ?? winner.OperationId,
                ...(originalPost && { reverse: winner.OperationId, reason: winner.Reason }), losing: [loser.OperationId] });
            pass(`03R F16-LEGACY-REC ${stockPath} ${action} originalWins=${originalWins}`, { tuple, replacement, revision: current.Entity.Revision });
        }
    }
}
