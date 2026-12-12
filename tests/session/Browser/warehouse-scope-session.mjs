import assert from "node:assert/strict";
import { verifyMobileReads, readMobileBootstrap } from "./mobile.mjs";

export async function warehouseScopeSession({
    browser, root, control, login, expire, reauthenticate, modal, triggerExpiry, pass, viewerPassword
}, fixture) {
    const { warehouse, secondWarehouse, customer, unit, product, date, sources } = fixture;
    const context = await browser.newContext({ locale: "vi-VN" });
    const page = await context.newPage();
    page.setDefaultTimeout(12_000);
    const salesPath = "Sales/SalesOrder";
    const returnPath = "Returns/CommercialReturn";
    const adjustmentPath = "Adjustments/StockAdjustment";
    const business = () => page.locator(".modal.show").last();
    const field = name => business().getByLabel(name, { exact: true });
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
        const account = await page.locator('meta[name="whms-account"]').getAttribute("content");
        await verifyMobileReads(page, account, fixture, pass);
        await openDraft(salesPath);
        await warehousePicker.selectOption(String(warehouse));
        await field("Khách hàng").selectOption(String(customer));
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
            const bootstrap = await readMobileBootstrap(page, account);
            assert.deepEqual(bootstrap.Warehouses.map(row => row.Id).sort(), granted.slice().sort());
            assert.equal(await hasWarehouse(secondWarehouse), granted.includes(secondWarehouse),
                "Warehouse choices must reflect granted scope after re-authentication");
            if (granted.includes(secondWarehouse))
                assert.equal(await warehousePicker.locator(`option[value="${secondWarehouse}"]`).textContent(), "Session second warehouse");
            assert.equal(await warehousePicker.inputValue(), String(warehouse));
            assert.deepEqual(await formState(), originalDraft);
            assert.equal(await control("return-snapshot"), physicalSnapshot);
        }
        pass("F28-SCOPE-REFRESH grant, revoke and restore update choices without replacing an authorized Sales Order draft");

        await openDraft(adjustmentPath);
        const adjustmentKind = field("Loại phiếu");
        const scrapWarehouse = field("Kho loại bỏ");
        await adjustmentKind.selectOption("1");
        await warehousePicker.selectOption(String(secondWarehouse));
        await field("Sản phẩm").selectOption(String(product));
        await field("Đơn vị tính").selectOption(String(unit));
        await field("Số lượng").fill("1,234567");
        await adjustmentKind.selectOption("3");
        await scrapWarehouse.selectOption(String(warehouse));
        await expireOn(adjustmentPath);
        await grant(String(warehouse));
        await recover();
        assert.equal(await scrapWarehouse.inputValue(), String(warehouse));
        assert.equal(await field("Số lượng").inputValue(), "1,234567");
        await adjustmentKind.selectOption("1");
        await warehousePicker.selectOption(String(warehouse));
        assert.equal(await hasWarehouse(secondWarehouse), false);
        await expireOn(adjustmentPath);
        await grant([warehouse, secondWarehouse].join(","));
        await recover();
        await business().getByRole("button", { name: "Thêm dòng", exact: true }).click();
        assert.equal(await warehousePicker.first().inputValue(), String(warehouse));
        assert.equal(await warehousePicker.last().locator(`option[value="${secondWarehouse}"]`).textContent(), "Session second warehouse");
        assert.equal(await field("Số lượng").first().inputValue(), "1,234567");
        assert.equal(await control("return-snapshot"), physicalSnapshot);
        pass("F28-SCOPE-REFRESH Adjustment recovery ignores a warehouse hidden by Scrap and new lines use restored choices");

        for (const { kind, first, second } of sources) {
            await openDraft(returnPath);
            const available = await pickReturnKind(kind);
            assert.deepEqual(available.map(row => [row.Id, row.WarehouseId]).sort(),
                [[first, warehouse], [second, secondWarehouse]].sort(), `${kind} sources and warehouses`);
            await selectSource(second);
            await selectSource(first);
            const line = await sourceLine.locator("option").nth(1).getAttribute("value");
            await sourceLine.selectOption(line);
            await returnQuantity.fill("0,123456");
            const draft = await formState();

            // Losing access to the previous source must not lock the new source.
            await expireOn(returnPath);
            await grant(String(warehouse));
            const refreshedSources = waitForReturnSources();
            await recover();
            const refreshed = await refreshedSources;
            assert.equal(refreshed.status(), 200);
            assert.deepEqual((await refreshed.json()).Entities.map(row => row.Id), [first]);
            assert.equal(await returnSource.locator(`option[value="${second}"]`).count(), 0);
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
                await pickReturnKind(kind);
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
        await returnSource.selectOption(String(id));
        await sourceLine.locator("option").nth(1).waitFor({ state: "attached" });
    }

    function waitForReturnSources() {
        return page.waitForResponse(response => new URL(response.url()).pathname === `/Services/${returnPath}/SourceList`);
    }

    async function pickReturnKind(kind) {
        const response = waitForReturnSources();
        await returnKind.selectOption(kind);
        const reply = await response;
        const result = await reply.json();
        assert.equal(reply.status(), 200, `${kind} source list: ${result.Error?.Code ?? reply.status()}`);
        return result.Entities;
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
