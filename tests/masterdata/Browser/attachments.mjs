import assert from "node:assert/strict";
import { confirmMessage, observeMessageDialogs } from "./message-dialog.mjs";
import { mkdir, readFile, writeFile } from "node:fs/promises";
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
const directory = join(process.env.MYWHMS_BROWSER_REPORT, "attachments");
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

const path = "Attachments/WarehouseAttachment";
const fileName = "bằng chứng 05C.png";
const bytes = Buffer.from(fixture.Image, "base64");
const owner = new URL(path, base);
owner.searchParams.set("OwnerKind", fixture.OwnerKind);
owner.searchParams.set("OwnerId", fixture.OwnerId);

try {
    await culture("vi-VN");
    await page.goto(new URL("Account/Login", base).href);
    await page.locator('input[name="Username"]').fill("masterdataviewer");
    await page.locator('input[name="Password"]').fill(password);
    await Promise.all([page.waitForURL(url => url.pathname === "/"), page.locator('#LoginPanel button[type="submit"]').click()]);
    await page.goto(owner.href);
    await page.locator("#AttachmentSelected").filter({ hasText: fixture.OwnerNumber }).waitFor();
    assert.equal(await page.locator("html").getAttribute("lang"), "vi-VN");
    assert.equal(await page.locator("#AttachmentOwnerKind").inputValue(), fixture.OwnerKind);
    assert.equal(await page.locator("#AttachmentOwnerId").inputValue(), fixture.OwnerId);
    assert.match(await page.locator("#AttachmentUpload").textContent(), /Tải|Đính|Tệp/i);
    const ownerRequest = { OwnerKind: fixture.OwnerKind, OwnerId: fixture.OwnerId };
    const rejected = await page.request.post(new URL(`Services/${path}/Upload`, base).href, {
        multipart: { ...ownerRequest, File: { name: "no-csrf.png", mimeType: "image/png", buffer: bytes } }
    });
    assert.equal(rejected.status(), 400);
    const csrf = (await context.cookies(base.href)).find(cookie => cookie.name === "CSRF-TOKEN");
    const beforeUpload = await page.request.post(new URL(`Services/${path}/List`, base).href, {
        headers: { "X-CSRF-TOKEN": decodeURIComponent(csrf.value) }, data: ownerRequest
    });
    assert.equal(beforeUpload.status(), 200);
    assert.deepEqual((await beforeUpload.json()).Files, []);
    pass("05C browser multipart without antiforgery does not create an attachment for an authenticated, authorized owner");
    await page.locator("#AttachmentFile").setInputFiles({ name: fileName, mimeType: "image/png", buffer: bytes });
    const sent = page.waitForResponse(reply => reply.url().endsWith(`/Services/${path}/Upload`));
    await page.locator("#AttachmentUpload").click();
    const upload = await sent;
    assert.equal(upload.status(), 200);
    const stored = await upload.json();
    assert.equal(stored.Name, fileName);
    assert.equal(stored.Size, bytes.length);
    const row = page.locator("#AttachmentList tbody tr").filter({ hasText: fileName });
    await row.getByRole("link").waitFor();
    await page.screenshot({ path: join(directory, "attachment-upload-vi.png"), animations: "disabled" });
    pass("05C browser Vietnamese deep link loads the authorized owner and uploads a localized filename");

    const [download] = await Promise.all([page.waitForEvent("download"), row.getByRole("link").click()]);
    assert.equal(download.suggestedFilename(), fileName);
    const downloaded = join(directory, "roundtrip.png");
    await download.saveAs(downloaded);
    assert.deepEqual(await readFile(downloaded), bytes);
    pass("05C browser native download writes the exact uploaded bytes and filename");

    await culture("en-US");
    await page.reload();
    await row.getByRole("link").waitFor();
    assert.equal(await page.locator("html").getAttribute("lang"), "en-US");
    assert.match(await page.locator("#AttachmentUpload").textContent(), /upload/i);
    const denied = await page.request.get(new URL(`Services/${path}/Download?id=${fixture.HiddenFileId}`, base).href);
    assert.equal(denied.status(), 404);
    const pending = page.waitForResponse(reply => reply.url().endsWith(`/Services/${path}/Remove`));
    await row.locator('[data-action="remove"]').click();
    await confirmMessage(page);
    const removal = await pending;
    assert.equal(removal.status(), 200);
    await row.waitFor({ state: "detached" });
    const removed = await page.request.get(new URL(`Services/${path}/Download?id=${stored.Id}`, base).href);
    assert.equal(removed.status(), 404);
    pass("05C browser English attachment page removes the permitted file while other warehouse bytes remain inaccessible");

    for (const record of fixture.OwnerDialogs) {
        await page.goto(new URL(record.Route, base).href);
        await page.locator(".s-EditLink").filter({ hasText: record.Number }).click();
        const link = page.locator(`a[href*="/${path}?OwnerKind="]:visible`);
        const [linkedPage] = await Promise.all([page.waitForEvent("popup"), link.click()]);
        try {
            await linkedPage.locator("#AttachmentSelected").filter({ hasText: record.Number }).waitFor();
            assert.equal(await linkedPage.locator("#AttachmentOwnerKind").inputValue(), record.Kind);
            assert.equal(await linkedPage.locator("#AttachmentOwnerId").inputValue(), record.Id);
            pass(`05R browser saved ${record.Kind} ${record.Number} opens its scoped attachment page`);
        } finally { await linkedPage.close(); }
    }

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

async function culture(language) {
    await context.addCookies([{ name: "LanguagePreference", value: language, url: base.href }]);
}

function pass(name) {
    evidence.checks.push({ name });
    console.log(`PASS ${name}`);
}
