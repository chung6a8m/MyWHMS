import { formatDate, postToService, resolveServiceUrl } from "@serenity-is/corelib";
import { guardSessionNavigation, sessionBoundUrl } from "../Common/Authentication/SessionManager";
import { formatExactDecimal } from "../Common/DecimalInput/ExactDecimal";
import { WarehouseReportRequest, WarehouseReportResponse, WarehouseReportService } from "../ServerTypes/Reports";
import { displayCount, displayMoney, reportText } from "./WarehouseReportDisplay";

type WarehouseFilters = Omit<WarehouseReportRequest, "Skip" | "Take">;

const pageSize = 50;
const methods = { blockUI: false, errorMode: "none" } as const;

export default function warehouseReportPage() {
    const root = document.querySelector<HTMLElement>("#WarehouseReport");
    if (!root) return;
    const form = root.querySelector<HTMLFormElement>("#WarehouseReportFilters");
    const report = root.querySelector<HTMLSelectElement>("#WarehouseReportType");
    const warehouse = root.querySelector<HTMLSelectElement>("#WarehouseReportWarehouse");
    const search = root.querySelector<HTMLInputElement>("#WarehouseReportSearch");
    const fromDate = root.querySelector<HTMLInputElement>("#WarehouseReportFromDate");
    const toDate = root.querySelector<HTMLInputElement>("#WarehouseReportToDate");
    const apply = root.querySelector<HTMLButtonElement>("#WarehouseReportApply");
    const exportButton = root.querySelector<HTMLButtonElement>("#WarehouseReportExport");
    const print = root.querySelector<HTMLAnchorElement>("#WarehouseReportPrint");
    const table = root.querySelector<HTMLTableElement>("#WarehouseReportTable");
    const caption = root.querySelector<HTMLTableCaptionElement>("#WarehouseReportCaption");
    const status = root.querySelector<HTMLElement>("#WarehouseReportStatus");
    const paging = root.querySelector<HTMLElement>("#WarehouseReportPaging");
    const previous = root.querySelector<HTMLButtonElement>("#WarehouseReportPrevious");
    const next = root.querySelector<HTMLButtonElement>("#WarehouseReportNext");
    const url = new URL(window.location.href);
    const initialWarehouse = url.searchParams.get("WarehouseId");
    let loading = false;
    let optionsLoaded = false;
    let applied: WarehouseFilters | undefined;
    let offset = 0;

    const requestedReport = url.searchParams.get("Report");
    if (Array.from(report.options).some(option => option.value === requestedReport))
        report.value = requestedReport;
    search.value = (url.searchParams.get("ContainsText") ?? "").slice(0, search.maxLength);
    fromDate.value = url.searchParams.get("FromDate") ?? "";
    toDate.value = url.searchParams.get("ToDate") ?? "";

    const updateDateFields = () => {
        const stock = report.value === "Stock";
        fromDate.disabled = toDate.disabled = stock;
        root.querySelector<HTMLElement>("#WarehouseReportFromField").hidden = stock;
        root.querySelector<HTMLElement>("#WarehouseReportToField").hidden = stock;
        toDate.setCustomValidity("");
    };
    report.addEventListener("change", updateDateFields);
    fromDate.addEventListener("input", () => toDate.setCustomValidity(""));
    toDate.addEventListener("input", () => toDate.setCustomValidity(""));
    updateDateFields();

    function readFilters(): WarehouseFilters {
        return {
            Report: report.value,
            WarehouseId: warehouse.value ? Number(warehouse.value) : undefined,
            ContainsText: search.value.trim() || undefined,
            FromDate: !fromDate.disabled ? fromDate.value || undefined : undefined,
            ToDate: !toDate.disabled ? toDate.value || undefined : undefined
        };
    }

    async function loadOptions() {
        const options = await WarehouseReportService.Options({}, undefined, methods);
        for (const item of options.Warehouses ?? [])
            warehouse.add(new Option(item.Name, String(item.Id)));
        if (initialWarehouse && /^[1-9]\d{0,9}$/.test(initialWarehouse) && Number(initialWarehouse) <= 2147483647) {
            if (!Array.from(warehouse.options).some(option => option.value === initialWarehouse))
                warehouse.add(new Option(reportText("UnavailableWarehouse"), initialWarehouse));
            warehouse.value = initialWarehouse;
        }
        warehouse.disabled = false;
        optionsLoaded = true;
    }

    async function load(skip: number, filters?: WarehouseFilters) {
        if (loading) return;
        loading = true;
        apply.disabled = previous.disabled = next.disabled = true;
        if (exportButton) exportButton.disabled = true;
        if (print) print.hidden = true;
        table.setAttribute("aria-busy", "true");
        status.textContent = reportText("Loading");
        try {
            if (!optionsLoaded) await loadOptions();
            const selection = filters ?? readFilters();
            if (selection.FromDate && selection.ToDate && selection.FromDate > selection.ToDate) {
                toDate.setCustomValidity(reportText("InvalidDateRange"));
                toDate.reportValidity();
                status.textContent = reportText("InvalidDateRange");
                return;
            }
            const data = await WarehouseReportService.List({
                ...selection, Skip: skip, Take: pageSize
            }, undefined, methods);
            render(table, data);
            applied = selection;
            offset = skip;
            caption.textContent = report.querySelector<HTMLOptionElement>(`option[value="${selection.Report}"]`).text;
            status.textContent = data.Rows.length ? reportText("ShowingRows")
                .replace("{0}", displayCount(skip + 1)).replace("{1}", displayCount(skip + data.Rows.length))
                : reportText("Empty");
            previous.disabled = !skip;
            next.disabled = !data.HasMore;
            paging.hidden = !skip && !data.HasMore;
            const query = filtersQuery(selection);
            url.search = query.toString();
            history.replaceState(history.state, "", url);
            if (exportButton) exportButton.disabled = false;
            if (print) {
                const printable = new URL(root.dataset.printUrl, window.location.href);
                printable.search = query.toString();
                print.href = sessionBoundUrl(printable);
                print.hidden = false;
            }
        } catch {
            table.tHead.replaceChildren();
            table.tBodies[0].replaceChildren();
            applied = undefined;
            paging.hidden = true;
            status.textContent = reportText("LoadFailed");
        } finally {
            table.removeAttribute("aria-busy");
            apply.disabled = false;
            loading = false;
        }
    }

    form.addEventListener("submit", event => {
        event.preventDefault();
        const filters = optionsLoaded ? readFilters() : undefined;
        if (filters?.FromDate && filters.ToDate && filters.FromDate > filters.ToDate) {
            toDate.setCustomValidity(reportText("InvalidDateRange"));
            toDate.reportValidity();
            return;
        }
        void load(0, filters);
    });
    previous.addEventListener("click", () => { if (applied && offset >= pageSize) void load(offset - pageSize, applied); });
    next.addEventListener("click", () => { if (applied) void load(offset + pageSize, applied); });
    print?.addEventListener("click", guardSessionNavigation);
    exportButton?.addEventListener("click", () => {
        if (applied && guardSessionNavigation())
            postToService({ url: sessionBoundUrl(resolveServiceUrl(WarehouseReportService.baseUrl + "/Export")),
                target: "_blank", request: applied });
    });
    void load(0);
}

