import assert from "node:assert/strict";
import { confirmMessage, observeMessageDialogs } from "./message-dialog.mjs";
import { documentLineWorkbook, documentListWorkbook } from "./document-excel.mjs";
import { mkdir, writeFile } from "node:fs/promises";
import { join } from "node:path";
import { pathToFileURL } from "node:url";

let input = "";
for await (const chunk of process.stdin) input += chunk;
const { address, password, fixture } = JSON.parse(input);
const url = new URL(address);
assert.equal(url.hostname, "127.0.0.1");
assert.equal(url.protocol, "http:");
assert.match(password, /^[a-f0-9]{32}$/);

const { chromium } = await import(pathToFileURL(process.env.MYWHMS_BROWSER_PLAYWRIGHT));
const report = join(process.env.MYWHMS_BROWSER_REPORT, "returns");
const evidence = { status: "failed", viewport: { width: 1440, height: 900 }, checks: [], consoleErrors: [], pageErrors: [] };
await mkdir(report, { recursive: true });
const browser = await chromium.launch({ channel: "chrome", headless: true });
evidence.chrome = browser.version();
const context = await browser.newContext({ viewport: evidence.viewport });
const page = await context.newPage();
page.setDefaultTimeout(10000);
await observeMessageDialogs(page);
page.on("console", message => {
    if (message.type() === "error" && message.text() !== "Failed to load resource: net::ERR_FAILED")
        evidence.consoleErrors.push(message.text());
});
page.on("pageerror", error => evidence.pageErrors.push(error.message));

const path = "Returns/CommercialReturn";
const vi = { kind: "Loại trả hàng", source: "Chứng từ gốc", line: "Dòng chứng từ gốc", unit: "Đơn vị tính",
    quantity: "Số lượng trả", save: "Lưu bản nháp", confirm: "Xác nhận", post: "Ghi sổ", retry: "Thử lại ghi sổ",
    reverse: "Đảo giao dịch", reason: "Lý do đảo giao dịch", print: "In hoặc lưu thành PDF" };
const en = { kind: "Return type", source: "Source document", line: "Source line", unit: "Unit", quantity: "Return quantity",
    save: "Save draft", confirm: "Confirm", post: "Post", print: "Print or save as PDF" };

