import { confirmDialog, notifyError } from "@serenity-is/corelib";
import { UnitMeasureRow } from "../ServerTypes/MasterData";
import { SalesOrderService, SalesDeliveryDetails, SalesDeliveryLineRequest, SalesDeliveryLineView,
    SalesDeliveryService, SalesUiTexts as text } from "../ServerTypes/Sales";
import { actionButton, appendStockOperation, amount, cells, command, decimalInput, decimalValue, el, field, input, lineTable, localDate,
    nonzero, openDialog, OrderState, deliveryStatus, DeliveryState, select, warehousePermission } from "./SalesDialog";

export async function openSalesDelivery(id: string | undefined, changed: () => void, newOrderId?: string) {
    const details: SalesDeliveryDetails = id ? await SalesDeliveryService.Retrieve({ Id: id }) :
        { Entity: { SalesOrderId: newOrderId }, Lines: [], OrderOpen: true };
    const content = openDialog(text.Delivery);

    const render = async (data: SalesDeliveryDetails) => {
        const delivery = data.Entity;
        const isDraft = delivery.State === DeliveryState.Draft || !delivery.Id;
        const editable = isDraft && warehousePermission(delivery.Id ? "Update" : "Create");
        const header = el("div", "d-flex align-items-center gap-3");
        if (delivery.Number) header.append(el("strong", "fs-5", delivery.Number));
        const badge = el("span", "badge bg-secondary", deliveryStatus(delivery.State ?? DeliveryState.Draft));
        badge.dataset.salesStatus = "delivery";
        header.append(badge);
        const summary = el("div", "d-flex flex-wrap gap-3");
        const actions = el("div", "d-flex flex-wrap gap-2");
        const reload = async (newId: string) => {
            changed();
            await render(await SalesDeliveryService.Retrieve({ Id: newId }));
        };
        const transition = (label: string, service: typeof SalesDeliveryService.Confirm, confirm: boolean) => {
            const invoke = command(content, async () => {
                const result = await service({ Id: delivery.Id, Revision: delivery.Revision });
                await reload(result.Id);
            });
            actions.append(actionButton(label, () => confirm ? confirmDialog(label + "?", invoke) : invoke()));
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
            let lineOptions = [] as { value: string; label: string }[];
            let lineSequence = data.Lines.reduce((maximum, line) => BigInt(line.LineId) > maximum ? BigInt(line.LineId) : maximum, 0n);
            let lookupRevision = 0;
            const addLine = (line?: SalesDeliveryLineView) => {
                const lineId = line?.LineId ?? (++lineSequence).toString();
                const row = table.body.insertRow();
                const source = select(text.OrderLine, lineOptions, line?.SalesOrderLineId ?? "");
                const unit = select(text.Unit, unitOptions, String(line?.UnitMeasureId ?? ""));
                const quantity = decimalInput(text.Quantity, line?.Quantity);
                fields.set(lineId, { source, unit, quantity });
                cells(row, source, unit, quantity, actionButton(text.RemoveLine, () => {
                    fields.delete(lineId);
                    row.remove();
                }));
            };
            const refreshLines = async (preserve = false) => {
                const revision = ++lookupRevision;
                const orderId = delivery.Id ? delivery.SalesOrderId : orderPicker.value;
                fields.clear();
                table.body.replaceChildren();
                warehouse.textContent = "";
                if (!orderId) return;
                const order = await SalesOrderService.Retrieve({ Id: orderId });
                if (revision !== lookupRevision) return;
                warehouse.textContent = order.Entity.WarehouseName ?? "";
                lineOptions = order.Lines.filter(line => nonzero(line.ReservedQuantity) ||
                    (preserve && data.Lines.some(saved => saved.SalesOrderLineId === line.LineId)))
                    .map(line => ({ value: line.LineId, label: `${line.LineId} · ${line.ProductName} (${amount(line.ReservedQuantity, line.BaseUnitName)})` }));
                if (preserve && data.Lines.length) data.Lines.forEach(addLine);
                else if (lineOptions.length) addLine();
            };
            orderPicker.addEventListener("change", () => void refreshLines().catch(() => undefined));
            actions.append(actionButton(text.AddLine, () => lineOptions.length && addLine()));
            actions.append(actionButton(text.SaveDraft, command(content, async () => {
                const lines: SalesDeliveryLineRequest[] = [];
                for (const [lineId, row] of fields) {
                    const quantity = decimalValue(row.quantity, true);
                    if (quantity == null) return;
                    lines.push({ LineId: lineId, SalesOrderLineId: row.source.value, UnitMeasureId: Number(row.unit.value), Quantity: quantity });
                }
                const orderId = delivery.Id ? delivery.SalesOrderId : orderPicker.value;
                if (!orderId || !date.value || !lines.length || lines.some(line => !line.SalesOrderLineId || !line.UnitMeasureId)) {
                    notifyError(text.InvalidRequest);
                    return;
                }
                const save = delivery.Id ? SalesDeliveryService.Update : SalesDeliveryService.Create;
                const response = await save({ Id: delivery.Id, Revision: delivery.Revision, SalesOrderId: orderId, DocumentDate: date.value, Lines: lines });
                await reload(response.Id);
            }), true));
            content.replaceChildren(header, summary, table.wrapper, actions);
            await refreshLines(true);
        } else {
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
            transition(text.Confirm, SalesDeliveryService.Confirm, false);
        if (delivery.Id && (isDraft || delivery.State === DeliveryState.Confirmed) && warehousePermission("Cancel"))
            transition(text.Cancel, SalesDeliveryService.Cancel, true);

        const operation = (action: "Post" | "Reverse", label: string, retryLabel: string, eligible: boolean) =>
            appendStockOperation({ document: delivery, namespace: "SalesDelivery", action, label, retryLabel, eligible,
                content, summary, actions, reasonLabel: text.ReversalReason, invalidMessage: text.InvalidRequest,
                submit: SalesDeliveryService[action], refresh: reload });
        operation("Post", text.Post, text.RetryPost, delivery.State === DeliveryState.Confirmed && data.OrderOpen);
        operation("Reverse", text.Reverse, text.RetryReverse, delivery.State === DeliveryState.Posted && data.OrderOpen);
    };

    await render(details);
}
