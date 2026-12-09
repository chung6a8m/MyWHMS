import assert from "node:assert/strict";
import { mkdir, writeFile } from "node:fs/promises";
import { join } from "node:path";
import { createInterface } from "node:readline";
import { pathToFileURL } from "node:url";
import { commercialSession } from "./commercial-session.mjs";

const pipe = createInterface({ input: process.stdin, crlfDelay: Infinity })[Symbol.asyncIterator]();
const { address, password, viewerPassword } = JSON.parse((await pipe.next()).value);
const root = new URL(address);
assert.equal(root.hostname, "127.0.0.1");
assert.equal(root.protocol, "http:");
const report = process.env.MYWHMS_SESSION_BROWSER_REPORT;
const { chromium } = await import(pathToFileURL(process.env.MYWHMS_SESSION_PLAYWRIGHT));
await mkdir(report, { recursive: true });
const receipt = { status: "failed", viewport: { width: 1440, height: 900 }, checks: [], errors: [] };
const browser = await chromium.launch({ channel: "chrome", headless: true });
receipt.chrome = browser.version();
const context = await browser.newContext({ viewport: receipt.viewport, locale: "vi-VN" });
const first = await context.newPage();
const second = await context.newPage();
const nativeCreate = "/Services/MasterData/UnitMeasure/Create";
const names = ["Session browser draft A", "Session browser draft B"];
const requests = { saves: 0, checks: 0, logins: 0 };
const modal = page => page.locator("dialog.whms-session-dialog[open]");
const nameField = page => page.locator('input[name="Name"]:visible');
const save = page => page.locator(".save-and-close-button:visible").click();
for (const page of [first, second]) {
    page.setDefaultTimeout(12_000);
    page.on("pageerror", error => receipt.errors.push(error.name));
    page.on("request", request => {
        const path = new URL(request.url()).pathname;
        if (path === nativeCreate) requests.saves++;
        if (path === "/Account/SessionStatus") requests.checks++;
        if (path === "/Account/Login" && request.method() === "POST") requests.logins++;
    });
}

