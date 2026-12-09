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
    StockAdjustmentAuditView, StockAdjustmentDetails, StockAdjustmentLineRequest, StockAdjustmentLineView,
    StockAdjustmentService as service, StockAdjustmentUiTexts as text
} from "../ServerTypes/Adjustments";

const enum Kind { Positive = 1, Negative, Scrap }
const enum State { Draft = 1, Confirmed, Posted, Cancelled, Reversed }

export function adjustmentKind(kind: number) {
    return ["", text.Positive, text.Negative, text.Scrap][kind] ?? "";
}

export function adjustmentStatus(state: number) {
    return ["", text.Draft, text.Confirmed, text.Posted, text.Cancelled, text.Reversed][state] ?? "";
}

export function canEditAdjustmentDraft(action: "Create" | "Update") {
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
    row: HTMLTableRowElement;
    warehouse: HTMLSelectElement;
    product: HTMLSelectElement;
    unit: HTMLSelectElement;
    quantity: HTMLInputElement;
    cost: HTMLInputElement;
}

export async function openStockAdjustment(id: string | undefined, changed: () => void) {
    const details: StockAdjustmentDetails = id ? await service.Retrieve({ Id: id }) : { Entity: {}, Lines: [], Audit: [] };
    const content = openDialog(text.Adjustment);

    const render = async (data: StockAdjustmentDetails) => {
        const { Entity: document, Lines: lines, Audit: audit } = data;
        content.dataset.sessionWarehouseIds = [document.ScrapWarehouseId, ...lines.map(line => line.WarehouseId)].join(",");
        const state = document.State ?? State.Draft;
        const canEdit = state === State.Draft && canEditAdjustmentDraft(document.Id ? "Update" : "Create");
        const options = canEdit ? await loadDraftOptions().catch(() => undefined) : undefined;
        const header = el("div", "d-flex align-items-center gap-3");
        if (document.Number) header.append(el("strong", "fs-5", document.Number));
        const badge = el("span", "badge bg-secondary", adjustmentStatus(state));
        badge.dataset.adjustmentStatus = String(state);
        header.append(badge);
        const summary = el("div", "d-flex flex-wrap gap-3");
        const actions = el("div", "d-flex flex-wrap gap-2");
        appendAttachmentLink(actions, "StockAdjustment", document.Id);
        appendDocumentDetailExcel(actions, "StockAdjustment", document.Id);
        appendWarehouseDocumentPrintLink(actions, "StockAdjustment", document.Id);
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
            summary.append(field(text.Kind, adjustmentKind(document.Kind)), field(text.DocumentDate, document.DocumentDate?.slice(0, 10) ?? ""));
            if (document.Kind === Kind.Scrap) summary.append(field(text.ScrapWarehouse, document.ScrapWarehouseName ?? ""));
            if (document.Reason) summary.append(field(text.Reason, document.Reason));
            if (canEdit) {
                const message = el("span", "text-body-secondary", text.DraftLookupsUnavailable);
                message.role = "status";
                summary.append(message);
            }
            entries = showLines(lines, document.Kind, document.ConfirmedCurrency);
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
            { action: "Reverse", eligible: state === State.Posted, label: text.Reverse, retryLabel: text.RetryReverse,
                submit: service.Reverse, inspect: service.InspectReverse }
        ] as const;
        for (const { submit, inspect, ...options } of commands) {
            appendStockOperation({ document, namespace: "StockAdjustment", content, summary, actions,
                invalidMessage: text.InvalidRequest, reasonLabel: text.ReversalReason, ...options,
                submit: (request, opt) => submit(request, undefined, opt), inspect: request => inspect(request), refresh });
        }
    };

    await render(details);
}

