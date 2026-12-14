import assert from "node:assert/strict";
import { mkdir, readFile, writeFile } from "node:fs/promises";
import { join } from "node:path";
import { pathToFileURL } from "node:url";
import { createInterface } from "node:readline";

// PG02 only. Independent SQL acknowledgement is required for every selection.
assert.equal(process.env.MYWHMS_PG02_SQL_OBSERVE, "1");
const reader = createInterface({ input: process.stdin, crlfDelay: Infinity });
const lines = reader[Symbol.asyncIterator]();
const first = await lines.next();
assert.equal(first.done, false, "Missing PG02 browser input");
const { address, password } = JSON.parse(first.value);
const url = new URL(address);
assert.equal(url.hostname, "127.0.0.1");
assert.equal(url.protocol, "http:");
assert.match(password, /^[a-f0-9]{32}$/);
const reportDirectory = process.env.MYWHMS_BROWSER_REPORT;
const playwrightPath = pathToFileURL(process.env.MYWHMS_BROWSER_PLAYWRIGHT);
const { chromium } = await import(playwrightPath);
const { version: playwright } = JSON.parse(await readFile(new URL("./package.json", playwrightPath), "utf8"));
const receipt = { status: "failed", node: process.version, playwright, viewport: { width: 1440, height: 900 },
    consoleErrors: [], consoleWarnings: [], pageErrors: [], checks: [] };

const labels = ["PG02 Lookup Ca", "PG02 Lookup Cá"];
const variants = ["plain", "marked"];
const slots = [
    ["Product", [["BaseUnitMeasureId", "UnitMeasure"], ["ProductGroupId", "ProductGroup"]]],
    ["ProductUnitConversion", [["UnitMeasureId", "UnitMeasure"]]],
    ["Customer", [["CustomerGroupId", "CustomerGroup"], ["CustomerCategoryId", "CustomerCategory"]]],
    ["Vendor", [["VendorGroupId", "VendorGroup"], ["VendorCategoryId", "VendorCategory"]]]
];
const conversionProduct = "01R browser price"; // The preceding decimal slice created this product with a different base UOM.
const seedIds = new Map();
let browser, page, authenticated = false, currentCheck = "PG02 lookup browser startup";
await mkdir(reportDirectory, { recursive: true });