try {
    await login(first, "admin", password);
    for (const [index, page] of [first, second].entries()) {
        await page.goto(new URL("MasterData/UnitMeasure", root).href);
        await page.locator(".add-button:visible").click();
        await nameField(page).fill(names[index]);
        await page.evaluate(() => { window.sessionFixtureIdentity = 1; });
    }
    await first.screenshot({ path: join(report, "01-unsaved-before.png") });
    requests.logins = 0;
    assert.equal(await control("unit-count"), "0");
    await expire(first);
    await save(first);
    await modal(first).getByRole("heading", { name: "Phiên đăng nhập đã hết hạn" }).waitFor();
    assert.equal(requests.saves, 0, "expired preflight dispatched a mutation");
    assert.equal(await control("unit-count"), "0");
    await first.screenshot({ path: join(report, "02-re-authentication.png") });
    pass("SES-02 expired preflight preserves draft and SQL remains unchanged");
    await reauthenticate(first, "incorrect");
    await modal(first).getByText("Mật khẩu không đúng.").waitFor();
    assert.equal(await nameField(first).inputValue(), names[0]);
    await first.screenshot({ path: join(report, "03-invalid-password.png") });
    await modal(first).getByRole("button", { name: "Để sau" }).click();
    await modal(first).waitFor({ state: "hidden" });
    assert.equal(await nameField(first).inputValue(), names[0]);
    await save(first);
    await modal(first).waitFor();
    assert.equal(requests.saves, 0, "known expired session dispatched a mutation");
    pass("SES-07 wrong password and cancellation preserve the draft");

    // A second page may have learned about expiry on becoming visible, but a
    // burst through the real fetch path must never create additional dialogs.
    const failures = await second.evaluate(async () => await Promise.all([
        fetch("/DynamicData/RemoteData.UserData"),
        fetch("/Services/MasterData/UnitMeasure/List", {
            method: "POST", headers: { "Content-Type": "application/json" }, body: "{}"
        }),
        fetch("/Services/MasterData/UnitMeasure/Retrieve", {
            method: "POST", headers: { "Content-Type": "application/json" }, body: '{"EntityId":1}'
        })
    ].map(async call => {
        try { return (await call).status; }
        catch (error) { return error.name; }
    })));
    await modal(second).waitFor();
    assert.equal(await modal(second).count(), 1);
    assert(failures.every(value => value === "AbortError" || value === 401 || value === 409));
    assert.equal(requests.logins, 1);
    pass("SES-05 concurrent reads in the second tab converge on one dialog", { failures });
    await reauthenticate(first, password);
    await modal(first).waitFor({ state: "hidden" });
    await modal(second).waitFor({ state: "hidden" });
    assert.equal(requests.saves, 0, "reauthentication replayed a mutation");
    for (const [index, page] of [first, second].entries()) {
        assert.equal(await nameField(page).inputValue(), names[index]);
        assert.equal(await page.evaluate(() => window.sessionFixtureIdentity), 1);
    }
    await first.screenshot({ path: join(report, "04-unsaved-after.png") });
    await save(first);
    await nameField(first).waitFor({ state: "hidden" });
    assert.equal(requests.saves, 1);
    assert.equal(await control("unit-count"), "1");
    pass("SES-11 same-account recovery updates both tabs without reload or replay");
    await commercialSession({ page: first, context, root, report, control, expire, password, reauthenticate, modal, pass });

    const beforeScopeDenial = await control("inventory-snapshot");
    await expire(first);
    assert.equal(await triggerExpiry(first, "/Services/Sales/SalesDelivery/List"), 401);
    await modal(first).waitFor();
    assert.equal(await control("revoke-warehouse"), "revoked");
    await reauthenticate(first, password);
    await modal(first).getByRole("heading", { name: "Bạn không còn quyền truy cập kho được yêu cầu." }).waitFor();
    assert.equal(await control("inventory-snapshot"), beforeScopeDenial);
    await first.screenshot({ path: join(report, "09-warehouse-scope-revoked.png") });

    const viewer = await context.newPage();
    viewer.setDefaultTimeout(12_000);
    await viewer.goto(new URL("Account/Signout", root).href);
    await modal(second).getByRole("heading", { name: "Phiên đăng nhập đã hết hạn" }).waitFor();
    assert.equal(await nameField(second).inputValue(), names[1]);
    await login(viewer, "sessionviewer", viewerPassword);
    await modal(second).getByRole("heading", { name: "Trình duyệt đang đăng nhập bằng tài khoản khác." }).waitFor();
    assert.equal(await modal(second).getByRole("button", { name: "Để sau" }).count(), 0);
    assert.equal(await second.evaluate(() => getComputedStyle(document.querySelector("dialog"), "::backdrop").backgroundColor),
        await second.evaluate(() => getComputedStyle(document.querySelector("dialog")).backgroundColor));
    const oldAccount = await second.locator('meta[name="whms-account"]').getAttribute("content");
    const newCsrf = (await context.cookies(root.href)).find(cookie => cookie.name === "CSRF-TOKEN");
    const staleWrite = await second.request.post(new URL(nativeCreate, root).href, {
        headers: { "X-CSRF-TOKEN": decodeURIComponent(newCsrf.value), "X-MyWHMS-Account": oldAccount },
        data: { Entity: { Name: names[1] } }
    });
    assert.equal(staleWrite.status(), 409);
    assert.equal((await staleWrite.json()).Error.Code, "AccountChanged");
    assert.equal(await control("unit-count"), "1");
    await second.screenshot({ path: join(report, "05-account-changed.png") });
    pass("SES-08 a different account locks old tabs and their data");

    await viewer.goto(new URL("MasterData/UnitMeasure", root).href);
    await viewer.locator(".slick-header-column").first().waitFor();
    await expire(viewer);
    assert.equal(await triggerExpiry(viewer, "/Services/MasterData/UnitMeasure/List"), 401);
    await modal(viewer).waitFor();
    assert.equal(await control("revoke-permission"), "revoked");
    await reauthenticate(viewer, viewerPassword);
    await modal(viewer).getByRole("heading", { name: "Bạn không còn quyền xem màn hình này." }).waitFor();
    await viewer.screenshot({ path: join(report, "10-permission-revoked.png") });
    const csrf = (await context.cookies(root.href)).find(cookie => cookie.name === "CSRF-TOKEN");
    const directDenial = await viewer.request.post(new URL("Services/MasterData/UnitMeasure/List", root).href, {
        headers: { "X-CSRF-TOKEN": decodeURIComponent(csrf.value) }, data: {}
    });
    assert.equal((await directDenial.json()).Error.Code, "AccessDenied");
    assert.equal(await control("deactivate-viewer"), "deactivated");
    const inactive = await viewer.request.post(new URL("Services/MasterData/UnitMeasure/List", root).href, {
        headers: { "X-CSRF-TOKEN": decodeURIComponent(csrf.value) }, data: {}
    });
    assert.equal(inactive.status(), 401);
    assert.equal(inactive.headers()["x-mywhms-session-error"], "AccountInactive");
    assert.equal(await control("unit-count"), "1");
    pass("SES-09 native functional and scope revocation and account deactivation stop access");
    assert.deepEqual(receipt.errors, []);
    receipt.status = "passed";
} catch (error) {
    const message = error.message.split("\n")[0].replaceAll(password, "[credential]").replaceAll(viewerPassword, "[credential]");
    receipt.failure = { name: error.name, message };
    console.error(error.name + ": " + message);
    process.exitCode = 1;
} finally {
    receipt.requests = requests;
    await writeFile(join(report, "session-chrome.json"), JSON.stringify(receipt, null, 2));
    await browser.close();
    process.stdin.destroy();
}

async function login(page, username, secret) {
    await page.goto(new URL("Account/Login", root).href);
    await page.locator('input[name="Username"]').fill(username);
    await page.locator('input[name="Password"]').fill(secret);
    await Promise.all([
        page.waitForURL(url => url.pathname === "/"),
        page.locator('#LoginPanel button[type="submit"]').click()
    ]);
}

async function reauthenticate(page, secret) {
    await modal(page).locator('input[type="password"]').fill(secret);
    await modal(page).getByRole("button", { name: "Đăng nhập lại" }).click();
}

function pass(name, observations) {
    receipt.checks.push({ name, ...observations });
}

async function control(command) {
    process.stdout.write(command + "\n");
    const result = await pipe.next();
    assert(!result.done, "Fixture control was closed unexpectedly.");
    return result.value;
}

async function expire(page) {
    const now = Date.parse(await control("advance"));
    assert(Number.isFinite(now));
    await page.clock.setFixedTime(now);
}

function triggerExpiry(page, path) {
    return page.evaluate(async url => (await fetch(url, {
        method: "POST", headers: { "Content-Type": "application/json" }, body: "{}"
    })).status, path);
}
