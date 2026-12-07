# WHMS-04B adjustments and scrap entry

WHMS-04A is [closed locally](WHMS-04A.md) and merged through [PR #17](https://github.com/chung6a8m/MyWHMS/pull/17). This increment applies the existing Owner decisions Q-04, Q-06, Q-07, Q-08 and Q-10. [Owner decisions](../decisions/OWNER_DECISIONS.md)

## Pinned upstream behavior

The local-only Indotalent checkout is commit `10d2fb5782cc1a371040a88f02de265c455dd643`, tree `eed9d1e51592cfaabb3b21ff1f42a8f9f98991d1`. The three source types have distinct audit identifiers and signed movements.

| Source paths in the local checkout | Observed behavior |
|---|---|
| `Core/Domain/Entities/PositiveAdjustment.cs`, `NegativeAdjustment.cs`, `Scrapping.cs` and their command folders under `Core/Application/Features/*Manager/Commands/` | Separate document numbers, dates, descriptions and status propagation. Adjustment lines identify warehouses independently. Scrap chooses a warehouse on its header. |
| `Core/Application/Features/InventoryTransactionManager/InventoryTransactionService.PositiveAdjustment.cs`, `.NegativeAdjustment.cs`, `.Scrapping.cs` and the shared `InventoryTransactionService.cs` | Adjustment increase is inbound. Adjustment decrease and scrap are outbound. Each has a distinct inventory source and counterpart warehouse. Upstream movement input supplies no acquisition price. |
| `Presentation/ASPNET/BackEnd/Controllers/PositiveAdjustmentController.cs`, `NegativeAdjustmentController.cs`, `ScrappingController.cs` and matching list and detail pages | The source exposes separate document, detail and line workflows. The [source inventory](../porting/INDOTALENT_SOURCE.tsv) lists the routes. |

## Implementation contract

- Expose three kinds in a native stock adjustment module. Give each kind its own numbering sequence and stock operation source. Keep the adjustment warehouse on each line and one warehouse for all scrap lines. Enforce permission and all affected warehouse scopes, including both saved and proposed warehouses on draft edits and all warehouse scopes on authorized reads and exact command replays.
- Reuse Draft, Confirmed, Posted, Cancelled and Reversed. Confirmation freezes the input unit and quantity, base unit, exact factor and base quantity. Positive adjustments accept an explicit six-place acquisition cost per base unit, including zero, and freeze it at confirmation. Post positive stock as an ordinary Q-06 receipt including applicable deficit settlement.
- Negative adjustment and scrap issue at moving average. Guard reservations on both. Only a negative adjustment with the Q-04 reason, separate permission and applicable policy can create or deepen a deficit. The ordinary stock post remains sufficient for an authorized non-deficit decrease.
- Record document number, kind, optional source reason, actor, action, timestamp and revision. Bind posting and reversal to the managed operation. Save the lifecycle audit in the same transaction and preserve it on exact retries. Reverse the entire original movement set under Q-10.

## Planned acceptance

| Case | Evidence |
|---|---|
| 04B-VAL/UOM | Exact multi-warehouse positive adjustment from alternate UOM, explicit zero cost, missing price rejection, frozen price and conversion after edit or deletion. Independent SQL quantity, values and reconstruction of persisted operation facts. |
| 04B-NEG/REV | Deny shortage by default, require Q-04 policy, reason and dedicated permission to deepen a deficit, protect reserves even when negative is enabled and reject scrap deficit regardless of policy. Verify moving average, ordinary positive settlement and whole-operation compensation with shared guards. |
| 04B-SEC/STATE | Scope each line on create, retained and proposed routes on update, and the entire document on list, retrieve, lifecycle commands, inspection and replay. Apply permissions and revision checks. Verify Confirm/Cancel and distinct operation source identifiers. |
| 04B-TXN/REC | Inject an audit failure after the core stock action and confirm the outer transaction retains no stock or audit effect. Compete two outflows for the same stock and verify one result per operation. Replay exact requests after a new process and ensure no duplicate audit. |
| 04B-MIG/UI | Run fresh, populated 1400 upgrade, repeat and the inherited core and commercial fixtures. Exercise Vietnamese and English screens, exact decimal input and browser recovery, and compare movements against independent SQL. |
