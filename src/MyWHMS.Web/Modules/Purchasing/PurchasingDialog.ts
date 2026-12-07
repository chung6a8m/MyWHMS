import { Authorization, Dialog, notifyError } from "@serenity-is/corelib";
import { formatExactDecimal, parseExactDecimal } from "../Common/DecimalInput/ExactDecimal";
import { PurchasingUiTexts as text } from "../ServerTypes/Purchasing/PurchasingUiTexts";

export const OrderState = { Draft: 1, Confirmed: 2, Closed: 3, Cancelled: 4 } as const;
export const ReceiptState = { Draft: 1, Confirmed: 2, Posted: 3, Cancelled: 4, Reversed: 5 } as const;

export function orderStatus(state: number): string {
    return { 1: text.Draft, 2: text.Confirmed, 3: text.Closed, 4: text.Cancelled }[state] ?? "";
}

export function receiptStatus(state: number): string {
    return { 1: text.Draft, 2: text.Confirmed, 3: text.Posted, 4: text.Cancelled, 5: text.Reversed }[state] ?? "";
}

export function warehousePermission(action: string) {
    return Authorization.hasPermission(`Warehouse:${action}`);
}

export function el<K extends keyof HTMLElementTagNameMap>(tag: K, css = "", content?: string): HTMLElementTagNameMap[K] {
    const node = document.createElement(tag);
    if (css) node.className = css;
    if (content != null) node.textContent = content;
    return node;
}

export function openDialog(title: string) {
    const content = el("div", "d-flex flex-column gap-3 p-2");
    new Dialog({ title, element: content, size: "xl", fullScreen: "md-down", scrollable: true });
    return content;
}

export function actionButton(label: string, run: () => void, primary = false) {
    const button = el("button", `btn btn-${primary ? "primary" : "outline-secondary"}`, label);
    button.type = "button";
    button.addEventListener("click", run);
    return button;
}

export function command(parent: HTMLElement, run: () => Promise<void>) {
    return async () => {
        if (parent.ariaBusy === "true") return;
        parent.ariaBusy = "true";
        const buttons = Array.from(parent.querySelectorAll<HTMLButtonElement>("button:enabled"));
        buttons.forEach(button => button.disabled = true);
        try {
            await run();
        } catch (error) {
            // Serenity service requests display their own validation and transport errors.
            if (!(error instanceof Error && "origin" in error && error.origin === "serviceCall"))
                notifyError(text.InvalidRequest);
        } finally {
            parent.ariaBusy = "false";
            buttons.forEach(button => button.disabled = false);
        }
    };
}

export function field(caption: string, control: HTMLElement | string) {
    const label = el("label", "d-flex flex-column gap-1");
    label.append(el("span", "form-label mb-0", caption));
    label.append(typeof control === "string" ? el("span", "fw-semibold", control) : control);
    return label;
}

export function input(kind: string, label: string, value: string) {
    const control = el("input", "form-control");
    control.type = kind;
    control.ariaLabel = label;
    control.value = value;
    return control;
}

export function localDate() {
    const now = new Date();
    return [now.getFullYear(), now.getMonth() + 1, now.getDate()].map((value, index) =>
        value.toString().padStart(index === 0 ? 4 : 2, "0")).join("-");
}

export interface Selection { value: string; label: string; }

export function select(label: string, items: Selection[], value: string, placeholder = text.SelectValue) {
    const control = el("select", "form-select");
    control.ariaLabel = label;
    control.append(new Option(placeholder, ""));
    for (const item of items) control.append(new Option(item.label, item.value));
    control.value = value;
    return control;
}

export function lineTable(columns: string[]) {
    const wrapper = el("div", "table-responsive");
    const table = el("table", "table table-sm align-middle mb-0");
    wrapper.append(table);
    const headers = table.createTHead().insertRow();
    columns.forEach(caption => {
        const header = el("th", "text-nowrap", caption);
        header.scope = "col";
        headers.append(header);
    });
    return { wrapper, body: table.createTBody() };
}

export function cells(row: HTMLTableRowElement, ...values: (HTMLElement | string)[]) {
    for (const value of values) {
        const cell = row.insertCell();
        if (typeof value === "string") cell.textContent = value;
        else cell.append(value);
    }
}

export function amount(value?: string | null, unit?: string | null) {
    return value == null ? "" : [formatExactDecimal(value), unit].filter(Boolean).join(" ");
}

export function decimalInput(label: string, value?: string) {
    const control = input("text", label, amount(value));
    control.inputMode = "decimal";
    return control;
}

export function decimalValue(control: HTMLInputElement, positive: boolean) {
    const value = parseExactDecimal(control.value.trim(), 6, positive ? "0.000001" : "0", "9999999999999.999999");
    control.setCustomValidity(value == null ? text.InvalidRequest : "");
    if (value == null) control.reportValidity();
    return value;
}

export function nonzero(value?: string | null) {
    return value != null && /[1-9]/.test(value);
}
