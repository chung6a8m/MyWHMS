import assert from "node:assert/strict";
import { confirmMessage, observeMessageDialogs } from "./message-dialog.mjs";
import { mkdir, writeFile } from "node:fs/promises";
import { join } from "node:path";
import { pathToFileURL } from "node:url";

let input = "";
for await (const chunk of process.stdin) input += chunk;
const { address, password, fixture } = JSON.parse(input);
const base = new URL(address);
assert.equal(base.hostname, "127.0.0.1");
assert.equal(base.protocol, "http:");
assert.match(password, /^[a-f0-9]{32}$/);

const { chromium } = await import(pathToFileURL(process.env.MYWHMS_BROWSER_PLAYWRIGHT));
const directory = join(process.env.MYWHMS_BROWSER_REPORT, "todo");
const evidence = { status: "failed", viewport: { width: 1440, height: 900 }, checks: [], consoleErrors: [], pageErrors: [] };
await mkdir(directory, { recursive: true });
const browser = await chromium.launch({ channel: "chrome", headless: true });
evidence.chrome = browser.version();
const context = await browser.newContext({ viewport: evidence.viewport });
const page = await context.newPage();
page.setDefaultTimeout(10000);
await observeMessageDialogs(page);
page.on("console", message => { if (message.type() === "error") evidence.consoleErrors.push(message.text()); });
page.on("pageerror", error => evidence.pageErrors.push(error.message));

const path = "Todo/PersonalTodo";
const name = "Công việc kho buổi sáng";
const list = page.locator("#PersonalTodoList");

try {
    await culture("vi-VN");
    await page.goto(new URL("Account/Login", base).href);
    await page.locator('input[name="Username"]').fill("masterdataviewer");
    await page.locator('input[name="Password"]').fill(password);
    await Promise.all([page.waitForURL(url => url.pathname === "/"), page.locator('#LoginPanel button[type="submit"]').click()]);
    await page.goto(new URL(path, base).href);
    await page.getByRole("heading", { name: "Danh sách việc cá nhân", exact: true }).waitFor();
    await page.locator("#PersonalTodoAdd").click();
    await editor().locator("#PersonalTodoName").fill(name);
    await editor().locator("#PersonalTodoDescription").fill("Ghi chú riêng");
    await editor().locator("#PersonalTodoAddItem").click();
    await editor().locator("#PersonalTodoAddItem").click();
    const names = editor().locator("[data-todo-item-name]");
    const completed = editor().locator("[data-todo-item-completed]");
    await names.nth(0).fill("Kiểm tra chứng từ");
    await names.nth(1).fill("Đếm kiện hàng");
    await completed.nth(1).check();
    const created = await command("Create", () => editor().locator("#PersonalTodoSave").click());
    const tile = list.locator(`[data-todo-id="${created.Id}"]`);
    await tile.getByText(name).waitFor();
    assert.equal(await list.getByText(fixture.AdminName).count(), 0);
    const exportLists = page.getByRole("button", { name: "Xuất danh sách việc", exact: true });
    await verifyDownload(exportLists, "Personal-Checklists.xlsx");
    await tile.click();
    await names.nth(1).waitFor();
    assert.equal(await names.nth(0).inputValue(), "Kiểm tra chứng từ");
    assert.equal(await names.nth(1).inputValue(), "Đếm kiện hàng");
    assert.equal(await completed.nth(1).isChecked(), true);
    await page.screenshot({ path: join(directory, "todo-edit-vi.png"), animations: "disabled" });
    pass("05C browser Vietnamese checklist creates and reopens ordered items without Warehouse permissions or other users' data");

    await completed.nth(0).check();
    const updated = await command("Update", () => editor().locator("#PersonalTodoSave").click());
    assert.equal(updated.Id, created.Id);
    assert.equal(updated.Revision, "2");
    await editor().waitFor({ state: "hidden" });
    await culture("en-US");
    await page.reload();
    await page.getByRole("heading", { name: "My checklists", exact: true }).waitFor();
    await tile.click();
    await completed.nth(1).waitFor();
    assert.equal(await completed.nth(0).isChecked(), true);
    assert.equal(await completed.nth(1).isChecked(), true);
    assert.equal(await editor().locator("#PersonalTodoSave").textContent(), "Save");
    await verifyDownload(editor().getByRole("button", { name: "Export saved items", exact: true }), "Checklist-Items.xlsx");
    assert.equal(await names.nth(1).inputValue(), "Đếm kiện hàng");
    pass("06A browser downloads localized Todo list and saved checklist workbooks from their normal entry points");
    await command("Delete", async () => {
        await editor().locator("#PersonalTodoDelete").click();
        await confirmMessage(page);
    });
    await tile.waitFor({ state: "detached" });
    assert.equal(await list.getByText(fixture.AdminName).count(), 0);
    pass("05C browser English checklist reloads saved completion and confirms owner-only removal");

    const accountPage = await page.goto(new URL("Account/ChangePassword", base).href);
    assert.equal(accountPage.status(), 200);
    const passwordFields = page.locator('input[type="password"]');
    await passwordFields.first().waitFor();
    assert.ok(await passwordFields.count() >= 2);
    const signedOut = await page.request.get(new URL("Account/Signout", base).href, { maxRedirects: 0 });
    assert.equal(signedOut.status(), 302);
    await page.goto(new URL("Account/Login", base).href);
    const cookies = await context.cookies(base.href);
    assert.ok(!cookies.some(cookie => cookie.name === ".AspNetAuth"));
    const csrf = cookies.find(cookie => cookie.name === "CSRF-TOKEN");
    const denied = await page.request.post(new URL(`Services/${path}/List`, base).href, {
        headers: { "X-CSRF-TOKEN": decodeURIComponent(csrf.value) }, data: {}
    });
    assert.equal((await denied.json()).Error?.Code, "NotLoggedIn");
    const deniedExport = await page.request.post(new URL(`Services/${path}/Export`, base).href, {
        headers: { "X-CSRF-TOKEN": decodeURIComponent(csrf.value) }, data: {}
    });
    assert.equal((await deniedExport.json()).Error?.Code, "NotLoggedIn");
    pass("05C browser reuses the native password page and Signout removes private Todo access");

    assert.deepEqual(evidence.consoleErrors, []);
    assert.deepEqual(evidence.pageErrors, []);
    evidence.status = "passed";
} catch (error) {
    evidence.error = error.stack;
    await page.screenshot({ path: join(directory, "failure.png"), animations: "disabled" }).catch(() => {});
    throw error;
} finally {
    await writeFile(join(directory, "browser.json"), JSON.stringify(evidence, null, 2));
    await browser.close();
}

function editor() { return page.locator(".modal.show").last(); }

async function verifyDownload(button, filename) {
    const [download] = await Promise.all([page.waitForEvent("download"), button.click()]);
    assert.equal(download.suggestedFilename(), filename);
    assert.equal(await download.failure(), null);
    await download.saveAs(join(directory, filename));
}

async function command(action, click) {
    const waiting = page.waitForResponse(reply => reply.url().endsWith(`/Services/${path}/${action}`));
    await click();
    const response = await waiting;
    const body = await response.json();
    assert.equal(response.status(), 200);
    assert.equal(body.Error ?? null, null);
    return body;
}

async function culture(language) {
    await context.addCookies([{ name: "LanguagePreference", value: language, url: base.href }]);
}

function pass(name) {
    evidence.checks.push({ name });
    console.log(`PASS ${name}`);
}
