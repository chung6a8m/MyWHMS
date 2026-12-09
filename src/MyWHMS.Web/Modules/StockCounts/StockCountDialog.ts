import { Authorization, ColumnSelection, confirmDialog, notifyError } from "@serenity-is/corelib";
import { appendAttachmentLink } from "../Attachments/DocumentAttachmentLink";
import { appendDocumentDetailExcel } from "../Reports/WarehouseDocumentExcel";
import { appendWarehouseDocumentPrintLink } from "../Reports/WarehouseDocumentPrintLink";
import {
    actionButton, amount, appendStockOperation, canLeaveDraft, cells, command, decimalInput, decimalValue,
    draftDecimal, el, field, input, lineTable, localDate, openDialog, refreshAfterCommand, select, setDraftCheck,
    warehousePermission
} from "../Common/CommercialDocuments/CommercialDialog";
import { ProductRow, ProductService, UnitMeasureRow, UnitMeasureService, WarehouseService } from "../ServerTypes/MasterData";
import {
    StockCountAuditView, StockCountDetails, StockCountLineRequest, StockCountLineView,
    StockCountService as service, StockCountUiTexts as text
} from "../ServerTypes/StockCounts";

const enum State { Draft = 1, Confirmed, Posted, Cancelled, Reversed }

export function stockCountStatus(state: number) {
    return ["", text.Draft, text.Confirmed, text.Posted, text.Cancelled, text.Reversed][state] ?? "";
}

export function canEditStockCountDraft(action: "Create" | "Update") {
    return warehousePermission(action) && Authorization.hasPermission(ProductRow.readPermission) &&
        Authorization.hasPermission(UnitMeasureRow.readPermission);
}

async function loadDraftOptions() {
    const options = { errorMode: "none" } as const;
    return Promise.all([
        WarehouseService.List({ ColumnSelection: ColumnSelection.Lookup }, undefined, options),
        ProductService.List({ ColumnSelection: ColumnSelection.Lookup, IncludeColumns: ["BaseUnitMeasureId"],
            EqualityFilter: { Physical: true } }, undefined, options),
        UnitMeasureService.List({ ColumnSelection: ColumnSelection.Lookup }, undefined, options)
    ]);
}

interface DraftLine {
    product: HTMLSelectElement;
    unit: HTMLSelectElement;
    counted: HTMLInputElement;
    cost: HTMLInputElement;
}

export async function openStockCount(id: string | undefined, changed: () => void) {
    const details: StockCountDetails = id ? await service.Retrieve({ Id: id }) : { Entity: {}, Lines: [], Audit: [] };
    const content = openDialog(text.Count);

    const render = async (data: StockCountDetails) => {
        const { Entity: document, Lines: lines, Audit: audit } = data;
        content.dataset.sessionWarehouseIds = String(document.WarehouseId ?? "");
        const state = document.State ?? State.Draft;
        const canEdit = state === State.Draft && canEditStockCountDraft(document.Id ? "Update" : "Create");
        const options = canEdit ? await loadDraftOptions().catch(() => undefined) : undefined;
        const header = el("div", "d-flex align-items-center gap-3");
        if (document.Number) header.append(el("strong", "fs-5", document.Number));
        const badge = el("span", "badge bg-secondary", stockCountStatus(state));
        badge.dataset.stockCountStatus = String(state);
        header.append(badge);
        const summary = el("div", "d-flex flex-wrap gap-3");
        const actions = el("div", "d-flex flex-wrap gap-2");
        appendAttachmentLink(actions, "StockCount", document.Id);
        appendDocumentDetailExcel(actions, "StockCount", document.Id);
        appendWarehouseDocumentPrintLink(actions, "StockCount", document.Id);
        const reload = async (newId: string) => {
            changed();
            await render(await service.Retrieve({ Id: newId }));
        };
        const refresh = (newId: string) => refreshAfterCommand(content, actions, newId, reload, text.InvalidRequest);

        let entries: HTMLElement;
        if (options) {
            entries = editDraft(content, summary, actions, data, options, refresh);
        } else {
            setDraftCheck(content, () => false);
            summary.append(field(text.Warehouse, document.WarehouseName ?? ""), field(text.DocumentDate, document.DocumentDate?.slice(0, 10) ?? ""));
            if (canEdit || (state === State.Posted && !document.HasVariance)) {
                const message = el("span", "text-body-secondary align-self-center",
                    canEdit ? text.DraftLookupsUnavailable : text.PostedWithoutVariance);
                message.role = "status";
                summary.append(message);
            }
            entries = showLines(lines, document.ConfirmedCurrency);
        }
        content.replaceChildren(header, summary, entries, actions);
        if (audit.length) content.append(showAudit(audit));

        const transition = (permission: string, label: string, invoke: typeof service.Confirm, ask: boolean) => {
            const run = command(content, async () => {
                if (!canLeaveDraft(content)) return;
                const result = await invoke({ Id: document.Id, Revision: document.Revision });
                await refresh(result.Id);
            }, text.InvalidRequest);
            actions.append(actionButton(label, () => ask ? confirmDialog(label + "?", run) : run(), false, permission));
        };
        if (document.Id && state === State.Draft && warehousePermission("Confirm"))
            transition("Confirm", text.Confirm, service.Confirm, false);
        if (document.Id && (state === State.Draft || state === State.Confirmed) && warehousePermission("Cancel"))
            transition("Cancel", text.Cancel, service.Cancel, true);

        const commands = [
            { action: "Post", eligible: state === State.Confirmed, label: text.Post, retryLabel: text.RetryPost,
                submit: service.Post, inspect: service.InspectPost },
            { action: "Reverse", eligible: state === State.Posted && document.HasVariance, label: text.Reverse, retryLabel: text.RetryReverse,
                submit: service.Reverse, inspect: service.InspectReverse }
        ] as const;
        for (const { submit, inspect, ...options } of commands) {
            appendStockOperation({ document, namespace: "StockCount", content, summary, actions,
                invalidMessage: text.InvalidRequest, reasonLabel: text.ReversalReason, ...options,
                submit: (request, opt) => submit(request, undefined, opt), inspect: request => inspect(request), refresh });
        }
    };

    await render(details);
}

