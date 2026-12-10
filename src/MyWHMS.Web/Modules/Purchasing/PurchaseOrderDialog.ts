import { Authorization, ColumnSelection, confirmDialog, notifyError, resolveUrl } from "@serenity-is/corelib";
import { appendAttachmentLink } from "../Attachments/DocumentAttachmentLink";
import { appendDocumentDetailExcel } from "../Reports/WarehouseDocumentExcel";
import { appendWarehouseDocumentPrintLink } from "../Reports/WarehouseDocumentPrintLink";
import { ProductRow, UnitMeasureRow, VendorRow, WarehouseService } from "../ServerTypes/MasterData";
import { TaxService } from "../ServerTypes/Settings";
import { PurchaseOrderDetails, PurchaseOrderLineRequest, PurchaseOrderLineView, PurchaseOrderService,
    PurchasingUiTexts as text } from "../ServerTypes/Purchasing";
import { actionButton, canLeaveDraft, draftDecimal, refreshAfterCommand, setDraftCheck, amount, cells, command, decimalInput, decimalValue, el, field, input, lineTable,
    localDate, nonzero, openDialog, OrderState, orderStatus, select, warehousePermission } from "./PurchasingDialog";

export async function openPurchaseOrder(id: string | undefined, changed: () => void) {
    const empty: PurchaseOrderDetails = { Entity: {}, Lines: [], HasOpenReceipts: false };
    const details = id ? await PurchaseOrderService.Retrieve({ Id: id }) : empty;
    const content = openDialog(text.PurchaseOrder);

    const render = async (data: PurchaseOrderDetails) => {
        const order = data.Entity;
        content.dataset.sessionWarehouseIds = String(order.WarehouseId ?? "");
        const isDraft = order.State === OrderState.Draft || !order.Id;
        const editable = isDraft && warehousePermission(order.Id ? "Update" : "Create");
        const hasStock = data.Lines.some(line => nonzero(line.ReceivedQuantity));
        const hasRemainder = data.Lines.some(line => nonzero(line.UnfulfilledQuantity));
        const status = order.State === OrderState.Confirmed && hasStock
            ? hasRemainder ? text.PartiallyReceived : text.FullyReceived
            : orderStatus(order.State ?? OrderState.Draft);

        const header = el("div", "d-flex align-items-center gap-3");
        if (order.Number) header.append(el("strong", "fs-5", order.Number));
        const badge = el("span", "badge bg-secondary", status);
        badge.dataset.purchaseStatus = "order";
        header.append(badge);
        const summary = el("div", "d-flex flex-wrap gap-3");
        const actions = el("div", "d-flex flex-wrap gap-2");
        appendAttachmentLink(actions, "PurchaseOrder", order.Id);
        appendDocumentDetailExcel(actions, "PurchaseOrder", order.Id);
        appendWarehouseDocumentPrintLink(actions, "PurchaseOrder", order.Id);
        const reload = async (newId: string) => {
            changed();
            await render(await PurchaseOrderService.Retrieve({ Id: newId }));
        };
        const refresh = (newId: string) => refreshAfterCommand(content, actions, newId, reload, text.InvalidRequest);
        const transition = (permission: string, label: string, service: typeof PurchaseOrderService.Confirm, confirm: boolean) => {
            const invoke = command(content, async () => {
                if (!canLeaveDraft(content)) return;
                const result = await service({ Id: order.Id, Revision: order.Revision });
                await refresh(result.Id);
            });
            actions.append(actionButton(label, () => confirm ? confirmDialog(label + "?", invoke) : invoke(), false, permission));
        };

        if (editable) {
            const [warehouseList, vendors, productList, units, taxes] = await Promise.all([
                WarehouseService.List({ ColumnSelection: ColumnSelection.Lookup }), VendorRow.getLookupAsync(), ProductRow.getLookupAsync(),
                UnitMeasureRow.getLookupAsync(), Authorization.hasPermission("Settings:Read")
                    ? TaxService.List({}) : Promise.resolve({ Entities: [] })
            ]);
            const warehouse = select(text.Warehouse, warehouseList.Entities.map(item => ({ value: String(item.Id), label: item.Name })),
                String(order.WarehouseId ?? ""));
            warehouse.dataset.sessionWarehouse = "";
            const vendor = select(text.Vendor, vendors.items.map(item => ({ value: String(item.Id), label: item.Name })),
                String(order.VendorId ?? ""));
            const date = input("date", text.OrderDate, order.OrderDate?.slice(0, 10) ?? localDate());
            const taxOptions = taxes.Entities.map(item => ({ value: String(item.Id), label: item.Name }));
            if (order.TaxId && !taxOptions.some(item => item.value === String(order.TaxId)))
                taxOptions.push({ value: String(order.TaxId), label: String(order.TaxId) });
            const tax = select(text.Tax, taxOptions, String(order.TaxId ?? ""), text.NoTax);
            summary.append(field(text.Warehouse, warehouse), field(text.Vendor, vendor), field(text.OrderDate, date), field(text.Tax, tax));

            const table = lineTable([text.Product, text.Unit, text.Quantity, text.UnitPrice, ""]);
            const productOptions = productList.items.map(item => ({ value: String(item.Id), label: item.Name }));
            const unitOptions = units.items.map(item => ({ value: String(item.Id), label: item.Name }));
            const fields = new Map<string, { product: HTMLSelectElement; unit: HTMLSelectElement;
                quantity: HTMLInputElement; price: HTMLInputElement }>();
            let lineSequence = data.Lines.reduce((maximum, line) => BigInt(line.LineId) > maximum ? BigInt(line.LineId) : maximum, 0n);
            const addLine = (line?: PurchaseOrderLineView) => {
                const lineId = line?.LineId ?? (++lineSequence).toString();
                const row = table.body.insertRow();
                const product = select(text.Product, productOptions, String(line?.ProductId ?? ""));
                const unit = select(text.Unit, unitOptions, String(line?.UnitMeasureId ?? ""));
                const quantity = decimalInput(text.Quantity, line?.Quantity);
                const price = decimalInput(text.UnitPrice, line?.UnitPrice);
                fields.set(lineId, { product, unit, quantity, price });
                cells(row, product, unit, quantity, price, actionButton(text.RemoveLine, () => {
                    fields.delete(lineId);
                    row.remove();
                }));
            };
            if (data.Lines.length) data.Lines.forEach(addLine);
            else addLine();
            const draft = () => JSON.stringify([warehouse.value, vendor.value, date.value, tax.value,
                Array.from(fields, ([lineId, row]) => [lineId, row.product.value, row.unit.value,
                    draftDecimal(row.quantity), draftDecimal(row.price)])]);
            const original = draft();
            setDraftCheck(content, () => draft() !== original);
            actions.append(actionButton(text.AddLine, () => addLine()));
            actions.append(actionButton(text.SaveDraft, command(content, async () => {
                const lines: PurchaseOrderLineRequest[] = [];
                for (const [lineId, row] of fields) {
                    const quantity = decimalValue(row.quantity, true);
                    const price = decimalValue(row.price, false);
                    if (quantity == null || price == null) return;
                    lines.push({ LineId: lineId, ProductId: Number(row.product.value), UnitMeasureId: Number(row.unit.value),
                        Quantity: quantity, UnitPrice: price });
                }
                if (!warehouse.value || !vendor.value || !date.value || !lines.length ||
                    lines.some(line => !line.ProductId || !line.UnitMeasureId)) {
                    notifyError(text.InvalidRequest);
                    return;
                }
                const save = order.Id ? PurchaseOrderService.Update : PurchaseOrderService.Create;
                const response = await save({ Id: order.Id, Revision: order.Revision, WarehouseId: Number(warehouse.value),
                    VendorId: Number(vendor.value), OrderDate: date.value, TaxId: tax.value ? Number(tax.value) : undefined, Lines: lines });
                await refresh(response.Id);
            }), true, order.Id ? "Update" : "Create"));
            content.replaceChildren(header, summary, table.wrapper, actions);
        } else {
            setDraftCheck(content, () => false);
            summary.append(field(text.Warehouse, order.WarehouseName ?? ""), field(text.Vendor, order.VendorName ?? ""),
                field(text.OrderDate, order.OrderDate?.slice(0, 10) ?? ""));
            if (order.Subtotal != null) {
                summary.append(field(text.TaxRate, amount(order.TaxRate)), field(text.Subtotal, amount(order.Subtotal, order.ConfirmedCurrency)),
                    field(text.Tax, amount(order.TaxAmount, order.ConfirmedCurrency)), field(text.Total, amount(order.Total, order.ConfirmedCurrency)));
            }
            const table = lineTable([text.Product, text.Quantity, text.UnitPrice, text.BaseQuantity, text.Factor, text.LineAmount,
                text.ReceivedQuantity, text.ReceivedAmount, text.UnfulfilledQuantity, text.UnfulfilledAmount]);
            for (const line of data.Lines) {
                cells(table.body.insertRow(), line.ProductName, amount(line.Quantity, line.UnitName), amount(line.UnitPrice),
                    amount(line.BaseQuantity, line.BaseUnitName), amount(line.ConversionFactor), amount(line.LineAmount),
                    amount(line.ReceivedQuantity), amount(line.ReceivedAmount), amount(line.UnfulfilledQuantity), amount(line.UnfulfilledAmount));
            }
            content.replaceChildren(header, summary, table.wrapper, actions);
        }

        if (order.Id && isDraft && warehousePermission("Confirm")) transition("Confirm", text.Confirm, PurchaseOrderService.Confirm, false);
        if (order.State === OrderState.Confirmed && hasRemainder && warehousePermission("Create")) {
            const receive = el("a", "btn btn-outline-primary", text.GoodsReceipt);
            receive.href = resolveUrl(`~/Purchasing/PurchaseReceipt?order=${encodeURIComponent(order.Id)}`);
            actions.append(receive);
        }
        if (order.State === OrderState.Confirmed && data.HasOpenReceipts)
            content.append(el("p", "text-body-secondary mb-0", text.UnresolvedReceipts));
        if (order.Id && (isDraft || order.State === OrderState.Confirmed) && !hasStock && !data.HasOpenReceipts && warehousePermission("Cancel"))
            transition("Cancel", text.Cancel, PurchaseOrderService.Cancel, true);
        if (order.State === OrderState.Confirmed && hasStock && !data.HasOpenReceipts && warehousePermission("Close"))
            transition("Close", text.Close, PurchaseOrderService.Close, true);
    };

    await render(details);
}
