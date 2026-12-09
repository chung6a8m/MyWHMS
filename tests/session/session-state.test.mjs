import assert from "node:assert/strict";
import test from "node:test";
import { accountLock, isSessionLock, statusIsFresh, validAcknowledgement, wasRejectedBeforeExecution } from "../../src/MyWHMS.Web/Modules/Common/Authentication/SessionState.ts";

test("continuation requires the stable account returned by the server", () => {
    assert.equal(accountLock("1", "1", false), undefined);
    assert.equal(accountLock("1", "2", false), "AccountChanged");
    assert.equal(accountLock("1", "", false), "NotLoggedIn");
    assert.equal(accountLock("1", null, true), "AccountInactive");
});

test("an authorization denial and unavailable transport are separate from expiration", () => {
    assert(isSessionLock("AccessRevoked"));
    assert(isSessionLock("WarehouseScopeDenied"));
    for (const code of ["AccessDenied", "ConnectionUnavailable", "AntiforgeryRejected", "OperationOutcomeUnknown"])
        assert.equal(isSessionLock(code), false);
});

test("preflight uses snapshot age and the known expiry", () => {
    assert(statusIsFresh(59_999, 120_000, 119_999));
    assert.equal(statusIsFresh(60_000, 120_000, 119_999), false);
    assert.equal(statusIsFresh(1, 120_000, 120_000), false);
    assert(statusIsFresh(1, Number.NaN, 120_000));
});

test("create accepts native and commercial acknowledgements but requires an identifier", () => {
    assert(validAcknowledgement("create", { EntityId: 2 }));
    assert(validAcknowledgement("create", { Id: "2" }));
    assert(validAcknowledgement("create", { Error: { Code: "ValidationError" } }));
    assert.equal(validAcknowledgement("create", {}), false);
    for (const value of [undefined, null, [], "truncated JSON"])
        assert.equal(validAcknowledgement("service", value), false);
    assert(validAcknowledgement("service", {}));
    assert.equal(validAcknowledgement("document", { Id: "1" }), false);
    assert(validAcknowledgement("document", { Id: "1", Revision: "2" }));
    assert.equal(validAcknowledgement("operation", { Id: "1", Revision: "2" }), false);
    assert(validAcknowledgement("operation", { Id: "1", Revision: "2", OperationId: "fixture" }));
});

test("a first definitive rejection differs from an ambiguous result", () => {
    assert(wasRejectedBeforeExecution("NotLoggedIn"));
    assert(wasRejectedBeforeExecution("AntiforgeryRejected"));
    assert.equal(wasRejectedBeforeExecution("OperationOutcomeUnknown"), false);
});
