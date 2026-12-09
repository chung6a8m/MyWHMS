import { confirmDialog, Dialog, localText, postToService, resolveServiceUrl } from "@serenity-is/corelib";
import { guardSessionNavigation, sessionBoundUrl } from "../Common/Authentication/SessionManager";
import { actionButton, command, el, field, input, openDialog, setDraftCheck } from "../Common/CommercialDocuments/CommercialDialog";
import { formatExactDecimal } from "../Common/DecimalInput/ExactDecimal";
import { PersonalTodoDetails, PersonalTodoItemData, PersonalTodoService as service, PersonalTodoSummary } from "../ServerTypes/Todo";

interface EditorOptions {
    maxName: number;
    maxDescription: number;
    maxItems: number;
}

const pageSize = 50;
const text = (key: string) => localText("Site.PersonalTodo." + key);

export default function personalTodoPage(options: EditorOptions) {
    const root = document.querySelector<HTMLElement>("#PersonalTodo");
    if (!root) return;
    const add = root.querySelector<HTMLButtonElement>("#PersonalTodoAdd");
    const reload = root.querySelector<HTMLButtonElement>("#PersonalTodoReload");
    const list = root.querySelector<HTMLElement>("#PersonalTodoList");
    const status = root.querySelector<HTMLElement>("#PersonalTodoStatus");
    const paging = root.querySelector<HTMLElement>("#PersonalTodoPaging");
    const previous = root.querySelector<HTMLButtonElement>("#PersonalTodoPrevious");
    const next = root.querySelector<HTMLButtonElement>("#PersonalTodoNext");
    let offset = 0;
    let loading = false;
    let opening = false;

    async function load(skip: number) {
        if (loading) return;
        loading = true;
        previous.disabled = next.disabled = true;
        reload.hidden = true;
        status.textContent = text("Loading");
        list.setAttribute("aria-busy", "true");
        try {
            let result = await service.List({ Skip: skip, Take: pageSize },
                undefined, { blockUI: false, errorMode: "none" });
            if (skip && skip >= result.TotalCount) {
                skip = result.TotalCount ? Math.floor((result.TotalCount - 1) / pageSize) * pageSize : 0;
                result = await service.List({ Skip: skip, Take: pageSize },
                    undefined, { blockUI: false, errorMode: "none" });
            }
            offset = skip;
            list.replaceChildren(...result.Entities.map(todo => tile(todo, () => open(todo.Id))));
            status.textContent = result.Entities.length ? "" : text("Empty");
            previous.disabled = !offset;
            next.disabled = offset + pageSize >= result.TotalCount;
            paging.hidden = previous.disabled && next.disabled;
        } catch {
            list.replaceChildren();
            paging.hidden = true;
            status.textContent = text("LoadFailed");
            reload.hidden = false;
        } finally {
            list.removeAttribute("aria-busy");
            loading = false;
        }
    }

    async function edit(id?: string) {
        if (opening) return;
        opening = true;
        try {
            const todo: PersonalTodoDetails = id ? await service.Retrieve({ Id: id }) : { Items: [] };
            editTodo(todo, options, () => { void load(id ? offset : 0); });
        } finally {
            opening = false;
        }
    }

    const open = (id?: string) => {
        void edit(id).catch(error => {
            if (error?.origin !== "serviceCall") console.error(error);
            void load(offset);
        });
    };
    add.addEventListener("click", () => open());
    root.querySelector<HTMLButtonElement>("#PersonalTodoExport").addEventListener("click", () => exportTodos());
    reload.addEventListener("click", () => void load(offset));
    previous.addEventListener("click", () => void load(Math.max(0, offset - pageSize)));
    next.addEventListener("click", () => void load(offset + pageSize));
    void load(0);
}

function exportTodos(id?: string) {
    if (guardSessionNavigation())
        postToService({ url: sessionBoundUrl(resolveServiceUrl(service.baseUrl + "/Export")), request: { Id: id }, target: "_blank" });
}

function tile(todo: PersonalTodoSummary, edit: () => void) {
    const button = el("button", "list-group-item list-group-item-action text-start");
    button.type = "button";
    button.dataset.todoId = todo.Id;
    const row = el("span", "d-flex flex-wrap align-items-baseline justify-content-between gap-2");
    const name = el("strong", "text-break", todo.Name);
    const progress = el("span", "small text-body-secondary", text("Progress")
        .replace("{0}", formatExactDecimal(String(todo.CompletedCount)))
        .replace("{1}", formatExactDecimal(String(todo.ItemCount))));
    row.append(name, progress);
    button.append(row);
    if (todo.Description) button.append(el("span", "d-block text-body-secondary text-break text-truncate", todo.Description));
    button.addEventListener("click", edit);
    return button;
}

