import { addServiceErrorRecovery, Authorization, Config, getCookie, getScriptDataHash, handleScriptDataError, notifyError, notifyInfo,
    resolveUrl, scriptDataHooks, setScriptData, Toolbar, tryGetWidget } from "@serenity-is/corelib";
import type { ScriptUserDefinition } from "../../ServerTypes/ScriptUserDefinition";
import { openSessionDialog, sessionText } from "./SessionDialog";
import { accountLock, isSessionLock, statusIsFresh, validAcknowledgement } from "./SessionState";
import type { Acknowledgement, SessionLock, SessionState } from "./SessionState";

const accountHeader = "X-MyWHMS-Account";
const channelName = "MyWHMS.Session";
const userDataKey = "RemoteData.UserData";
export const sessionWarehouseScopeRefreshed = "whms-session-warehouse-scope-refreshed";
let navigationAllowed = () => true;
let operationAllowed = () => Promise.resolve(true);

const readActions = new Set(["list", "retrieve", "options", "lookup", "getoperationstatus", "operationstatus",
    "inspectoperation", "inspect", "inspectpost", "inspectreverse", "inspectdispatch", "inspectreceive",
    "inspectreversereceipt", "inspectreversedispatch",
    "sourcelist", "sourcelines", "owners", "dashboard", "summary", "export", "listexcel", "download", "print"]);
const documentServices = new Set(["purchasing/purchaseorder", "purchasing/purchasereceipt", "sales/salesorder",
    "sales/salesdelivery", "transfers/warehousetransfer", "adjustments/stockadjustment", "stockcounts/stockcount",
    "returns/commercialreturn"]);
const stockActions = new Set(["post", "reverse", "dispatch", "receive", "reversereceipt", "reversedispatch"]);
const documentActions = new Set(["create", "update", "confirm", "cancel", "close"]);

interface SessionStatus {
    UserId: string | null;
    IssuedUtc: string | null;
    ExpiresUtc: string | null;
    AccountInactive: boolean;
    UserData?: ScriptUserDefinition;
    Warehouses?: { Id: number; Name: string }[];
    DeniedServiceActions?: string[];
}

export function announceSessionChange() {
    if (typeof BroadcastChannel === "undefined")
        return;
    const channel = new BroadcastChannel(channelName);
    channel.postMessage("changed");
    channel.close();
}

export function sessionBoundUrl(value: string | URL) {
    const url = new URL(value, document.baseURI);
    const account = readMeta("whms-account");
    if (account && url.origin === location.origin)
        url.searchParams.set("whmsAccount", account);
    return url.href;
}

export function guardSessionNavigation(event?: Event) {
    const allowed = navigationAllowed();
    if (!allowed)
        event?.preventDefault();
    return allowed;
}

export function guardSessionOperation() {
    return operationAllowed();
}

