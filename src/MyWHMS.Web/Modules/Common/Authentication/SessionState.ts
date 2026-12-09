export type SessionLock = "NotLoggedIn" | "AccountInactive" | "AccountChanged" | "AccessRevoked" | "WarehouseScopeDenied" | "PageUnverified";
export type SessionState = "ready" | "checking" | "unavailable" | "reauthenticating" | "refreshing" | SessionLock;

const locks = new Set<string>(["NotLoggedIn", "AccountInactive", "AccountChanged", "AccessRevoked", "WarehouseScopeDenied", "PageUnverified"]);
const rejectedBeforeExecution = new Set(["NotLoggedIn", "AccountInactive", "AccountChanged", "AntiforgeryRejected",
    "SessionBlocked", "ActionAccessRevoked"]);
const maxStatusAgeMs = 60_000;

export function isSessionLock(value: string): value is SessionLock {
    return locks.has(value);
}

export function accountLock(expected: string, observed: string | null, inactive: boolean): SessionLock | undefined {
    if (observed === expected)
        return undefined;
    if (observed)
        return "AccountChanged";
    return inactive ? "AccountInactive" : "NotLoggedIn";
}

export function statusIsFresh(ageMs: number, expiresAt: number, now: number): boolean {
    return ageMs < maxStatusAgeMs && (!Number.isFinite(expiresAt) || now < expiresAt);
}

export function wasRejectedBeforeExecution(code: string): boolean {
    return rejectedBeforeExecution.has(code);
}

export function validAcknowledgement(action: string, value: unknown): boolean {
    if (value == null || typeof value !== "object" || Array.isArray(value))
        return false;
    if (action === "create" && !("Error" in value && value.Error != null))
        return ("Id" in value && value.Id != null) || ("EntityId" in value && value.EntityId != null);
    return true;
}
