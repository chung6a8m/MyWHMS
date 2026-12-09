import { Authorization, ColumnSelection, confirmDialog, localText, notifyError } from "@serenity-is/corelib";
import { appendAttachmentLink } from "../Attachments/DocumentAttachmentLink";
import { appendDocumentDetailExcel, receiptExcelLabel } from "../Reports/WarehouseDocumentExcel";
import { appendWarehouseDocumentPrintLink } from "../Reports/WarehouseDocumentPrintLink";
import {
    actionButton, amount, appendStockOperation, canLeaveDraft, cells, command, decimalInput, decimalValue,
    draftDecimal, el, field, input, lineTable, localDate, openDialog, refreshAfterCommand, select, setDraftCheck,
    warehousePermission
} from "../Common/CommercialDocuments/CommercialDialog";
import { ProductRow, ProductService, UnitMeasureRow, UnitMeasureService, WarehouseService } from "../ServerTypes/MasterData";
import {
    TransferUiTexts as text, WarehouseTransferDetails, WarehouseTransferLineRequest, WarehouseTransferLineView,
    WarehouseTransferService as service
} from "../ServerTypes/Transfers";

const enum State { Draft = 1, Confirmed, Dispatched, Received, Cancelled, Reversed }

export function transferStatus(state: number) {
    return ["", text.Draft, text.Confirmed, text.Dispatched, text.Received, text.Cancelled, text.Reversed][state] ?? "";
}

export function canEditTransferDraft(action: "Create" | "Update") {
    return warehousePermission(action) && Authorization.hasPermission(ProductRow.readPermission) &&
        Authorization.hasPermission(UnitMeasureRow.readPermission);
}

async function loadDraftOptions() {
    const options = { errorMode: "none" } as const;
    return Promise.all([
        WarehouseService.List({ ColumnSelection: ColumnSelection.Lookup }, undefined, options),
        ProductService.List({ ColumnSelection: ColumnSelection.Lookup, EqualityFilter: { Physical: true } }, undefined, options),
        UnitMeasureService.List({ ColumnSelection: ColumnSelection.Lookup }, undefined, options)
    ]);
}

interface DraftLine {
    product: HTMLSelectElement;
    unit: HTMLSelectElement;
    quantity: HTMLInputElement;
}