function description(label: string, value: string | undefined, cap: number) {
    const control = el("textarea", "form-control");
    control.rows = 2;
    control.value = value ?? "";
    control.maxLength = cap;
    control.ariaLabel = label;
    return control;
}

function editTodo(todo: PersonalTodoDetails, limits: EditorOptions, changed: () => void) {
    const content = openDialog(text(todo.Id ? "Edit" : "Add"));
    const dialog = Dialog.getInstance(content);
    const name = input("text", text("Name"), todo.Name ?? "");
    name.id = "PersonalTodoName";
    name.maxLength = limits.maxName;
    name.required = true;
    const notes = description(text("Description"), todo.Description, limits.maxDescription);
    notes.id = "PersonalTodoDescription";
    const itemList = el("ul", "list-unstyled d-flex flex-column gap-2 mb-0");
    const lines = new Set<{ name: HTMLInputElement; notes: HTMLTextAreaElement; complete: HTMLInputElement }>();
    const addItem = actionButton(text("AddItem"), () => appendItem(undefined, true));
    addItem.id = "PersonalTodoAddItem";
    const appendItem = (initial?: PersonalTodoItemData, focus = false) => {
        if (lines.size >= limits.maxItems) return;
        const item = el("li", "border rounded p-2");
        const top = el("div", "d-flex flex-wrap gap-2 justify-content-between align-items-end mb-2");
        const itemName = input("text", text("ItemName"), initial?.Name ?? "");
        itemName.maxLength = limits.maxName;
        itemName.required = true;
        itemName.dataset.todoItemName = "";
        const itemNotes = description(text("ItemDescription"), initial?.Description, limits.maxDescription);
        itemNotes.dataset.todoItemDescription = "";
        const complete = el("input", "form-check-input m-0");
        complete.type = "checkbox";
        complete.checked = initial?.Completed ?? false;
        complete.dataset.todoItemCompleted = "";
        const flag = el("label", "d-flex align-items-center gap-1 py-2");
        flag.append(complete, el("span", "", text("Completed")));
        const line = { name: itemName, notes: itemNotes, complete };
        lines.add(line);
        const remove = actionButton(text("RemoveItem"), () => {
            lines.delete(line);
            item.remove();
            addItem.disabled = false;
            addItem.focus();
        });
        const nameField = field(text("ItemName"), itemName);
        nameField.classList.add("flex-grow-1");
        top.append(nameField, flag, remove);
        item.append(top, field(text("ItemDescription"), itemNotes));
        itemList.append(item);
        addItem.disabled = lines.size >= limits.maxItems;
        if (focus) itemName.focus();
    };
    todo.Items.forEach(item => appendItem(item));
    const section = el("section", "d-flex flex-column align-items-start gap-2");
    section.setAttribute("aria-labelledby", "PersonalTodoItemsTitle");
    const title = el("h2", "h6 mb-0", text("Items"));
    title.id = "PersonalTodoItemsTitle";
    itemList.classList.add("w-100");
    section.append(title, itemList, addItem);
    const draft = () => ({
        Name: name.value, Description: notes.value,
        Items: Array.from(lines, item => ({ Name: item.name.value, Description: item.notes.value, Completed: item.complete.checked }))
    });
    const original = JSON.stringify(draft());
    setDraftCheck(content, () => original !== JSON.stringify(draft()));

    const finishAfter = (run: () => PromiseLike<unknown>) => async () => {
        let succeeded = false;
        const execute = command(content, async () => {
            await run();
            setDraftCheck(content, () => false);
            succeeded = true;
        }, text("Invalid"));
        await execute();
        if (succeeded) {
            dialog.close();
            changed();
        }
    };
    const upsert = todo.Id ? service.Update : service.Create;
    const persist = finishAfter(() => upsert({ Id: todo.Id, Revision: todo.Revision, ...draft() }));
    const save = actionButton(text("Save"), () => {
        for (const control of [name, ...Array.from(lines, item => item.name)]) {
            control.setCustomValidity(control.value.trim() ? "" : text("Invalid"));
            if (!control.reportValidity()) return;
        }
        void persist();
    }, true);
    save.id = "PersonalTodoSave";
    const actions = el("div", "d-flex flex-wrap gap-2");
    actions.append(save);
    if (todo.Id) {
        actions.append(actionButton(text("ExportItems"), () => exportTodos(todo.Id)));
        const remove = finishAfter(() => service.Delete({ Id: todo.Id, Revision: todo.Revision }));
        const button = actionButton(text("Delete"), () => confirmDialog(text("ConfirmDelete"), remove));
        button.id = "PersonalTodoDelete";
        button.className = "btn btn-outline-danger";
        actions.append(button);
    }
    content.append(field(text("Name"), name), field(text("Description"), notes), section, actions);
    name.focus();
}
