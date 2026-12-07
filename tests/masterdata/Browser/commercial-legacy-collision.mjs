import assert from "node:assert/strict";
import { execFile } from "node:child_process";
import { randomUUID } from "node:crypto";
import { writeFile } from "node:fs/promises";
import { join } from "node:path";
import { promisify } from "node:util";

const runSql = promisify(execFile);

export async function commercialLegacyCollision(fixture) {
    const { page, confirm, reopenDocument, service, stockPath, stockDraft, createOrder, otherProduct,
        button, response, pass, base, accountId } = fixture;
    const namespace = stockPath.split("/")[1];
    const sales = namespace === "SalesDelivery";
    const evidencePath = join(process.env.MYWHMS_BROWSER_REPORT, sales ? "sales" : "purchasing", "f20-legacy-collision.json");
    const cases = [];
    const checkOutcome = () => button("Kiểm tra kết quả").click();
    const busy = () => page.locator('.modal [aria-busy="false"]').waitFor();
    const replace = () => button("Thay thế thao tác cũ");
    const countPath = "StockCounts/StockCount";
    const { EntityId: warehouse } = await service("MasterData/Warehouse", "Create", { Entity: { Name: `F20 audit-only ${namespace}` } });
    const count = await service(countPath, "Create", { WarehouseId: warehouse, DocumentDate: "2026-12-07",
        Lines: [{ ProductId: otherProduct, UnitMeasureId: base, CountedQuantity: "0" }] });
    const counted = await service(countPath, "Confirm", { Id: count.Id, Revision: count.Revision });
    const consumed = randomUUID();
    await service(countPath, "Post", { Id: counted.Id, Revision: counted.Revision, OperationId: consumed });

    try {
        for (const earlierCommitted of [false, true]) {
            const parent = await createOrder(otherProduct);
            const draft = await service(stockPath, "Create", stockDraft(parent.Id));
            const ready = await service(stockPath, "Confirm", { Id: draft.Id, Revision: draft.Revision });
            const earlier = { Id: ready.Id, Revision: ready.Revision, OperationId: randomUUID() };
            const legacyKey = `MyWHMS.${namespace}.${ready.Id}.Post`;
            const pendingKey = `MyWHMS.StockOperation.v1.${accountId}.${namespace}.${ready.Id}.Post`;
            const storage = () => page.evaluate(([legacy, pending]) => ({
                legacy: JSON.parse(sessionStorage.getItem(legacy)), pending: JSON.parse(sessionStorage.getItem(pending))
            }), [legacyKey, pendingKey]);
            const snapshot = () => readCommercialFacts(ready.Id, consumed);
            const trace = { earlierCommitted, earlier, inspections: [] };
            cases.push(trace);
            await page.evaluate(([key, value]) => sessionStorage.setItem(key, JSON.stringify(value)), [legacyKey, earlier]);
            await reopenDocument(stockPath, ready.Id);
            const initial = response(stockPath, "InspectPost");
            await checkOutcome();
            trace.firstInspection = await readReply(await initial);
            assert.deepEqual(trace.firstInspection.request, earlier);
            assert.equal(trace.firstInspection.body.Outcome, "Unknown");
            await busy();
            trace.beforeReplacement = await storage();
            assert.deepEqual(trace.beforeReplacement, { legacy: earlier, pending: null });
            trace.beforeSql = await snapshot();
            assert.equal(trace.beforeSql.document.State, 2);
            assert.equal(String(trace.beforeSql.document.Revision), ready.Revision);
            assert.deepEqual(trace.beforeSql.operations, []);
            assert.deepEqual(trace.beforeSql.ledger, []);
            assert.deepEqual(trace.beforeSql.receiptAmounts, []);
            assert.equal(trace.beforeSql.countAudit.length, 1);
            assert.equal(trace.beforeSql.countAudit[0].Action, "Post");
            assert.equal(trace.beforeSql.countAudit[0].VarianceDocumentId, null);
            assert.deepEqual(trace.beforeSql.consumedOperations, []);

            await page.evaluate(value => {
                const original = crypto.randomUUID.bind(crypto);
                crypto.randomUUID = () => { crypto.randomUUID = original; return value; };
            }, consumed);
            await page.route(`**/Services/${stockPath}/Post`, async route => {
                const reply = await route.fetch();
                trace.rejection = { request: route.request().postDataJSON(), status: reply.status(), body: await reply.json() };
                await route.abort();
            }, { times: 1 });
            const lost = page.waitForEvent("requestfailed", { predicate: request => request.url().endsWith(`/Services/${stockPath}/Post`) });
            await replace().click();
            await confirm();
            await lost;
            const collided = { ...earlier, OperationId: consumed };
            assert.deepEqual(trace.rejection.request, collided);
            assert.equal(trace.rejection.status, 400);
            assert.equal(trace.rejection.body.Error.Code, "InventoryReplayConflict");
            assert.equal(trace.rejection.body.Error.Arguments, "MyWHMS.StockOperationRejected.v1");
            trace.afterRejectedSql = await snapshot();
            assert.deepEqual(trace.afterRejectedSql, trace.beforeSql);

            if (earlierCommitted) trace.originalCommit = await service(stockPath, "Post", earlier);
            trace.beforeReopenInspectionSql = await snapshot();
            await reopenDocument(stockPath, ready.Id);
            trace.afterReload = await storage();
            assert.deepEqual(trace.afterReload.legacy, earlier);
            assert.deepEqual(trace.afterReload.pending?.request, collided);
            const onResponse = item => {
                if (item.url().endsWith(`/Services/${stockPath}/InspectPost`)) trace.inspections.push(readReply(item));
            };
            page.on("response", onResponse);
            const refreshed = response(stockPath, "Retrieve");
            try {
                await checkOutcome();
                trace.refresh = await readReply(await refreshed);
                await busy();
            } finally {
                page.off("response", onResponse);
                trace.inspections = await Promise.all(trace.inspections);
                trace.afterInspection = await storage();
            }
            const priorOutcome = earlierCommitted ? "Committed" : "Unknown";
            assert.deepEqual(trace.afterInspection, { legacy: earlierCommitted ? null : earlier, pending: null },
                `F20-01 ${namespace} retained the wrong tuples after the replacement conflict`);
            assert.deepEqual(trace.inspections.map(item => [item.request, item.status, item.body.Outcome]),
                [[collided, 200, "Conflicted"], [earlier, 200, priorOutcome]], `F20-01 ${namespace} must inspect each tuple independently`);
            assert.equal(trace.refresh.body.Entity.State, earlierCommitted ? 3 : 2);
            trace.afterInspectionSql = await snapshot();
            assert.deepEqual(trace.afterInspectionSql, trace.beforeReopenInspectionSql);

            let winner = earlier;
            if (!earlierCommitted) {
                const repeatLegacy = response(stockPath, "InspectPost");
                await checkOutcome();
                trace.reauthorize = await readReply(await repeatLegacy);
                assert.deepEqual(trace.reauthorize.request, earlier);
                assert.equal(trace.reauthorize.body.Outcome, "Unknown");
                await replace().waitFor();
                const posted = response(stockPath, "Post");
                await replace().click();
                await confirm();
                trace.freshCommit = await readReply(await posted);
                assert.equal(trace.freshCommit.status, 200);
                winner = trace.freshCommit.request;
                assert.equal(winner.Revision, earlier.Revision);
                assert.notEqual(winner.OperationId, earlier.OperationId);
                assert.notEqual(winner.OperationId, consumed);
                await busy();
                trace.losingEarlier = await service(stockPath, "Post", earlier, "InventoryReplayConflict");
            }
            trace.settledStorage = await storage();
            assert.deepEqual(trace.settledStorage, { legacy: null, pending: null });
            trace.beforeReplaySql = await snapshot();
            trace.replay = await service(stockPath, "Post", winner);
            assert.equal(trace.replay.Replayed, true);
            assert.equal(trace.replay.OperationId, winner.OperationId);
            const revision = String(BigInt(ready.Revision) + 1n);
            assert.equal(trace.replay.Revision, revision);
            trace.afterReplaySql = await snapshot();
            assert.deepEqual(trace.afterReplaySql, trace.beforeReplaySql);
            assert.deepEqual(trace.afterReplaySql.document, { State: 3, Revision: Number(revision), PostedOperationId: winner.OperationId });
            assert.deepEqual(trace.afterReplaySql.operations, [{ OperationId: winner.OperationId }]);
            assert.deepEqual(trace.afterReplaySql.ledger, [{ QuantityDelta: sales ? -1 : 1, ValueDelta: sales ? -8 : 8 }]);
            assert.deepEqual(trace.afterReplaySql.receiptAmounts, sales ? [] : [{ Amount: 8 }]);
            const originalBalance = trace.beforeSql.balances[0] ?? { OnHandQuantity: 0, InventoryValue: 0, ReservedQuantity: 0 };
            const sign = sales ? -1 : 1;
            assert.deepEqual(trace.afterReplaySql.balances, [{ OnHandQuantity: originalBalance.OnHandQuantity + sign,
                InventoryValue: originalBalance.InventoryValue + 8 * sign,
                ReservedQuantity: originalBalance.ReservedQuantity - (sales ? 1 : 0) }]);
            assert.deepEqual(trace.afterReplaySql.reservations, sales ? [{ RemainingQuantity: 1, ReleasedQuantity: 0 }] : []);
            assert.deepEqual(trace.afterReplaySql.countAudit, trace.beforeSql.countAudit);
            assert.deepEqual(trace.afterReplaySql.consumedOperations, []);
            pass(`F20-01 ${namespace} replacement collision with earlier ${priorOutcome}`, { earlier, collided, winner, revision });
        }
    } finally {
        await writeFile(evidencePath, JSON.stringify(cases, null, 2));
    }
}

