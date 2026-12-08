import { formatDate, resolveUrl } from "@serenity-is/corelib";
import { displayCount, displayMoney, reportText } from "../../Reports/WarehouseReportDisplay";
import { WarehouseDashboardResponse, WarehouseDashboardRow, WarehouseReportService } from "../../ServerTypes/Reports";

export default async function warehouseDashboardPage() {
    const root = document.querySelector<HTMLElement>("#WarehouseDashboard");
    if (!root) return;
    const status = root.querySelector<HTMLElement>("#WarehouseDashboardStatus");
    root.setAttribute("aria-busy", "true");
    try {
        const response = await WarehouseReportService.Dashboard({},
            undefined, { blockUI: false, errorMode: "none" });
        if (!response.Warehouses.length) {
            status.textContent = reportText("NoWarehouseScope");
            return;
        }
        renderCards(root, response.Warehouses);
        renderWarehouses(root, response);
        renderClassifications(root, response.PartnerClassifications);
        renderRecentLines(root, "RecentPurchaseLines", "~/Purchasing/PurchaseOrder", response.RecentPurchaseLines);
        renderRecentLines(root, "RecentSalesLines", "~/Sales/SalesOrder", response.RecentSalesLines);
        status.textContent = "";
        status.hidden = true;
    } catch {
        status.textContent = reportText("LoadFailed");
    } finally {
        root.removeAttribute("aria-busy");
    }
}

function renderRecentLines(root: HTMLElement, id: string, orderPage: string, rows: WarehouseDashboardResponse["RecentPurchaseLines"]) {
    if (!rows?.length) return;
    const table = root.querySelector<HTMLTableElement>("#" + id);
    const url = resolveUrl(orderPage) + "#edit/";
    for (const line of rows) {
        const row = table.tBodies[0].insertRow();
        row.dataset.orderId = line.OrderId;
        row.dataset.lineId = line.LineId;
        const heading = document.createElement("th");
        heading.scope = "row";
        const link = document.createElement("a");
        link.textContent = line.OrderNumber;
        link.href = url + encodeURIComponent(line.OrderId);
        heading.append(link);
        row.append(heading);
        for (const text of [formatDate(line.OrderDate, "d"), line.WarehouseName, line.Partner, line.Product, line.Unit])
            row.insertCell().textContent = text;
        const quantity = row.insertCell();
        quantity.className = "text-end";
        quantity.textContent = displayCount(line.Quantity);
        const price = row.insertCell();
        price.className = "text-end";
        price.textContent = displayCount(line.UnitPrice) + " " + line.Currency;
    }
    table.parentElement.hidden = false;
}

function renderClassifications(root: HTMLElement, rows: WarehouseDashboardResponse["PartnerClassifications"]) {
    if (!rows?.length) return;
    const table = root.querySelector<HTMLTableElement>("#WarehouseClassificationTable");
    const states = ["", "Draft", "Confirmed", "Closed", "Cancelled"];
    for (const entry of rows) {
        const row = table.tBodies[0].insertRow();
        row.insertCell().textContent = reportText("DashboardClassification." + entry.Kind);
        const name = document.createElement("th");
        name.scope = "row";
        name.textContent = entry.Name;
        row.append(name);
        row.insertCell().textContent = reportText("State." + states[entry.State]);
        row.insertCell().textContent = entry.Unit;
        const quantity = row.insertCell();
        quantity.className = "text-end";
        quantity.textContent = displayCount(entry.Quantity);
    }
    table.parentElement.hidden = false;
}

function renderCards(root: HTMLElement, warehouses: WarehouseDashboardRow[]) {
    const total = (read: (warehouse: WarehouseDashboardRow) => number) =>
        warehouses.reduce((sum, warehouse) => sum + BigInt(read(warehouse)), 0n);
    const cards = root.querySelector<HTMLElement>("#WarehouseDashboardCards");
    const summaries = [
        ["Warehouses", BigInt(warehouses.length)],
        ["StockItems", total(warehouse => warehouse.StockItems)],
        ["OpenPurchases", total(warehouse => warehouse.OpenPurchaseOrders)],
        ["OpenSales", total(warehouse => warehouse.OpenSalesOrders)]
    ] as const;
    for (const [key, count] of summaries) {
        const wrapper = document.createElement("div");
        wrapper.className = "col";
        const card = document.createElement("dl");
        card.className = "card card-body h-100 mb-0";
        const label = document.createElement("dt");
        label.className = "fw-normal text-body-secondary";
        label.textContent = reportText(key);
        const value = document.createElement("dd");
        value.className = "h3 mb-0";
        value.textContent = displayCount(count);
        value.dataset.metric = key;
        card.append(label, value);
        wrapper.append(card);
        cards.append(wrapper);
    }
    cards.hidden = false;
}

function renderWarehouses(root: HTMLElement, { Warehouses, Currency, DisplayDecimals }: WarehouseDashboardResponse) {
    const table = root.querySelector<HTMLTableElement>("#WarehouseDashboardTable");
    const columns = [
        { key: "StockItems", read: (row: WarehouseDashboardRow) => displayCount(row.StockItems) },
        { key: "Column.Value", read: (row: WarehouseDashboardRow) => row.InventoryValue == null ? reportText("Unvalued") :
            displayMoney(row.InventoryValue, Currency, DisplayDecimals) },
        { key: "UnvaluedItems", read: (row: WarehouseDashboardRow) => displayCount(row.UnvaluedItems) },
        { key: "OpenPurchases", read: (row: WarehouseDashboardRow) => displayCount(row.OpenPurchaseOrders) },
        { key: "OpenSales", read: (row: WarehouseDashboardRow) => displayCount(row.OpenSalesOrders) },
        { key: "PostedMovements", read: (row: WarehouseDashboardRow) => displayCount(row.PostedMovements) }
    ];
    const head = table.tHead.insertRow();
    for (const key of ["Warehouse", ...columns.map(column => column.key)]) {
        const cell = document.createElement("th");
        cell.scope = "col";
        cell.textContent = reportText(key);
        head.append(cell);
    }
    for (const warehouse of Warehouses) {
        const row = table.tBodies[0].insertRow();
        row.dataset.warehouseId = String(warehouse.WarehouseId);
        const heading = document.createElement("th");
        heading.scope = "row";
        const link = document.createElement("a");
        const report = new URL(root.dataset.reportsUrl, window.location.href);
        report.searchParams.set("WarehouseId", String(warehouse.WarehouseId));
        link.href = report.href;
        link.textContent = warehouse.WarehouseName;
        heading.append(link);
        row.append(heading);
        for (const column of columns) {
            const cell = row.insertCell();
            cell.className = "text-end";
            cell.dataset.column = column.key;
            cell.textContent = column.read(warehouse);
        }
    }
    table.parentElement.hidden = false;
}