function editDraft(content: HTMLElement, summary: HTMLElement, actions: HTMLElement, { Entity: document, Lines: lines }: StockCountDetails,
    [warehouses, products, units]: Awaited<ReturnType<typeof loadDraftOptions>>, refresh: (id: string) => Promise<void>) {
    const warehouseOptions = warehouses.Entities.map(row => ({ value: String(row.Id), label: row.Name }));
    const warehouse = select(text.Warehouse, warehouseOptions, String(document.WarehouseId ?? ""), text.SelectValue);
    warehouse.dataset.sessionWarehouse = "";
    const date = input("date", text.DocumentDate, document.DocumentDate?.slice(0, 10) ?? localDate());
    summary.append(field(text.Warehouse, warehouse), field(text.DocumentDate, date));

    const table = lineTable([text.Product, text.Unit, text.CountedQuantity, text.BaseUnitCost, ""]);
    const productOptions = products.Entities.map(row => ({ value: String(row.Id), label: row.Name }));
    const unitOptions = units.Entities.map(row => ({ value: String(row.Id), label: row.Name }));
    const fields = new Set<DraftLine>();
    const addLine = (line?: StockCountLineView) => {
        const productId = String(line?.ProductId ?? "");
        const choices = line && !productOptions.some(option => option.value === productId)
            ? [...productOptions, { value: productId, label: line.ProductName }] : productOptions;
        const product = select(text.Product, choices, productId, text.SelectValue);
        const unit = select(text.Unit, unitOptions, String(line?.UnitMeasureId ?? ""), text.SelectValue);
        const counted = decimalInput(text.CountedQuantity, line?.CountedQuantity);
        const cost = decimalInput(text.BaseUnitCost, line?.BaseUnitCost);
        const baseUnit = el("span", "form-text");
        const updateBaseUnit = () => {
            const item = products.Entities.find(row => String(row.Id) === product.value);
            baseUnit.textContent = units.Entities.find(row => row.Id === item?.BaseUnitMeasureId)?.Name ?? "";
        };
        product.addEventListener("change", updateBaseUnit);
        updateBaseUnit();
        const costEditor = el("div");
        costEditor.append(cost, baseUnit);
        const row = table.body.insertRow();
        const controls = { product, unit, counted, cost };
        fields.add(controls);
        cells(row, product, unit, counted, costEditor, actionButton(text.RemoveLine, () => {
            fields.delete(controls);
            row.remove();
        }));
    };
    if (lines.length) lines.forEach(addLine);
    else addLine();
    const snapshot = () => JSON.stringify([warehouse.value, date.value,
        Array.from(fields, row => [row.product.value, row.unit.value, draftDecimal(row.counted), draftDecimal(row.cost)])]);
    const saved = snapshot();
    setDraftCheck(content, () => snapshot() !== saved);

    actions.append(actionButton(text.AddLine, () => addLine()), actionButton(text.SaveDraft, command(content, async () => {
        if (!warehouse.value || !date.value || !fields.size || [...fields].some(row => !row.product.value || !row.unit.value)) {
            notifyError(text.InvalidRequest);
            return;
        }
        if (new Set([...fields].map(row => row.product.value)).size !== fields.size) {
            notifyError(text.DuplicateProduct);
            return;
        }
        const draftLines: StockCountLineRequest[] = [];
        for (const row of fields) {
            const counted = decimalValue(row.counted, false, text.InvalidRequest);
            if (counted == null) return;
            const cost = row.cost.value.trim() ? decimalValue(row.cost, false, text.InvalidRequest) : undefined;
            if (cost === null) return;
            draftLines.push({ ProductId: Number(row.product.value), UnitMeasureId: Number(row.unit.value),
                CountedQuantity: counted, BaseUnitCost: cost });
        }
        const save = document.Id ? service.Update : service.Create;
        const result = await save({ Id: document.Id, Revision: document.Revision, WarehouseId: Number(warehouse.value),
            DocumentDate: date.value, Lines: draftLines });
        await refresh(result.Id);
    }, text.InvalidRequest), true, document.Id ? "Update" : "Create"));
    const entries = el("div");
    entries.append(table.wrapper, el("p", "form-text mb-0", text.BaseUnitCostHint));
    return entries;
}

