import assert from "node:assert/strict";
import { mkdir, readFile, writeFile } from "node:fs/promises";
import { join } from "node:path";
import { pathToFileURL } from "node:url";
import { createInterface } from "node:readline";

// The SQL Server caller keeps its original EOF input protocol. PG02 alone
// uses one input line plus acknowledgements from a read-only SQL observer.
const pg02Observe = process.env.MYWHMS_PG02_SQL_OBSERVE === "1";
const pg02Reader = pg02Observe ? createInterface({ input: process.stdin, crlfDelay: Infinity }) : null;
const pg02Lines = pg02Reader?.[Symbol.asyncIterator]() ?? null;
let inputJson = "";
if (pg02Lines) {
    const first = await pg02Lines.next();
    assert.equal(first.done, false, "Missing PG02 browser input");
    inputJson = first.value;
} else {
    for await (const chunk of process.stdin) inputJson += chunk;
}
const { address, password } = JSON.parse(inputJson);
const url = new URL(address);
assert.equal(url.hostname, "127.0.0.1", "Use the acceptance fixture's loopback app");
assert.equal(url.protocol, "http:");
assert.match(password, /^[a-f0-9]{32}$/);
const reportDirectory = process.env.MYWHMS_BROWSER_REPORT;
const playwrightPath = pathToFileURL(process.env.MYWHMS_BROWSER_PLAYWRIGHT);
const { chromium } = await import(playwrightPath);
const { version: playwright } = JSON.parse(await readFile(new URL("./package.json", playwrightPath), "utf8"));
const receipt = { status: "failed", node: process.version, playwright, viewport: { width: 1440, height: 900 },
    browserPlugin: "Browser skill unavailable, running Playwright against installed Chrome",
    consoleErrors: [], consoleWarnings: [], pageErrors: [], checks: [] };
const names = { base: "01R browser base", alternate: "01R browser alternate", group: "01R browser group",
    product: "01R browser price", tax: "01R browser tax" };
const definitions = {
    product: { path: "MasterData/Product", field: "UnitPriceText", minimum: "0.000000", maximum: "9999999999999.999999",
        exact: "9999999999999.123456", invalid: ["-1", "10000000000000", "1e2", "1.1234567"] },
    tax: { path: "Settings/Tax", field: "PercentageText", minimum: "0.000000", maximum: "100.000000",
        exact: "7.125001", invalid: ["-1", "100.000001", "1e2", "1.1234567"] },
    factor: { path: "MasterData/ProductUnitConversion", field: "FactorText", minimum: "0.000000001",
        maximum: "9999999999.999999999", exact: "9999999999.123456789",
        invalid: ["0", "10000000000", "1e2", "1.1234567891"] }
};

