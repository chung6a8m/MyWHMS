import { confirmDialog, notifyError } from "@serenity-is/corelib";
import { UnitMeasureRow } from "../ServerTypes/MasterData";
import { PurchaseOrderService, PurchaseReceiptDetails, PurchaseReceiptLineRequest, PurchaseReceiptLineView,
    PurchaseReceiptOperationRequest, PurchaseReceiptService, PurchasingUiTexts as text } from "../ServerTypes/Purchasing";
import { actionButton, amount, cells, command, decimalInput, decimalValue, el, field, input, lineTable, localDate,
    nonzero, openDialog, OrderState, receiptStatus, ReceiptState, select, warehousePermission } from "./PurchasingDialog";

export async function openPurchaseReceipt(id: string | undefined, changed: () => void, newOrderId?: string) {
    const details: PurchaseReceiptDetails = id ? await PurchaseReceiptService.Retrieve({ Id: id }) :
        { Entity: { PurchaseOrderId: newOrderId }, Lines: [], OrderOpen: true };
    const content = openDialog(text.GoodsReceipt);

    const render = async (data: PurchaseReceiptDetails) => {
        const receipt = data.Entity;
        const isDraft = receipt.State === ReceiptState.Draft || !receipt.Id;
        const editable = isDraft && warehousePermission(receipt.Id ? "Update" : "Create");
        const header = el("div", "d-flex align-items-center gap-3");
        if (receipt.Number) header.append(el("strong", "fs-5", receipt.Number));
        const badge = el("span", "badge bg-secondary", receiptStatus(receipt.State ?? ReceiptState.Draft));
        badge.dataset.purchaseStatus = "receipt";
        header.append(badge);
        const summary = el("div", "d-flex flex-wrap gap-3");
        const actions = el("div", "d-flex flex-wrap gap-2");
        const reload = async (newId: string) => {
            changed();
            await render(await PurchaseReceiptService.Retrieve({ Id: newId }));
        };
        const transition = (label: string, service: typeof PurchaseReceiptService.Confirm, confirm: boolean) => {
            const invoke = command(content, async () => {
                const result = await service({ Id: receipt.Id, Revision: receipt.Revision });
                await reload(result.Id);
            });
            actions.append(actionButton(label, () => confirm ? confirmDialog(label + "?", invoke) : invoke()));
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
            let lineOptions = [] as { value: string; label: string }[];
            let lineSequence = data.Lines.reduce((maximum, line) => BigInt(line.LineId) > maximum ? BigInt(line.LineId) : maximum, 0n);
            let lookupRevision = 0;
            const addLine = (line?: PurchaseReceiptLineView) => {
                const lineId = line?.LineId ?? (++lineSequence).toString();
                const row = table.body.insertRow();
                const source = select(text.OrderLine, lineOptions, line?.PurchaseOrderLineId ?? "");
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
                const orderId = receipt.Id ? receipt.PurchaseOrderId : orderPicker.value;
                fields.clear();
                table.body.replaceChildren();
                warehouse.textContent = "";
                if (!orderId) return;
                const order = await PurchaseOrderService.Retrieve({ Id: orderId });
                if (revision !== lookupRevision) return;
                warehouse.textContent = order.Entity.WarehouseName ?? "";
                lineOptions = order.Lines.filter(line => nonzero(line.UnfulfilledQuantity) ||
                    (preserve && data.Lines.some(saved => saved.PurchaseOrderLineId === line.LineId)))
                    .map(line => ({ value: line.LineId, label: `${line.LineId} · ${line.ProductName} (${amount(line.UnfulfilledQuantity, line.BaseUnitName)})` }));
                if (preserve && data.Lines.length) data.Lines.forEach(addLine);
                else if (lineOptions.length) addLine();
            };
            orderPicker.addEventListener("change", () => void refreshLines().catch(() => undefined));
            actions.append(actionButton(text.AddLine, () => lineOptions.length && addLine()));
            actions.append(actionButton(text.SaveDraft, command(content, async () => {
                const lines: PurchaseReceiptLineRequest[] = [];
                for (const [lineId, row] of fields) {
                    const quantity = decimalValue(row.quantity, true);
                    if (quantity == null) return;
                    lines.push({ LineId: lineId, PurchaseOrderLineId: row.source.value, UnitMeasureId: Number(row.unit.value), Quantity: quantity });
                }
                const orderId = receipt.Id ? receipt.PurchaseOrderId : orderPicker.value;
                if (!orderId || !date.value || !lines.length || lines.some(line => !line.PurchaseOrderLineId || !line.UnitMeasureId)) {
                    notifyError(text.InvalidRequest);
                    return;
                }
                const save = receipt.Id ? PurchaseReceiptService.Update : PurchaseReceiptService.Create;
                const response = await save({ Id: receipt.Id, Revision: receipt.Revision, PurchaseOrderId: orderId, DocumentDate: date.value, Lines: lines });
                await reload(response.Id);
            }), true));
            content.replaceChildren(header, summary, table.wrapper, actions);
            await refreshLines(true);
        } else {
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
            transition(text.Confirm, PurchaseReceiptService.Confirm, false);
        if (receipt.Id && (isDraft || receipt.State === ReceiptState.Confirmed) && warehousePermission("Cancel"))
            transition(text.Cancel, PurchaseReceiptService.Cancel, true);

        const operation = (action: "Post" | "Reverse", label: string, retryLabel: string, eligible: boolean) => {
            if (!receipt.Id || !warehousePermission(action)) return;
            const storageKey = `MyWHMS.PurchaseReceipt.${receipt.Id}.${action}`;
            const previous = sessionStorage.getItem(storageKey);
            let pending = previous ? JSON.parse(previous) as PurchaseReceiptOperationRequest : null;
            if (!eligible && !pending) return;
            const reason = input("text", text.ReversalReason, pending?.Reason ?? "");
            reason.maxLength = 250;
            reason.readOnly = pending != null;
            if (action === "Reverse") summary.append(field(text.ReversalReason, reason));
            const invoke = command(content, async () => {
                const reasonText = reason.value.trim();
                if (action === "Reverse" && (!reasonText || reasonText.length > 250 || /[\u0000-\u001f\u007f-\u009f]/.test(reasonText))) {
                    reason.setCustomValidity(text.InvalidRequest);
                    reason.reportValidity();
                    return;
                }
                pending ??= { Id: receipt.Id, Revision: receipt.Revision, OperationId: crypto.randomUUID(),
                    Reason: action === "Reverse" ? reasonText : undefined };
                reason.readOnly = true;
                sessionStorage.setItem(storageKey, JSON.stringify(pending));
                await PurchaseReceiptService[action](pending);
                sessionStorage.removeItem(storageKey);
                await reload(receipt.Id);
            });
            reason.addEventListener("input", () => reason.setCustomValidity(""));
            actions.append(actionButton(pending ? retryLabel : label, () => confirmDialog(label + "?", invoke), action === "Post"));
        };
        operation("Post", text.Post, text.RetryPost, receipt.State === ReceiptState.Confirmed && data.OrderOpen);
        operation("Reverse", text.Reverse, text.RetryReverse, receipt.State === ReceiptState.Posted && data.OrderOpen);
    };

    await render(details);
}