function filtersQuery(filters: WarehouseFilters) {
    const query = new URLSearchParams();
    for (const [key, value] of Object.entries(filters)) {
        if (value != null) query.set(key, String(value));
    }
    return query;
}

function render(table: HTMLTableElement, { Columns, Rows, Currency, DisplayDecimals }: WarehouseReportResponse) {
    const header = document.createElement("tr");
    const currencyIndex = Columns.findIndex(column => column.Key === "Currency");
    const numeric = new Set(["Money", "Quantity", "Count"]);
    for (const column of Columns) {
        const cell = document.createElement("th");
        cell.scope = "col";
        if (numeric.has(column.Format)) cell.className = "text-end";
        cell.textContent = column.Title;
        header.append(cell);
    }
    table.tHead.replaceChildren(header);
    const body = document.createDocumentFragment();
    for (const row of Rows) {
        const tr = document.createElement("tr");
        Columns.forEach((column, index) => {
            const cell = tr.insertCell();
            if (numeric.has(column.Format)) cell.className = "text-end text-nowrap";
            cell.dataset.column = column.Key;
            cell.textContent = formatValue(row.Values[index], column.Format, row.Values[currencyIndex] ?? Currency, DisplayDecimals);
        });
        body.append(tr);
    }
    table.tBodies[0].replaceChildren(body);
}

function formatValue(value: string | null, format: string, currency: string, decimals: number) {
    if (value == null) return "—";
    switch (format) {
        case "Money": return displayMoney(value, currency, decimals);
        case "Quantity":
        case "Count": return formatExactDecimal(value);
        case "Date": return formatDate(value, "d");
        case "Utc": {
            const [date, time] = value.replace(/Z$/, "").split("T");
            return time ? `${formatDate(date, "d")} ${time} UTC` : value;
        }
        default: return value;
    }
}
