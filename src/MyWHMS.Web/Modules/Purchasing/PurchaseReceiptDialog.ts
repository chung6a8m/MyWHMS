import { confirmDialog, localText, notifyError } from "@serenity-is/corelib";
import { appendAttachmentLink } from "../Attachments/DocumentAttachmentLink";
import { appendDocumentDetailExcel } from "../Reports/WarehouseDocumentExcel";
import { appendWarehouseDocumentPrintLink } from "../Reports/WarehouseDocumentPrintLink";
import { UnitMeasureRow } from "../ServerTypes/MasterData";
import { PurchaseOrderService, PurchaseReceiptDetails, PurchaseReceiptLineRequest, PurchaseReceiptLineView,
    PurchaseReceiptService, PurchasingUiTexts as text } from "../ServerTypes/Purchasing";
import { actionButton, appendStockOperation, canLeaveDraft, confirmDiscard, draftDecimal, refreshAfterCommand,
    setDraftCheck, SourceLineLookup, sourceLookupMessage, amount, cells, command, decimalInput, decimalValue, el, field, input, lineTable, localDate,
    nonzero, openDialog, OrderState, receiptStatus, ReceiptState, select, warehousePermission } from "./PurchasingDialog";

export async function openPurchaseReceipt(id: string | undefined, changed: () => void, newOrderId?: string) {
    const details: PurchaseReceiptDetails = id ? await PurchaseReceiptService.Retrieve({ Id: id }) :
        { Entity: { PurchaseOrderId: newOrderId }, Lines: [], OrderOpen: true };
    const content = openDialog(text.GoodsReceipt);

    const render = async (data: PurchaseReceiptDetails) => {
        const receipt = data.Entity;
        content.dataset.sessionWarehouseIds = String(receipt.WarehouseId ?? "");
        const isDraft = receipt.State === ReceiptState.Draft || !receipt.Id;
        const editable = isDraft && warehousePermission(receipt.Id ? "Update" : "Create");
        const header = el("div", "d-flex align-items-center gap-3");
        if (receipt.Number) header.append(el("strong", "fs-5", receipt.Number));
        const badge = el("span", "badge bg-secondary", receiptStatus(receipt.State ?? ReceiptState.Draft));
        badge.dataset.purchaseStatus = "receipt";
        header.append(badge);
        const summary = el("div", "d-flex flex-wrap gap-3");
        const actions = el("div", "d-flex flex-wrap gap-2");
        appendAttachmentLink(actions, "PurchaseReceipt", receipt.Id);
        appendDocumentDetailExcel(actions, "PurchaseReceipt", receipt.Id);
        appendWarehouseDocumentPrintLink(actions, "PurchaseReceipt", receipt.Id);
        let sourceLookup: SourceLineLookup | undefined;
        const reload = async (newId: string) => {
            sourceLookup?.retire();
            changed();
            await render(await PurchaseReceiptService.Retrieve({ Id: newId }));
        };
        const refresh = (newId: string) => refreshAfterCommand(content, actions, newId, reload, text.InvalidRequest);
        let sourceReady = () => true;
        let confirmButton: HTMLButtonElement | undefined;
        const transition = (permission: string, label: string, service: typeof PurchaseReceiptService.Confirm, confirm: boolean) => {
            const invoke = command(content, async () => {
                if (!canLeaveDraft(content) || (service === PurchaseReceiptService.Confirm && !sourceReady())) return;
                const result = await service({ Id: receipt.Id, Revision: receipt.Revision });
                await refresh(result.Id);
            });
            const button = actionButton(label, () => confirm ? confirmDialog(label + "?", invoke) : invoke(), false, permission);
            if (service === PurchaseReceiptService.Confirm) {
                confirmButton = button;
                button.disabled = !sourceReady();
            }
            actions.append(button);
        };

        if (editable) {
            const [units, orders] = await Promise.all([UnitMeasureRow.getLookupAsync(), receipt.Id ? null :
                PurchaseOrderService.List({ EqualityFilter: { State: OrderState.Confirmed } })]);
            const date = input("date", text.ReceiptDate, receipt.DocumentDate?.slice(0, 10) ?? localDate());
            const orderPicker = select(text.PurchaseOrder, orders?.Entities.map(order => ({ value: order.Id, label: order.Number })) ?? [],
                receipt.PurchaseOrderId ?? "");
            const warehouse = el("span", "fw-semibold", receipt.WarehouseName ?? "");
            summary.append(field(text.PurchaseOrder, receipt.Id ? receipt.PurchaseOrderNumber : orderPicker),
                field(text.ReceiptDate, date), field(text.Warehouse, warehouse));
            const table = lineTable([text.OrderLine, text.Unit, text.Quantity, ""]);
            const unitOptions = units.items.map(item => ({ value: String(item.Id), label: item.Name }));
            const fields = new Map<string, { source: HTMLSelectElement; unit: HTMLSelectElement; quantity: HTMLInputElement }>();
            const lookup = sourceLookup = new SourceLineLookup();
            let selectedParent = receipt.PurchaseOrderId ?? "";
            const originalParent = selectedParent;
            const originalDate = date.value;
            const readLines = () => JSON.stringify(Array.from(fields, ([lineId, row]) => [
                lineId, row.source.value, row.unit.value, draftDecimal(row.quantity)
            ]));
            let lineSequence = data.Lines.reduce((maximum, line) => BigInt(line.LineId) > maximum ? BigInt(line.LineId) : maximum, 0n);
            const addLine = (options: { value: string; label: string }[], line?: PurchaseReceiptLineView) => {
                const lineId = line?.LineId ?? (++lineSequence).toString();
                const row = table.body.insertRow();
                const source = select(text.OrderLine, options, line?.PurchaseOrderLineId ?? "");
                const unit = select(text.Unit, unitOptions, String(line?.UnitMeasureId ?? ""));
                const quantity = decimalInput(text.Quantity, line?.Quantity);
                fields.set(lineId, { source, unit, quantity });
                cells(row, source, unit, quantity, actionButton(text.RemoveLine, () => {
                    fields.delete(lineId);
                    row.remove();
                }));
            };
            const savedOptions = data.Lines.map(line => ({ value: line.PurchaseOrderLineId, label: line.ProductName }));
            data.Lines.forEach(line => addLine(savedOptions, line));
            let originalLines = readLines();
            setDraftCheck(content, () => selectedParent !== originalParent || date.value !== originalDate || readLines() !== originalLines);

            const lookupStatus = el("span", "text-body-secondary");
            lookupStatus.role = "status";
            summary.append(lookupStatus);
            sourceReady = () => (lookup.optionsFor(selectedParent)?.length ?? 0) > 0;
            const add = actionButton(text.AddLine, () => {
                const options = lookup.optionsFor(selectedParent);
                if (options?.length) addLine(options);
            });
            const retry = actionButton(localText("Site.Commercial.RetrySource", "Reload source order"),
                () => void refreshLines());
            const refreshLines = () => lookup.load(selectedParent,
                id => PurchaseOrderService.Retrieve({ Id: id }, undefined, { blockUI: false, errorMode: "none" }),
                order => order.Entity.State === OrderState.Confirmed
                    ? order.Lines.filter(line => nonzero(line.UnfulfilledQuantity) ||
                        data.Lines.some(saved => saved.PurchaseOrderLineId === line.LineId))
                        .map(line => ({ value: line.LineId, label: `${line.LineId} · ${line.ProductName} (${amount(line.UnfulfilledQuantity, line.BaseUnitName)})` }))
                    : undefined,
                (order, options) => {
                    warehouse.textContent = order.Entity.WarehouseName ?? "";
                    content.dataset.sessionWarehouseIds = String(order.Entity.WarehouseId ?? "");
                    if (data.Lines.length) {
                        for (const { source } of fields.values()) {
                            const value = source.value;
                            const choices = options.some(option => option.value === value)
                                ? options : [...options, ...savedOptions.filter(option => option.value === value)];
                            source.replaceChildren(new Option(text.SelectValue, ""),
                                ...choices.map(option => new Option(option.label, option.value)));
                            source.value = value;
                        }
                    } else if (options.length) {
                        addLine(options);
                        originalLines = readLines();
                    }
                },
                state => {
                    if (!receipt.Id && state !== "ready") warehouse.textContent = "";
                    lookupStatus.textContent = sourceLookupMessage(state);
                    retry.hidden = state !== "failed";
                    table.wrapper.inert = state !== "ready";
                    add.disabled = saveDraft.disabled = !sourceReady();
                    if (confirmButton) confirmButton.disabled = !sourceReady();
                });
            orderPicker.addEventListener("change", () => {
                const proposed = orderPicker.value;
                orderPicker.value = selectedParent;
                const changeSource = () => {
                    selectedParent = orderPicker.value = proposed;
                    fields.clear();
                    table.body.replaceChildren();
                    originalLines = readLines();
                    void refreshLines();
                };
                if (readLines() !== originalLines) confirmDiscard(changeSource);
                else changeSource();
            });
            const saveDraft = actionButton(text.SaveDraft, command(content, async () => {
                const orderId = selectedParent;
                const options = lookup.optionsFor(orderId);
                if (!options?.length || (!receipt.Id && orderPicker.value !== orderId)) return;
                const lines: PurchaseReceiptLineRequest[] = [];
                for (const [lineId, row] of fields) {
                    const quantity = decimalValue(row.quantity, true);
                    if (quantity == null) return;
                    lines.push({ LineId: lineId, PurchaseOrderLineId: row.source.value, UnitMeasureId: Number(row.unit.value), Quantity: quantity });
                }
                const currentLines = new Set(options.map(option => option.value));
                if (!date.value || !lines.length || lines.some(line => !currentLines.has(line.PurchaseOrderLineId) || !line.UnitMeasureId)) {
                    notifyError(text.InvalidRequest);
                    return;
                }
                const save = receipt.Id ? PurchaseReceiptService.Update : PurchaseReceiptService.Create;
                const response = await save({ Id: receipt.Id, Revision: receipt.Revision, PurchaseOrderId: orderId, DocumentDate: date.value, Lines: lines });
                await refresh(response.Id);
            }), true, receipt.Id ? "Update" : "Create");
            actions.append(add, saveDraft, retry);
            content.replaceChildren(header, summary, table.wrapper, actions);
            void refreshLines();
        } else {
            setDraftCheck(content, () => false);
            summary.append(field(text.PurchaseOrder, receipt.PurchaseOrderNumber ?? ""), field(text.Warehouse, receipt.WarehouseName ?? ""),
                field(text.ReceiptDate, receipt.DocumentDate?.slice(0, 10) ?? ""));
            const table = lineTable([text.OrderLine, text.Product, text.Quantity, text.BaseQuantity, text.Factor,
                text.AcquisitionAmount, text.AcquisitionUnitCost]);
            for (const line of data.Lines) {
                cells(table.body.insertRow(), line.PurchaseOrderLineId, line.ProductName, amount(line.Quantity, line.UnitName),
                    amount(line.BaseQuantity, line.BaseUnitName), amount(line.ConversionFactor),
                    amount(line.AcquisitionAmount, receipt.ConfirmedCurrency), amount(line.AcquisitionUnitCost));
            }
            content.replaceChildren(header, summary, table.wrapper, actions);
        }

        if (isDraft || receipt.State === ReceiptState.Confirmed)
            content.append(el("p", "text-body-secondary mb-0", text.AmountAtPosting));
        if (receipt.Id && isDraft && data.OrderOpen && warehousePermission("Confirm"))
            transition("Confirm", text.Confirm, PurchaseReceiptService.Confirm, false);
        if (receipt.Id && (isDraft || receipt.State === ReceiptState.Confirmed) && warehousePermission("Cancel"))
            transition("Cancel", text.Cancel, PurchaseReceiptService.Cancel, true);

        const operation = (action: "Post" | "Reverse", label: string, retryLabel: string, eligible: boolean) =>
            appendStockOperation({ document: receipt, namespace: "PurchaseReceipt", action, label, retryLabel, eligible,
                content, summary, actions, reasonLabel: text.ReversalReason, invalidMessage: text.InvalidRequest,
                submit: (request, options) => PurchaseReceiptService[action](request, undefined, options),
                inspect: request => (action === "Post" ? PurchaseReceiptService.InspectPost : PurchaseReceiptService.InspectReverse)(request),
                refresh });
        operation("Post", text.Post, text.RetryPost, receipt.State === ReceiptState.Confirmed && data.OrderOpen);
        operation("Reverse", text.Reverse, text.RetryReverse, receipt.State === ReceiptState.Posted && data.OrderOpen);
    };

    await render(details);
}