export function initializeSessionManager() {
    const account = readMeta("whms-account");
    if (!account) {
        if (new URL(location.href).pathname.replace(/\/$/, "").toLowerCase() === appPath("~/Account/Login").toLowerCase())
            announceSessionChange();
        return;
    }

    const username = readMeta("username");
    const pagePermission = readMeta("whms-page-permission");
    const servicePath = appPath("~/Services/").toLowerCase();
    const dynamicPath = appPath("~/DynamicData/").toLowerCase();
    const loginUrl = resolveUrl("~/Account/Login");
    const statusUrl = resolveUrl("~/Account/SessionStatus");
    const channel = typeof BroadcastChannel !== "undefined" ? new BroadcastChannel(channelName) : undefined;
    const originalFetch = window.fetch.bind(window);
    let state: SessionState = "ready";
    let checkedAt = performance.now();
    let issuedAt = Date.parse(readMeta("whms-ticket-issued"));
    let expiresAt = Date.parse(readMeta("whms-ticket-expires"));
    let checking: Promise<boolean> | undefined;
    let dialog: ReturnType<typeof openSessionDialog> | undefined;
    let sessionGeneration = 0;
    let noticeGeneration = 0;
    let needsVerification = false;
    let signingIn = false;
    let isolated = false;
    let deniedActions = new Set<string>();
    const fresh = () => statusIsFresh(performance.now() - checkedAt, expiresAt, Date.now());

    function lock(reason: SessionLock, operationBlocked = false) {
        isolated ||= reason !== "NotLoggedIn";
        state = reason;
        if (!dialog?.open)
            dialog = openSessionDialog(username, reason, isolated, reauthenticate, () => verify(true));
        dialog.update(reason, operationBlocked, isolated);
    }

    function failure(code: string, status: number, reason?: string): Response {
        return new Response(JSON.stringify({ Error: { Code: code, Message: sessionText(code), Arguments: reason } }), {
            status, headers: { "Content-Type": "application/json", "X-MyWHMS-Session-Error": code }
        });
    }

    async function status(refreshToken: boolean, refreshPermissions = false): Promise<SessionStatus> {
        const hasWarehouseContext = refreshPermissions &&
            !!document.querySelector("[data-session-warehouse], [data-session-warehouse-ids]");
        const query = refreshPermissions ? "?refreshToken=true&refreshAuthorization=true" +
            (hasWarehouseContext ? "&refreshWarehouseScope=true" : "") :
            refreshToken ? "?refreshToken=true" : "";
        const response = await originalFetch(statusUrl + query, {
            headers: { Accept: "application/json", [accountHeader]: account }, cache: "no-store", redirect: "error",
            signal: AbortSignal.timeout(10_000)
        });
        if (!response.ok || !response.headers.get("Content-Type")?.includes("json"))
            throw new Error("Session status is unavailable.");
        const result: SessionStatus = await response.json();
        if (!("UserId" in result) || typeof result.AccountInactive !== "boolean")
            throw new Error("Invalid session status.");
        return result;
    }

    function refreshAuthorization(result: SessionStatus) {
        const user = result.UserData;
        if (!user)
            throw new Error("Authorization context is unavailable.");
        if (String(user.UserId) !== account) {
            lock("AccountChanged");
            return false;
        }
        setScriptData(userDataKey, user);
        deniedActions = new Set((result.DeniedServiceActions ?? []).map(path => appPath("~/" + path).toLowerCase()));
        for (const node of document.querySelectorAll(".s-Toolbar"))
            tryGetWidget(node, Toolbar)?.updateInterface();
        for (const button of document.querySelectorAll<HTMLButtonElement>("[data-session-permission]"))
            button.setAttribute("aria-disabled", String(!Authorization.hasPermission(button.dataset.sessionPermission)));
        if (pagePermission && pagePermission !== "?" && !Authorization.hasPermission(pagePermission)) {
            lock("AccessRevoked");
            return false;
        }
        if (result.Warehouses) {
            const allowed = new Set(result.Warehouses.map(warehouse => String(warehouse.Id)));
            const selections = document.querySelectorAll<HTMLSelectElement>("select[data-session-warehouse]");
            const documents = document.querySelectorAll<HTMLElement>("[data-session-warehouse-ids]");
            if ([...selections].some(select => select.dataset.sessionWarehouse !== "inactive" &&
                select.value && !allowed.has(select.value)) ||
                [...documents].some(document => document.dataset.sessionWarehouseIds.split(",")
                    .some(id => id && !allowed.has(id)))) {
                lock("WarehouseScopeDenied");
                return false;
            }
            for (const select of selections) {
                const selected = select.value;
                const placeholder = select.querySelector<HTMLOptionElement>('option[value=""]');
                select.replaceChildren(...(placeholder ? [placeholder] : []), ...result.Warehouses.map(warehouse =>
                    new Option(warehouse.Name, String(warehouse.Id))));
                select.value = selected;
            }
        }
        return true;
    }

    function accept(result: SessionStatus) {
        const issueTime = Date.parse(result.IssuedUtc ?? "");
        if (!Object.is(issuedAt, issueTime))
            sessionGeneration++;
        checkedAt = performance.now();
        issuedAt = issueTime;
        expiresAt = Date.parse(result.ExpiresUtc ?? "");
        state = "ready";
        isolated = false;
        dialog?.close();
        if (result.Warehouses) {
            for (const element of document.querySelectorAll("[data-session-warehouse-ids]"))
                element.dispatchEvent(new Event(sessionWarehouseScopeRefreshed));
        }
    }

    function verifyNotifiedChange() {
        if (!needsVerification || checking || signingIn)
            return;
        needsVerification = false;
        void verify(true);
    }

    function verify(forceRefresh = false): Promise<boolean> {
        if (checking)
            return checking;
        if (signingIn)
            return Promise.resolve(false);
        const previous = state;
        const generation = noticeGeneration;
        state = "checking";
        checking = (async () => {
            try {
                const result = await status(false);
                if (generation !== noticeGeneration)
                    return false;
                const failure = accountLock(account, result.UserId, result.AccountInactive || previous === "AccountInactive");
                if (failure) {
                    lock(failure);
                    return false;
                }
                if (forceRefresh || previous !== "ready" ||
                    (Number.isFinite(issuedAt) && issuedAt !== Date.parse(result.IssuedUtc ?? ""))) {
                    state = "refreshing";
                    const refreshed = await status(true, true);
                    if (generation !== noticeGeneration)
                        return false;
                    const refreshFailure = accountLock(account, refreshed.UserId, refreshed.AccountInactive);
                    if (refreshFailure) {
                        lock(refreshFailure);
                        return false;
                    }
                    if (!refreshAuthorization(refreshed))
                        return false;
                    accept(refreshed);
                } else {
                    accept(result);
                }
                return true;
            } catch {
                // Keep any privacy lock in place when the server is unreachable.
                state = dialog?.open ? previous : "unavailable";
                return false;
            } finally {
                checking = undefined;
                verifyNotifiedChange();
            }
        })();
        return checking;
    }

    async function reauthenticate(password: string) {
        while (checking)
            await checking;
        const previous = state;
        signingIn = true;
        state = "reauthenticating";
        try {
            await status(true);
            const token = getCookie("CSRF-TOKEN");
            if (!token)
                return "AntiforgeryRejected";
            const response = await originalFetch(loginUrl, {
                method: "POST", redirect: "error", cache: "no-store",
                signal: AbortSignal.timeout(15_000),
                headers: { "Content-Type": "application/json", Accept: "application/json",
                    "X-CSRF-TOKEN": token, [accountHeader]: account },
                body: JSON.stringify({ Username: username, Password: password })
            });
            if (response.status === 429)
                return "TooManyAttempts";
            if (!response.headers.get("Content-Type")?.includes("json"))
                return response.status === 400 ? "AntiforgeryRejected" : "ConnectionUnavailable";
            const payload = await response.json();
            if (payload.Error?.Code === "InactivatedAccount") {
                lock("AccountInactive");
                return;
            }
            if (!response.ok || payload.Error)
                return payload.Error?.Code === "AuthenticationError" ? "InvalidCredentials" :
                    payload.Error?.Code === "AccountChanged" ? "AccountChanged" : "ConnectionUnavailable";
            state = "refreshing";
            const generation = noticeGeneration;
            const result = await status(true, true);
            if (generation !== noticeGeneration)
                return;
            const failure = accountLock(account, result.UserId, result.AccountInactive);
            if (failure) {
                lock(failure);
                return;
            }
            if (refreshAuthorization(result)) {
                accept(result);
                notifyInfo(sessionText("Restored"));
            }
            channel?.postMessage("changed");
        } catch {
            return "ConnectionUnavailable";
        } finally {
            if (state === "reauthenticating" || state === "refreshing")
                state = previous;
            signingIn = false;
            verifyNotifiedChange();
        }
    }

    function applySessionError(code: string, operationBlocked: boolean) {
        if (code === "NotLoggedIn" || code === "AccountChanged" || code === "AccountInactive") {
            // The response may belong to an earlier request whose cookie was replaced meanwhile.
            lock(code, operationBlocked);
        }
    }

    const priorNotLoggedIn = Config.notLoggedInHandler;
    Config.notLoggedInHandler = (options, response) => {
        if (!options?.url || !isProtected(options.url, servicePath))
            return priorNotLoggedIn?.(options, response) ?? false;
        if (state === "ready")
            lock("NotLoggedIn");
        return true;
    };
    addServiceErrorRecovery((error, options) => {
        if (!isProtected(options?.url, servicePath))
            return undefined;
        if (error.Code === "AccountChanged" || error.Code === "AccountInactive" || error.Code === "SessionBlocked")
            return Promise.resolve(false);
        // Stock dialogs already show an unresolved outcome with a durable operation ID.
        const action = new URL(options.url, document.baseURI).pathname.toLowerCase().split("/").at(-1);
        if (error.Code === "OperationOutcomeUnknown" && error.Arguments === "ConnectionLost" &&
            options.request?.OperationId && stockActions.has(action))
            return Promise.resolve(false);
        if (error.Code === "AccessDenied" || error.Code === "AntiforgeryRejected")
            void verify(true);
        return undefined;
    });

    window.fetch = async (input, init) => {
        const url = input instanceof Request ? input.url : String(input);
        const service = isProtected(url, servicePath);
        const dynamic = isProtected(url, dynamicPath);
        if (!service && !dynamic)
            return originalFetch(input, init);
        const method = (init?.method ?? (input instanceof Request ? input.method : "GET")).toUpperCase();
        const path = new URL(url, document.baseURI).pathname.toLowerCase();
        const action = path.split("/").at(-1) ?? "";
        const mutation = service && !["GET", "HEAD", "OPTIONS"].includes(method) && !readActions.has(action);
        const headers = new Headers(init?.headers ?? (input instanceof Request ? input.headers : undefined));
        const originalToken = headers.has("X-CSRF-TOKEN") ? getCookie("CSRF-TOKEN") : undefined;
        if (state !== "ready" || (mutation && !fresh())) {
            const valid = checking && !signingIn ? await checking :
                state === "ready" || state === "checking" || state === "unavailable" ? await verify() : false;
            if (!valid) {
                if (isSessionLock(state))
                    lock(state, mutation);
                if (dynamic)
                    throw canceledLookup();
                return state === "unavailable" ? failure("ConnectionUnavailable", 503) : failure("SessionBlocked", 409);
            }
        }
        if (mutation && deniedActions.has(path))
            return failure("ActionAccessRevoked", 403);
        const generation = sessionGeneration;
        headers.set(accountHeader, account);
        if (originalToken && headers.get("X-CSRF-TOKEN") === originalToken) {
            // A status check may have renewed Serenity's request token while the call was queued.
            const token = getCookie("CSRF-TOKEN");
            if (token)
                headers.set("X-CSRF-TOKEN", token);
        }
        try {
            const response = await originalFetch(input, { ...init, headers, cache: "no-store" });
            const sessionError = response.headers.get("X-MyWHMS-Session-Error");
            if (generation !== sessionGeneration && dynamic)
                throw canceledLookup();
            if (sessionError && isSessionLock(sessionError) && generation !== sessionGeneration) {
                return failure("SessionBlocked", 409);
            }
            if (sessionError)
                applySessionError(sessionError, mutation);
            else if (response.status === 401 || (response.redirected && response.url &&
                new URL(response.url).pathname.toLowerCase().replace(/\/$/, "") === appPath("~/Account/Login").toLowerCase())) {
                void verify();
                if (dynamic)
                    throw canceledLookup();
                return failure(mutation ? "OperationOutcomeUnknown" : "ConnectionUnavailable", 502);
            }
            if (dynamic && sessionError)
                throw canceledLookup();
            if (response.status === 503 && service && mutation && action === "upload" &&
                response.headers.get("Retry-After")) {
                const error = await response.clone().json().catch(() => undefined);
                if (error?.Error?.Code === "AttachmentValidationBusy")
                    return response;
            }
            if (service && (response.status >= 500 ||
                (response.headers.get("Content-Type")?.includes("text/html") && !response.ok)))
                return failure(mutation ? "OperationOutcomeUnknown" : "ConnectionUnavailable", 502);
            if (mutation && response.ok) {
                const contentType = response.headers.get("Content-Type") ?? "";
                const acknowledgement = contentType.includes("json") ? await response.clone().json().catch(() => undefined) : undefined;
                const serviceKey = path.slice(servicePath.length, path.lastIndexOf("/"));
                let expected: Acknowledgement = action === "create" ? "create" : "service";
                if (documentServices.has(serviceKey)) {
                    if (stockActions.has(action))
                        expected = "operation";
                    else if (documentActions.has(action))
                        expected = "document";
                }
                if (!validAcknowledgement(expected, acknowledgement))
                    return failure("OperationOutcomeUnknown", 502);
            }
            if (service && response.ok && response.headers.get("Content-Type")?.includes("text/html"))
                return failure("UnexpectedResponse", 502);
            return response;
        } catch (error) {
            if (error?.name === "AbortError" && !mutation)
                throw error;
            if (dynamic) {
                notifyError(sessionText("ConnectionUnavailable"));
                throw canceledLookup();
            }
            return mutation ? failure("OperationOutcomeUnknown", 503, "ConnectionLost") :
                failure("ConnectionUnavailable", 503);
        }
    };

    // Legacy synchronous lookup consumers cannot await preflight. Bind the actual request
    // to this account and keep Serenity's cache and Lookup conversion.
    scriptDataHooks.fetchScriptData = <T>(name: string, sync?: boolean, dynJs?: boolean) => {
        if (!sync || dynJs)
            return undefined;
        if (isSessionLock(state)) {
            lock(state);
            throw canceledLookup();
        }
        const xhr = new XMLHttpRequest();
        const url = resolveUrl("~/DynamicData/") + name + "?v=" + (getScriptDataHash(name) ?? Date.now());
        xhr.open("GET", url, false);
        xhr.setRequestHeader(accountHeader, account);
        xhr.setRequestHeader("Accept", "application/json");
        xhr.send();
        const error = xhr.getResponseHeader("X-MyWHMS-Session-Error");
        if (error) {
            applySessionError(error, false);
            throw canceledLookup();
        }
        if (xhr.status !== 200)
            handleScriptDataError(name, xhr.status, xhr.statusText);
        return JSON.parse(xhr.responseText) as T;
    };

    if (channel)
        channel.onmessage = event => {
            if (event.data !== "changed")
                return;
            noticeGeneration++;
            needsVerification = true;
            verifyNotifiedChange();
        };
    operationAllowed = async () => {
        if (state === "ready" && fresh())
            return true;
        if (isSessionLock(state)) {
            lock(state, true);
            return false;
        }
        const valid = await verify();
        if (!valid && isSessionLock(state))
            lock(state, true);
        if (state === "unavailable")
            notifyError(sessionText("ConnectionUnavailable"));
        return valid;
    };
    navigationAllowed = () => {
        if (isSessionLock(state)) {
            lock(state);
            return false;
        }
        if (state === "ready" && fresh())
            return true;
        void verify().then(valid => {
            if (valid)
                notifyInfo(sessionText("DownloadReady"));
            else if (state === "unavailable")
                notifyError(sessionText("ConnectionUnavailable"));
        });
        return false;
    };
    document.addEventListener("visibilitychange", () => {
        if (document.visibilityState === "visible")
            void verify();
    });
    window.addEventListener("pagehide", event => {
        if (event.persisted)
            document.documentElement.classList.add("whms-session-suspended");
    });
    window.addEventListener("pageshow", event => {
        if (event.persisted)
            void verify(true).then(valid => {
                if (!valid && !dialog?.open)
                    lock("PageUnverified");
                document.documentElement.classList.remove("whms-session-suspended");
            });
    });
}

function readMeta(name: string) {
    return document.querySelector<HTMLMetaElement>(`meta[name="${name}"]`)?.content ?? "";
}

function appPath(path: string) {
    return new URL(resolveUrl(path), document.baseURI).pathname;
}

function isProtected(input: string | undefined, prefix: string) {
    if (!input)
        return false;
    const url = new URL(input, document.baseURI);
    return url.origin === location.origin && url.pathname.toLowerCase().startsWith(prefix);
}

function canceledLookup() {
    return Object.assign(new Error("Session check stopped the lookup."), {
        name: "AbortError", origin: "serviceCall", kind: "abort"
    });
}
