import { confirmDialog, notifyError, resolveUrl } from "@serenity-is/corelib";
import { appendAttachmentLink } from "../Attachments/DocumentAttachmentLink";
import { guardSessionNavigation, sessionBoundUrl, sessionWarehouseScopeRefreshed } from "../Common/Authentication/SessionManager";
import { appendDocumentDetailExcel } from "../Reports/WarehouseDocumentExcel";
import {
    actionButton, amount, appendStockOperation, canLeaveDraft, cells, command, confirmDiscard, decimalInput,
    decimalValue, draftDecimal, el, field, input, lineTable, localDate, openDialog, refreshAfterCommand,
    select, setDraftCheck, warehousePermission
} from "../Common/CommercialDocuments/CommercialDialog";
import {
    CommercialReturnDetails, CommercialReturnLineView, CommercialReturnService as service,
    CommercialReturnSourceLineView, CommercialReturnSourceView, ReturnUiTexts as text
} from "../ServerTypes/Returns";

const enum State { Draft = 1, Confirmed, Posted, Cancelled, Reversed }

export function returnKind(value: string) {
    if (value === "PurchaseReturn") return text.PurchaseReturn;
    if (value === "SalesReturn") return text.SalesReturn;
    return "";
}

export function returnStatus(value: number) {
    return ["", text.Draft, text.Confirmed, text.Posted, text.Cancelled, text.Reversed][value] ?? "";
}

export async function openCommercialReturn(id: string | undefined, changed: () => void) {
    const details: CommercialReturnDetails = id ? await service.Retrieve({ Id: id }) : { Lines: [] };
    const content = openDialog(text.Return);
    let retireEditor: (() => void) | undefined;

    const render = (data: CommercialReturnDetails) => {
        content.dataset.sessionWarehouseIds = String(data.WarehouseId ?? "");
        const state = data.State ?? State.Draft;
        const editable = state === State.Draft && warehousePermission(data.Id ? "Update" : "Create");
        const header = el("div", "d-flex align-items-center gap-3");
        if (data.Number) header.append(el("strong", "fs-5", data.Number));
        const badge = el("span", "badge bg-secondary", returnStatus(state));
        badge.dataset.returnStatus = String(state);
        header.append(badge);

        const summary = el("div", "d-flex flex-wrap gap-3");
        const actions = el("div", "d-flex flex-wrap gap-2");
        appendAttachmentLink(actions, "CommercialReturn", data.Id);
        appendDocumentDetailExcel(actions, "CommercialReturn", data.Id);
        if (data.Id && warehousePermission("View") && warehousePermission("Export")) {
            const print = el("a", "btn btn-outline-secondary", text.Print);
            print.href = sessionBoundUrl(resolveUrl("~/Returns/CommercialReturn/Print") + "?" + new URLSearchParams({ id: data.Id }));
            print.addEventListener("click", guardSessionNavigation);
            print.target = "_blank";
            print.rel = "noopener";
            actions.append(print);
        }
        const reload = async (newId: string) => {
            retireEditor?.();
            changed();
            render(await service.Retrieve({ Id: newId }));
        };
        const refresh = (newId: string) => refreshAfterCommand(content, actions, newId, reload, text.InvalidRequest);
        if (editable) {
            const editor = editDraft(content, summary, actions, data, refresh);
            content.replaceChildren(header, summary, editor.element, actions);
            retireEditor = editor.retire;
            editor.start();
        } else {
            retireEditor = undefined;
            setDraftCheck(content, () => false);
            summary.append(field(text.Kind, returnKind(data.Kind)), field(text.Source, data.SourceNumber ?? ""),
                field(text.Warehouse, data.WarehouseName ?? ""), field(text.DocumentDate, data.DocumentDate ?? ""));
            content.replaceChildren(header, summary, showLines(data), actions);
        }

        const transition = (permission: string, label: string, invoke: typeof service.Confirm, ask: boolean) => {
            const run = command(content, async () => {
                if (!canLeaveDraft(content)) return;
                const response = await invoke({ Id: data.Id, Revision: data.Revision });
                await refresh(response.Id);
            }, text.InvalidRequest);
            actions.append(actionButton(label, () => ask ? confirmDialog(label + "?", run) : run(), false, permission));
        };
        if (data.Id && state === State.Draft && warehousePermission("Confirm"))
            transition("Confirm", text.Confirm, service.Confirm, false);
        if (data.Id && (state === State.Draft || state === State.Confirmed) && warehousePermission("Cancel"))
            transition("Cancel", text.Cancel, service.Cancel, true);

        const operations = [
            { action: "Post", eligible: state === State.Confirmed, label: text.Post, retryLabel: text.RetryPost,
                submit: service.Post, inspect: service.InspectPost },
            { action: "Reverse", eligible: state === State.Posted, label: text.Reverse, retryLabel: text.RetryReverse,
                submit: service.Reverse, inspect: service.InspectReverse }
        ] as const;
        for (const { submit, inspect, ...options } of operations) {
            appendStockOperation({ document: data, namespace: "CommercialReturn", content, summary, actions,
                reasonLabel: text.Reason, invalidMessage: text.InvalidRequest, ...options, refresh,
                submit: (request, opt) => submit(request, undefined, opt), inspect: request => inspect(request) });
        }
    };

    render(details);
}

