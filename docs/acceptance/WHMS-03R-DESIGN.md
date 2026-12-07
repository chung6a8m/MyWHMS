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
- Goods Receipt and Sales Delivery keep a versioned session entry keyed by authenticated user ID, namespace, document and action. The browser clears it after a matching command receipt or authorized inspection. A validation exception carries a structured marker and still goes through Serenity's transaction rollback. Inspection uses the same commercial and inventory scope checks before comparing revision, committed operation and reversal reason. An unscoped entry from 1100 can be inspected and, while the original revision is still eligible, explicitly replaced under the current account. The dialog retains the earlier tuple until the shared revision and binding establish its disposition.
- Migration 1200 seals sales-owned reservation quantities when the release action is set. The release sets that marker after updating the allocations and stock balance. The sales parent still checks the terminal facts while holding its existing lifecycle lock. Migration validation rejects existing terminal rows with an inconsistent release marker, positive remainder, or released quantity that disagrees with effective posted delivery quantities.

Qualification uses committed inputs, an archive publish per revision, and disposable LocalDB instances. The staged inventory test preserves existing upgrade stages before applying 1200 to a populated 1100 schema. The final evidence records exact tested revisions, results and remaining coverage. Hosted CI remediation and WHMS-04 implementation are outside the increment.

## Round-one review remediation

The reviewed PR HEAD is `c04c1ec1a53778d331e556cc1cfa5c1c4b81c33f` with application publish `c9c1306b55bea91181090efc71b2389927f59d8b`. The original candidate results are retained as history.

| Finding | Repair and verification |
|---|---|
| F16-LEGACY-REC | After scoped inspection returns Unknown for the displayed revision, offer explicit replacement under the signed-in account. Send a new operation ID against the same input revision using the existing Post or Reverse command. The authoritative document lock and operation binding allow one winner even if the earlier request arrives late. Keep the legacy tuple while neither outcome has been established. A replacement Reverse requires a freshly entered reason. Verify never-sent and late-arriving originals for both actions and both document types. |
| F16-STALE-UNLOCK | Retire the source lookup when the acknowledged command begins its refresh. The old generation loses its snapshot and cannot update the old render. Verify a committed Cancel with a failed refresh followed by the old parent response and a successful reload by acknowledged document ID. |
| F16-UPGRADE-SEAL | Extend unreleased migration 1200 to compare consumed quantity implied by each allocation against exact effective posted delivery lines. Reject drift before installing either guard. Stage release-only drift on populated 1100 with triggers enabled, check failure, version history and unchanged fingerprints, then upgrade the intact fixture. |

## Final disposition — 2026-12-07

**CLOSED (LOCAL VERIFIED / OWNER ACCEPTED) — 2026-12-07.** [independent static review round 2](https://github.com/chung6a8m/MyWHMS/pull/16#pullrequestreview-6219139130) at `47a300b3e403b8155f27fba2dfe1db9c0130604a` accepted F16-LEGACY-REC, F16-STALE-UNLOCK and F16-UPGRADE-SEAL as FIXED, closing the remaining gaps in F03-01, F03-03 and F03-04; F03-02 was already accepted through static review in round 1. No additional actionable findings in the remediation delta. The Owner accepted this scope on the local qualification and committed evidence basis. See the [closeout receipt](evidence/WHMS-03R-CLOSEOUT.md); no new runtime qualification or hosted CI PASS is claimed.
