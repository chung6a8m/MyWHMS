# WHMS-00A — partial implementation evidence

Status: BLOCKED; G-VENDOR NOT PASSED. Candidate pins verified via GitHub API on 2026-12-06 (UTC). Full recursive Git tree results not truncated. Counts below include all tracked blobs, before exclusions, raw bytes not repository history or checkout size.

| Source | Commit | Files | Bytes |
|---|---|---:|---:|
| Serenity | 73606a9739c2dd93298fcb658233842421c6c0a4 | 4989 | 24207346 |
| Serenity Docs | d142056c46af6bc87094173892d2b09ed0f9cd88 | 10115 | 96516438 |
| Indotalent | 10d2fb5782cc1a371040a88f02de265c455dd643 | 2700 | 123273605 |

Serenity advanced since charter observation; candidate lock records new SHA. No symlinks or submodules reported in these trees. Serenity root MIT and notices, nested notices require review. Indotalent root CC BY 4.0, nested licensing, 122333086 bytes under Presentation including Syncfusion. Serenity Docs: no conventional license file found anywhere in tree; permission unresolved (Q-01). Exact roots and evidence links in vendor/THIRD-PARTY-NOTICES.md.

Environment blocker: git ls-remote https://github.com/serenity-is/Serenity.git HEAD exited 128, Could not resolve host: github.com. Connector supports metadata/tree and individual files but not a network-enabled Git clone/push workspace. No full upstream import or content-level review executed. No upstream files committed. Do not confuse pinned candidates with imported baselines.

Local synthetic tooling test (Linux, git 2.47.3): python -m py_compile vendor.py; python test_vendor.py, 2 tests PASS. Fixture creates disposable source Git repo, tests incomplete review rejection, exact CRLF preservation, reconstruction of tree, partial verify, strict missing-source failure, tamper detection, unsafe paths and blocked license. This was local precommit testing of the script, not protected CI or actual upstream verification; final HEAD qualification still required.

| Acceptance | Result |
|---|---|
| Current candidate SHA/tree inventory | VERIFIED_OBSERVATION |
| Redistribution rights for all sources | BLOCKED (Docs, detailed third-party review pending) |
| Raw snapshot import and per-file review | NOT_VERIFIED |
| Integrity tooling fixture | LOCAL_VERIFIED (synthetic only) |
| Actual snapshot SHA-256, staged modes and clean checkout | NOT_VERIFIED |
| Build exclusion | NOT_VERIFIED (application not yet generated) |
| G-VENDOR | BLOCKED |

Complete using network-enabled workstation on same PR, or explicitly approve an alternative for Docs; no silent substitution. Independent review and final HEAD evidence required. No merge authorization.

## Committed tooling identity

On PR #1 initial HEAD dc57ee3419e140bc16a17e168349b9989d79e992, the GitHub tree blob SHA of vendor.py (277ec73de8d5ac274bb5f5574b002eb36cf8e2db) and test_vendor.py (c2b41dec3b9c230f55bcf97417424d52b3841a5c) matched local git hash-object --no-filters of the tested files. Python 3.13.5, Git 2.47.3. This anchors synthetic local evidence to those exact file bytes, not full final-HEAD qualification.
