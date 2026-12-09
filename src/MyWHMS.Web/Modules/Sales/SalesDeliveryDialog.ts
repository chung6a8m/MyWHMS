import { confirmDialog, localText, notifyError } from "@serenity-is/corelib";
import { appendAttachmentLink } from "../Attachments/DocumentAttachmentLink";
import { appendDocumentDetailExcel } from "../Reports/WarehouseDocumentExcel";
import { appendWarehouseDocumentPrintLink } from "../Reports/WarehouseDocumentPrintLink";
import { UnitMeasureRow } from "../ServerTypes/MasterData";
import { SalesOrderService, SalesDeliveryDetails, SalesDeliveryLineRequest, SalesDeliveryLineView,
    SalesDeliveryService, SalesUiTexts as text } from "../ServerTypes/Sales";
import { actionButton, appendStockOperation, canLeaveDraft, confirmDiscard, draftDecimal, refreshAfterCommand,
    setDraftCheck, SourceLineLookup, sourceLookupMessage, amount, cells, command, decimalInput, decimalValue, el, field, input, lineTable, localDate,
    nonzero, openDialog, OrderState, deliveryStatus, DeliveryState, select, warehousePermission } from "./SalesDialog";

export async function openSalesDelivery(id: string | undefined, changed: () => void, newOrderId?: string) {
    const details: SalesDeliveryDetails = id ? await SalesDeliveryService.Retrieve({ Id: id }) :
        { Entity: { SalesOrderId: newOrderId }, Lines: [], OrderOpen: true };
    const content = openDialog(text.Delivery);

    const render = async (data: SalesDeliveryDetails) => {
        const delivery = data.Entity;
        content.dataset.sessionWarehouseIds = String(delivery.WarehouseId ?? "");
        const isDraft = delivery.State === DeliveryState.Draft || !delivery.Id;
        const editable = isDraft && warehousePermission(delivery.Id ? "Update" : "Create");
        const header = el("div", "d-flex align-items-center gap-3");
        if (delivery.Number) header.append(el("strong", "fs-5", delivery.Number));
        const badge = el("span", "badge bg-secondary", deliveryStatus(delivery.State ?? DeliveryState.Draft));
        badge.dataset.salesStatus = "delivery";
        header.append(badge);
        const summary = el("div", "d-flex flex-wrap gap-3");
        const actions = el("div", "d-flex flex-wrap gap-2");
        appendAttachmentLink(actions, "SalesDelivery", delivery.Id);
        appendDocumentDetailExcel(actions, "SalesDelivery", delivery.Id);
        appendWarehouseDocumentPrintLink(actions, "SalesDelivery", delivery.Id);
        let sourceLookup: SourceLineLookup | undefined;
        const reload = async (newId: string) => {
            sourceLookup?.retire();
            changed();
            await render(await SalesDeliveryService.Retrieve({ Id: newId }));
        };
        const refresh = (newId: string) => refreshAfterCommand(content, actions, newId, reload, text.InvalidRequest);
        let sourceReady = () => true;
        let confirmButton: HTMLButtonElement | undefined;
        const transition = (permission: string, label: string, service: typeof SalesDeliveryService.Confirm, confirm: boolean) => {
            const invoke = command(content, async () => {
                if (!canLeaveDraft(content) || (service === SalesDeliveryService.Confirm && !sourceReady())) return;
                const result = await service({ Id: delivery.Id, Revision: delivery.Revision });
                await refresh(result.Id);
            });
            const button = actionButton(label, () => confirm ? confirmDialog(label + "?", invoke) : invoke(), false, permission);
            if (service === SalesDeliveryService.Confirm) {
                confirmButton = button;
                button.disabled = !sourceReady();
            }
            actions.append(button);
        };

        if (editable) {
            const [units, orders] = await Promise.all([UnitMeasureRow.getLookupAsync(), delivery.Id ? null :
                SalesOrderService.List({ EqualityFilter: { State: OrderState.Confirmed } })]);
            const date = input("date", text.DeliveryDate, delivery.DocumentDate?.slice(0, 10) ?? localDate());
            const orderPicker = select(text.SalesOrder, orders?.Entities.map(order => ({ value: order.Id, label: order.Number })) ?? [],
                delivery.SalesOrderId ?? "");
            const warehouse = el("span", "fw-semibold", delivery.WarehouseName ?? "");
            summary.append(field(text.SalesOrder, delivery.Id ? delivery.SalesOrderNumber : orderPicker),
                field(text.DeliveryDate, date), field(text.Warehouse, warehouse));
            const table = lineTable([text.OrderLine, text.Unit, text.Quantity, ""]);
            const unitOptions = units.items.map(item => ({ value: String(item.Id), label: item.Name }));
            const fields = new Map<string, { source: HTMLSelectElement; unit: HTMLSelectElement; quantity: HTMLInputElement }>();
            const lookup = sourceLookup = new SourceLineLookup();
            let selectedParent = delivery.SalesOrderId ?? "";
            const originalParent = selectedParent;
            const originalDate = date.value;
            const readLines = () => JSON.stringify(Array.from(fields, ([lineId, row]) => [
                lineId, row.source.value, row.unit.value, draftDecimal(row.quantity)
            ]));
            let lineSequence = data.Lines.reduce((maximum, line) => BigInt(line.LineId) > maximum ? BigInt(line.LineId) : maximum, 0n);
            const addLine = (options: { value: string; label: string }[], line?: SalesDeliveryLineView) => {
                const lineId = line?.LineId ?? (++lineSequence).toString();
                const row = table.body.insertRow();
                const source = select(text.OrderLine, options, line?.SalesOrderLineId ?? "");
                const unit = select(text.Unit, unitOptions, String(line?.UnitMeasureId ?? ""));
                const quantity = decimalInput(text.Quantity, line?.Quantity);
                fields.set(lineId, { source, unit, quantity });
                cells(row, source, unit, quantity, actionButton(text.RemoveLine, () => {
                    fields.delete(lineId);
                    row.remove();
                }));
            };
            const savedOptions = data.Lines.map(line => ({ value: line.SalesOrderLineId, label: line.ProductName }));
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
                id => SalesOrderService.Retrieve({ Id: id }, undefined, { blockUI: false, errorMode: "none" }),
                order => order.Entity.State === OrderState.Confirmed
                    ? order.Lines.filter(line => nonzero(line.ReservedQuantity) ||
                        data.Lines.some(saved => saved.SalesOrderLineId === line.LineId))
                        .map(line => ({ value: line.LineId, label: `${line.LineId} · ${line.ProductName} (${amount(line.ReservedQuantity, line.BaseUnitName)})` }))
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
                    if (!delivery.Id && state !== "ready") warehouse.textContent = "";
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
                if (!options?.length || (!delivery.Id && orderPicker.value !== orderId)) return;
                const lines: SalesDeliveryLineRequest[] = [];
                for (const [lineId, row] of fields) {
                    const quantity = decimalValue(row.quantity, true);
                    if (quantity == null) return;
                    lines.push({ LineId: lineId, SalesOrderLineId: row.source.value, UnitMeasureId: Number(row.unit.value), Quantity: quantity });
                }
                const currentLines = new Set(options.map(option => option.value));
                if (!date.value || !lines.length || lines.some(line => !currentLines.has(line.SalesOrderLineId) || !line.UnitMeasureId)) {
                    notifyError(text.InvalidRequest);
                    return;
                }
                const save = delivery.Id ? SalesDeliveryService.Update : SalesDeliveryService.Create;
                const response = await save({ Id: delivery.Id, Revision: delivery.Revision, SalesOrderId: orderId, DocumentDate: date.value, Lines: lines });
                await refresh(response.Id);
            }), true, delivery.Id ? "Update" : "Create");
            actions.append(add, saveDraft, retry);
            content.replaceChildren(header, summary, table.wrapper, actions);
            void refreshLines();
        } else {
            setDraftCheck(content, () => false);
            summary.append(field(text.SalesOrder, delivery.SalesOrderNumber ?? ""), field(text.Warehouse, delivery.WarehouseName ?? ""),
                field(text.DeliveryDate, delivery.DocumentDate?.slice(0, 10) ?? ""));
            const table = lineTable([text.OrderLine, text.Product, text.Quantity, text.BaseQuantity, text.Factor,
                text.StockValue, text.UnitCost]);
            for (const line of data.Lines) {
                cells(table.body.insertRow(), line.SalesOrderLineId, line.ProductName, amount(line.Quantity, line.UnitName),
                    amount(line.BaseQuantity, line.BaseUnitName), amount(line.ConversionFactor),
                    amount(line.StockValue, delivery.ConfirmedCurrency), amount(line.UnitCost));
            }
            content.replaceChildren(header, summary, table.wrapper, actions);
        }

        if (isDraft || delivery.State === DeliveryState.Confirmed)
            content.append(el("p", "text-body-secondary mb-0", text.CostAtPosting));
        if (delivery.Id && isDraft && data.OrderOpen && warehousePermission("Confirm"))
            transition("Confirm", text.Confirm, SalesDeliveryService.Confirm, false);
        if (delivery.Id && (isDraft || delivery.State === DeliveryState.Confirmed) && warehousePermission("Cancel"))
            transition("Cancel", text.Cancel, SalesDeliveryService.Cancel, true);

        const operation = (action: "Post" | "Reverse", label: string, retryLabel: string, eligible: boolean) =>
            appendStockOperation({ document: delivery, namespace: "SalesDelivery", action, label, retryLabel, eligible,
                content, summary, actions, reasonLabel: text.ReversalReason, invalidMessage: text.InvalidRequest,
                submit: (request, options) => SalesDeliveryService[action](request, undefined, options),
                inspect: request => (action === "Post" ? SalesDeliveryService.InspectPost : SalesDeliveryService.InspectReverse)(request),
                refresh });
        operation("Post", text.Post, text.RetryPost, delivery.State === DeliveryState.Confirmed && data.OrderOpen);
        operation("Reverse", text.Reverse, text.RetryReverse, delivery.State === DeliveryState.Posted && data.OrderOpen);
    };

    await render(details);
}