let browser;
let page;
let authenticated = false;
let saveRequests = 0;
let currentCheck = "01R-I18N-01 browser startup";
await mkdir(reportDirectory, { recursive: true });
try {
    browser = await chromium.launch({ channel: "chrome", headless: true });
    receipt.chrome = browser.version();
    const context = await browser.newContext({ viewport: receipt.viewport });
    // Attach before creating the first page, including any real popup.
    context.on("page", observed => {
        observed.on("pageerror", error => receipt.pageErrors.push(error.message.replaceAll(password, "[redacted]")));
        observed.on("console", message => {
            if (message.type() === "error") receipt.consoleErrors.push(message.text().replaceAll(password, "[redacted]"));
            if (message.type() === "warning") receipt.consoleWarnings.push(message.text().replaceAll(password, "[redacted]"));
        });
    });
    page = await context.newPage();
    page.setDefaultTimeout(8000);
    page.on("request", request => {
        if (request.method() === "POST" && /\/Services\/.*\/(Create|Update)$/.test(new URL(request.url()).pathname))
            saveRequests++;
    });

    await page.goto(new URL("Account/Login", url).href);
    await input("Username").fill("admin");
    await input("Password").fill(password);
    await Promise.all([
        page.waitForURL(candidate => candidate.pathname === "/"),
        page.locator('#LoginPanel button[type="submit"]').click()
    ]);
    authenticated = true;
    pass("01R-I18N-01 native browser sign-in");

    await service("MasterData/UnitMeasure", "Create", { Entity: { Name: names.base } });
    await service("MasterData/UnitMeasure", "Create", { Entity: { Name: names.alternate } });
    await service("MasterData/ProductGroup", "Create", { Entity: { Name: names.group } });
    const initialSettings = (await service("Settings/CompanySettings", "Retrieve", { EntityId: 1 })).Entity;
    await settings("USD", "3");

    const { product } = definitions;
    const entered = {
        "vi-VN": { product: "9.999.999.999.999,123456", tax: "7,125001", factor: "9.999.999.999,123456789" },
        "en-US": { product: "9,999,999,999,999.123456", tax: "7.125001", factor: "9,999,999,999.123456789" }
    };
    await setCulture("vi-VN");
    const productEntity = await createRecords("vi-VN", entered["vi-VN"], definitions);

    for (const culture of ["vi-VN", "en-US"]) {
        await setCulture(culture);
        const vi = culture === "vi-VN";
        const visible = vi ? ["9.999.999.999.999,123 USD", "7,125001", "9.999.999.999,123456789"]
            : ["9,999,999,999,999.123 USD", "7.125001", "9,999,999,999.123456789"];
        for (const [index, [key, test]] of Object.entries(definitions).entries()) {
            currentCheck = `01R-I18N-03 ${culture} ${key} list and reopen`;
            await openPage(test.path, culture);
            await gridRow(visible[index]).waitFor();
            await reopen(visible[index]);
            assert.equal(await input(test.field).inputValue(), localized(test.exact, vi, true));
            await page.screenshot({ path: join(reportDirectory, `${culture}-${key}-reopen.png`) });
            pass(currentCheck, { list: visible[index], exactInput: await input(test.field).inputValue() });

            currentCheck = `01R-I18N-04 ${culture} ${key} invalid input`;
            const wrongGrouping = vi ? "12.34,5" : "12,34.5";
            for (const bad of [...test.invalid.map(value => localized(value, vi)), wrongGrouping]) {
                await input(test.field).fill(bad);
                const priorRequests = saveRequests;
                await saveButton().click();
                await input(test.field).and(page.locator(".error")).waitFor();
                assert.equal(saveRequests, priorRequests, `Invalid ${key} value ${bad} reached the save endpoint`);
                assert.equal(await input(test.field).inputValue(), bad);
                await get(test, test.exact);
            }
            assert.match(await page.locator(`.field.${test.field}`).innerText(),
                vi ? /Nhập số thập phân/ : /Enter a decimal/);
            pass(currentCheck, { rejected: [...test.invalid.map(value => localized(value, vi)), wrongGrouping] });

            for (const boundary of ["minimum", "maximum", "exact"]) {
                currentCheck = `01R-I18N-05 ${culture} ${key} ${boundary} save and reopen`;
                await input(test.field).fill(localized(test[boundary], vi));
                await save(test, "Update", test[boundary], currentCheck);
                await get(test, test[boundary]);
                await reopen(key === "product" ? productEntity.Number :
                    key === "tax" ? names.tax : names.alternate);
                assert.equal(await input(test.field).inputValue(), localized(test[boundary], vi, true));
                pass(currentCheck, { invariant: test[boundary], reopened: await input(test.field).inputValue() });
            }
        }
    }

    const precisionCheck = "01R-I18N-06 display precision changes only the price list and preserves exact price on save";
    await settings("USD", "0");
    currentCheck = precisionCheck;
    await openPage(product.path, "en-US");
    await reopen("9,999,999,999,999 USD");
    assert.equal(await input(product.field).inputValue(), "9,999,999,999,999.123456");
    await input("Description").fill("Price untouched after changing display precision");
    await save(product, "Update", product.exact, currentCheck);
    await get(product, product.exact);
    await setCulture("vi-VN");
    await openPage(product.path, "vi-VN");
    await reopen("9.999.999.999.999 USD");
    assert.equal(await input(product.field).inputValue(), "9.999.999.999.999,123456");
    await settings(initialSettings.BaseCurrency, String(initialSettings.DisplayDecimals));
    pass(precisionCheck, { precision: [3, 0], invariant: product.exact });

    await setCulture("en-US");
    await createRecords("en-US", entered["en-US"], structuredClone(definitions), " English");

    currentCheck = "01R-I18N-07 browser runtime health";
    assert.deepEqual(receipt.pageErrors, []);
    assert.deepEqual(receipt.consoleErrors, []);
    pass(currentCheck, { warnings: receipt.consoleWarnings });
    receipt.status = "passed";
} catch (error) {
    receipt.failure = { check: currentCheck, detail: String(error).replaceAll(password, "[redacted]") };
    if (authenticated) {
        await page.screenshot({ path: join(reportDirectory, "browser-failure.png") }).catch(() => {});
    }
    console.error(`FAIL ${currentCheck}: ${receipt.failure.detail}`);
    process.exitCode = 1;
} finally {
    try {
        if (browser) {
            await browser.close();
            receipt.browserClosed = true;
        }
    } finally {
        await writeFile(join(reportDirectory, "exact-decimal-browser.json"), JSON.stringify(receipt, null, 2) + "\n");
        if (pg02Reader) {
            // The observer intentionally keeps the input pipe open while waiting
            // for the browser exit. Closing the iterator alone does not close it.
            pg02Reader.close();
            process.stdin.destroy();
        }
    }
}

function pass(check, observation = {}) {
    receipt.checks.push({ check, status: "passed", ...observation });
    console.log(`PASS ${check}`);
}

function input(name) {
    return page.locator(`input[name="${name}"]:visible`);
}

