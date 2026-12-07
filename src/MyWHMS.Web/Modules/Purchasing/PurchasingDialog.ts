import { command as sharedCommand, decimalValue as sharedDecimalValue, select as sharedSelect, Selection } from "../Common/CommercialDocuments/CommercialDialog";
import { PurchasingUiTexts as text } from "../ServerTypes/Purchasing/PurchasingUiTexts";

export * from "../Common/CommercialDocuments/CommercialDialog";

export const OrderState = { Draft: 1, Confirmed: 2, Closed: 3, Cancelled: 4 } as const;
export const ReceiptState = { Draft: 1, Confirmed: 2, Posted: 3, Cancelled: 4, Reversed: 5 } as const;

export function orderStatus(state: number): string {
    return { 1: text.Draft, 2: text.Confirmed, 3: text.Closed, 4: text.Cancelled }[state] ?? "";
}

export function receiptStatus(state: number): string {
    return { 1: text.Draft, 2: text.Confirmed, 3: text.Posted, 4: text.Cancelled, 5: text.Reversed }[state] ?? "";
}

export function command(parent: HTMLElement, run: () => Promise<void>) {
    return sharedCommand(parent, run, text.InvalidRequest);
}

export function decimalValue(control: HTMLInputElement, positive: boolean) {
    return sharedDecimalValue(control, positive, text.InvalidRequest);
}

export function select(label: string, items: Selection[], value: string, placeholder = text.SelectValue) {
    return sharedSelect(label, items, value, placeholder);
}
