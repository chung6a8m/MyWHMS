# WHMS-MAINT-01 — Evidence index

Owner accepted 2026-12-09. [Closeout](WHMS-MAINT-01-CLOSEOUT.md) · [Acceptance contract](../WHMS-MAINT-01.md) · [PR #29](https://github.com/chung6a8m/MyWHMS/pull/29).

## Immutable laptop evidence archives

These archives are retained externally by the Owner and were supplied for independent review; large ZIPs, publish binaries and SQL backups are not committed to Git. Preserve both archives and sidecars. Archive names and SHA-256 below identify exact bytes, not mutable local paths.

| Archive | Tested HEAD | Manifest entries | SHA-256 |
|---|---|---:|---|
| `WHMS-MAINT-01-7b9c53dbc883-raw-evidence.zip` | `7b9c53dbc88338d3a964f0567f9044978a9d1cd8` | 2693 | `c81f9b74da14b2a7bfc99baec0832ebf9fa1993f168e17ca585b373d9a0e0e5e` |
| `WHMS-MAINT-01-7de5454f9e2b3f513945d3224264dc0717c3089c-remediation-evidence.zip` | `7de5454f9e2b3f513945d3224264dc0717c3089c` | 117 | `d4d4034e66a2f7e9f0fd996b171cd7271e30d3f7ce6729c6f1c113ef903fc44c` |

Both archive hashes and every listed payload entry were independently rehashed in the preceding reviews; no missing/extra payloads or duplicate paths. Preserve failed-attempt logs. See [round 1](https://github.com/chung6a8m/MyWHMS/pull/29#pullrequestreview-6258457236) and [round 2](https://github.com/chung6a8m/MyWHMS/pull/29#pullrequestreview-6259099382) for verification details and limitations.

## Receipt routing

| Evidence class | Source and status |
|---|---|
| MAINT-01 guard red/green | Supplement: reviewed/pin-before.log, local/pin-after.log; 11/11 invalid cases rejected after fix; 22/22 total. Four host checks. |
| MAINT-02/03 build and runtime | Supplement: final build/publish receipts and manifests, runtime-smoke receipts (local/Windows/Ubuntu); 567 publish entries, 37 smoke assertions each. |
| MAINT-04 full regression | Original: qualification summary, acceptance matrix, full-06a/qualification.json, http-browser-retry/master-data-acceptance.json, Golden replay, session receipts. Reuse at original tested SHA; 22/22 groups after same-publish retry. |
| MAINT-05 targeted journey | Supplement: ten checkpoints including T1, BeforeUpdate, Update, Resume, T2, replay, Restored, Retained-T2, Forward-Update, Final-Retained-T2; release manifests, actual filesystem inventories, backup manifest and independent SQL evidence. Prior unaffected lifecycle/offline/fault cases remain in original archive. |
| MAINT-06 Linux | Supplement: final hosted Linux build/runtime and SQL cleanup receipts. |
| Resource observations | Supplement resources.json: one necessary historical baseline rebuilt, twelve avoided; sampling not continuous peak or final post-cleanup free space. |

Synthetic content hashes independently computed from committed test source: `qualification/T1.txt` (56 bytes) SHA-256 `17C8B21C45A098D84A09DA7F232ACBE33FC59C8AD30CF709781B5B2897D97D79`; `qualification/T2.txt` (44 bytes) SHA-256 `07409C4E0055C634A146DCCD52D3920C2F5F96ECE3CF3C77C15829C9CB1CD025`. The restored generation has only F1; retained T2 has both. Filesystem fixture, not upload UI proof.

## Hosted evidence

| Revision | Source verification | Build/runtime smoke | Status |
|---|---|---|---|
| Reviewed round 1 | [48274167517](https://github.com/chung6a8m/MyWHMS/actions/runs/48274167517) | [48274167781](https://github.com/chung6a8m/MyWHMS/actions/runs/48274167781) | 4/4 PASS |
| Final reviewed HEAD | [48286719167](https://github.com/chung6a8m/MyWHMS/actions/runs/48286719167) | [48286719309](https://github.com/chung6a8m/MyWHMS/actions/runs/48286719309) | 4/4 PASS |
| Merge commit | [48289959324](https://github.com/chung6a8m/MyWHMS/actions/runs/48289959324) | [48289959351](https://github.com/chung6a8m/MyWHMS/actions/runs/48289959351) | PASS (4/4 hosted jobs at merge commit) |

Final PR artifacts (digest metadata matched live GitHub API; original CI ZIP bytes not independently downloaded/rehashed):

| Artifact | ID | SHA-256 digest |
|---|---:|---|
| build-vendor-ubuntu-24.04 | 16275350168 | `122f43d8178394223e22594277b4b9030ad678985179a635780c9d2acf3b7548` |
| runtime-sql-windows-2025 | 16275070911 | `2f88abf2a7af93eed6d448eebcd868e6b6e248c10540e07638b95d961e461200` |
| build-vendor-windows-2025 | 16273493696 | `f500a9cc49a9f435cf463ccc2d6d545ed35db897f4d6866a6b1669c629ed0938` |
| foundation-practice-windows | 16273444382 | `e93698cc2190a858e6fce5502dfeddddb5782bfae80be1c13116e19a93b977a0` |
| runtime-sql-ubuntu-24.04 | 16273339072 | `e68c9408a7002188615f4e74c26092c8e0fb08db355b2373229ff3ca071fd23b` |

CI artifact retention is limited; external archives remain the Owner-held evidence. No evidence is relabeled as executed on another SHA. Merge `1af98abf1d0dd4c6066697f10efdf1e033a1c1c3` and final HEAD have identical Git tree `837209e1ecf8c0f6e277c98e3b32c38edd3a6677`. G-DEPLOY NOT_VERIFIED.