async function setCulture(culture) {
    await page.context().addCookies([{ name: "LanguagePreference", value: culture, url: url.href }]);
}

async function createRecords(culture, entered, { product, tax, factor }, suffix = "") {
    const setup = {
        product: async () => {
            await input("Name").fill(names.product + suffix);
            await lookup("BaseUnitMeasureId", names.base);
            await lookup("ProductGroupId", names.group);
        },
        tax: () => input("Name").fill(names.tax + suffix),
        factor: async () => {
            await lookup("ProductId", names.product + suffix);
            await lookup("UnitMeasureId", names.alternate);
        }
    };
    let productEntity;
    for (const [key, test] of Object.entries({ product, tax, factor })) {
        const check = `01R-I18N-02 ${culture} ${key} create`;
        currentCheck = check;
        await openPage(test.path, culture);
        await openCreate();
        await setup[key]();
        await input(test.field).fill(entered[key]);
        test.id = await save(test, "Create", test.exact, check);
        const entity = await get(test, test.exact);
        pass(check, { entered: entered[key], retrieved: entity[test.field], id: test.id });
        if (key === "product")
            productEntity = entity;
    }
    return productEntity;
}

async function openPage(path, culture) {
    await page.goto(new URL(path, url).href);
    assert.equal(new URL(page.url()).pathname, "/" + path);
    assert.match(await page.title(), /\S/);
    if (culture)
        assert.equal(await page.locator("html").getAttribute("lang"), culture);
    await page.locator(".slick-header-columns .slick-header-column").first().waitFor();
}

async function openCreate() {
    await page.locator('.add-button:visible').click();
    await saveButton().waitFor();
}

function gridRow(value) {
    return page.locator(".slick-row").filter({ has: page.getByText(value, { exact: true }) });
}

async function reopen(value) {
    await gridRow(value).locator(".s-EditLink:visible").first().click();
    await saveButton().waitFor();
}

function saveButton() {
    return page.locator(".save-and-close-button:visible");
}

async function lookup(field, name) {
    await page.locator(`.field.${field} .select2-choice:visible`).click();
    const dropdown = page.locator(".select2-drop:visible");
    await dropdown.locator(".select2-input").fill(name);
    await dropdown.getByText(name, { exact: true }).click();
}

async function save(test, action, expected, check) {
    currentCheck = check;
    const route = `/Services/${test.path}/${action}`;
    const [response] = await Promise.all([
        page.waitForResponse(candidate => new URL(candidate.url()).pathname === route &&
            candidate.request().method() === "POST", { timeout: 8000 }),
        saveButton().click()
    ]);
    const body = await response.json();
    assert.equal(body.Error?.Code, undefined, `Save endpoint rejected browser input with ${body.Error?.Code}`);
    assert.equal(response.status(), 200);
    if (test.field)
        assert.equal(response.request().postDataJSON().Entity[test.field], expected);
    await saveButton().waitFor({ state: "hidden" });
    return body.EntityId;
}

async function get(test, expected) {
    const { Entity } = await service(test.path, "Retrieve", { EntityId: test.id });
    assert.equal(Entity[test.field], expected);
    if (pg02Lines) {
        // No credentials or cookies enter the protocol. Wait for an independent
        // typed SQL read after every actual browser mutation/rejection.
        console.log("PG02-SQL " + JSON.stringify({ check: currentCheck, path: test.path, field: test.field, id: test.id, expected }));
        const answer = await pg02Lines.next();
        assert.equal(answer.done, false, "PG02 SQL observer disconnected");
        assert.equal(JSON.parse(answer.value).ok, true, "PG02 independent SQL observation failed");
    }
    return Entity;
}

async function service(path, action, body) {
    const cookie = (await page.context().cookies(url.href)).find(cookie => cookie.name === "CSRF-TOKEN");
    const response = await page.request.post(new URL(`Services/${path}/${action}`, url).href, {
        headers: { "X-CSRF-TOKEN": decodeURIComponent(cookie.value) }, data: body, timeout: 8000
    });
    const result = await response.json();
    assert.equal(result.Error?.Code, undefined, `${path}/${action} returned ${result.Error?.Code}`);
    assert.equal(response.status(), 200);
    return result;
}

async function settings(currency, precision) {
    const path = "Settings/CompanySettings";
    await openPage(path);
    await page.locator(".slick-row .s-EditLink:visible").first().click();
    await input("BaseCurrency").fill(currency);
    await input("DisplayDecimals").fill(precision);
    await save({ path }, "Update", null, "Update display settings in browser");
}

function localized(value, vi, group) {
    const [whole, fraction] = value.split(".");
    const groupMark = vi ? "." : ",";
    const integer = group ? whole.replace(/\B(?=(\d{3})+(?!\d))/g, groupMark) : whole;
    return fraction === undefined ? integer : integer + (vi ? "," : ".") + fraction;
}