function editDraft(content: HTMLElement, summary: HTMLElement, actions: HTMLElement, { Entity: document, Lines: lines }: StockAdjustmentDetails,
    [warehouses, products, units]: Awaited<ReturnType<typeof loadDraftOptions>>, refresh: (id: string) => Promise<void>) {
    const warehouseOptions = warehouses.Entities.map(row => ({ value: String(row.Id), label: row.Name }));
    const warehouse = select(text.ScrapWarehouse, warehouseOptions, String(document.ScrapWarehouseId ?? ""), text.SelectValue);
    const warehouseField = field(text.ScrapWarehouse, warehouse);
    const kindPicker = select(text.Kind, [Kind.Positive, Kind.Negative, Kind.Scrap].map(kind => ({
        value: String(kind), label: adjustmentKind(kind)
    })), String(document.Kind ?? ""), text.SelectValue);
    const kind = () => Number(kindPicker.value);
    const date = input("date", text.DocumentDate, document.DocumentDate?.slice(0, 10) ?? localDate());
    const reason = input("text", text.Reason, document.Reason ?? "");
    reason.maxLength = 250;
    const reasonHint = el("span", "form-text", text.DeficitReason);
    const reasonField = field(text.Reason, reason);
    reasonField.append(reasonHint);
    summary.append(field(text.Kind, document.Id ? adjustmentKind(document.Kind) : kindPicker), field(text.DocumentDate, date),
        warehouseField, reasonField);

    const table = lineTable([text.Warehouse, text.Product, text.Unit, text.Quantity, text.BaseUnitCost, ""]);
    const lineHeader = table.body.closest("table").tHead.rows[0];
    const productOptions = products.Entities.map(row => ({ value: String(row.Id), label: row.Name }));
    const unitOptions = units.Entities.map(row => ({ value: String(row.Id), label: row.Name }));
    const fields = new Set<DraftLine>();
    const updateLayout = () => {
        const scrap = kind() === Kind.Scrap;
        warehouse.dataset.sessionWarehouse = scrap ? "" : "inactive";
        warehouseField.hidden = !scrap;
        warehouseField.classList.toggle("d-flex", !warehouseField.hidden);
        reasonHint.hidden = kind() !== Kind.Negative;
        for (const row of [lineHeader, ...Array.from(fields, value => value.row)]) {
            row.cells[0].hidden = scrap;
            row.cells[4].hidden = kind() !== Kind.Positive;
        }
        for (const line of fields)
            line.warehouse.dataset.sessionWarehouse = scrap ? "inactive" : "";
    };
    kindPicker.addEventListener("change", updateLayout);
    const addLine = (line?: StockAdjustmentLineView) => {
        const productId = String(line?.ProductId ?? "");
        const choices = line && !productOptions.some(option => option.value === productId)
            ? [...productOptions, { value: productId, label: line.ProductName }] : productOptions;
        const currentWarehouses = Array.from(warehouse.options)
            .filter(option => option.value).map(option => ({ value: option.value, label: option.text }));
        const lineWarehouse = select(text.Warehouse, currentWarehouses, String(line?.WarehouseId ?? ""), text.SelectValue);
        const product = select(text.Product, choices, productId, text.SelectValue);
        const unit = select(text.Unit, unitOptions, String(line?.UnitMeasureId ?? ""), text.SelectValue);
        const quantity = decimalInput(text.Quantity, line?.Quantity);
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
        const controls = { row, warehouse: lineWarehouse, product, unit, quantity, cost };
        fields.add(controls);
        cells(row, lineWarehouse, product, unit, quantity, costEditor, actionButton(text.RemoveLine, () => {
            fields.delete(controls);
            row.remove();
        }));
        updateLayout();
    };
    if (lines.length) lines.forEach(addLine);
    else addLine();
    const snapshot = () => JSON.stringify([kind(), date.value, reason.value.trim(), kind() === Kind.Scrap ? warehouse.value : undefined,
        Array.from(fields, row => [kind() === Kind.Scrap ? undefined : row.warehouse.value, row.product.value, row.unit.value,
            draftDecimal(row.quantity), kind() === Kind.Positive ? draftDecimal(row.cost) : undefined])]);
    const saved = snapshot();
    setDraftCheck(content, () => snapshot() !== saved);

    actions.append(actionButton(text.AddLine, () => addLine()), actionButton(text.SaveDraft, command(content, async () => {
        const selectedKind = kind();
        if (!selectedKind || !date.value || !fields.size || (selectedKind === Kind.Scrap && !warehouse.value)) {
            notifyError(text.InvalidRequest);
            return;
        }
        const draftLines: StockAdjustmentLineRequest[] = [];
        for (const row of fields) {
            if (!row.product.value || !row.unit.value || (selectedKind !== Kind.Scrap && !row.warehouse.value)) {
                notifyError(text.InvalidRequest);
                return;
            }
            const quantity = decimalValue(row.quantity, true, text.InvalidRequest);
            if (quantity == null) return;
            const cost = selectedKind === Kind.Positive ? decimalValue(row.cost, false, text.InvalidRequest) : undefined;
            if (cost === null) return;
            draftLines.push({ WarehouseId: selectedKind === Kind.Scrap ? undefined : Number(row.warehouse.value),
                ProductId: Number(row.product.value), UnitMeasureId: Number(row.unit.value), Quantity: quantity, BaseUnitCost: cost });
        }
        const save = document.Id ? service.Update : service.Create;
        const result = await save({ Id: document.Id, Revision: document.Revision, Kind: selectedKind, DocumentDate: date.value,
            ScrapWarehouseId: selectedKind === Kind.Scrap ? Number(warehouse.value) : undefined,
            Reason: reason.value.trim() || undefined, Lines: draftLines });
        await refresh(result.Id);
    }, text.InvalidRequest), true, document.Id ? "Update" : "Create"));
    return table.wrapper;
}

