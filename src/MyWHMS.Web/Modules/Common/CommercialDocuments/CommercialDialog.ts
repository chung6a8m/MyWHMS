import { Authorization, confirmDialog, Dialog, localText, notifyError, notifyInfo, notifyWarning,
    ServiceOptions, ServiceResponse } from "@serenity-is/corelib";
import { ScriptUserDefinition } from "../../ServerTypes/ScriptUserDefinition";
import { formatExactDecimal, parseExactDecimal } from "../DecimalInput/ExactDecimal";
import { guardSessionOperation } from "../Authentication/SessionManager";
import { wasRejectedBeforeExecution } from "../Authentication/SessionState";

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
    const dialog = new Dialog({ title, element: content, size: "xl", fullScreen: "md-down", scrollable: true });
    let discarding = false;
    dialog.onClose((_, event) => {
        if (content.inert) {
            event.preventDefault();
        } else if (!discarding && draftIsDirty(content)) {
            event.preventDefault();
            confirmDiscard(() => {
                discarding = true;
                dialog.close();
            });
        }
    }, { before: true });
    const beforeUnload = (event: BeforeUnloadEvent) => {
        if (content.inert || draftIsDirty(content)) {
            event.preventDefault();
            event.returnValue = "";
        }
    };
    window.addEventListener("beforeunload", beforeUnload);
    dialog.onClose(() => window.removeEventListener("beforeunload", beforeUnload));
    return content;
}

const draftChecks = new WeakMap<HTMLElement, () => boolean>();

export function setDraftCheck(content: HTMLElement, isDirty: () => boolean) {
    draftChecks.set(content, isDirty);
}

function draftIsDirty(content: HTMLElement) {
    return draftChecks.get(content)?.() === true;
}

export function canLeaveDraft(content: HTMLElement) {
    if (!draftIsDirty(content)) return true;
    notifyWarning(localText("Site.Commercial.SaveBeforeTransition", "Save the draft or continue editing."));
    return false;
}

export function confirmDiscard(discard: () => void) {
    confirmDialog(localText("Site.Commercial.DiscardDraft", "Discard unsaved changes?"), discard);
}

export async function refreshAfterCommand(content: HTMLElement, actions: HTMLElement, id: string,
    refresh: (id: string) => Promise<void>, invalidRequest: string) {
    try {
        await refresh(id);
    } catch (error) {
        // The command was acknowledged. A failed refresh must not re-enable the old revision.
        setDraftCheck(content, () => false);
        for (const control of content.querySelectorAll<HTMLInputElement | HTMLSelectElement | HTMLButtonElement>("input, select, button"))
            control.disabled = true;
        const retry = command(content, () => refresh(id), invalidRequest);
        actions.append(actionButton(localText("Site.Commercial.ReloadDocument", "Reload document"), retry));
        throw error;
    }
}

export function draftDecimal(control: HTMLInputElement) {
    const value = parseExactDecimal(control.value.trim(), 6, "0", "9999999999999.999999");
    // Invalid input stays distinct from a valid decimal and is preserved verbatim.
    return value == null ? [control.value] : value.replace(/(\.\d*?)0+$/, "$1").replace(/\.$/, "");
}

export function actionButton(label: string, run: () => void, primary = false, warehouseAction?: string) {
    const button = el("button", `btn btn-${primary ? "primary" : "outline-secondary"}`, label);
    button.type = "button";
    if (warehouseAction)
        button.dataset.sessionPermission = `Warehouse:${warehouseAction}`;
    button.addEventListener("click", () => {
        if (!button.closest("[inert]") && (!warehouseAction || warehousePermission(warehouseAction))) run();
    });
    return button;
}