try {
    await page.goto(new URL("Account/Login", url).href);
    await page.locator('input[name="Username"]').fill("admin");
    await page.locator('input[name="Password"]').fill(password);
    await Promise.all([page.waitForURL(candidate => candidate.pathname === "/"),
        page.locator('#LoginPanel button[type="submit"]').click()]);

    await open("vi-VN");
    const purchaseDraft = await draft(fixture.Purchase, fixture.AlternateUnit, "0,500000", "0.500000", vi);
    await status(1, "Bản nháp");
    await control(vi.quantity).fill("0,250000");
    const [update, updated] = await action("Update", vi.save);
    assert.equal(update.Lines[0].Quantity, "0.250000");
    assert.equal(updated.Id, purchaseDraft.Id);
    await control(vi.quantity).fill("0,500000");
    await action("Update", vi.save);
    await action("Confirm", vi.confirm);
    await status(2, "Đã xác nhận");
    const frozen = await retrieve(purchaseDraft.Id);
    assert.equal(frozen.Lines[0].BaseQuantity, "1.500000");
    assert.equal(frozen.Lines[0].UnitMeasureId, fixture.AlternateUnit);
    await modal().getByText("1,500000", { exact: true }).waitFor();
    pass("05A browser Vietnamese purchase return uses exact input and the original frozen factor after a conversion edit",
        { source: fixture.Purchase, line: frozen.Lines[0] });

    let tuple;
    let committed;
    await page.route(`**/Services/${path}/Post`, async route => {
        tuple = route.request().postDataJSON();
        committed = await (await route.fetch()).json();
        await route.abort();
    }, { times: 1 });
    const lost = page.waitForEvent("requestfailed", { predicate: request => request.url().endsWith(`/${path}/Post`) });
    await button(vi.post).click();
    await confirm();
    await lost;
    assert.equal(committed?.Error ?? null, null);
    assert.equal(committed.OperationId, tuple.OperationId);
    await open("vi-VN");
    await reopen(frozen.Number);
    await status(3, "Đã ghi sổ");
    const [retry, replay] = await action("Post", vi.retry, true);
    assert.deepEqual(retry, tuple);
    assert.equal(replay.Replayed, true);
    assert.equal(replay.OperationId, tuple.OperationId);
    assert.equal(replay.Revision, committed.Revision);
    await button(vi.retry).waitFor({ state: "hidden" });
    const posted = await retrieve(purchaseDraft.Id);
    assert.equal(posted.Lines[0].ValueDelta, "-15.000000");
    await modal().getByText(`-15,000000 ${posted.Currency}`, { exact: true }).waitFor();
    await page.screenshot({ path: join(report, "purchase-posted-vi.png"), animations: "disabled" });
    pass("05A browser reopens a committed purchase return after a lost response and retries the same exact operation",
        { tuple, replay, line: posted.Lines[0] });

    await control(vi.reason).fill("Correct partial return");
    const [reversal, reversed] = await action("Reverse", vi.reverse, true);
    await status(5, "Đã đảo giao dịch");
    assert.equal(reversal.Reason, "Correct partial return");
    assert.equal(reversal.OperationId, reversed.OperationId);
    const historical = await retrieve(purchaseDraft.Id);
    assert.equal(historical.Lines[0].ValueDelta, posted.Lines[0].ValueDelta);
    pass("05A browser reverses the purchase return and preserves its historical posted value", { reversal, historical });
    await documentLineWorkbook(page, "CommercialReturn", purchaseDraft.Id, report, "purchase-return");

    await open("en-US");
    const salesDraft = await draft(fixture.Sale, fixture.BaseUnit, "1.250000", "1.250000", en);
    await status(1, "Draft");
    await action("Confirm", en.confirm);
    await status(2, "Confirmed");
    await action("Post", en.post, true);
    await status(3, "Posted");
    const sales = await retrieve(salesDraft.Id);
    assert.equal(sales.Lines[0].BaseQuantity, "1.250000");
    assert.equal(sales.Lines[0].ValueDelta, "12.500000");
    await modal().getByText(`12.500000 ${sales.Currency}`, { exact: true }).waitFor();
    await page.screenshot({ path: join(report, "sales-posted-en.png"), animations: "disabled" });
    pass("05A browser English sales return posts exact base units and original delivery value after its sales order closed",
        { source: fixture.Sale, line: sales.Lines[0] });
    await documentLineWorkbook(page, "CommercialReturn", salesDraft.Id, report, "sales-return");
    await documentListWorkbook(page, path, "CommercialReturn", sales.Number, report, "sales-return");
    await documentListWorkbook(page, path, "CommercialReturn", historical.Number, report, "purchase-return");
    pass("06A-DOCUMENT-XLSX Chrome downloads both filtered return kinds and their saved line workbook");

    await checkPrint(fixture.Purchase, "purchase", fixture.AlternateUnit, "1.500000", ["-15.000000", "-7.000000"],
        ["Trả hàng nhà cung cấp", "Purchase return"]);
    await checkPrint(fixture.Sale, "sales", fixture.BaseUnit, "0.500000", ["5.000000", "7.000000"],
        ["Khách hàng trả hàng", "Sales return"]);

    assert.deepEqual(evidence.pageErrors, []);
    assert.deepEqual(evidence.consoleErrors, []);
    evidence.status = "passed";
} catch (error) {
    evidence.error = error.stack;
    await page.screenshot({ path: join(report, "failure.png"), animations: "disabled" }).catch(() => {});
    throw error;
} finally {
    await writeFile(join(report, "browser.json"), JSON.stringify(evidence, null, 2));
    await browser.close();
}

