import assert from "node:assert/strict";

export async function warehouseScopeSession({
    browser, root, control, login, expire, reauthenticate, modal, triggerExpiry, pass, viewerPassword
}, { warehouse, secondWarehouse, customer, unit, product, date, sources }) {
    const context = await browser.newContext({ locale: "vi-VN" });
    const page = await context.newPage();
    page.setDefaultTimeout(12_000);
    const salesPath = "Sales/SalesOrder";
    const returnPath = "Returns/CommercialReturn";
    const business = () => page.locator(".modal.show").last();
    const field = name => business().getByLabel(name, { exact: true });
    const button = name => business().getByRole("button", { name, exact: true });
    const lock = () => modal(page).getByRole("heading", { name: "Bạn không còn quyền truy cập kho được yêu cầu." });
    const warehousePicker = field("Kho");
    const returnKind = field("Loại trả hàng");
    const returnSource = field("Chứng từ gốc");
    const sourceLine = field("Dòng chứng từ gốc");
    const returnQuantity = field("Số lượng trả");
    const physicalSnapshot = await control("return-snapshot");
    let writes = 0;
    page.on("request", request => {
        if (new URL(request.url()).pathname === `/Services/${returnPath}/Create`) writes++;
    });

    try {
        await grant(String(warehouse));
        await login(page, "sessionviewer", viewerPassword);
        await openDraft(salesPath);
        await warehousePicker.selectOption(String(warehouse));
        await field("Khách hàng").selectOption(String(customer));
        await button("Thêm dòng").click();
        await field("Sản phẩm").selectOption(String(product));
        await field("Đơn vị tính").selectOption(String(unit));
        await field("Số lượng").fill("1,234567");
        const originalDraft = await formState();
        assert.equal(await hasWarehouse(secondWarehouse), false);
        for (const granted of [
            [warehouse, secondWarehouse], [warehouse], [warehouse, secondWarehouse]
        ]) {
            await expireOn(salesPath);
            await grant(granted.join(","));
            await recover();
            assert.equal(await hasWarehouse(secondWarehouse), granted.includes(secondWarehouse),
                "Warehouse choices must reflect granted scope after re-authentication");
            assert.equal(await warehousePicker.inputValue(), String(warehouse));
            assert.deepEqual(await formState(), originalDraft);
            assert.equal(await control("return-snapshot"), physicalSnapshot);
        }
        pass("F28-SCOPE-REFRESH grant, revoke and restore update choices without replacing an authorized Sales Order draft");

        for (const { kind, first, second } of sources) {
            await openDraft(returnPath);
            await returnKind.selectOption(kind);
            await selectSource(second);
            await selectSource(first);
            const line = await sourceLine.locator("option").nth(1).getAttribute("value");
            await sourceLine.selectOption(line);
            await returnQuantity.fill("0,123456");
            const draft = await formState();

            // Losing access to the previous source must not lock the new source.
            await expireOn(returnPath);
            await grant(String(warehouse));
            await recover();
            assert.deepEqual(await formState(), draft);

            await expireOn(returnPath);
            await grant(String(secondWarehouse));
            await reauthenticate(page, viewerPassword);
            await lock().waitFor();
            assert.deepEqual(await formState(), draft);
            assert.equal(await modal(page).getByRole("button", { name: "Để sau" }).count(), 0);
            const listed = await native("SourceList", { Kind: kind });
            assert.deepEqual(listed.Entities.map(row => [row.Id, row.WarehouseId]), [[second, secondWarehouse]]);
            const denied = await native("Create", { Kind: kind, SourceId: first, DocumentDate: date,
                Lines: [{ SourceLineId: line, UnitMeasureId: unit, Quantity: "0.123456" }] });
            assert.equal(denied.Error.Code, "InvalidSource");
            assert.equal(writes, 0, "Recovery dispatched a browser mutation");
            assert.equal(await control("return-snapshot"), physicalSnapshot);

            await grant([warehouse, secondWarehouse].join(","));
            await page.bringToFront();
            await page.evaluate(() => document.dispatchEvent(new Event("visibilitychange")));
            await modal(page).waitFor({ state: "hidden" });
            assert.deepEqual(await formState(), draft);

            // Both explicit clearing and changing the kind remove the selected warehouse.
            for (const clear of [() => returnSource.selectOption(""), () => returnKind.selectOption("")]) {
                await openDraft(returnPath);
                await returnKind.selectOption(kind);
                await selectSource(first);
                await clear();
                assert.equal(await returnSource.inputValue(), "");
                await expireOn(returnPath);
                await grant(String(secondWarehouse));
                await recover();
                assert.equal(await returnSource.inputValue(), "");
                assert.equal(await control("return-snapshot"), physicalSnapshot);
                await grant([warehouse, secondWarehouse].join(","));
            }
            pass(`F28-SCOPE ${kind} tracks replacement and clearing, locks the revoked source and preserves exact input`,
                { denied: denied.Error.Code, draft, persisted: JSON.parse(physicalSnapshot) });
        }
    } finally {
        await context.close();
    }

    await grant("all");

    async function grant(ids) {
        assert.equal(await control(`grant-viewer:${ids}`), "updated");
    }

    async function openDraft(path) {
        await page.goto(new URL(path, root).href);
        await page.locator(".add-button:visible").click();
    }

    async function expireOn(path) {
        await expire(page);
        assert.equal(await triggerExpiry(page, `/Services/${path}/List`), 401);
        await modal(page).waitFor();
    }

    async function recover() {
        await reauthenticate(page, viewerPassword);
        await modal(page).waitFor({ state: "hidden" });
    }

    function hasWarehouse(id) {
        return warehousePicker.locator(`option[value="${id}"]`).count().then(count => count > 0);
    }

    async function selectSource(id) {
        await returnSource.selectOption(id);
        await sourceLine.locator("option").nth(1).waitFor({ state: "attached" });
    }

    function formState() {
        return business().locator("input, select").evaluateAll(elements =>
            elements.map(element => [element.getAttribute("aria-label"), element.value]));
    }

    async function native(action, data) {
        const csrf = (await context.cookies(root.href)).find(cookie => cookie.name === "CSRF-TOKEN");
        const response = await page.request.post(new URL(`Services/${returnPath}/${action}`, root).href, {
            headers: { "X-CSRF-TOKEN": decodeURIComponent(csrf.value) }, data
        });
        return response.json();
    }
}