export function command(parent: HTMLElement, run: () => Promise<void>, invalidRequest: string) {
    return async () => {
        if (parent.inert) return;
        parent.ariaBusy = "true";
        parent.inert = true;
        try {
            await run();
        } catch (error) {
            // Serenity service requests display their own validation and transport errors.
            if (!(error instanceof Error && "origin" in error && error.origin === "serviceCall"))
                notifyError(invalidRequest);
        } finally {
            parent.ariaBusy = "false";
            parent.inert = false;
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

type LookupState = "empty" | "loading" | "ready" | "failed";

export class SourceLineLookup {
    private generation = 0;
    private snapshot: { parent: string; options: Selection[] } | undefined;
    private retired = false;

    retire() {
        this.retired = true;
        ++this.generation;
        this.snapshot = undefined;
    }

    optionsFor(parent: string) {
        return this.snapshot?.parent === parent ? this.snapshot.options : undefined;
    }

    async load<T extends { Entity?: { Id?: string } }>(parent: string,
        retrieve: (id: string) => PromiseLike<T>, choices: (order: T) => Selection[] | undefined,
        apply: (order: T, options: Selection[]) => void, update: (state: LookupState) => void) {
        if (this.retired) return;
        const generation = ++this.generation;
        this.snapshot = undefined;
        update(parent ? "loading" : "empty");
        if (!parent) return;
        try {
            const order = await retrieve(parent);
            if (generation !== this.generation) return;
            const options = order.Entity?.Id === parent ? choices(order) : undefined;
            if (!options) {
                update("failed");
                return;
            }
            this.snapshot = { parent, options };
            apply(order, options);
            update("ready");
        } catch (error) {
            if (generation !== this.generation) return;
            this.snapshot = undefined;
            update("failed");
            if (!(error instanceof Error && "origin" in error && error.origin === "serviceCall"))
                notifyError(localText("Site.Commercial.SourceUnavailable", "The source order could not be loaded."));
        }
    }
}

export function sourceLookupMessage(state: LookupState) {
    if (state === "loading") return localText("Site.Commercial.LoadingSource", "Loading source order…");
    if (state === "failed") return localText("Site.Commercial.SourceUnavailable", "The source order could not be loaded.");
    return "";
}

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
    ReceiptDate?: string;
}

interface StockOperationResult extends ServiceResponse {
    Id?: string;
    Revision?: string;
    OperationId?: string;
}

type StockAction = "Post" | "Reverse" | "Dispatch" | "Receive" | "ReverseReceipt" | "ReverseDispatch";
type StockNamespace = "PurchaseReceipt" | "SalesDelivery" | "WarehouseTransfer" | "StockAdjustment" | "StockCount" | "CommercialReturn";

interface PendingStockOperation {
    version: 1;
    account: number;
    namespace: StockNamespace;
    action: StockAction;
    request: StockOperationRequest;
}

interface StockOperationOptions {
    document: { Id?: string; Revision?: string };
    namespace: StockNamespace;
    action: StockAction;
    eligible: boolean;
    label: string;
    retryLabel: string;
    reasonLabel: string;
    receiptDateLabel?: string;
    invalidMessage: string;
    content: HTMLElement;
    summary: HTMLElement;
    actions: HTMLElement;
    submit: (request: StockOperationRequest, options: ServiceOptions<StockOperationResult>) => PromiseLike<StockOperationResult>;
    inspect: (request: StockOperationRequest) => PromiseLike<{ Outcome?: string }>;
    refresh: (id: string) => Promise<void>;
}

const positiveInt64 = (value: unknown): value is string =>
    typeof value === "string" && /^[1-9]\d{0,18}$/.test(value) && BigInt(value) <= 9223372036854775807n;
const operationId = (value: unknown): value is string => typeof value === "string" &&
    /^[0-9a-f]{8}(?:-[0-9a-f]{4}){3}-[0-9a-f]{12}$/i.test(value) && value !== "00000000-0000-0000-0000-000000000000";
const reasonWhitespace = /^[\u0009-\u000d\u0020\u0085\u00a0\u1680\u2000-\u200a\u2028\u2029\u202f\u205f\u3000]+|[\u0009-\u000d\u0020\u0085\u00a0\u1680\u2000-\u200a\u2028\u2029\u202f\u205f\u3000]+$/g;
const normalizeReason = (value: string) => value.replace(reasonWhitespace, "");
const validReason = (value: unknown): value is string => typeof value === "string" &&
    value.length > 0 && value.length <= 250 && !/[\u0000-\u001f\u007f-\u009f]/.test(value) && normalizeReason(value) === value;
const isReversal = (action: StockAction) => action.startsWith("Reverse");

function validReceiptDate(value: unknown): value is string {
    if (typeof value !== "string" || !/^\d{4}-\d{2}-\d{2}$/.test(value) || value.startsWith("0000-") || value === "0001-01-01")
        return false;
    const date = new Date(`${value}T00:00:00Z`);
    return !Number.isNaN(date.getTime()) && date.toISOString().slice(0, 10) === value;
}

function parseStoredOperation(stored: string): unknown {
    if (stored.length > 2048) return undefined;
    try {
        return JSON.parse(stored);
    } catch (error) {
        if (!(error instanceof SyntaxError)) throw error;
        return undefined;
    }
}

function validateStoredOperation(value: unknown, id: string, action: StockAction) {
    const request = value as Partial<StockOperationRequest> | undefined;
    if (request?.Id === id && positiveInt64(request.Revision) &&
        operationId(request.OperationId) && (isReversal(action) ? validReason(request.Reason) : request.Reason === undefined) &&
        (request.ReceiptDate === undefined || (action === "Receive" && validReceiptDate(request.ReceiptDate))))
        return { Id: request.Id, Revision: request.Revision, OperationId: request.OperationId,
            Reason: request.Reason, ReceiptDate: request.ReceiptDate };
    return undefined;
}

function readPending(key: string, account: number, namespace: StockNamespace, action: StockAction, id: string, legacy = false) {
    const stored = sessionStorage.getItem(key);
    if (stored == null) return undefined;
    const entry = parseStoredOperation(stored) as Partial<PendingStockOperation> | undefined;
    const request = legacy ? validateStoredOperation(entry, id, action) :
        entry?.version === 1 && entry.account === account && entry.namespace === namespace && entry.action === action
            ? validateStoredOperation(entry.request, id, action) : undefined;
    if (!request) sessionStorage.removeItem(key);
    return request;
}

export function appendStockOperation(options: StockOperationOptions) {
    const { action, namespace, eligible, content, summary, actions, label, retryLabel, reasonLabel, invalidMessage } = options;
    const { Id, Revision } = options.document;
    const account = (Authorization.userDefinition as ScriptUserDefinition)?.UserId;
    const reverse = isReversal(action);
    if (!account || !positiveInt64(Id) || !positiveInt64(Revision) || !warehousePermission(reverse ? "Reverse" : "Post")) return;

    const storageKey = `MyWHMS.StockOperation.v1.${account}.${namespace}.${Id}.${action}`;
    const legacyKey = `MyWHMS.${namespace}.${Id}.${action}`;
    let pending: StockOperationRequest | undefined;
    let legacy: StockOperationRequest | undefined;
    let replacementAuthorized = false;
    try {
        pending = readPending(storageKey, account, namespace, action, Id);
        if (namespace === "PurchaseReceipt" || namespace === "SalesDelivery")
            legacy = readPending(legacyKey, account, namespace, action, Id, true);
    } catch (error) {
        if (!(error instanceof DOMException)) throw error;
        if (eligible) summary.append(el("span", "text-body-secondary",
            localText("Site.Commercial.OperationStorageUnavailable", "The browser cannot preserve the operation for a safe retry.")));
        return;
    }
    if (!eligible && !pending && !legacy) return;

    const reason = input("text", reasonLabel, pending?.Reason ?? "");
    reason.maxLength = 250;
    if (reverse) summary.append(field(reasonLabel, reason));
    reason.addEventListener("input", () => reason.setCustomValidity(""));
    const receiptDate = action === "Receive" && options.receiptDateLabel
        ? input("date", options.receiptDateLabel, pending?.ReceiptDate ?? "") : undefined;
    if (receiptDate) {
        summary.append(field(options.receiptDateLabel, receiptDate));
        receiptDate.addEventListener("input", () => receiptDate.setCustomValidity(""));
    }

    const progress = el("span", "text-body-secondary");
    progress.role = "status";
    const unknown = localText("Site.Commercial.OperationUnknown", "The outcome is unknown. Check the result or retry the same operation.");
    const retireLegacy = (settled: StockOperationRequest) => {
        // A committed or superseded action fences every operation ID at the
        // same input revision. Leave a different legacy revision for inspection.
        if (legacy?.Revision !== settled.Revision) return;
        const stored = readPending(legacyKey, account, namespace, action, Id, true);
        const matches = stored?.Revision === legacy.Revision && stored.OperationId === legacy.OperationId;
        if (matches) sessionStorage.removeItem(legacyKey);
        legacy = matches ? undefined : stored;
        replacementAuthorized = false;
    };
    const reconcile = async (rejection?: { Code?: string; Message?: string }) => {
        const target = pending ?? legacy;
        if (!target) return;
        const { Outcome } = await options.inspect(target);
        if (!pending && Outcome === "Unknown") {
            replacementAuthorized = eligible && target.Revision === Revision;
            update();
            return;
        }
        if (Outcome !== "Committed" && Outcome !== "Conflicted" && !(Outcome === "Unknown" && rejection)) return;

        const inspectLegacy = Outcome === "Conflicted" && pending && legacy?.Revision === target.Revision ? legacy : undefined;
        if (Outcome === "Committed" || (Outcome === "Conflicted" && !pending)) retireLegacy(target);
        if (pending) {
            sessionStorage.removeItem(storageKey);
            pending = undefined;
        }
        update();
        if (inspectLegacy) {
            // A GUID collision can settle the replacement while leaving the earlier tuple eligible.
            const earlier = await options.inspect(inspectLegacy);
            if (earlier.Outcome === "Committed" || earlier.Outcome === "Conflicted") {
                retireLegacy(inspectLegacy);
                update();
            }
        }
        if (Outcome === "Committed") {
            notifyInfo(localText("Site.Commercial.OperationCommitted", "The operation was committed."));
            await options.refresh(Id);
        } else if (Outcome === "Conflicted" || rejection?.Code === "InventoryReplayConflict") {
            notifyWarning(localText("Site.Commercial.OperationConflicted", "Another change superseded the operation."));
            await options.refresh(Id);
        } else {
            notifyError(rejection?.Message ??
                localText("Site.Commercial.OperationRejected", "The operation was rejected. Adjust the request and try again."));
        }
    };

    const invoke = (replace: boolean) => command(content, async () => {
        if (replace ? !replacementAuthorized || !legacy || pending : !pending && legacy) return;
        if (!await guardSessionOperation()) return;
        if (!warehousePermission(reverse ? "Reverse" : "Post")) return;
        const reasonText = normalizeReason(reason.value);
        const newAttempt = pending == null;
        if (!pending && reverse && !validReason(reasonText)) {
            reason.setCustomValidity(invalidMessage);
            reason.reportValidity();
            return;
        }
        if (!pending) {
            if (receiptDate && (receiptDate.validity.badInput || (receiptDate.value && !validReceiptDate(receiptDate.value)))) {
                receiptDate.setCustomValidity(invalidMessage);
                receiptDate.reportValidity();
                return;
            }
            // New identity and fresh authorization, but the same server revision
            // fence. An earlier request can win the race only once.
            const request = { Id, Revision: replace ? legacy.Revision : Revision,
                OperationId: crypto.randomUUID(), Reason: reverse ? reasonText : undefined,
                ReceiptDate: receiptDate?.value || undefined };
            const entry: PendingStockOperation = { version: 1, account, namespace, action, request };
            sessionStorage.setItem(storageKey, JSON.stringify(entry));
            pending = request;
        }
        update();
        let rejection: { Code?: string; Message?: string };
        let result: StockOperationResult;
        try {
            result = await options.submit(pending, {
                onError: (response, info) => {
                    if (info?.status === 400 && response?.Error?.Arguments === "MyWHMS.StockOperationRejected.v1") {
                        rejection = response.Error;
                        return true;
                    }
                }
            });
        } catch (error) {
            if (!rejection) {
                const code = (error as { fetchResponse?: Response })?.fetchResponse?.headers.get("X-MyWHMS-Session-Error");
                if (newAttempt && code && wasRejectedBeforeExecution(code)) {
                    sessionStorage.removeItem(storageKey);
                    pending = undefined;
                    update();
                }
                throw error;
            }
            await reconcile(rejection);
            return;
        }
        // A transport success only settles this particular command when the receipt matches.
        if (result?.Id !== Id || result.OperationId?.toLowerCase() !== pending.OperationId.toLowerCase() ||
            !positiveInt64(result.Revision) || BigInt(result.Revision) !== BigInt(pending.Revision) + 1n)
            return;
        retireLegacy(pending);
        sessionStorage.removeItem(storageKey);
        pending = undefined;
        update();
        await options.refresh(Id);
    }, invalidMessage);
    const permission = reverse ? "Reverse" : "Post";
    const submit = actionButton(label, () => confirmDialog(label + "?", invoke(false)), !reverse, permission);
    const replace = actionButton(localText("Site.Commercial.ReplaceLegacyOperation", "Replace earlier operation"), () =>
        confirmDialog(localText("Site.Commercial.ConfirmLegacyReplacement",
            "The earlier request may still arrive. Submit a replacement for the same document revision?"), invoke(true)), false, permission);
    const inspect = actionButton(localText("Site.Commercial.CheckOperation", "Check outcome"),
        command(content, () => reconcile(), invalidMessage), false, permission);
    const update = () => {
        reason.readOnly = pending != null || (!!legacy && !replacementAuthorized);
        if (receiptDate) receiptDate.readOnly = pending != null;
        submit.textContent = pending ? retryLabel : label;
        submit.hidden = !pending && (!!legacy || !eligible);
        replace.hidden = !legacy || !!pending || !replacementAuthorized;
        inspect.hidden = !pending && !legacy;
        progress.textContent = pending ? unknown : legacy
            ? replacementAuthorized
                ? localText("Site.Commercial.LegacyReplacementAvailable", "The earlier operation is unresolved. You can submit a replacement for this revision.")
                : localText("Site.Commercial.LegacyOperation", "An earlier pending operation has no account binding. Check its recorded outcome.")
            : "";
    };
    actions.append(submit, inspect, replace);
    summary.append(progress);
    update();
}
