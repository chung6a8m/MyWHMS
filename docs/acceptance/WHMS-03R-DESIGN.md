# WHMS-03R commercial workflow hardening

Reviewed baseline `f64f199ec3286f21bceede72b3b7b4a09c039ee7` incorporates both locally accepted commercial increments. Source mapping follows the [purchase](WHMS-03A-DESIGN.md) and [sales](WHMS-03B-DESIGN.md) evidence at Indotalent pin `10d2fb5782cc1a371040a88f02de265c455dd643`. This increment hardens MyWHMS document boundaries under Q-05, Q-08, Q-10 and Q-12.

| Finding | Baseline counterexample | Repair and qualification |
|---|---|---|
| F03-01 | Confirm uses the previous revision and ignores unsaved input. Save locks buttons while other inputs remain editable. | Compare canonical draft input, guard transitions and departure, and lock controls until a command and its refresh finish. Run Chrome against each order and stock document. |
| F03-02 | A pending source-order read leaves the previous order's line choices reachable. Line IDs may repeat between orders. | Invalidate source selections immediately. Bind eligible choices to parent ID and lookup generation. Require explicit discard before leaving an edited source. Test with controlled Chrome request barriers. |
| F03-03 | A losing or rejected operation keeps an immutable pending tuple forever. Malformed storage can interrupt rendering. | Keep the exact tuple across uncertain responses. Resolve it using a scoped server comparison of revision and committed binding, preserving exact replay. Run loss, rollback, competing-session and reload cases. |
| F03-04 | Direct SQL can reintroduce a positive remaining reservation after terminal release or change the release action. | Seal sales reservations on release with forward migration 1200. Qualify real SQL guards and independent oracle mutations in separate fixtures. |

Save Draft and Confirm remain separate. A dirty transition tells the user to save or continue editing. Closing the dialog or changing a selected source with edits offers explicit discard. Source lookup completion never replaces a newer selection. Stock recovery leaves warehouse checks authoritative in the same scope as the command.

Qualification uses committed inputs, an archive publish per revision, and disposable LocalDB instances. The staged inventory test preserves existing upgrade stages before applying 1200 to a populated 1100 schema. The final evidence records exact tested revisions, results and remaining coverage. Hosted CI remediation and WHMS-04 implementation are outside the increment.
