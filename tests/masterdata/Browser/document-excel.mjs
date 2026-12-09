import assert from "node:assert/strict";
import { readFile } from "node:fs/promises";
import { join } from "node:path";

export async function documentListWorkbook(page, route, kind, number, artifactRoot, tag = kind) {
    const key = `/Services/${route}/List`;
    const initial = page.waitForResponse(response => response.url().endsWith(key));
    await page.goto(new URL(`/${route}`, page.url()).href);
    assert.equal((await initial).status(), 200);
    const filtered = page.waitForResponse(response => response.url().endsWith(key) &&
        response.request().postDataJSON().ContainsText === number);
    await page.locator("input.s-QuickSearchInput").fill(number);
    assert.equal((await filtered).status(), 200);
    const language = await page.locator("html").getAttribute("lang");
    const button = page.locator(".s-Toolbar .export-xlsx-button");
    const title = language === "vi-VN" ? "Xuất danh sách chứng từ XLSX" : "Export documents XLSX";
    assert.ok((await button.innerText()).includes(title));
    await workbook(page, button, kind, "ListExcel", artifactRoot, `${tag}-list`, request => assert.equal(request.ContainsText, number));
}

export async function documentLineWorkbook(page, kind, id, artifactRoot, tag = kind, revision) {
    const language = await page.locator("html").getAttribute("lang");
    const label = revision
        ? (language === "vi-VN" ? `Xuất phiếu nhận, phiên bản ${revision}` : `Export receipt, revision ${revision}`)
        : (language === "vi-VN" ? "Xuất dòng đã lưu XLSX" : "Export saved lines XLSX");
    const button = page.locator(".modal.show").last().getByRole("button", { name: label, exact: true });
    await workbook(page, button, kind, "DetailExcel", artifactRoot, `${tag}-lines`, request => {
        assert.equal(request.Id, id);
        assert.equal(request.Revision, revision);
    });
}

async function workbook(page, control, kind, action, artifactRoot, tag, verify) {
    const suffix = `/Services/Reports/WarehouseDocumentExport/${kind}/${action}`;
    const [request, file] = await Promise.all([
        page.context().waitForEvent("request", request => new URL(request.url()).pathname.endsWith(suffix)),
        page.waitForEvent("download"),
        control.click()
    ]);
    const submitted = JSON.parse(new URLSearchParams(request.postData()).get("request"));
    verify(submitted);
    assert.equal(file.suggestedFilename(), `${kind}-${action === "ListExcel" ? "Documents" : "Lines"}.xlsx`);
    assert.equal(await file.failure(), null);
    const filename = join(artifactRoot, `${tag}.xlsx`);
    await file.saveAs(filename);
    const bytes = await readFile(filename);
    assert.deepEqual([...bytes.subarray(0, 4)], [0x50, 0x4b, 0x03, 0x04]);
}