try {
    browser = await chromium.launch({ channel: "chrome", headless: true });
    receipt.chrome = browser.version();
    const context = await browser.newContext({ viewport: receipt.viewport });
    context.on("page", observed => {
        observed.on("pageerror", error => receipt.pageErrors.push(redact(error.message)));
        observed.on("console", message => {
            if (message.type() === "error") receipt.consoleErrors.push(redact(message.text()));
            if (message.type() === "warning") receipt.consoleWarnings.push(redact(message.text()));
        });
    });
    page = await context.newPage();
    page.setDefaultTimeout(8000);
    await page.goto(new URL("Account/Login", url).href);
    await input("Username").fill("admin");
    await input("Password").fill(password);
    await Promise.all([
        page.waitForURL(candidate => candidate.pathname === "/"),
        page.locator('#LoginPanel button[type="submit"]').click()
    ]);
    authenticated = true;
    pass("PG02 lookup native sign-in");
    await context.addCookies([{ name: "LanguagePreference", value: "vi-VN", url: url.href }]);

    currentCheck = "PG02 lookup fixture seed";
    for (const table of new Set(slots.flatMap(([, fields]) => fields.map(([, lookup]) => lookup)))) {
        const ids = [];
        for (const Name of labels)
            ids.push(asId((await service(table, "Create", { Entity: { Name } })).EntityId));
        assert.notEqual(ids[0], ids[1], "Accent pair must have distinct native identities");
        seedIds.set(table, ids);
    }

    for (const [table, fields] of slots) {
        for (const [index, variant] of variants.entries()) {
            const label = labels[index];
            currentCheck = "PG02 lookup " + table + " " + variant + " Create";
            const entityName = table === "ProductUnitConversion" ? conversionProduct : "PG02 Lookup " + table + " " + variant;
            await openPage(table);
            await page.locator(".add-button:visible").click();
            await saveButton().waitFor();
            let conversionParent;
            if (table === "ProductUnitConversion") {
                conversionParent = await selectConversionProduct(variant);
                await input("FactorText").fill("2");
            } else {
                await input("Name").fill(entityName);
                if (table === "Product")
                    await input("UnitPriceText").fill("1");
                else {
                    for (const [field, value] of Object.entries({
                        Street: "Synthetic street", City: "Hai Phong", State: "Hai Phong",
                        ZipCode: "180000", PhoneNumber: "0000000000", EmailAddress: "fixture@example.invalid"
                    })) await input(field).fill(value);
                }
            }

            const selections = [];
            for (const [field, lookup] of fields) {
                currentCheck = checkName(table, field, variant);
                const ids = seedIds.get(lookup);
                const dropdown = await openLookup(field);
                const options = await completeLookupSearch(dropdown, labels[0], labels);
                await page.screenshot({ path: join(reportDirectory, table + "-" + field + "-" + variant + "-options.png") });
                await exactOption(dropdown, label).click();
                const selected = await selectedChoice(field, label);
                assert.equal(selected.id, ids[index]);
                selections.push({ field, lookup, options, seedIds: ids, selectedId: selected.id, selectedLabel: selected.label });
            }

            currentCheck = "PG02 lookup " + table + " " + variant + " native Save";
            const createRoute = "/Services/MasterData/" + table + "/Create";
            const [response] = await Promise.all([waitResponse(createRoute), saveButton().click()]);
            const created = await response.json();
            assert.equal(response.status(), 200);
            assert.equal(created.Error?.Code, undefined);
            const entityId = asId(created.EntityId);
            const posted = response.request().postDataJSON().Entity;
            if (conversionParent) {
                conversionParent.postedId = asId(posted.ProductId);
                assert.equal(conversionParent.postedId, conversionParent.id, "Native posted conversion ProductId");
            }
            for (const selection of selections)
                assert.equal(asId(posted[selection.field]), selection.selectedId, "Native posted FK");
            await saveButton().waitFor({ state: "hidden" });

            currentCheck = "PG02 lookup " + table + " " + variant + " native reopen";
            // Conversion uses the newly created unique unit label; other grids expose the unique fixture Name.
            const gridLabel = table === "ProductUnitConversion" ? label : entityName;
            const row = page.locator(".slick-row").filter({ has: page.getByText(gridLabel, { exact: true }) });
            await row.waitFor();
            const [retrieved] = await Promise.all([
                waitResponse("/Services/MasterData/" + table + "/Retrieve"),
                row.locator(".s-EditLink:visible").first().click()
            ]);
            const reopened = await retrieved.json();
            assert.equal(retrieved.status(), 200);
            assert.equal(reopened.Error?.Code, undefined);
            const retrievedEntityId = asId(reopened.Entity.Id);
            assert.equal(retrievedEntityId, entityId, "Reopen must retrieve the same created row");
            await saveButton().waitFor();
            if (conversionParent) {
                const reopenedProduct = await selectedChoice("ProductId", conversionProduct);
                conversionParent.reopenedId = reopenedProduct.id;
                conversionParent.reopenedLabel = reopenedProduct.label;
                conversionParent.retrievedId = asId(reopened.Entity.ProductId);
                assert.equal(conversionParent.reopenedId, conversionParent.id);
                assert.equal(conversionParent.retrievedId, conversionParent.id);
            }
            for (const selection of selections) {
                currentCheck = checkName(table, selection.field, variant);
                const reopenedChoice = await selectedChoice(selection.field, label);
                const retrievedId = asId(reopened.Entity[selection.field]);
                assert.equal(reopenedChoice.id, selection.selectedId);
                assert.equal(retrievedId, selection.selectedId);
                const observation = {
                    check: currentCheck, table, variant, entityName, entityId, retrievedEntityId,
                    ...selection, postedValue: posted[selection.field], postedId: asId(posted[selection.field]),
                    reopenedId: reopenedChoice.id, reopenedLabel: reopenedChoice.label, retrievedId,
                    createRoute, createStatus: response.status(), retrieveStatus: retrieved.status(),
                    ...(conversionParent ? { conversionParent } : {})
                };
                console.log("PG02-SQL " + JSON.stringify(observation));
                const answer = await lines.next();
                assert.equal(answer.done, false, "PG02 SQL observer disconnected");
                assert.equal(JSON.parse(answer.value).ok, true, "Independent lookup SQL observation failed");
                pass(currentCheck, { observation });
            }
            await page.screenshot({ path: join(reportDirectory, table + "-" + variant + "-reopen.png") });
        }
    }
    currentCheck = "PG02 lookup browser runtime health";
    assert.deepEqual(receipt.pageErrors, []);
    assert.deepEqual(receipt.consoleErrors, []);
    pass(currentCheck, { warnings: receipt.consoleWarnings });
    receipt.status = "passed";
} catch (error) {
    receipt.failure = { check: currentCheck, detail: redact(String(error)) };
    if (authenticated) await page.screenshot({ path: join(reportDirectory, "browser-failure.png") }).catch(() => {});
    console.error("FAIL " + currentCheck + ": " + receipt.failure.detail);
    process.exitCode = 1;
} finally {
    try {
        if (browser) {
            await browser.close();
            receipt.browserClosed = true;
        }
    } finally {
        await writeFile(join(reportDirectory, "accent-lookup-browser.json"), JSON.stringify(receipt, null, 2) + "\n");
        reader.close();
        process.stdin.destroy();
    }
}

