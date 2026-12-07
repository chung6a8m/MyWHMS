import { Authorization, confirmDialog, Dialog, notifyError } from "@serenity-is/corelib";
import { formatExactDecimal, parseExactDecimal } from "../DecimalInput/ExactDecimal";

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

export function command(parent: HTMLElement, run: () => Promise<void>, invalidRequest: string) {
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
                notifyError(invalidRequest);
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

export function select(label: string, items: Selection[], value: string, placeholder: string) {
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

export function decimalValue(control: HTMLInputElement, positive: boolean, invalidRequest: string) {
    const value = parseExactDecimal(control.value.trim(), 6, positive ? "0.000001" : "0", "9999999999999.999999");
    control.setCustomValidity(value == null ? invalidRequest : "");
    if (value == null) control.reportValidity();
    return value;
}

export function nonzero(value?: string | null) {
    return value != null && /[1-9]/.test(value);
}

interface StockOperationRequest {
    Id: string;
    Revision: string;
    OperationId: string;
    Reason?: string;
}

interface StockOperationOptions {
    document: { Id?: string; Revision?: string };
    namespace: string;
    action: "Post" | "Reverse";
    eligible: boolean;
    label: string;
    retryLabel: string;
    reasonLabel: string;
    invalidMessage: string;
    content: HTMLElement;
    summary: HTMLElement;
    actions: HTMLElement;
    submit: (request: StockOperationRequest) => PromiseLike<unknown>;
    refresh: (id: string) => Promise<void>;
}

export function appendStockOperation(options: StockOperationOptions) {
    const { action, eligible, content, summary, actions, label, retryLabel, reasonLabel, invalidMessage } = options;
    const { Id, Revision } = options.document;
    if (!Id || !warehousePermission(action)) return;

    const storageKey = `MyWHMS.${options.namespace}.${Id}.${action}`;
    const previous = sessionStorage.getItem(storageKey);
    let pending = previous ? JSON.parse(previous) as StockOperationRequest : null;
    if (!eligible && !pending) return;

    const reverse = action === "Reverse";
    const reason = input("text", reasonLabel, pending?.Reason ?? "");
    reason.maxLength = 250;
    reason.readOnly = pending != null;
    if (reverse) summary.append(field(reasonLabel, reason));
    reason.addEventListener("input", () => reason.setCustomValidity(""));

    const invoke = command(content, async () => {
        const reasonText = reason.value.trim();
        if (reverse && (!reasonText || reasonText.length > 250 || /[\u0000-\u001f\u007f-\u009f]/.test(reasonText))) {
            reason.setCustomValidity(invalidMessage);
            reason.reportValidity();
            return;
        }
        pending ??= { Id, Revision, OperationId: crypto.randomUUID(), Reason: reverse ? reasonText : undefined };
        reason.readOnly = true;
        sessionStorage.setItem(storageKey, JSON.stringify(pending));
        await options.submit(pending);
        sessionStorage.removeItem(storageKey);
        await options.refresh(Id);
    }, invalidMessage);
    actions.append(actionButton(pending ? retryLabel : label, () => confirmDialog(label + "?", invoke), !reverse));
}