async function readReply(item) {
    return { request: item.request().postDataJSON(), status: item.status(), body: await item.json() };
}

async function readCommercialFacts(id, consumed) {
    const connection = process.env.MYWHMS_MASTERDATA_SQL ?? "";
    const isolated = connection.match(/^Server=(\(localdb\)\\MyWhms01B_[0-9a-f]{32});Database=MasterDataFresh;Integrated Security=true;Encrypt=false$/);
    assert.ok(isolated, "F20-01 SQL observations require the disposable MasterDataFresh fixture");
    assert.match(id, /^[1-9]\d{0,18}$/);
    assert.match(consumed, /^[0-9a-f-]{36}$/);
    const { stdout } = await runSql("sqlcmd", ["-S", isolated[1], "-d", "MasterDataFresh", "-E", "-C", "-b", "-Q", `
        SET NOCOUNT ON;
        DECLARE @id bigint = ${id}, @consumed uniqueidentifier = '${consumed}';
        DECLARE @facts nvarchar(max) = (SELECT
          JSON_QUERY((SELECT State, Revision, LOWER(CONVERT(char(36), PostedOperationId)) AS PostedOperationId FROM dbo.InventoryDocument WHERE Id = @id
            FOR JSON PATH, WITHOUT_ARRAY_WRAPPER, INCLUDE_NULL_VALUES)) AS document,
          JSON_QUERY(COALESCE((SELECT LOWER(CONVERT(char(36), OperationId)) AS OperationId FROM dbo.InventoryOperation WHERE SourceNamespace = 1 AND DocumentId = @id
            ORDER BY OperationId FOR JSON PATH), '[]')) AS operations,
          JSON_QUERY(COALESCE((SELECT movement.QuantityDelta, movement.ValueDelta FROM dbo.InventoryLedger AS movement
            JOIN dbo.InventoryOperation AS operation ON operation.OperationId = movement.OperationId
            WHERE operation.SourceNamespace = 1 AND operation.DocumentId = @id ORDER BY movement.Id FOR JSON PATH), '[]')) AS ledger,
          JSON_QUERY(COALESCE((SELECT Amount FROM dbo.InventoryDocumentReceiptAmount WHERE DocumentId = @id
            ORDER BY LineId FOR JSON PATH), '[]')) AS receiptAmounts,
          JSON_QUERY(COALESCE((SELECT balance.OnHandQuantity, balance.InventoryValue, balance.ReservedQuantity
            FROM dbo.InventoryDocumentLine AS line JOIN dbo.InventoryBalance AS balance
                ON balance.WarehouseId = line.WarehouseId AND balance.ProductId = line.ProductId
            WHERE line.DocumentId = @id ORDER BY line.LineId FOR JSON PATH, INCLUDE_NULL_VALUES), '[]')) AS balances,
          JSON_QUERY(COALESCE((SELECT reservation.RemainingQuantity, reservation.ReleasedQuantity
            FROM dbo.SalesDelivery AS delivery JOIN dbo.SalesOrder AS sales ON sales.Id = delivery.SalesOrderId
            JOIN dbo.InventoryReservation AS reservation ON reservation.OrderId = sales.ReservationOrderId
            WHERE delivery.DocumentId = @id ORDER BY reservation.LineId FOR JSON PATH), '[]')) AS reservations,
          JSON_QUERY(COALESCE((SELECT * FROM dbo.StockCountAudit WHERE OperationId = @consumed FOR JSON PATH, INCLUDE_NULL_VALUES), '[]')) AS countAudit,
          JSON_QUERY(COALESCE((SELECT OperationId FROM dbo.InventoryOperation WHERE OperationId = @consumed FOR JSON PATH), '[]')) AS consumedOperations
        FOR JSON PATH, WITHOUT_ARRAY_WRAPPER);
        IF DATALENGTH(@facts) > 8000 THROW 51989, 'Commercial fixture receipt exceeds the SQL output limit.', 1;
        PRINT @facts;
    `], { timeout: 15000, windowsHide: true });
    return JSON.parse(stdout.trim());
}
