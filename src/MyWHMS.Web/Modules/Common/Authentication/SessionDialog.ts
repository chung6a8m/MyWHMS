import { localText, resolveUrl } from "@serenity-is/corelib";
import type { SessionLock } from "./SessionState";

export function sessionText(key: string) {
    return localText("Site.Session." + key);
}

export function openSessionDialog(username: string, initialReason: SessionLock, isolated: boolean,
    authenticate: (password: string) => Promise<string | undefined>, verify: () => Promise<boolean>) {
    const previousFocus = document.activeElement instanceof HTMLElement ? document.activeElement : null;
    const modal = document.createElement("dialog");
    modal.className = "whms-session-dialog rounded border shadow p-4";
    modal.setAttribute("aria-labelledby", "WhmsSessionTitle");
    modal.setAttribute("aria-describedby", "WhmsSessionDetail");
    const form = document.createElement("form");
    form.className = "d-grid gap-3";
    const title = document.createElement("h2");
    title.id = "WhmsSessionTitle";
    title.className = "h5 mb-0";
    const detail = document.createElement("p");
    detail.id = "WhmsSessionDetail";
    detail.className = "mb-0";

    const account = document.createElement("input");
    account.readOnly = true;
    account.autocomplete = "username";
    account.value = username;
    account.className = "form-control";
    const password = document.createElement("input");
    password.type = "password";
    password.autocomplete = "current-password";
    password.required = true;
    password.className = "form-control";
    function field(key: string, input: HTMLInputElement) {
        const label = document.createElement("label");
        label.className = "form-label mb-0";
        label.append(sessionText(key), input);
        return label;
    }
    const accountField = field("Account", account);
    const passwordField = field("Password", password);
    const message = document.createElement("div");
    message.className = "text-danger";
    message.setAttribute("role", "status");
    const actions = document.createElement("div");
    actions.className = "d-flex flex-wrap gap-2 justify-content-end align-items-center";
    const later = document.createElement("button");
    later.type = "button";
    later.className = "btn btn-secondary";
    later.textContent = sessionText("Later");
    const leave = document.createElement("a");
    leave.className = "btn btn-secondary";
    leave.href = resolveUrl("~/");
    leave.textContent = sessionText("Leave");
    const retry = document.createElement("button");
    retry.type = "button";
    retry.className = "btn btn-primary";
    retry.textContent = sessionText("VerifySession");
    const submit = document.createElement("button");
    submit.type = "submit";
    submit.className = "btn btn-primary";
    actions.append(later, leave, retry, submit);
    form.append(title, detail, accountField, passwordField, message, actions);
    modal.append(form);
    let reason = initialReason;
    let busy = false;
    const canSignIn = () => reason === "NotLoggedIn" || reason === "AccountChanged";
    const render = () => {
        modal.classList.toggle("whms-session-isolated", isolated);
        title.textContent = sessionText(reason === "NotLoggedIn" ? "Expired" : reason);
        detail.textContent = sessionText(reason === "NotLoggedIn" ? "DataPreserved" :
            reason === "AccountChanged" ? "ReturnToAccount" : "AccessLocked");
        accountField.hidden = !canSignIn();
        passwordField.hidden = !canSignIn();
        submit.hidden = !canSignIn();
        password.disabled = !canSignIn() || busy;
        later.hidden = isolated;
        leave.hidden = !isolated;
        retry.hidden = reason !== "PageUnverified";
        retry.disabled = busy;
        submit.disabled = busy;
        later.disabled = busy;
        submit.textContent = sessionText(busy ? "SigningIn" : "ReAuthenticate");
        form.setAttribute("aria-busy", String(busy));
    };
    later.onclick = () => modal.close();
    retry.onclick = async () => {
        busy = true;
        render();
        try {
            if (!await verify() && modal.open && reason === "PageUnverified")
                message.textContent = sessionText("ConnectionUnavailable");
        } finally {
            busy = false;
            if (modal.open)
                render();
        }
    };
    modal.addEventListener("cancel", event => {
        if (busy || isolated)
            event.preventDefault();
    });
    modal.addEventListener("close", () => {
        password.value = "";
        modal.remove();
        if (previousFocus?.isConnected)
            previousFocus.focus({ preventScroll: true });
    });
    form.onsubmit = async event => {
        event.preventDefault();
        if (!canSignIn() || busy)
            return;
        busy = true;
        const submittedPassword = password.value;
        password.value = "";
        message.textContent = "";
        render();
        try {
            const error = await authenticate(submittedPassword);
            if (modal.open)
                message.textContent = error ? sessionText(error) : "";
        } finally {
            busy = false;
            if (modal.open) {
                render();
                if (canSignIn())
                    password.focus();
            }
        }
    };
    render();
    document.body.append(modal);
    modal.showModal();
    (canSignIn() ? password : leave).focus();
    return {
        get open() { return modal.open; },
        close() { modal.close(); },
        update(value: SessionLock, operationBlocked: boolean, privacy: boolean) {
            if (reason !== value || isolated !== privacy) {
                reason = value;
                isolated = privacy;
                render();
            }
            if (operationBlocked && !busy)
                message.textContent = sessionText("OperationNotExecuted");
        }
    };
}
