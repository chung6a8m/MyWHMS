# WHMS-04R closeout — 2026-12-07

**CLOSED (LOCAL VERIFIED / OWNER ACCEPTED) — 2026-12-07.** The Owner explicitly authorized merge at the exact reviewed HEAD and closeout on reported laptop verification and independent static review round 2, excluding hosted CI. This is scoped warehouse operations hardening and returns entry readiness, not returns implementation, full functional parity or production qualification.

## Merge provenance

| Item | Value |
|---|---|
| PR | [#20](https://github.com/chung6a8m/MyWHMS/pull/20) |
| Pre-merge main | `9a25af1ee5513d07414bb5245d186e03b2462e95` |
| Initial tested revision | `93ea0aaf30e7297e5b1483f435be36abe64b29d5` |
| Follow-up tested application/fixture revision | `ad83a773517a57aada7b2cf05cf64d508954e1b1` |
| Reviewed PR HEAD | `eaa52616fcbc3407cfcbf37d81485a2861db5dfc` |
| Merge commit | `7150c5d572e3b4b06c66e19e230bdee777b7aa45` |
| Reviewed and merge Git tree | `cc7a619c4ad8074f766408893498cf7fe7bf25db` |

GitHub independently returned the two merge parents (pre-merge main and reviewed HEAD), identical reviewed/merged tree hashes, and main pointing to the merge commit immediately after merge. Draft status was cleared for the Owner-authorized merge; the merge required the exact expected HEAD. The [tested-to-reviewed comparison](https://github.com/chung6a8m/MyWHMS/compare/ad83a773517a57aada7b2cf05cf64d508954e1b1...eaa52616fcbc3407cfcbf37d81485a2861db5dfc) contains only the acceptance record and follow-up machine-readable receipt. The documentation-only closeout is not a new runtime qualification.

## Review and final dispositions

[Round 1](https://github.com/chung6a8m/MyWHMS/pull/20#pullrequestreview-6222329405) · [Round 2](https://github.com/chung6a8m/MyWHMS/pull/20#pullrequestreview-6222789471).

| Finding | Final disposition |
|---|---|
| F04-01 | FIXED — common operation identity lock and scope-first occupancy/replay checks, including audit-only count GUID collisions |
| F04-02 | FIXED — migration 1900 enforces frozen counted-key ledger watermark under transaction-owned stock locks |
| F04-03 | FIXED — independent exact count valuation, midpoint-to-even, descriptive costs and signed reversal oracle |
| F04-04 | FIXED — named historical fact fingerprints, bidirectional transfer bindings and command transition sequence |
| F04-05 | FIXED — costing/lifecycle and supporting roadmap, acceptance and parity documentation synchronized |
| F20-01 | FIXED — real Chrome regression of legacy replacement collision recovery for PurchaseReceipt and SalesDelivery, earlier tuple Unknown and Committed, with independent SQL effects and reported old-retirement mutant rejection |
| F20-02 | FIXED — explicit and omitted receipt-date fixture input anchors, historical state per action, mutation rejection and separate-process exact/changed-presence replay after upgrade |

Independent static review round 2 accepted the two follow-up findings. No new actionable findings were identified in that reviewed delta.

## Owner-accepted local qualification

| Reported local group | Result |
|---|---:|
| Fresh Inventory | 964/964 |
| Populated count upgrade | 36/36 |
| Separate-process restart/replay | 29/29 |
| Warehouse hardening | 67/67 |
| Historical count replay | 7/7 |
| Historical transfer replay | 8/8 |
| Foundation/HTTP/Chrome | 690/690 |
| Transfer binding oracle mutations | 9/9 detected (including three follow-up mutations) |

Named comparisons in the [follow-up JSON](WHMS-04R-PR20-REVIEW.json) report no prior cases lost. Four new Chrome groups exercise both modules and both legacy outcomes; the reported persisted SQL snapshots show rejection and exact replay are side-effect-free, one effective stock movement and continued audit-only GUID ownership. ExplicitDateLost and OmittedDateAdded were rejected with 51946 and HistoricalState with 51945; named fingerprints were reported preserved. Separate-process transfer replay checks exact and changed-date-presence tuples for both receipt variants after the populated upgrade through migration 1900. Independent original date presence is anchored only for those two fixture commands; effective document date cannot reconstruct the original optional input for arbitrary persisted rows.

Locked restore, Release build, TypeScript, Sergen drift, clean-archive publish (530 files), Foundation Practice, LocalDB Inventory acceptance, HTTP/Chrome, provenance, vendor, source-inventory and cleanup checks passed as reported. Environment: SQL Server LocalDB 15.0.4382.1 and Chrome 158.0.8127.108. See [acceptance](../WHMS-04R.md) and [initial qualification JSON](WHMS-04R-REVIEW.json) for prior evidence. Historical machine-readable receipts retain their status as captured, not current closeout status.

- Final tested DLL SHA-256: `84BEEF255EFE437F93B0AD5317F11584C04FD6B0FE057AB7EDC6F99985A0A206`.
- Publish provenance SHA-256: `E2EE6B19F35073B5E310837DED696F0DF6FAC02F6444CA8841A1B5BDDB9AC2D1`.
- Follow-up raw archive: `%LOCALAPPDATA%/MyWHMS/Evidence/WHMS-04R/PR20-review/WHMS-04R-PR20-review-raw.zip`, SHA-256 `15FE193556C92BC8B053AE743C09A5B54A8A8D3FFFAB74019AED030A55A24BBD`; 700 manifest entries reported verified.
- Initial raw archive: `%LOCALAPPDATA%/MyWHMS/Evidence/WHMS-04R/WHMS-04R-raw-evidence.zip`, SHA-256 `7D3346B1205B253A1E8F6B893FC678FD58470C8668733636F284FE4F7D2E8122`; 702 manifest entries reported verified.

The raw laptop ZIPs and manifest checksums were not independently rehashed, and LocalDB/Chrome tests were not independently rerun. The committed receipts and static inspection of implementation, harnesses and assertions are not substitutes for the raw archives. The Owner expressly accepted this local verification basis.

## Acceptance boundary and next increment

- Scoped G-IDEMP, G-REC, G-SEC, G-TXN, G-CONC, G-MIG and G-VAL accepted on the above basis. Preserve applicable prior commercial, warehouse and inventory regressions.
- Hosted CI: **OUT_OF_SCOPE** by explicit Owner waiver. Main runtime: **NOT_VERIFIED** independently. No CI_VERIFIED claim; no workflow or branch protection changes.
- Deploy migration 1900 with its matching application build; maintain the transaction-owned operation and balance locks and do not bypass the stale-count guard.
- WHMS-05A — Sales Return & Purchase Return — is next for entry design. Map the two upstream flows and original receipt/delivery line links, enforce return quantity caps and original recorded value under approved Q-06, establish frozen UOM, permission/scope and exact replay contracts, and obtain Owner approval for remaining workflow-specific Q-10 dependencies/reversal and other unresolved policies before implementation. Define acceptance cases and preserve prior regressions. This closeout does not approve any new return policy or qualify returns.
- Full G-PARITY and G-DEPLOY remain **NOT_VERIFIED**.