function modal() { return page.locator(".modal.show").last(); }
function button(name) { return modal().getByRole("button", { name, exact: true }); }
function control(label) { return modal().getByLabel(label, { exact: true }); }
async function pick(label, value) { await control(label).selectOption(String(value)); }
function confirm(options) { return confirmMessage(page, options); }
async function reopen(number) { await page.locator(".s-EditLink").filter({ hasText: number }).click(); }
async function status(value, label) { await modal().locator(`[data-return-status="${value}"]:text-is("${label}")`).waitFor(); }

async function open(language) {
    await context.addCookies([{ name: "LanguagePreference", value: language, url: url.href }]);
    await page.goto(new URL(path, url).href);
    assert.equal(new URL(page.url()).pathname, `/${path}`);
    assert.equal(await page.locator("html").getAttribute("lang"), language);
    await page.locator(".slick-header-column").first().waitFor();
}

function pass(name, observed) {
    evidence.checks.push({ name, observed });
    console.log(`PASS ${name}`);
}

async function draft(source, unit, localized, invariant, labels) {
    await page.locator(".add-button:visible").click();
    await pick(labels.kind, source.Kind);
    await pick(labels.source, source.Id);
    await pick(labels.line, source.Line);
    await pick(labels.unit, unit);
    await control(labels.quantity).fill(localized);
    const [request, created] = await action("Create", labels.save);
    assert.deepEqual([request.Kind, request.SourceId, request.Lines[0].SourceLineId, request.Lines[0].Quantity],
        [source.Kind, source.Id, source.Line, invariant]);
    return created;
}

async function action(endpoint, label, confirmation = false) {
    const sent = page.waitForResponse(response => response.url().endsWith(`/Services/${path}/${endpoint}`));
    await button(label).click();
    if (confirmation) await confirm();
    const response = await sent;
    const body = await response.json();
    assert.equal(body.Error ?? null, null, `${endpoint} ${JSON.stringify(body.Error)}`);
    assert.equal(response.status(), 200);
    return [response.request().postDataJSON(), body];
}

async function retrieve(id) {
    return service("Retrieve", { Id: id });
}

async function service(endpoint, data) {
    const csrf = (await context.cookies(url.href)).find(cookie => cookie.name === "CSRF-TOKEN");
    const response = await page.request.post(new URL(`Services/${path}/${endpoint}`, url).href, {
        headers: { "X-CSRF-TOKEN": decodeURIComponent(csrf.value) }, data
    });
    const body = await response.json();
    assert.equal(body.Error ?? null, null, `${endpoint} ${JSON.stringify(body.Error)}`);
    assert.equal(response.status(), 200);
    return body;
}