function showLines(lines: StockAdjustmentLineView[], kind: number, currency?: string) {
    const fields = [
        ...(kind === Kind.Scrap ? [] : [{ title: text.Warehouse, value: (line: StockAdjustmentLineView) => line.WarehouseName }]),
        { title: text.Product, value: (line: StockAdjustmentLineView) => line.ProductName },
        { title: text.Quantity, value: (line: StockAdjustmentLineView) => amount(line.Quantity, line.UnitName) },
        { title: text.BaseQuantity, value: (line: StockAdjustmentLineView) => amount(line.BaseQuantity, line.BaseUnitName) },
        { title: text.ConversionFactor, value: (line: StockAdjustmentLineView) => amount(line.ConversionFactor) }
    ];
    if (kind === Kind.Positive) fields.push({ title: text.BaseUnitCost, value: line => amount(line.BaseUnitCost, currency) });
    if (lines.some(line => line.PostedQuantity != null)) fields.push(
        { title: text.PostedQuantity, value: line => amount(line.PostedQuantity, line.BaseUnitName) },
        { title: text.PostedValue, value: line => amount(line.PostedValue, currency) });
    if (lines.some(line => line.SettlementValue != null))
        fields.push({ title: text.SettlementValue, value: line => amount(line.SettlementValue, currency) });
    if (lines.some(line => line.ReversedQuantity != null)) fields.push(
        { title: text.ReversedQuantity, value: line => amount(line.ReversedQuantity, line.BaseUnitName) },
        { title: text.ReversedValue, value: line => amount(line.ReversedValue, currency) });
    const table = lineTable(fields.map(column => column.title));
    for (const line of lines) cells(table.body.insertRow(), ...fields.map(column => column.value(line)));
    return table.wrapper;
}

function showAudit(audit: StockAdjustmentAuditView[]) {
    const captions = { Create: text.Created, Update: text.Updated, Confirm: text.Confirmed, Cancel: text.Cancelled,
        Post: text.Posted, Reverse: text.Reversed };
    const fields = [
        { title: text.Revision, value: (item: StockAdjustmentAuditView) => item.Revision },
        { title: text.Action, value: (item: StockAdjustmentAuditView) => captions[item.Action] ?? item.Action },
        { title: text.Actor, value: (item: StockAdjustmentAuditView) => item.ActorName || String(item.ActorUserId) },
        { title: text.TimeUtc, value: (item: StockAdjustmentAuditView) => item.OccurredAtUtc }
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
