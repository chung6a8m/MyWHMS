# WHMS-00A — Vendor baseline evidence

WHMS-00A remains **BLOCKED** on draft PR #1. Serenity is imported. Serenity Docs and Indotalent WHMS are withheld pending redistribution clearance.

## Upstream pins and file counts

On 2026-12-07 Bangkok time (2026-12-06 UTC), `git ls-remote --symref URL HEAD` returned `refs/heads/master` for all three sources. Each shallow `git clone --no-checkout --depth 1 --template=` succeeded in a temporary directory outside MyWHMS. Clone HEAD and tree matched the lock for all three. No pin or upstream inventory total changed from the existing PR. The clones were read as Git objects without checking out or executing upstream code.

| Source | Upstream HEAD | Tracked files | Tracked bytes | Imported files | Imported bytes | Excluded or withheld files | Excluded or withheld bytes |
|---|---|---:|---:|---:|---:|---:|---:|
| Serenity | `73606a9739c2dd93298fcb658233842421c6c0a4` | 4,989 | 24,207,346 | 4,858 | 20,986,054 | 131 excluded | 3,221,292 |
| Serenity Docs | `d142056c46af6bc87094173892d2b09ed0f9cd88` | 10,115 | 96,516,438 | 0 | 0 | 10,115 withheld | 96,516,438 |
| Indotalent WHMS | `10d2fb5782cc1a371040a88f02de265c455dd643` | 2,700 | 123,273,605 | 0 | 0 | 2,700 withheld | 123,273,605 |

Counts and bytes are for uncompressed Git blobs. The three shallow pack sizes were 5,828 KiB, 79,461 KiB, and 26,020 KiB respectively. Inventory found no symlinks or submodules. The Serenity manifest records every upstream path, mode, blob ID, size and selection reason, and the SHA-256 of every included blob. See the [baseline lock](../../vendor/baselines.lock.json) and [manifest](../../vendor/manifests/serenity.json).

## Content and redistribution review

- **Serenity** is cleared for the selected source-only import. Preserved legal files include the Serenity and Serene MIT licenses, root third-party notices, Domwise and DTS Bundler license/notice pairs, SleekGrid MIT, VSIX MIT, and TypeScript Apache-2.0. The raw object review checked all three trees for credential patterns, binary content, generated content, embedded asset distributions and LFS markers. The selection omits 24 Serenity binary assets, packaged asset stylesheets, generated outputs, credential-shaped candidates, Northwind seed data, local settings, nested Git attributes, and third-party derivations lacking matching notices. Independent review compared all 4,989 upstream manifest tuples and identified additional attribution exclusions before the snapshot was finalized.
- **Serenity Docs** has no conventional license or notice in the pinned tree. GitHub reports a null license. The public EULA does not provide a redistribution grant for the snapshot. Q-01 remains open.
- **Indotalent WHMS** declares CC BY 4.0 at the root. The nested application license retains a permission requirement for third-party uploads and conditions distribution on the upstream brand. The later root declaration does not expressly supersede that file. No separate grant was found in Core or Infrastructure and the nested wording describes the whole application. Neither a whole-project nor a source-only public import was cleared. The object review also identified Syncfusion distribution, AdminLTE and other packaged assets, generated content and demo or credential-shaped candidates. No Indotalent bytes are included.

Pinned texts, attribution and the specific rights issues are in [third-party notices](../../vendor/THIRD-PARTY-NOTICES.md).

## Windows clean checkout and raw results

Snapshot and tooling commit `4470e2685b1349dd6e2bbcd42f8ff1400b992f61`, tree `1838acb81168841cd2a9b68ef70330415e45a73e`. A fresh, non-local clone of the PR branch was created with `core.autocrlf=true` outside MyWHMS and tested with Python 3.14.1 and Git 2.55.0.windows.5.

| Command or check | Exit | Observed result |
|---|---:|---|
| `python -m py_compile scripts/vendor/vendor.py scripts/vendor/test_vendor.py` | 0 | No output |
| `python scripts/vendor/test_vendor.py -v` | 0 | `Ran 2 tests in 1.063s`, `OK` |
| `python scripts/vendor/vendor.py verify --ref HEAD --allow-incomplete` | 0 | `serenity: verified 4858 included files`, `serenity: verified committed paths, Git blobs and modes against HEAD`, `INCOMPLETE: serenity-docs, indotalent-whms` |
| `python -u scripts/vendor/vendor.py verify --ref HEAD` | 1 | `ERROR: G-VENDOR cannot pass while sources are missing` after Serenity verification |
| Independent `git ls-tree -r -l -z` and `git cat-file --batch` comparison | 0 | All three inventories matched lock totals. All 4,989 Serenity tuples matched the manifest. All 4,858 selected objects matched checkout bytes and SHA-256. Two files contained CRLF. All 4,858 committed modes were `100644`. Both withheld snapshot paths were absent from HEAD |
| `git status --porcelain=v1 --untracked-files=all` | 0 | Empty after verification |

The fixture exercises exact CRLF preservation, unsafe paths, incomplete review, blocked import, tampering, strict failure for missing sources, rejection of an incorrect committed executable mode, and acceptance after restoring the correct mode. Git emitted line-ending warnings for fixture or metadata files outside the snapshot. No Serenity snapshot file uses executable mode at this pin. Results are workstation evidence without protected CI or application build evidence.

## Gate status and Owner action

| Acceptance | Result |
|---|---|
| Upstream SHA, tree and full inventory | VERIFIED for all three |
| Redistribution and attribution | VERIFIED for the Serenity selection. BLOCKED for Serenity Docs and Indotalent WHMS |
| Committed paths and modes, Git bytes, SHA-256 and clean checkout | VERIFIED for the Serenity snapshot and the complete Serenity manifest |
| Reference-only repository structure | VERIFIED structurally. No app project, solution or runtime vendor dependency is tracked |
| Runtime build exclusion | NOT_VERIFIED. Verify against the WHMS-00B application build |
| G-VENDOR | BLOCKED |

The Owner should request written permission for Serenity Docs or approve the Q-01 link or local-only alternative. The Owner should also obtain written confirmation from Indotalent that the required source-only selection can be republished in MyWHMS with attribution and that the nested restrictions do not apply to that grant. Keep WHMS-00A open until the gate requirements are met.

Previous evidence remains in the PR history, including the original DNS blocker and synthetic Linux fixture on `dc57ee3419e140bc16a17e168349b9989d79e992`. The Windows workstation resolved the network blocker.