async function checkPrint(source, name, firstUnit, firstBase, amounts, titles) {
    const draft = await service("Create", { Kind: source.Kind, SourceId: source.Id, DocumentDate: "2026-12-07", Lines: [
        { SourceLineId: source.Line, UnitMeasureId: firstUnit, Quantity: "0.5" },
        { SourceLineId: source.SecondLine, UnitMeasureId: fixture.AlternateUnit, Quantity: "0.5" }
    ] });
    const { Number: number, Currency: draftCurrency } = await retrieve(draft.Id);
    assert.equal(draftCurrency ?? null, null);
    if (name === "purchase") {
        const anonymous = await browser.newContext();
        try {
            const response = await anonymous.request.get(new URL(`${path}/Print?id=${draft.Id}`, url).href, { maxRedirects: 0 });
            assert.equal(response.status(), 302);
            assert.match(new URL(response.headers().location, url).pathname, /^\/Account\/Login\/?$/);
            assert.match(response.headers()["cache-control"], /no-store/);
            assert.ok(!(await response.text()).includes(number));
            pass("F05-02 anonymous direct print redirects to sign-in without caching or exposing the return");
        } finally {
            await anonymous.close();
        }
    }
    await comparePrintStates("draft", ["Bản nháp", "Draft"], false, false);
    const confirmed = await service("Confirm", identity(draft));
    const posted = await service("Post", { ...identity(confirmed), OperationId: crypto.randomUUID() });
    await comparePrintStates("posted", ["Đã ghi sổ", "Posted"], true, true);
    await service("Reverse", { ...identity(posted), OperationId: crypto.randomUUID(), Reason: "Print the historical return" });
    await comparePrintStates("reversed", ["Đã đảo giao dịch", "Reversed"], true, true);

    async function comparePrintStates(state, states, showAmounts, savePdf) {
        for (const [index, language] of ["vi-VN", "en-US"].entries()) {
            const labels = index === 0 ? vi : en;
            const exact = value => index === 0 ? value.replace(".", ",") : value;
            await open(language);
            await reopen(number);
            const link = modal().getByRole("link", { name: labels.print, exact: true });
            const target = new URL(await link.getAttribute("href"), url);
            assert.equal(target.pathname, `/${path}/Print`);
            assert.equal(target.searchParams.get("id"), draft.Id);
            const [printed] = await Promise.all([context.waitForEvent("page"), link.click()]);
            try {
                await printed.getByRole("heading", { name: `${titles[index]} ${number}` }).waitFor();
                assert.equal(await printed.locator("html").getAttribute("lang"), language);
                assert.equal(await printed.locator("[data-return-status]").textContent(), states[index]);
                assert.equal(await printed.locator("[data-return-source]").textContent(), source.Number);
                assert.equal(await printed.locator("[data-return-warehouse]").textContent(), "05A visible warehouse");
                const date = printed.locator("[data-return-date]");
                assert.equal(await date.getAttribute("datetime"), "2026-12-07");
                assert.match(await date.textContent(), index === 0 ? /^0?7\/12\/2026$/ : /^12\/0?7\/2026$/);
                const rows = printed.locator("tbody tr");
                assert.equal(await rows.count(), 2);
                assert.equal(await rows.nth(1).locator("[data-return-product]").textContent(), fixture.PrintProduct);
                assert.equal(await printed.locator("i[data-return-fixture]").count(), 0);
                assert.deepEqual(await rows.locator("[data-return-quantity]").allTextContents(), [
                    `${exact("0.500000")} ${name === "purchase" ? "05A case" : "05A each"}`,
                    `${exact("0.500000")} 05A case`
                ]);
                assert.deepEqual(await rows.locator("[data-return-base-quantity]").allTextContents(), showAmounts ? [
                    `${exact(firstBase)} 05A each`, `${exact("1.000000")} 05A each`
                ] : []);
                assert.deepEqual(await rows.locator("[data-return-posted-value]").allTextContents(), showAmounts ?
                    amounts.map(amount => `${exact(amount)} USD`) : []);
                if (state === "reversed") {
                    const note = index === 0 ? "Hiển thị lần ghi sổ gốc để tham khảo. Các biến động tồn kho đã được đảo." :
                        "Original posting shown for reference. Its stock effects have been reversed.";
                    await printed.getByText(note, { exact: true }).waitFor();
                }
                const printButton = printed.getByRole("button", { name: labels.print, exact: true });
                await printed.evaluate(() => { window.print = () => { window.printCount = (window.printCount ?? 0) + 1; }; });
                await printButton.click();
                assert.equal(await printed.evaluate(() => window.printCount), 1);
                if (savePdf) {
                    await printed.emulateMedia({ media: "print" });
                    assert.equal(await printButton.isVisible(), false);
                    const pdf = await printed.pdf({ path: join(report, `${name}-${state}-${language}.pdf`), preferCSSPageSize: true });
                    assert.equal(pdf.subarray(0, 5).toString(), "%PDF-");
                    assert.ok(pdf.length > 1024);
                }
                pass(`F05-02 ${name} ${state} ${language} print preserves both exact return lines and lifecycle`,
                    { number, source: source.Number, amounts: showAmounts ? amounts : [], pdfSaved: savePdf });
            } finally {
                await printed.close();
            }
        }
    }
}

function identity({ Id, Revision }) { return { Id, Revision }; }
