export type SessionLock = "NotLoggedIn" | "AccountInactive" | "AccountChanged" | "AccessRevoked" | "WarehouseScopeDenied";
export type SessionState = "ready" | "checking" | "unavailable" | "reauthenticating" | "refreshing" | SessionLock;

const locks = new Set<string>(["NotLoggedIn", "AccountInactive", "AccountChanged", "AccessRevoked", "WarehouseScopeDenied"]);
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
