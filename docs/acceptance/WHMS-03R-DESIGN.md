# WHMS-03R commercial workflow hardening

Reviewed baseline `f64f199ec3286f21bceede72b3b7b4a09c039ee7` incorporates both locally accepted commercial increments. Source mapping follows the [purchase](WHMS-03A-DESIGN.md) and [sales](WHMS-03B-DESIGN.md) evidence at Indotalent pin `10d2fb5782cc1a371040a88f02de265c455dd643`. This increment hardens MyWHMS document boundaries under Q-05, Q-08, Q-10 and Q-12.

| Finding | Baseline counterexample | Repair and qualification |
|---|---|---|
| F03-01 | Confirm uses the previous revision and ignores unsaved input. Save locks buttons while other inputs remain editable. | Compare canonical draft input, guard transitions and departure, and lock controls until a command and its refresh finish. Run Chrome against each order and stock document. |
| F03-02 | A pending source-order read leaves the previous order's line choices reachable. Line IDs may repeat between orders. | Invalidate source selections immediately. Bind eligible choices to parent ID and lookup generation. Require explicit discard before leaving an edited source. Test with controlled Chrome request barriers. |
| F03-03 | A losing or rejected operation keeps an immutable pending tuple forever. Malformed storage can interrupt rendering. | Keep the exact tuple across uncertain responses. Resolve it using a scoped server comparison of revision and committed binding, preserving exact replay. Run loss, rollback, competing-session and reload cases. |
| F03-04 | Direct SQL can reintroduce a positive remaining reservation after terminal release or change the release action. | Seal sales reservations on release with forward migration 1200. Qualify real SQL guards and independent oracle mutations in separate fixtures. |

Save Draft and Confirm remain separate. A dirty transition tells the user to save or continue editing. Closing the dialog or changing a selected source with edits offers explicit discard. Source lookup completion never replaces a newer selection. Stock recovery leaves warehouse checks authoritative in the same scope as the command.

## Implementation choices

- The four dialogs compare normalized draft snapshots and keep invalid text in the comparison. Controls stay inert through the asynchronous command and refresh. An acknowledged Save followed by a failed read offers a reload using the acknowledged ID so another Save cannot send an obsolete revision or repeat a create.
- Receipt and delivery choices use the confirmed parent and one lookup generation. A parent change invalidates the previous snapshot synchronously. The save handler checks that each selected source line belongs to the current snapshot, and the server still derives product and warehouse from the persisted source identity.
- Goods Receipt and Sales Delivery keep a versioned session entry keyed by authenticated user ID, namespace, document and action. The browser clears it after a matching command receipt or authorized inspection. A validation exception carries a structured marker and still goes through Serenity's transaction rollback. Inspection uses the same commercial and inventory scope checks before comparing revision, committed operation and reversal reason. An unscoped entry from 1100 permits inspection only. The dialog retains it while the outcome is unknown because the old entry cannot establish which account initiated the command.
- Migration 1200 seals sales-owned reservation quantities when the release action is set. The release sets that marker after updating the allocations and stock balance. The sales parent still checks the terminal facts while holding its existing lifecycle lock. Migration validation rejects existing terminal rows with an inconsistent release marker or positive remainder.

Qualification uses committed inputs, an archive publish per revision, and disposable LocalDB instances. The staged inventory test preserves existing upgrade stages before applying 1200 to a populated 1100 schema. The final evidence records exact tested revisions, results and remaining coverage. Hosted CI remediation and WHMS-04 implementation are outside the increment.
