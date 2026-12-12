import assert from "node:assert/strict";
import { randomUUID } from "node:crypto";
import { join } from "node:path";

export async function commercialSession({ page, context, root, report, control, expire, password, reauthenticate, modal, pass }) {
    const orderPath = "Sales/SalesOrder";
    const deliveryPath = "Sales/SalesDelivery";
    const purchasePath = "Purchasing/PurchaseOrder";
    const receiptPath = "Purchasing/PurchaseReceipt";
    const date = "2026-12-08";
    const business = () => page.locator(".modal.show").last();
    const label = (name) => business().getByLabel(name, { exact: true });
    const button = (name) => business().getByRole("button", { name, exact: true });
    const requests = { orderSaves: 0, confirms: 0, posts: 0 };
    const observe = req => {
        const path = new URL(req.url()).pathname;
        if (path === `/Services/${orderPath}/Create`) requests.orderSaves++;
        if (path === `/Services/${orderPath}/Confirm`) requests.confirms++;
        if (path === `/Services/${deliveryPath}/Post`) requests.posts++;
    };
    page.on("request", observe);

    try {
        const warehouse = await create("MasterData/Warehouse", { Name: "Session stock warehouse" });
        const unit = await create("MasterData/UnitMeasure", { Name: "Session stock unit" });
        const productGroup = await create("MasterData/ProductGroup", { Name: "Session products" });
        const product = await create("MasterData/Product", {
            Name: "Session stock product", BaseUnitMeasureId: unit, ProductGroupId: productGroup, UnitPriceText: "8.000000"
        });
        const address = { Street: "Trial street", City: "City", State: "Region", ZipCode: "10000", PhoneNumber: "5550100" };
        const customer = await create("MasterData/Customer", {
            ...address, Name: "Session customer", EmailAddress: "session-customer@example.test",
            CustomerGroupId: await create("MasterData/CustomerGroup", { Name: "Session customers" }),
            CustomerCategoryId: await create("MasterData/CustomerCategory", { Name: "Session customer category" })
        });
        const vendor = await create("MasterData/Vendor", {
            ...address, Name: "Session vendor", EmailAddress: "session-vendor@example.test",
            VendorGroupId: await create("MasterData/VendorGroup", { Name: "Session vendors" }),
            VendorCategoryId: await create("MasterData/VendorCategory", { Name: "Session vendor category" })
        });
        const purchased = await service(purchasePath, "Create", { WarehouseId: warehouse, VendorId: vendor, OrderDate: date,
            Lines: [{ LineId: "1", ProductId: product, UnitMeasureId: unit, Quantity: "10", UnitPrice: "8" }] });
        await service(purchasePath, "Confirm", { Id: purchased.Id, Revision: purchased.Revision });
        const receipt = await service(receiptPath, "Create", { PurchaseOrderId: purchased.Id, DocumentDate: date,
            Lines: [{ LineId: "1", PurchaseOrderLineId: "1", UnitMeasureId: unit, Quantity: "10" }] });
        const confirmedReceipt = await service(receiptPath, "Confirm", { Id: receipt.Id, Revision: receipt.Revision });
        await service(receiptPath, "Post", { Id: receipt.Id, Revision: confirmedReceipt.Revision, OperationId: randomUUID() });
        const seeded = await snapshot();
        assert.equal(seeded.quantity, "10.000000");
        assert.equal(seeded.reserved, "0.000000");
        assert.equal(seeded.value, "80.000000");
        assert.equal(seeded.operationCount, 1);
        assert.equal(seeded.ledgerCount, 1);
        assert.equal(seeded.orderCount, 0);

        await page.goto(new URL(orderPath, root).href);
        await page.locator(".add-button:visible").click();
        await label("Kho").selectOption(String(warehouse));
        await label("Khách hàng").selectOption(String(customer));
        await button("Thêm dòng").click();
        const quantities = ["1,000001", "2,000002"];
        const prices = ["8,123456", "7,000001"];
        for (const index of [0, 1]) {
            await label("Sản phẩm").nth(index).selectOption(String(product));
            await label("Đơn vị tính").nth(index).selectOption(String(unit));
            await label("Số lượng").nth(index).fill(quantities[index]);
            await label("Đơn giá chưa thuế").nth(index).fill(prices[index]);
        }
        const editing = label("Số lượng").nth(1);
        await editing.focus();
        const stateBefore = await formState();
        await expire(page);
        // Force a real protected read while a detail editor owns focus.
        const denied = await page.evaluate(async () => (await fetch("/Services/Sales/SalesOrder/List", {
            method: "POST", headers: { "Content-Type": "application/json" }, body: "{}"
        })).status);
        assert.equal(denied, 401);
        await modal(page).waitFor();
        assert.equal(requests.orderSaves, 0);
        await page.screenshot({ path: join(report, "06-commercial-expired-editor.png") });
        await recover();
        assert.deepEqual(await formState(), stateBefore);
        assert.equal(await editing.evaluate(node => document.activeElement === node), true);
        assert.deepEqual(await snapshot(), seeded);
        const draft = await action(orderPath, "Create", "Lưu nháp");
        assert.equal(requests.orderSaves, 1);
        const drafted = await snapshot();
        assert.equal(drafted.orderCount, 1);
        assert.deepEqual(drafted.orderLines, [
            { LineId: 1, quantity: "1.000001", unitPrice: "8.123456" },
            { LineId: 2, quantity: "2.000002", unitPrice: "7.000001" }
        ]);
        pass("SES-06 Sales Order retains two exact-decimal editors, header and focus", { form: stateBefore, sql: drafted });

        await button("Xác nhận").waitFor();
        await expire(page);
        await button("Xác nhận").click();
        await modal(page).waitFor();
        assert.equal(requests.confirms, 0);
        assert.deepEqual(await snapshot(), drafted);
        assert.equal(await control("edit-order"), "updated");
        const changed = await snapshot();
        assert.equal(changed.orderRevision, drafted.orderRevision + 1);
        await recover();
        const staleReply = page.waitForResponse(reply => new URL(reply.url()).pathname === `/Services/${orderPath}/Confirm`);
        await button("Xác nhận").click();
        assert.equal((await (await staleReply).json()).Error.Code, "SalesOrderRevisionConflict");
        assert.deepEqual(await snapshot(), changed);
        pass("SES-09 a revision changed during expiry remains fenced after re-authentication", { oldRevision: drafted.orderRevision, current: changed.orderRevision });
        await page.goto(new URL(orderPath, root).href);
        const orderNumber = (await service(orderPath, "Retrieve", { Id: draft.Id })).Entity.Number;
        await page.locator(".s-EditLink").filter({ hasText: orderNumber }).click();
        let confirmed;
        await page.route(`**/Services/${orderPath}/Confirm`, async route => {
            const actual = await route.fetch();
            assert.equal(actual.status(), 200);
            confirmed = await actual.json();
            await route.fulfill({ status: 200, contentType: "application/json", body: "{}" });
        }, { times: 1 });
        await button("Xác nhận").click();
        await page.getByText("Chưa xác định được kết quả thao tác. Hãy kiểm tra kết quả đã ghi nhận trước khi thử lại.").waitFor();
        assert.equal(requests.confirms, 2, "one stale attempt and one commit without replay");
        await page.goto(new URL(orderPath, root).href);
        await page.locator(".s-EditLink").filter({ hasText: orderNumber }).click();
        await business().getByText("Đã xác nhận", { exact: true }).waitFor();
        const reserved = await snapshot();
        assert.equal(reserved.orderRevision, changed.orderRevision + 1);
        assert.equal(reserved.reserved, "3.000003");
        assert.equal(reserved.operationCount, 1);
        assert.equal(reserved.ledgerCount, 1);
        pass("A committed Confirm with an empty JSON reply reports the unknown outcome", { confirmed, reserved });

        const delivery = await service(deliveryPath, "Create", { SalesOrderId: draft.Id, DocumentDate: date,
            Lines: [{ LineId: "1", SalesOrderLineId: "1", UnitMeasureId: unit, Quantity: "1.000000" }] });
        await service(deliveryPath, "Confirm", { Id: delivery.Id, Revision: delivery.Revision });
        const deliveryNumber = (await service(deliveryPath, "Retrieve", { Id: delivery.Id })).Entity.Number;
        await page.goto(new URL(deliveryPath, root).href);
        await page.locator(".s-EditLink").filter({ hasText: deliveryNumber }).click();
        const beforePost = await snapshot();
        await expire(page);
        await button("Ghi sổ").click();
        await business().locator(".modal-footer .btn-primary").click();
        await modal(page).waitFor();
        assert.equal(requests.posts, 0);
        assert.deepEqual(await snapshot(), beforePost);
        await recover();
        pass("SES-03 blocked Confirm and Post keep lifecycle, reservation, value and receipts unchanged",
            { draft: drafted, authorizedConfirm: confirmed.Revision, beforePost });

        await page.route(`**/Services/${deliveryPath}/Post`, async route => {
            await control("advance");
            await route.continue();
        }, { times: 1 });
        const rejectedPost = page.waitForResponse(reply => new URL(reply.url()).pathname === `/Services/${deliveryPath}/Post`);
        await button("Ghi sổ").click();
        await business().locator(".modal-footer .btn-primary").click();
        assert.equal((await rejectedPost).status(), 401);
        await modal(page).waitFor();
        await recover();
        await button("Ghi sổ").waitFor();
        assert.equal(await button("Kiểm tra kết quả").isVisible(), false);
        assert.deepEqual(await snapshot(), beforePost);
        const postCountBeforeCommit = requests.posts;
        pass("SES-03 expiry between client preflight and server execution leaves no stock effects or unresolved tuple");

        let submitted;
        await page.route(`**/Services/${deliveryPath}/Post`, async route => {
            submitted = route.request().postDataJSON();
            const committedReply = await route.fetch();
            assert.equal(committedReply.status(), 200);
            await route.abort();
        }, { times: 1 });
        const networkFailure = page.waitForEvent("requestfailed", { predicate: req => new URL(req.url()).pathname === `/Services/${deliveryPath}/Post` });
        await button(/^(Ghi sổ|Thử lại ghi sổ)$/).click();
        await business().locator(".modal-footer .btn-primary").click();
        await networkFailure;
        await business().getByText(/Chưa xác định được kết quả/).waitFor();
        const posted = await snapshot();
        assert.equal(posted.deliveryOperation.toLowerCase(), submitted.OperationId.toLowerCase());
        assert.equal(posted.deliveryRevision, beforePost.deliveryRevision + 1);
        assert.equal(posted.ledgerCount, beforePost.ledgerCount + 1);
        assert.equal(posted.operationCount, beforePost.operationCount + 1);
        assert.equal(posted.quantity, "9.000000");
        assert.equal(posted.reserved, "2.000003");
        assert.equal(posted.value, "72.000000");
        await page.screenshot({ path: join(report, "07-post-outcome-unknown.png") });

        await expire(page);
        await button("Kiểm tra kết quả").click();
        await modal(page).waitFor();
        await recover();
        assert.equal(requests.posts, postCountBeforeCommit + 1);
        await button("Kiểm tra kết quả").click();
        await business().getByText("Đã ghi sổ", { exact: true }).waitFor();
        assert.equal(requests.posts, postCountBeforeCommit + 1, "reconciliation replayed Post");
        assert.deepEqual(await snapshot(), posted);
        await page.screenshot({ path: join(report, "08-post-reconciled.png") });
        pass("SES-10 lost ACK after a real commit survives expiry, then reconciles without a second post", { posted, requests });

        const secondWarehouse = await create("MasterData/Warehouse", { Name: "Session second warehouse" });
        const secondPurchase = await service(purchasePath, "Create", { WarehouseId: secondWarehouse, VendorId: vendor, OrderDate: date,
            Lines: [{ LineId: "1", ProductId: product, UnitMeasureId: unit, Quantity: "4", UnitPrice: "8" }] });
        await service(purchasePath, "Confirm", { Id: secondPurchase.Id, Revision: secondPurchase.Revision });
        const secondReceipt = await service(receiptPath, "Create", { PurchaseOrderId: secondPurchase.Id, DocumentDate: date,
            Lines: [{ LineId: "1", PurchaseOrderLineId: "1", UnitMeasureId: unit, Quantity: "4" }] });
        const confirmedSecondReceipt = await service(receiptPath, "Confirm", { Id: secondReceipt.Id, Revision: secondReceipt.Revision });
        await service(receiptPath, "Post", { Id: secondReceipt.Id, Revision: confirmedSecondReceipt.Revision, OperationId: randomUUID() });
        const secondOrder = await service(orderPath, "Create", { WarehouseId: secondWarehouse, CustomerId: customer, OrderDate: date,
            Lines: [{ LineId: "1", ProductId: product, UnitMeasureId: unit, Quantity: "2", UnitPrice: "8" }] });
        await service(orderPath, "Confirm", { Id: secondOrder.Id, Revision: secondOrder.Revision });
        const secondDelivery = await service(deliveryPath, "Create", { SalesOrderId: secondOrder.Id, DocumentDate: date,
            Lines: [{ LineId: "1", SalesOrderLineId: "1", UnitMeasureId: unit, Quantity: "2" }] });
        const confirmedSecondDelivery = await service(deliveryPath, "Confirm", { Id: secondDelivery.Id, Revision: secondDelivery.Revision });
        await service(deliveryPath, "Post", { Id: secondDelivery.Id, Revision: confirmedSecondDelivery.Revision, OperationId: randomUUID() });
        const pricedProduct = await create("MasterData/Product", {
            Name: "Session priced lookup", BaseUnitMeasureId: unit, ProductGroupId: productGroup,
            UnitPriceText: "9999999999999.999999"
        });
        await create("MasterData/Product", {
            Name: "Session nonphysical lookup", Physical: false, BaseUnitMeasureId: unit, ProductGroupId: productGroup
        });
        return {
            warehouse, secondWarehouse, customer, unit, product, pricedProduct, date, secondOrderId: secondOrder.Id,
            sources: [
                { kind: "PurchaseReturn", first: receipt.Id, second: secondReceipt.Id },
                { kind: "SalesReturn", first: delivery.Id, second: secondDelivery.Id }
            ]
        };
    } catch (error) {
        await page.screenshot({ path: join(report, "commercial-failure.png") }).catch(() => {});
        throw error;
    } finally {
        page.off("request", observe);
    }

    async function recover() {
        await reauthenticate(page, password);
        await modal(page).waitFor({ state: "hidden" });
    }

    async function snapshot() {
        return JSON.parse(await control("inventory-snapshot"));
    }

    async function formState() {
        return business().locator("select, input[type=date], input[type=text]").evaluateAll(nodes =>
            nodes.map(node => ({ label: node.getAttribute("aria-label"), value: node.value })));
    }

    async function action(path, endpoint, name) {
        const waiting = page.waitForResponse(reply => new URL(reply.url()).pathname === `/Services/${path}/${endpoint}`);
        await button(name).click();
        const response = await waiting;
        const body = await response.json();
        assert.equal(body.Error?.Code, undefined);
        assert.equal(response.status(), 200);
        return body;
    }

    async function create(path, entity) {
        return (await service(path, "Create", { Entity: entity })).EntityId;
    }

    async function service(path, endpoint, data) {
        const csrf = (await context.cookies(root.href)).find(cookie => cookie.name === "CSRF-TOKEN");
        const response = await page.request.post(new URL(`Services/${path}/${endpoint}`, root).href, {
            headers: { "X-CSRF-TOKEN": decodeURIComponent(csrf.value) }, data
        });
        const body = await response.json();
        assert.equal(body.Error?.Code, undefined, `${path}/${endpoint}`);
        assert.equal(response.status(), 200);
        return body;
    }
}