function redact(value) { return value.replaceAll(password, "[redacted]"); }
function pass(check, data = {}) {
    receipt.checks.push({ check, status: "passed", ...data });
    console.log("PASS " + check);
}
function asId(value) {
    assert.ok(typeof value === "number" || (typeof value === "string" && /^[1-9]\d*$/.test(value)), "Expected native integer identity");
    const id = Number(value);
    assert.ok(Number.isSafeInteger(id) && id > 0 && id <= 2147483647);
    return id;
}
function checkName(table, field, variant) { return "PG02 lookup " + table + "/" + field + "/" + variant; }
function input(field) { return page.locator('input[name="' + field + '"]:visible'); }
function saveButton() { return page.locator(".save-and-close-button:visible"); }
async function openPage(table) {
    const path = "MasterData/" + table;
    await page.goto(new URL(path, url).href);
    assert.equal(new URL(page.url()).pathname, "/" + path);
    assert.equal(await page.locator("html").getAttribute("lang"), "vi-VN");
    await page.locator(".slick-header-columns .slick-header-column").first().waitFor();
}
async function openLookup(field) {
    await page.locator(".field." + field + " .select2-choice:visible").click();
    return page.locator(".select2-drop:visible");
}

// Native Select2 retains its old results while the new term is debounced.
// Waiting for expected label presence alone accepts the old, unfiltered list.
// Observe the replacement of a previously rendered native result and the
// loading marker clearing, then assert the entire visible result multiset.
// Even when initial and searched labels are identical, require a new render.
async function completeLookupSearch(dropdown, term, expected) {
    const search = dropdown.locator(".select2-input:visible");
    const idle = dropdown.locator(".select2-input:visible:not(.select2-active)");
    const labels = dropdown.locator(".select2-result-label:visible");
    await idle.waitFor();
    await labels.first().waitFor();
    assert.equal(await search.inputValue(), "", "Native lookup must start with an empty search");
    assert.equal(await dropdown.locator(".select2-more-results:visible").count(), 0, "Unexpected initial pagination in small fixture");
    const before = await labels.first().elementHandle();
    assert.ok(before, "Initial native result missing");
    try {
        await search.fill(term);
        const replaced = await page.waitForFunction(old => !old.isConnected, before, { timeout: 8000 });
        await replaced.dispose();
        await idle.waitFor();
        assert.equal(await search.inputValue(), term, "Native search term changed");
        assert.equal(await dropdown.locator(".select2-more-results:visible, .select2-no-results:visible, .select2-ajax-error:visible, .select2-searching:visible").count(), 0, "Incomplete or failed native lookup results");
        const options = await labels.allInnerTexts();
        assert.deepEqual(options.slice().sort(), expected.slice().sort(), "Exact native dropdown options");
        return options;
    } finally {
        await before.dispose();
    }
}
// Match the complete native result label, not a nested .select2-match
// highlight. Exact duplicate option labels still fail Playwright strict mode.
function exactOption(dropdown, label) {
    const escaped = label.replace(/[.*+?^$(){}|[\]\\]/g, "\\$&");
    return dropdown.locator(".select2-result-label:visible").filter({ hasText: new RegExp("^" + escaped + "$") });
}
async function selectConversionProduct(variant) {
    const dropdown = await openLookup("ProductId");
    // Both names come from the preceding decimal slice. Keep the actual prefix
    // collision in the regression; do not remove or rename the competing record.
    const expected = [conversionProduct, conversionProduct + " English"];
    const options = await completeLookupSearch(dropdown, conversionProduct, expected);
    await page.screenshot({ path: join(reportDirectory, "ProductUnitConversion-ProductId-" + variant + "-options.png") });
    await exactOption(dropdown, conversionProduct).click();
    const selected = await selectedChoice("ProductId", conversionProduct);
    return { options, ...selected };
}
async function selectedChoice(field, expectedLabel) {
    const chosen = page.locator(".field." + field + " .select2-chosen:visible");
    await chosen.filter({ hasText: expectedLabel }).waitFor();
    const label = await chosen.innerText();
    assert.equal(label, expectedLabel);
    // Read, never set, the underlying native form value.
    const id = asId(await page.locator('.field.' + field + ' input[name="' + field + '"]').inputValue());
    return { id, label };
}
function waitResponse(route) {
    return page.waitForResponse(candidate => new URL(candidate.url()).pathname === route &&
        candidate.request().method() === "POST", { timeout: 8000 });
}
async function service(table, action, body) {
    const cookie = (await page.context().cookies(url.href)).find(value => value.name === "CSRF-TOKEN");
    const response = await page.request.post(new URL("Services/MasterData/" + table + "/" + action, url).href, {
        headers: { "X-CSRF-TOKEN": decodeURIComponent(cookie.value) }, data: body, timeout: 8000
    });
    const result = await response.json();
    assert.equal(response.status(), 200);
    assert.equal(result.Error?.Code, undefined);
    return result;
}
