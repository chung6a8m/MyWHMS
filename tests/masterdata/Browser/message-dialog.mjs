export async function observeMessageDialogs(page) {
    await page.addInitScript(() => {
        document.addEventListener("shown.bs.modal", event => {
            if (event.target.matches(".modal.s-MessageDialog"))
                event.target.dataset.messageDialogReady = "true";
        });
    });
}

export async function clickMessageButton(page, dialogClass, buttonSelector, { waitForClose = true } = {}) {
    const dialog = page.locator(`.modal.${dialogClass}`);
    // Bootstrap ignores hide requests while the dialog is still opening.
    const ready = dialog.and(page.locator('[data-message-dialog-ready="true"]:visible')).last();
    await ready.locator(`.modal-footer ${buttonSelector}`).first().click();
    if (waitForClose) await dialog.last().waitFor({ state: "hidden" });
}

export function confirmMessage(page, options) {
    return clickMessageButton(page, "s-ConfirmDialog", ".btn-primary", options);
}

export function dismissAlert(page) {
    return clickMessageButton(page, "s-AlertDialog", ".btn-danger");
}
