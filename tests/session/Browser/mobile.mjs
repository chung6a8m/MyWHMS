import assert from "node:assert/strict";

export const bootstrapPath = "/Services/Mobile/V1/Bootstrap";

export async function readMobileBootstrap(page, account) {
    const response = await page.request.get(new URL(bootstrapPath, page.url()).href, {
        headers: { "X-MyWHMS-Account": account }
    });
    assert.equal(response.status(), 200);
    assert.match(response.headers()["cache-control"], /(?:^|,\s*)no-store(?:,|$)/);
    return response.json();
}

export async function verifyMobileReads(page, account, fixture, pass) {
    const { warehouse, secondWarehouse, customer, unit, product, pricedProduct, date, secondOrderId } = fixture;
    const bootstrap = await readMobileBootstrap(page, account);
    assert.equal(bootstrap.UserId, account);
    assert.equal(bootstrap.Username, "sessionviewer");
    assert.deepEqual(bootstrap.Permissions, ["MasterData:Read", "Warehouse:Create", "Warehouse:Update", "Warehouse:View"]);
    assert.deepEqual(bootstrap.Warehouses, [{ Id: warehouse, Name: "Session stock warehouse" }]);
    assert.deepEqual(bootstrap.Capabilities, {
        CanReadSalesDrafts: true, CanCreateSalesDraft: true, CanUpdateSalesDraft: true
    });
    const csrf = (await page.context().cookies(page.url())).find(cookie => cookie.name === "CSRF-TOKEN");
    assert.equal(csrf.sameSite, "Lax");
    assert.equal(csrf.httpOnly, false);
    const headers = { "X-CSRF-TOKEN": decodeURIComponent(csrf.value), "X-MyWHMS-Account": account };

    const customerColumns = ["Id", "Number", "Name"];
    const customers = await post("MasterData/Customer/List", {
        ContainsText: "Session customer", ColumnSelection: 3, IncludeColumns: customerColumns, Sort: ["Name", "Id"], Take: 1
    });
    assert.equal(customers.TotalCount, 1);
    assert.deepEqual(Object.keys(customers.Entities[0]).sort(), customerColumns.slice().sort());
    assert.equal(customers.Entities[0].Id, customer);
    assert.equal(customers.Entities[0].Name, "Session customer");
    const productColumns = [...customerColumns, "BaseUnitMeasureId", "BaseUnitMeasureName", "UnitPriceText"];
    const productRequest = {
        ContainsText: "Session", ColumnSelection: 3, IncludeColumns: productColumns, Sort: ["Name", "Id"],
        Criteria: [["Physical"], "=", true], Take: 1
    };
    const first = await post("MasterData/Product/List", productRequest);
    const second = await post("MasterData/Product/List", { ...productRequest, Skip: 1 });
    assert.equal(first.TotalCount, 2);
    assert.equal(second.TotalCount, 2);
    assert.equal(first.Entities.length, 1);
    assert.equal(second.Entities.length, 1);
    for (const row of [...first.Entities, ...second.Entities]) {
        assert.deepEqual(Object.keys(row).sort(), productColumns.slice().sort());
        assert.equal(row.BaseUnitMeasureId, unit);
        assert.equal(row.BaseUnitMeasureName, "Session stock unit");
    }
    assert.equal(first.Entities[0].Id, pricedProduct);
    assert.equal(first.Entities[0].UnitPriceText, "9999999999999.999999");
    assert.equal(second.Entities[0].Id, product);
    const byNumber = await post("MasterData/Product/List", {
        ...productRequest, ContainsText: first.Entities[0].Number
    });
    assert.deepEqual(byNumber.Entities, first.Entities);
    pass("MW-BE-01 lookup contracts use the existing paged services with explicit fields, physical criteria and exact prices");

    const orders = await post("Sales/SalesOrder/List", {});
    assert.equal(orders.Entities.length, 1);
    assert.equal(orders.Entities[0].WarehouseId, warehouse);
    assert.equal(typeof orders.Entities[0].Id, "string");
    const order = await post("Sales/SalesOrder/Retrieve", { Id: orders.Entities[0].Id });
    assert.equal(typeof order.Entity.Revision, "string");
    for (const line of order.Lines)
        assert.deepEqual([typeof line.LineId, typeof line.Quantity, typeof line.UnitPrice], ["string", "string", "string"]);
    await post("Sales/SalesOrder/Retrieve", { Id: secondOrderId }, "DocumentUnavailable");
    await post("Sales/SalesOrder/Create", {
        WarehouseId: secondWarehouse, CustomerId: customer, OrderDate: date, TaxId: null,
        Lines: [{ LineId: "1", ProductId: product, UnitMeasureId: unit, Quantity: "1", UnitPrice: "0" }]
    }, "WarehouseScopeDenied");
    await post("Sales/SalesOrder/Confirm", {}, "AccessDenied");
    await post("MasterData/Customer/Create", {}, "AccessDenied");
    await post("Sales/SalesDelivery/Post", {}, "AccessDenied");
    await post("Sales/SalesDelivery/List", {});
    await post("Purchasing/PurchaseOrder/List", {});
    pass("MW-BE-01 the trial account has scoped Sales reads and writes, shared Warehouse reads and no lifecycle or catalog administration");

    async function post(path, data, error) {
        const response = await page.request.post(new URL(`/Services/${path}`, page.url()).href, { headers, data });
        const body = await response.json();
        assert.equal(body.Error?.Code, error, path);
        assert.equal(response.status(), error ? 400 : 200, path);
        return body;
    }
}