interface DraftLine {
    source: HTMLSelectElement;
    unit: HTMLSelectElement;
    quantity: HTMLInputElement;
}

function editDraft(content: HTMLElement, summary: HTMLElement, actions: HTMLElement, data: CommercialReturnDetails,
    refresh: (id: string) => Promise<void>) {
    let currentKind = data.Kind ?? "";
    let selected: CommercialReturnSourceView | undefined = data.SourceId
        ? { Id: data.SourceId, Number: data.SourceNumber, WarehouseId: data.WarehouseId, WarehouseName: data.WarehouseName } : undefined;
    let retired = false;
    let sourceGeneration = 0;
    let lineGeneration = 0;
    let searchTimer: number | undefined;
    let skip = 0;
    const pageSize = 30;
    const kinds = ["PurchaseReturn", "SalesReturn"].map(kind => ({ value: kind, label: returnKind(kind) }));
    const kind = select(text.Kind, kinds, currentKind, text.Select);
    const findSource = input("search", text.SearchSource, "");
    const source = select(text.Source, [], "", text.Select);
    const warehouse = el("span", "fw-semibold", data.WarehouseName ?? "");
    const date = input("date", text.DocumentDate, data.DocumentDate ?? localDate());

    const sourceStatus = el("span", "form-text");
    sourceStatus.role = "status";
    const sourceTools = el("div", "d-flex flex-wrap gap-2");
    const previous = actionButton(text.PreviousSources, () => void loadSources(skip - pageSize));
    const next = actionButton(text.NextSources, () => void loadSources(skip + pageSize));
    const retrySources = actionButton(text.RetryLookup, () => void loadSources(skip));
    retrySources.ariaLabel = text.SourcesUnavailable + " " + text.RetryLookup;
    sourceTools.append(previous, next, retrySources);
    if (data.Id) {
        summary.append(field(text.Kind, returnKind(currentKind)), field(text.Source, data.SourceNumber ?? ""));
    } else {
        const sourceField = field(text.Source, source);
        sourceField.append(sourceStatus, sourceTools);
        summary.append(field(text.Kind, kind), field(text.SearchSource, findSource), sourceField);
    }
    summary.append(field(text.Warehouse, warehouse), field(text.DocumentDate, date));

    const lines = new Set<DraftLine>();
    const table = lineTable([text.SourceLine, text.Unit, text.Quantity, ""]);
    const lineStatus = el("div", "form-text");
    lineStatus.role = "status";
    const retryLines = actionButton(text.RetryLookup, () => void loadLines(data.Lines));
    retryLines.ariaLabel = text.LinesUnavailable + " " + text.RetryLookup;
    const element = el("section");
    element.append(lineStatus, retryLines, table.wrapper);
    let sourceOptions: CommercialReturnSourceView[] = [];
    let lineOptions = new Map<string, CommercialReturnSourceLineView>();
    const readLines = () => JSON.stringify([...lines].map(row => [row.source.value, row.unit.value, draftDecimal(row.quantity)]));
    const originalDate = date.value;
    const originalKind = currentKind;
    const originalSource = selected?.Id;
    let originalLines = "[]";
    let ready = false;
    const isCurrent = () => !retired && content.isConnected;

    const setEnabled = (value: boolean) => {
        ready = value;
        add.disabled = save.disabled = !ready;
        table.wrapper.inert = !ready;
    };

    function addLine(initial?: CommercialReturnLineView) {
        const choices = [...lineOptions.values()].map(line => {
            const capacity = amount(line.RemainingBaseQuantity, line.BaseUnitName);
            return { value: line.Id, label: `${line.ProductName} · ${capacity} (#${line.Id})` };
        });
        const picker = select(text.SourceLine, choices, initial?.SourceLineId ?? "", text.Select);
        const unit = select(text.Unit, [], "", text.Select);
        const quantity = decimalInput(text.Quantity, initial?.Quantity);
        const updateUnit = (prior: string) => {
            const option = lineOptions.get(picker.value);
            const units = option ? [new Option(option.UnitName, String(option.UnitMeasureId))] : [];
            if (option && option.BaseUnitMeasureId !== option.UnitMeasureId)
                units.push(new Option(option.BaseUnitName, String(option.BaseUnitMeasureId)));
            unit.replaceChildren(new Option(text.Select, ""), ...units);
            unit.disabled = !option;
            unit.value = units.some(item => item.value === prior) ? prior : units[0]?.value ?? "";
        };
        updateUnit(String(initial?.UnitMeasureId ?? ""));
        picker.addEventListener("change", () => {
            if (picker.value !== initial?.SourceLineId) updateUnit("");
            else updateUnit(String(initial?.UnitMeasureId ?? ""));
        });
        const row = table.body.insertRow();
        const controls = { source: picker, unit, quantity };
        lines.add(controls);
        cells(row, picker, unit, quantity, actionButton(text.RemoveLine, () => {
            lines.delete(controls);
            row.remove();
        }));
    }

    function populateSources() {
        const options = [...sourceOptions];
        if (selected && !options.some(item => item.Id === selected.Id)) options.unshift(selected);
        source.replaceChildren(new Option(text.Select, ""), ...options.map(item =>
            new Option(`${item.Number} · ${item.WarehouseName}`, item.Id)));
        source.value = selected?.Id ?? "";
        source.disabled = !options.length;
    }

    async function loadSources(offset: number) {
        const generation = ++sourceGeneration;
        skip = offset;
        sourceOptions = [];
        populateSources();
        findSource.disabled = !currentKind;
        previous.hidden = next.hidden = retrySources.hidden = true;
        sourceStatus.textContent = "";
        if (!currentKind) return;
        sourceStatus.textContent = text.LoadingSources;
        try {
            const result = await service.SourceList({ Kind: currentKind, Skip: offset, Take: pageSize,
                ContainsText: findSource.value.trim() || undefined }, undefined, { blockUI: false, errorMode: "none" });
            if (!isCurrent() || generation !== sourceGeneration) return;
            sourceOptions = result.Entities ?? [];
            populateSources();
            previous.hidden = !offset;
            next.hidden = offset + pageSize >= (result.TotalCount ?? 0);
            sourceStatus.textContent = sourceOptions.length ? "" : text.NoSources;
        } catch {
            if (!isCurrent() || generation !== sourceGeneration) return;
            sourceStatus.textContent = text.SourcesUnavailable;
            retrySources.hidden = false;
        }
    }

    function refreshSources() {
        window.clearTimeout(searchTimer);
        previous.disabled = next.disabled = false;
        void loadSources(0);
    }

    async function loadLines(saved?: CommercialReturnLineView[]) {
        const generation = ++lineGeneration;
        const sourceId = selected?.Id;
        setEnabled(false);
        retryLines.hidden = true;
        lineStatus.textContent = "";
        if (!sourceId) return;
        lineStatus.textContent = text.LoadingLines;
        try {
            const result = await service.SourceLines({ Kind: currentKind, SourceId: sourceId, ReturnId: data.Id },
                undefined, { blockUI: false, errorMode: "none" });
            if (!isCurrent() || generation !== lineGeneration) return;
            lineOptions = new Map((result.Entities ?? []).map(line => [line.Id, line]));
            lineStatus.textContent = lineOptions.size ? "" : text.NoLines;
            if (!lineOptions.size) return;
            lines.clear();
            table.body.replaceChildren();
            if (saved?.length) saved.forEach(addLine);
            else addLine();
            originalLines = readLines();
            setEnabled(true);
        } catch {
            if (!isCurrent() || generation !== lineGeneration) return;
            lineStatus.textContent = text.LinesUnavailable;
            retryLines.hidden = false;
        }
    }

    function replaceSource(replace: () => void) {
        const apply = () => {
            replace();
            warehouse.textContent = selected?.WarehouseName ?? "";
            content.dataset.sessionWarehouseIds = String(selected?.WarehouseId ?? "");
            lines.clear();
            table.body.replaceChildren();
            lineOptions.clear();
            originalLines = readLines();
            void loadLines();
        };
        if (readLines() !== originalLines) confirmDiscard(apply);
        else apply();
    }

    kind.addEventListener("change", () => {
        const proposed = kind.value;
        kind.value = currentKind;
        replaceSource(() => {
            window.clearTimeout(searchTimer);
            currentKind = kind.value = proposed;
            findSource.value = "";
            selected = undefined;
            void loadSources(0);
        });
    });
    source.addEventListener("change", () => {
        const proposed = sourceOptions.find(item => item.Id === source.value);
        source.value = selected?.Id ?? "";
        if (proposed?.Id === selected?.Id) return;
        replaceSource(() => {
            selected = proposed;
            populateSources();
        });
    });
    findSource.addEventListener("input", () => {
        window.clearTimeout(searchTimer);
        ++sourceGeneration;
        source.disabled = previous.disabled = next.disabled = true;
        searchTimer = window.setTimeout(() => {
            previous.disabled = next.disabled = false;
            void loadSources(0);
        }, 250);
    });

    const add = actionButton(text.AddLine, () => addLine());
    const save = actionButton(text.SaveDraft, command(content, async () => {
        if (!ready || !selected?.Id || !currentKind || !date.value || !lines.size ||
            [...lines].some(row => !lineOptions.has(row.source.value) || !row.unit.value)) {
            notifyError(text.InvalidRequest);
            return;
        }
        if (new Set([...lines].map(row => row.source.value)).size !== lines.size) {
            notifyError(text.DuplicateLine);
            return;
        }
        const entries = [];
        for (const row of lines) {
            const quantity = decimalValue(row.quantity, true, text.InvalidRequest);
            if (quantity == null) return;
            entries.push({ SourceLineId: row.source.value, UnitMeasureId: Number(row.unit.value), Quantity: quantity });
        }
        const submit = data.Id ? service.Update : service.Create;
        const result = await submit({ Id: data.Id, Revision: data.Revision, Kind: currentKind, SourceId: selected.Id,
            DocumentDate: date.value, Lines: entries });
        await refresh(result.Id);
    }, text.InvalidRequest), true, data.Id ? "Update" : "Create");
    actions.append(add, save);
    setDraftCheck(content, () => currentKind !== originalKind || selected?.Id !== originalSource || date.value !== originalDate ||
        readLines() !== originalLines);

    return {
        element,
        start: () => {
            if (!data.Id) {
                content.addEventListener(sessionWarehouseScopeRefreshed, refreshSources);
                void loadSources(0);
            }
            void loadLines(data.Lines);
        },
        retire: () => {
            retired = true;
            window.clearTimeout(searchTimer);
            content.removeEventListener(sessionWarehouseScopeRefreshed, refreshSources);
        }
    };
}

function showLines(data: CommercialReturnDetails) {
    const lines = data.Lines ?? [];
    const showBase = lines.some(line => line.BaseQuantity != null);
    const showValue = lines.some(line => line.ValueDelta != null);
    const table = lineTable([
        text.SourceLine, text.Product, text.Quantity, ...(showBase ? [text.BaseQuantity] : []),
        ...(showValue ? [text.PostedValue] : [])
    ]);
    for (const line of lines) {
        cells(table.body.insertRow(), line.SourceLineId, line.ProductName, amount(line.Quantity, line.UnitName),
            ...(showBase ? [amount(line.BaseQuantity)] : []), ...(showValue ? [amount(line.ValueDelta, data.Currency)] : []));
    }
    return table.wrapper;
}
