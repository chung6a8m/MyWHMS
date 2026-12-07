# WHMS-04A transfer entry

WHMS-03R is [closed](evidence/WHMS-03R-CLOSEOUT.md). The Owner [approved Q-09 and the transfer-specific Q-10 rules](../decisions/OWNER_DECISIONS.md#whms-04a-transfer-approved-2026-12-07) on 2026-12-07. The [local acceptance receipt](WHMS-04A.md) records the verified outcomes.

## Source mapping

Reviewed the read-only Indotalent checkout at commit `10d2fb5782cc1a371040a88f02de265c455dd643`, tree `eed9d1e51592cfaabb3b21ff1f42a8f9f98991d1`, matching the [local-only pin](../../vendor/baselines.lock.json). Record `04A-TRANSFER-01` in the [parity matrix](../porting/FEATURE_PARITY_MATRIX.md) remains at ANALYZED.

| Source paths in the local checkout | Observed behavior |
|---|---|
| `Core/Domain/Entities/TransferOut.cs`, `TransferIn.cs` and `Core/Application/Features/TransferOutManager/Commands/CreateTransferOut.cs`, `TransferInManager/Commands/CreateTransferIn.cs` | The release identifies the source and destination warehouses. The receipt links to the release and initially copies the release's physical-product movements. |
| `Core/Application/Features/InventoryTransactionManager/InventoryTransactionService.TransferOut.cs`, `InventoryTransactionService.TransferIn.cs`, `InventoryTransactionService.cs` | The outbound movement is an issue at the source. The inbound movement derives its warehouse from the linked release's destination. Processing assigns the system transfer warehouse as the route counterparty. The movement handlers also expose line edits and deletion. |
| `Presentation/ASPNET/BackEnd/Controllers/TransferOutController.cs`, `TransferInController.cs`, `InventoryTransactionController.cs` and `Presentation/ASPNET/FrontEnd/Pages/TransferOuts/`, `TransferIns/` | Separate transfer-out and transfer-in list, detail, document and line actions. The [source inventory](../porting/INDOTALENT_SOURCE.tsv) records the routes and pages. |

MyWHMS uses the existing immutable ledger, transaction-bound warehouse scope, exact replay and reversal contracts. In-transit quantity/value accounting, receipt limits and authorized corrections require MyWHMS acceptance cases. Upstream movement creation and routing alone do not establish those guarantees.

`python tests/porting/Test-SourceInventory.py` returned `01A-MAP-01 PASS` against this pin on 2026-12-07, with 705 metadata records across nine categories. This checks source inventory reproducibility.

## Approaches considered

| Question | Options and effects |
|---|---|
| Q-09 transfer model | The Owner chose two-stage full receipt, preserving separate release and receipt. Direct transfer would post both legs at dispatch. Partial receipt would also need per-line remaining quantity and value, allocation rounding and a policy for unresolved remainders. |
| Q-09 warehouse scope | The Owner chose both warehouses for each action. Separate scoped roles for dispatch and receipt would require phase-specific document visibility. |
| Q-09 destination deficits | The Owner chose to reject receipt into a deficit. Q-06 settlement would introduce a separate linked value adjustment at the destination. |
| Transfer-specific Q-10 | The Owner chose whole receipt reversal before dispatch reversal, applying all shared Q-10 guards. A reversed receipt restores its original quantity and value in transit. |

## Implementation design

- Use one warehouse transfer record with separate immutable dispatch and receipt stock operations. The transfer advances from Draft to Confirmed to Dispatched to Received. Cancel ends a Draft or Confirmed transfer. Reverse Receipt restores Dispatched and allows a later full receipt. Reverse Dispatch ends the transfer in Reversed. Receipt preparation and posting run in one transaction and leave no intermediate editable receipt.
- Capture each line's input quantity and UOM, exact factor, base unit and base quantity at transfer confirmation. Dispatch posts from those snapshots. Receipt copies them and carries the exact absolute value from each immutable dispatch ledger line. If a receipt document date is omitted, use the trusted current company business date. Shared stock posting retains its existing separate server timestamp and posting business date.
- Represent transit for a transfer as the effective dispatched ledger lines while no effective receipt exists. This preserves route-level quantity and value independently of unrelated transfers and keeps transit outside the warehouse stock and reservation pools. A deficit rejection leaves transit in place. Once the destination can accept receipt, the operator can retry at the same revision. Dispatch reversal remains subject to Q-10.
- Lock the transfer and validate both scopes in the same unit of work for mutations and operation checks. Use shared stock-document authorization and ledger locking for both stages. Keep transfer state, stock operations, exact command receipts, and any related links atomic. Read scopes apply to both warehouses before returning transfer data.
- Preserve the input revision, action, operation GUID, and any normalized reason or supplied receipt date in the durable command receipt. Return the historical resulting state and revision for an authorized exact retry. Expose inspection for lost responses and a native Serenity page for authorized operators in Vietnamese and English.

## Planned acceptance cases

Run against isolated real SQL, with an independent ledger and balance oracle and authenticated HTTP/browser coverage of the exposed workflow. See the [local acceptance receipt](WHMS-04A.md) for the executed qualification.

| Case | Expected behavior to verify |
|---|---|
| 04A-VAL-01 | Seed 3 base units at source with exact value 100.000000 and an empty destination. Transfer all 3. Source ends at 0/0.000000 and destination at 3/100.000000, including when the descriptive cost is 33.333333. The same 3/100.000000 is in transit between the two commits and is exhausted on receipt. Verify existing valued destination stock incorporates the transferred amount at its serialized posting position. |
| 04A-VAL-02/03 | Reject a dispatch whose exact rounded issue amount would exceed the supported receipt cost. Receipt of 100,000,000 units with exact value 100,000,000,000,000,000,000 must succeed without overflow in the SQL binding or reconciliation query. |
| 04A-QTY-01 | Reject a same-warehouse transfer, a nonphysical product, and a source issue that would consume another document's reservation or create a deficit. Confirm the approved receipt limits and destination deficit behavior. Verify quantity and authoritative value across all affected positions. |
| 04A-UOM-01 | Persist input quantity/unit, base unit, exact factor and base quantity on confirmation. Change or delete the alternate conversion and post using the persisted quantities. A failed confirmation leaves no frozen facts. |
| 04A-SEC-01 | Exercise action permissions and the approved warehouse scopes for list, retrieve, lookup, save, confirm, post, cancel, reverse, inspection and exact replay wherever exposed. Include missing permission, wrong warehouse, same-session revocation and a warehouse-grant race. |
| 04A-TXN-01 | Inject failure after an inventory write and before the document transition. Verify the affected stage's ledger, balances, state and any transit/receipt counters roll back together. Race an outflow with a competing reservation or transfer and check deterministic lock order for opposite transfer directions. |
| 04A-REV-01 | Verify whole-operation compensation preserves original signed quantity/value and rejects later effective stock valuation, reservation violation and deficit recreation. For separate stages verify the approved dependency and receipt-order guards. |
| 04A-REC-01 | Lose the response after commit, restart and retry with the original command revision and operation ID. Verify one effect and the original receipt, including after reversal. A different revision, operation ID or normalized reversal reason must follow the shared conflict rules. |
| 04A-MIG-UI-01 | Verify fresh, populated upgrade and repeat migration. Exercise the approved workflow through native Serenity UI in vi/en and confirm independent SQL outcomes. Preserve the applicable WHMS-03R and Inventory Core regressions. |