export async function openWarehouseTransfer(id: string | undefined, changed: () => void) {
    const details: WarehouseTransferDetails = id ? await service.Retrieve({ Id: id }) : { Entity: {}, Lines: [] };
    const content = openDialog(text.Transfer);

    const render = async ({ Entity: transfer, Lines: lines, ReceiptHistory: receipts = [] }: WarehouseTransferDetails) => {
        content.dataset.sessionWarehouseIds = [transfer.SourceWarehouseId, transfer.DestinationWarehouseId].join(",");
        const state = transfer.State ?? State.Draft;
        const canEdit = state === State.Draft && canEditTransferDraft(transfer.Id ? "Update" : "Create");
        const draftOptions = canEdit ? await loadDraftOptions().catch(() => undefined) : undefined;
        const header = el("div", "d-flex align-items-center gap-3");
        if (transfer.Number) header.append(el("strong", "fs-5", transfer.Number));
        const badge = el("span", "badge bg-secondary", transferStatus(state));
        badge.dataset.transferStatus = String(state);
        header.append(badge);
        const summary = el("div", "d-flex flex-wrap gap-3");
        const actions = el("div", "d-flex flex-wrap gap-2");
        appendAttachmentLink(actions, "WarehouseTransfer", transfer.Id);
        appendDocumentDetailExcel(actions, "TransferDispatch", transfer.Id);
        appendWarehouseDocumentPrintLink(actions, "TransferDispatch", transfer.Id);
        if (transfer.ReceiptDate)
            appendWarehouseDocumentPrintLink(actions, "TransferReceipt", transfer.Id, transfer.Revision);
        const reload = async (newId: string) => {
            changed();
            await render(await service.Retrieve({ Id: newId }));
        };
        const refresh = (newId: string) => refreshAfterCommand(content, actions, newId, reload, text.InvalidRequest);

        if (draftOptions) {
            const [warehouses, products, units] = draftOptions;
            const warehouseOptions = warehouses.Entities.map(row => ({ value: String(row.Id), label: row.Name }));
            const source = select(text.SourceWarehouse, warehouseOptions, String(transfer.SourceWarehouseId ?? ""), text.SelectValue);
            const destination = select(text.DestinationWarehouse, warehouseOptions, String(transfer.DestinationWarehouseId ?? ""), text.SelectValue);
            source.dataset.sessionWarehouse = destination.dataset.sessionWarehouse = "";
            const date = input("date", text.DocumentDate, transfer.DocumentDate?.slice(0, 10) ?? localDate());
            summary.append(field(text.SourceWarehouse, source), field(text.DestinationWarehouse, destination), field(text.DocumentDate, date));

            const table = lineTable([text.Product, text.Unit, text.Quantity, ""]);
            const productOptions = products.Entities.map(row => ({ value: String(row.Id), label: row.Name }));
            const unitOptions = units.Entities.map(row => ({ value: String(row.Id), label: row.Name }));
            const fields = new Set<DraftLine>();
            const addLine = (line?: WarehouseTransferLineView) => {
                const productId = String(line?.ProductId ?? "");
                const choices = line && !productOptions.some(option => option.value === productId)
                    ? [...productOptions, { value: productId, label: line.ProductName }] : productOptions;
                const product = select(text.Product, choices, productId, text.SelectValue);
                const unit = select(text.Unit, unitOptions, String(line?.UnitMeasureId ?? ""), text.SelectValue);
                const quantity = decimalInput(text.Quantity, line?.Quantity);
                const controls = { product, unit, quantity };
                fields.add(controls);
                const row = table.body.insertRow();
                cells(row, product, unit, quantity, actionButton(text.RemoveLine, () => {
                    fields.delete(controls);
                    row.remove();
                }));
            };
            if (lines.length) lines.forEach(addLine);
            else addLine();
            const snapshot = () => JSON.stringify([source.value, destination.value, date.value,
                Array.from(fields, ({ product, unit, quantity }) => [product.value, unit.value, draftDecimal(quantity)])]);
            const saved = snapshot();
            setDraftCheck(content, () => snapshot() !== saved);

            actions.append(actionButton(text.AddLine, () => addLine()), actionButton(text.SaveDraft, command(content, async () => {
                if (!source.value || !destination.value || source.value === destination.value || !date.value || !fields.size) {
                    notifyError(text.InvalidRequest);
                    return;
                }
                const draftLines: WarehouseTransferLineRequest[] = [];
                for (const { product, unit, quantity } of fields) {
                    if (!product.value || !unit.value) {
                        notifyError(text.InvalidRequest);
                        return;
                    }
                    const exact = decimalValue(quantity, true, text.InvalidRequest);
                    if (exact == null) return;
                    draftLines.push({ ProductId: Number(product.value), UnitMeasureId: Number(unit.value), Quantity: exact });
                }
                const save = transfer.Id ? service.Update : service.Create;
                const result = await save({ Id: transfer.Id, Revision: transfer.Revision, SourceWarehouseId: Number(source.value),
                    DestinationWarehouseId: Number(destination.value), DocumentDate: date.value, Lines: draftLines });
                await refresh(result.Id);
            }, text.InvalidRequest), true, transfer.Id ? "Update" : "Create"));
            content.replaceChildren(header, summary, table.wrapper, actions);
        } else {
            setDraftCheck(content, () => false);
            summary.append(field(text.SourceWarehouse, transfer.SourceWarehouseName ?? ""),
                field(text.DestinationWarehouse, transfer.DestinationWarehouseName ?? ""),
                field(text.DocumentDate, transfer.DocumentDate?.slice(0, 10) ?? ""));
            if (transfer.ReceiptDate) summary.append(field(text.ReceiptDate, transfer.ReceiptDate.slice(0, 10)));
            if (canEdit) {
                const lookupStatus = el("div", "text-body-secondary", localText("Site.Transfers.DraftLookupsUnavailable",
                    "Could not load the draft fields. Reopen the transfer to edit."));
                lookupStatus.role = "status";
                summary.append(lookupStatus);
            }
            content.replaceChildren(header, summary, showLines(lines, state, transfer.ConfirmedCurrency), actions);
        }

        if (transfer.Id && receipts.length && warehousePermission("View") && warehousePermission("Export")) {
            const history = el("section", "mt-3");
            history.setAttribute("aria-label", text.ReceiptHistory);
            const list = el("ul", "list-unstyled d-grid gap-2 mb-0");
            for (const receipt of receipts) {
                const item = el("li", "d-flex align-items-center flex-wrap gap-2");
                const label = text.PrintReceiptRevision.replace("{0}", receipt.Revision);
                appendWarehouseDocumentPrintLink(item, "TransferReceipt", transfer.Id, receipt.Revision, label);
                appendDocumentDetailExcel(item, "TransferReceipt", transfer.Id, receipt.Revision, receiptExcelLabel(receipt.Revision));
                item.append(el("span", "text-body-secondary",
                    `${receipt.DocumentDate} · ${receipt.Reversed ? text.Reversed : text.Received}`));
                list.append(item);
            }
            history.append(el("h2", "h6", text.ReceiptHistory), list);
            content.append(history);
        }

        const transition = (permission: string, label: string, invoke: typeof service.Confirm, ask: boolean) => {
            const run = command(content, async () => {
                if (!canLeaveDraft(content)) return;
                const result = await invoke({ Id: transfer.Id, Revision: transfer.Revision });
                await refresh(result.Id);
            }, text.InvalidRequest);
            actions.append(actionButton(label, () => ask ? confirmDialog(label + "?", run) : run(), false, permission));
        };
        if (transfer.Id && state === State.Draft && warehousePermission("Confirm"))
            transition("Confirm", text.Confirm, service.Confirm, false);
        if (transfer.Id && (state === State.Draft || state === State.Confirmed) && warehousePermission("Cancel"))
            transition("Cancel", text.Cancel, service.Cancel, true);

        const operations = [
            { action: "Dispatch", eligible: state === State.Confirmed, label: text.Dispatch, retryLabel: text.RetryDispatch,
                submit: service.Dispatch, inspect: service.InspectDispatch },
            { action: "Receive", eligible: state === State.Dispatched, label: text.Receive, retryLabel: text.RetryReceive,
                receiptDateLabel: text.ReceiptDateOptional, submit: service.Receive, inspect: service.InspectReceive },
            { action: "ReverseReceipt", eligible: state === State.Received, label: text.ReverseReceipt, retryLabel: text.RetryReverseReceipt,
                reasonLabel: text.ReverseReceiptReason, submit: service.ReverseReceipt, inspect: service.InspectReverseReceipt },
            { action: "ReverseDispatch", eligible: state === State.Dispatched, label: text.ReverseDispatch, retryLabel: text.RetryReverseDispatch,
                reasonLabel: text.ReverseDispatchReason, submit: service.ReverseDispatch, inspect: service.InspectReverseDispatch }
        ] as const;
        for (const { submit, inspect, ...options } of operations) {
            appendStockOperation({ document: transfer, namespace: "WarehouseTransfer", content, summary, actions,
                invalidMessage: text.InvalidRequest, reasonLabel: "", ...options,
                submit: (request, opt) => submit(request, undefined, opt), inspect: request => inspect(request), refresh });
        }
    };

    await render(details);
}

function showLines(lines: WarehouseTransferLineView[], state: State, currency?: string) {
    const movement = state === State.Dispatched ? {
        captions: [text.TransitQuantity, text.TransitValue], quantity: "TransitQuantity", value: "TransitValue"
    } as const : state === State.Received ? {
        captions: [text.ReceivedQuantity, text.ReceivedValue], quantity: "ReceivedQuantity", value: "ReceivedValue"
    } as const : state === State.Reversed ? {
        captions: [text.DispatchedQuantity, text.DispatchedValue], quantity: "DispatchedQuantity", value: "DispatchedValue"
    } as const : undefined;
    const table = lineTable([text.Product, text.Quantity, text.BaseQuantity, text.ConversionFactor, ...(movement?.captions ?? [])]);
    for (const line of lines) {
        const row = table.body.insertRow();
        cells(row, line.ProductName, amount(line.Quantity, line.UnitName), amount(line.BaseQuantity, line.BaseUnitName),
            amount(line.ConversionFactor));
        if (movement) cells(row, amount(line[movement.quantity], line.BaseUnitName), amount(line[movement.value], currency));
    }
    return table.wrapper;
}
