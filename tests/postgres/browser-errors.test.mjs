import assert from "node:assert/strict";
import { EventEmitter } from "node:events";
import test from "node:test";
import { observeBrowserErrors } from "../masterdata/Browser/browser-errors.mjs";

for (const scope of [false, true]) {
    test(`Playwright error, assertion and page events on main and popup, scope=${scope}`, () => {
        const context = new EventEmitter(), main = new EventEmitter(), popup = new EventEmitter();
        const receipt = { pageErrors: [], consoleErrors: [], consoleWarnings: [] };
        const redact = s => s.replaceAll("secret", "[redacted]");
        const route = "/Services/MasterData/Warehouse/Update";
        const message = type => ({ type: () => type, text: () => type + " secret",
            location: () => ({ url: "http://127.0.0.1:1234" + route + "?token=secret" }) });
        let check = "before";
        observeBrowserErrors(context, receipt, redact, scope ? {
            actor: "ordinary", check: () => check, page: () => main, origin: "http://127.0.0.1:1234"
        } : undefined);
        for (const page of [main, popup]) {
            context.emit("page", page);
            check = page === main ? "save" : "export";
            for (const type of ["error", "assert", "warning", "log"]) page.emit("console", message(type));
            page.emit("pageerror", new Error("page secret"));
        }
        assert.equal(receipt.pageErrors.length, 2);
        assert.equal(receipt.consoleWarnings.length, 2);
        assert.equal(receipt.consoleErrors.length, 4);
        assert.ok(!JSON.stringify(receipt).includes("secret"));
        const text = value => typeof value === "string" ? value : value.text;
        assert.deepEqual(receipt.consoleErrors.map(text), ["error [redacted]", "assert [redacted]", "error [redacted]", "assert [redacted]"]);
        if (scope) {
            assert.deepEqual(receipt.consoleErrors.map(e => e.actorPage), [true, true, false, false]);
            assert.deepEqual(receipt.consoleErrors.map(e => e.check), ["save", "save", "export", "export"]);
            assert.deepEqual(receipt.consoleErrors.map(e => e.type), ["error", "assert", "error", "assert"]);
            assert.ok(receipt.consoleErrors.every(e => e.resourcePath === route && e.actor === "ordinary"));
        } else {
            assert.equal(receipt.consoleErrors[1].type, "assert");
            assert.equal(receipt.consoleErrors[3].type, "assert");
        }
    });
}