function showLines(lines: StockCountLineView[], currency?: string) {
    const fields = [
        { title: text.Product, value: (line: StockCountLineView) => line.ProductName },
        { title: text.CountedQuantity, value: (line: StockCountLineView) => amount(line.CountedQuantity, line.UnitName) }
    ];
    if (lines.some(line => line.CountedBaseQuantity != null)) fields.push(
        { title: text.CountedBaseQuantity, value: line => amount(line.CountedBaseQuantity, line.BaseUnitName) },
        { title: text.ConversionFactor, value: line => amount(line.ConversionFactor) },
        { title: text.SystemQuantity, value: line => amount(line.SystemQuantity, line.BaseUnitName) },
        { title: text.SystemValue, value: line => amount(line.SystemValue, currency) },
        { title: text.VarianceQuantity, value: line => amount(line.VarianceQuantity, line.BaseUnitName) });
    if (lines.some(line => line.BaseUnitCost != null))
        fields.push({ title: text.BaseUnitCost, value: line => amount(line.BaseUnitCost, currency) });
    if (lines.some(line => line.PostedQuantity != null))
        fields.push({ title: text.PostedValue, value: line => amount(line.PostedValue, currency) });
    else if (lines.some(line => line.AcquisitionAmount != null))
        fields.push({ title: text.AcquisitionAmount, value: line => amount(line.AcquisitionAmount, currency) });
    if (lines.some(line => line.ReversedQuantity != null)) fields.push(
        { title: text.ReversedQuantity, value: line => amount(line.ReversedQuantity, line.BaseUnitName) },
        { title: text.ReversedValue, value: line => amount(line.ReversedValue, currency) });
    const table = lineTable(fields.map(column => column.title));
    table.wrapper.querySelectorAll("thead th").forEach(header => header.classList.remove("text-nowrap"));
    for (const line of lines) cells(table.body.insertRow(), ...fields.map(column => column.value(line)));
    return table.wrapper;
}

function showAudit(audit: StockCountAuditView[]) {
    const captions = { Create: text.Created, Update: text.Updated, Confirm: text.Confirmed, Cancel: text.Cancelled,
        Post: text.Posted, Reverse: text.Reversed };
    const fields = [
        { title: text.Revision, value: (item: StockCountAuditView) => item.Revision },
        { title: text.Action, value: (item: StockCountAuditView) => captions[item.Action] ?? item.Action },
        { title: text.Actor, value: (item: StockCountAuditView) => item.ActorName || String(item.ActorUserId) },
        { title: text.TimeUtc, value: (item: StockCountAuditView) => item.OccurredAtUtc }
    ];
    if (audit.some(item => item.OperationId)) fields.push(
        { title: text.BusinessDate, value: item => item.BusinessDate ?? "" },
        { title: text.OperationId, value: item => item.OperationId ?? "" });
    if (audit.some(item => item.ReversalReason)) fields.push({ title: text.ReversalReason, value: item => item.ReversalReason ?? "" });
    const table = lineTable(fields.map(field => field.title));
    for (const item of audit) cells(table.body.insertRow(), ...fields.map(field => field.value(item)));
    const history = el("section");
    history.append(el("h6", "mb-2", text.Audit), table.wrapper);
    return history;
}
