// Install before newPage. Playwright reports a failed console.assert as
// "assert", independently of "error" and the pageerror event.
export function observeBrowserErrors(context, receipt, redact, scope) {
    context.on("page", page => {
        page.on("pageerror", error => {
            const text = redact(error.message);
            receipt.pageErrors.push(scope ? { actor: scope.actor, check: scope.check(), text } : text);
        });
        page.on("console", message => {
            const type = message.type();
            if (type === "warning") {
                const text = redact(message.text());
                receipt.consoleWarnings.push(scope ? { actor: scope.actor, text } : text);
            }
            if (type === "error" || type === "assert") {
                const text = redact(message.text());
                if (!scope) {
                    receipt.consoleErrors.push(type === "error" ? text : { type, text });
                    return;
                }
                const event = { actor: scope.actor, check: scope.check(), text, type, actorPage: page === scope.page() };
                receipt.consoleErrors.push(event);
                // Only store the redacted same-origin path. Never retain query, fragment or credentials.
                const url = URL.parse(message.location().url);
                event.resourcePath = url?.origin === scope.origin ? redact(url.pathname) : null;
            }
        });
    });
}
