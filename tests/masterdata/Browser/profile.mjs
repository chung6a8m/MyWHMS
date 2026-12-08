import assert from "node:assert/strict";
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
const report = join(process.env.MYWHMS_BROWSER_REPORT, "profile");
await mkdir(report, { recursive: true });
const browser = await chromium.launch({ channel: "chrome", headless: true });
const evidence = { status: "failed", chrome: browser.version(), checks: [], pageErrors: [] };
const avatar = Buffer.from(fixture.Avatar, "base64");
try {
    const vi = await signIn("vi-VN");
    const page = vi.pages()[0];
    await page.getByRole("heading", { name: "Hồ sơ của tôi" }).waitFor();
    await page.getByLabel("Tên", { exact: true }).fill("Minh");
    await page.getByLabel("Họ", { exact: true }).fill("Nguyễn");
    await page.getByLabel("Nhãn công ty", { exact: true }).fill("Nhãn riêng");
    await page.getByRole("button", { name: "Lưu hồ sơ" }).click();
    await page.getByRole("status").getByText("Đã lưu hồ sơ.").waitFor();
    await page.getByLabel("Tệp ảnh đại diện", { exact: true }).setInputFiles({
        name: "avatar.jpg", mimeType: "image/jpeg", buffer: avatar
    });
    await page.getByRole("button", { name: "Cập nhật ảnh đại diện" }).click();
    await page.getByRole("status").getByText("Đã cập nhật ảnh đại diện.").waitFor();
    await verifyAvatar(page, "Ảnh đại diện");
    await verifyDownload(page, "Xuất hồ sơ", "vi-VN");
    await page.screenshot({ path: join(report, "vi-profile.png"), animations: "disabled" });
    pass("vi-VN native profile saves fields, replaces avatar and downloads the owner's workbook");
    await vi.close();

    const en = await signIn("en-US");
    const english = en.pages()[0];
    await english.getByRole("heading", { name: "My profile" }).waitFor();
    await english.waitForFunction(() => document.querySelector("#PersonalProfileFirstName").value === "Minh");
    assert.equal(await english.getByLabel("Last name", { exact: true }).inputValue(), "Nguyễn");
    assert.equal(await english.getByLabel("Company label", { exact: true }).inputValue(), "Nhãn riêng");
    await verifyAvatar(english, "Profile avatar");
    await verifyDownload(english, "Export profile", "en-US");
    await Promise.all([
        english.waitForURL(url => url.pathname === "/Account/ChangePassword"),
        english.getByRole("link", { name: "Change password", exact: true }).click()
    ]);
    assert.deepEqual(evidence.pageErrors, []);
    pass("fresh en-US session reloads exact values and avatar, downloads XLSX and follows the native password route");
    await en.close();
    evidence.status = "passed";
} catch (error) {
    evidence.error = error.stack;
    throw error;
} finally {
    await writeFile(join(report, "browser.json"), JSON.stringify(evidence, null, 2));
    await browser.close();
}

async function signIn(language) {
    const context = await browser.newContext({ acceptDownloads: true, viewport: { width: 1440, height: 900 } });
    await context.addCookies([{ name: "LanguagePreference", value: language, url: base.href }]);
    const page = await context.newPage();
    page.setDefaultTimeout(12000);
    page.on("pageerror", error => evidence.pageErrors.push(error.message));
    await page.goto(new URL("Account/Login", base).href);
    await page.locator('input[name="Username"]').fill("masterdataviewer");
    await page.locator('input[name="Password"]').fill(password);
    await Promise.all([page.waitForURL(url => url.pathname === "/"), page.locator('#LoginPanel button[type="submit"]').click()]);
    await page.goto(new URL("Account/Profile", base).href);
    assert.equal(await page.locator("html").getAttribute("lang"), language);
    return context;
}

async function verifyAvatar(page, label) {
    const image = page.getByRole("img", { name: label, exact: true });
    await image.waitFor();
    const src = await image.getAttribute("src");
    const response = await page.request.get(new URL(src, base).href);
    assert.equal(response.headers()["content-type"], "image/jpeg");
    assert.deepEqual(await response.body(), avatar);
}

async function verifyDownload(page, label, locale) {
    const [download] = await Promise.all([
        page.waitForEvent("download"), page.getByRole("button", { name: label, exact: true }).click()
    ]);
    assert.equal(download.suggestedFilename(), "Personal-Profile.xlsx");
    await download.saveAs(join(report, `profile-${locale}.xlsx`));
    const body = [];
    for await (const chunk of await download.createReadStream()) body.push(chunk);
    assert.equal(Buffer.concat(body).subarray(0, 4).toString("hex"), "504b0304");
}

function pass(name) {
    evidence.checks.push({ name });
    console.log(`PASS 06A-PROFILE browser ${name}`);
}
