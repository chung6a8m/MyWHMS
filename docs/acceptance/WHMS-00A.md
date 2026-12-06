# WHMS-00A — Vendor baseline evidence

WHMS-00A is in review on open PR #1. Serenity is the required public snapshot. The Owner confirmed Serenity Docs and Indotalent WHMS as local-only and reaffirmed MIT for original MyWHMS code on 2026-12-07. Indotalent redistribution permission is outside the approved scope. G-VENDOR is author-reported **LOCAL_VERIFIED**. Independent PR acceptance is pending. Earlier sections preserve historical results.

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

## Original gate status and Owner action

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

## Q-01 Owner decision on 2026-12-07

The local-only exception allows a pinned private clone for development reference, subject to applicable upstream terms. Public redistribution of Serenity Docs remains blocked. The clone is optional for a clean MyWHMS checkout. The MyWHMS index and public tree must contain no clone files or Git link. The pinned URL, SHA, and acquisition instructions are in the [baseline lock](../../vendor/baselines.lock.json) and [runbook](../../scripts/vendor/README.md#serenity-docs-local-only-reference). Indotalent redistribution remains unresolved, and G-VENDOR remains blocked.

Working-tree evidence on Windows (pending commit) recorded a clean detached Serenity Docs checkout with 10,115 tracked upstream files. Its HEAD and tree matched the lock. MyWHMS `git check-ignore` matched the directory, and `git ls-files` and `git ls-tree -r HEAD` returned no clone or manifest paths. The regression suite passed three tests, including checkout absence and staged Git link rejection. Partial verification exited 0 with `serenity-docs: local-only clone matches pin` and `INCOMPLETE: indotalent-whms`.

## Indotalent WHMS Owner decision on 2026-12-07

The Owner approved a private pinned checkout for reference while requesting written clarification of redistribution rights. The Windows workstation checkout is clean at `10d2fb5782cc1a371040a88f02de265c455dd643` with tree `eed9d1e51592cfaabb3b21ff1f42a8f9f98991d1` and 2,700 upstream files. MyWHMS ignores the directory. Its index and HEAD have no Indotalent checkout or manifest paths. The regression suite passed four tests. Partial verification exited 0 and matched both local-only pins. Strict verification exited 1 with `INCOMPLETE: indotalent-whms`. These are working-tree updates for review.

The Owner reported sending the redistribution clarification request to `hi@indotalent.com` on 2026-12-07. The request concerns a public, source-only snapshot at the pinned commit and asks how the nested application terms apply. Written response pending. Public redistribution remains blocked and G-VENDOR remains **BLOCKED**.

## Local-only verifier follow-up on 2026-12-07

The verifier rejects import of an active local-only source and checks the selected Git ref as well as the index for both local-only content and manifests. The Windows working-tree check verified the 4,858 imported Serenity files and both local-only pins. A separate Windows clone at PR HEAD `0c2878c233ae18fa41d5c467e1d14e2a6823d38e`, with `core.autocrlf=true` and the uncommitted candidate changes applied, contained neither local-only checkout. All four regression tests passed there, including rejection of a historical ref containing a local-only manifest and rejection of a staged Git link. Partial verification exited 0. Strict verification exited 1 with `INCOMPLETE: indotalent-whms`, reflecting the unresolved redistribution requirement.

## Final local-only scope approved on 2026-12-07

The Owner removed the public Indotalent snapshot requirement and retained MIT for original MyWHMS code. The outstanding email response is recorded for provenance and is outside the revised G-VENDOR criteria. The required public Serenity snapshot still needs redistribution evidence, notices, exclusions and checksum verification. The two local references require pinned acquisition guidance and must stay outside the tracked tree, including manifests and Git links. An absent local checkout is valid in a clean MyWHMS clone. When present, the checkout must match its pin and be clean.

This decision supersedes the earlier redistribution blocker for WHMS-00A. Build exclusion still needs verification against an application build, and acceptance must be anchored to the final HEAD. See the [revised gate](ACCEPTANCE_GATES.md) and [Owner decision](../decisions/OWNER_DECISIONS.md#whms-00a-scope-amendment-approved-2026-12-07).

On Windows, all four regression tests passed with the revised criteria. Strict `verify --ref HEAD` exited 0 both with the two pinned local checkouts present and on a separate MyWHMS clone with them absent. The separate clone used `core.autocrlf=true`, PR HEAD `0c2878c233ae18fa41d5c467e1d14e2a6823d38e`, and the uncommitted candidate changes applied for testing. Both runs verified all 4,858 public Serenity files against the manifest and committed paths, blobs and modes. The tracked MyWHMS `LICENSE` had no differences from HEAD. This records source and repository isolation checks for the candidate. G-VENDOR remains **NOT_VERIFIED**.

## WHMS-00B scaffold build-exclusion probe on 2026-12-07

An isolated Windows clone of PR HEAD `0c2878c233ae18fa41d5c467e1d14e2a6823d38e` contained the committed Serenity snapshot (4,858 files) and private copies of the pinned Serenity Docs (10,115 files) and Indotalent WHMS (2,700 files) trees at their normal `vendor/` paths. The local-only checkout metadata was excluded from the copies. The probe used .NET SDK 10.0.404, Node v26.13.1, and npm 12.2.3.

Downloaded `Serene.Templates@10.12.1` directly from NuGet.org. Package SHA-256 was `42ca2585e058fd79ee8b8d5f1c850427990aecb7060cb90e4946801043518fd7`. `dotnet nuget verify --all` accepted its NuGet.org repository signature. An isolated template hive produced the project with `dotnet new serene -n MyWHMS --DemoModules false`. The generated project was placed at `src/MyWHMS.Web/MyWHMS.Web.csproj` and was the only project in `MyWHMS.slnx`. The project used Serenity NuGet packages, with zero evaluated `ProjectReference` items. No changes were made to the generated project configuration for this probe.

| Check | Actual result |
|---|---|
| `dotnet restore MyWHMS.slnx --source https://api.nuget.org/v3/index.json` and local `dotnet tool restore` | Exit 0. Restored Sergen 10.12.1. Initial MSBuild evaluation found 113 compile, 55 content, 81 none and 11 embedded resource items, with zero paths under `vendor/`. |
| `dotnet build MyWHMS.slnx -c Release --no-restore` with temporary audit targets | Exit 0, 0 MSBuild warnings and errors. The audited compile-associated items, references and analyzers totaled 677 paths. The TS build target recorded 215 input paths. Both lists had zero paths under `vendor/`. |
| Independent TypeScript compiler invocation | The generated `npm run tsc` script exited 1 because npm's bin directory had no `tsc` executable. The restored `Microsoft.TypeScript.MSBuild/7.0.1` package provided a native compiler reporting `7.1.0-dev.20260817.1`. Its `--project tsconfig.json --noEmit --listFiles` check exited 0 with 151 resolved file paths, zero under `vendor/`. |
| `dotnet publish src/MyWHMS.Web/MyWHMS.Web.csproj -c Release --no-build --no-restore` with the same audit targets | Exit 0. All 441 publish input records had zero paths under `vendor/`. The 115 Release build files and 397 publish files had no vendor directory, Indotalent, Syncfusion or Serenity Docs paths. Publish contained 13 JavaScript modules. Both `MyWHMS.Web.deps.json` files listed only `MyWHMS.Web/1.0.0` as a project library. |

The temporary MSBuild targets recorded and guarded input paths at `CoreCompile`, `CollectTSBuildInputs` and `ComputeFilesToPublish`. They ran in the isolated clone. Git reported an empty diff against HEAD for the committed Serenity snapshot and clean status for both laptop local-only checkouts. npm emitted install notices, including an esbuild postinstall warning, and the template's esbuild step completed with output. The probe stopped at publish.

**Build exclusion is verified for this isolated scaffold.** The probe did not qualify database migrations, login, or the final WHMS-00B application. G-VENDOR remains **NOT_VERIFIED** until the build-exclusion check is anchored to the final application candidate and acceptance is anchored to final HEAD. The shared PR branch has no new commit.

## WHMS-00B application candidate verification on 2026-12-07

The dedicated `codex/whms-00b` worktree was based on `0c2878c233ae18fa41d5c467e1d14e2a6823d38e`. Its uncommitted application candidate came from the signed Serene.Templates 10.12.1 package with demos disabled. It used `MyWHMS.slnx`, `src/MyWHMS.Web`, locked NuGet and npm dependencies, .NET SDK 10.0.404, .NET/ASP.NET Core 10.0.15, and Node.js 24.23.0 with npm 11.21.3.

| Isolated candidate check | Observed result |
|---|---|
| Worktree with all three vendor trees present | Release build and publish exited 0. Audit recorded 677 compile-associated inputs, 324 TypeScript build inputs, 151 resolved TypeScript compiler inputs and 441 publish inputs, all with zero paths under `vendor/`. The 115 build files and 397 publish files contained zero vendor paths. Both runtime manifests listed only `MyWHMS.Web/1.0.0` as a project dependency. |
| Separate clean clone with only the public Serenity snapshot | Candidate source was replayed without local-only checkouts, `obj`, or `node_modules`. Locked restore, npm ci, Sergen, TypeScript, Release build and publish succeeded. Audit recorded 663 compile-associated paths and the same TypeScript and publish counts, all with zero vendor paths. Publish again produced 397 files and 13 application ES modules. |
| Published app and SQL smoke | Clean clone output started on loopback and migrated a new SQL Server LocalDB 2019 (15.0.4382.1) database through all five migrations. Anonymous dashboard returned 302, login and authenticated dashboard returned 200, and the published login module returned 200. A second fixture upgraded from four to five migrations and verified the seeded user's normalized username. Repeating the native migrate command preserved the migration receipt. |

The initial build's high-severity npm advisory was resolved by pinning DOMPurify 3.5.1 in the WHMS-00B candidate. The follow-up audit reported zero vulnerabilities. The Windows build smoke workflow was rehearsed locally through the same script. Hosted CI and a final candidate commit still require evidence. The WHMS-00B worktree holds its own acceptance record.

**Vendor build and publish exclusion is verified for the uncommitted WHMS-00B candidate.** G-VENDOR remains **NOT_VERIFIED** pending final-HEAD evidence. PR #1 remains draft.

## WHMS-00B machine-local configuration follow-up on 2026-12-07

The WHMS-00B worktree now places machine-local JSON below environment and command-line overrides and excludes matching files from build and publish output. The regression harness with a fake JSON file verified CLI precedence, environment precedence and machine-file fallback. A clean build and publish with fake root and nested machine settings found zero matching files in either artifact tree and zero matching publish inputs. The regular appsettings.json remained in both outputs.

The updated WHMS-00B candidate also passed the vendor isolation smoke with all three vendor trees present and zero vendor paths in compile, TypeScript, publish, and artifact checks. The two fixes and evidence remain local. G-VENDOR remains **NOT_VERIFIED** pending final-HEAD evidence.

## Committed G-VENDOR verification on 2026-12-07

**Historical result: locally verified.** PR #1 was still a draft at WHMS-00A commit `17472db642e6ca6eab281d485f251cd901747de0`. The application build used local WHMS-00B commit `28c2112b970191b77335dcfbed5491b8fcf6da1e`, whose direct parent is that WHMS-00A commit. The two commits have the same vendor tree, lock, ignore rules, byte-preservation attributes and verifier. The Serenity subtree ID is `e98dcaa0ec77c2542d7d7d158481a48d75b10260` in both.

| Check | Expected | Observed |
|---|---|---|
| Vendor regression and strict verification on Windows | Verify the public Serenity snapshot and accept a fresh checkout without the private references | All 4 tests passed. Strict verification exited 0, checked 4,858 Serenity files, Git blobs and modes, and accepted both local-only checkout paths as absent. The clone was clean after verification. |
| Strict verification with both private references present | Verify exact pins and repository isolation | Strict verification exited 0. Serenity Docs and Indotalent WHMS matched their pins. Their contents, Git links and manifests stayed outside the MyWHMS index and committed tree. |
| Locked restore, Release build and publish with all three vendor trees present | Zero vendor inputs and outputs | All steps exited 0. The audit found zero vendor paths across 663 compile-associated, 324 TypeScript build, 151 TypeScript compiler and 441 publish records. It checked 115 build files and 397 publish files. MyWHMS.Web was the only runtime project dependency. The build clone stayed clean. |

This was the initial committed build probe. The review follow-up reran the probe using the same application commit and the hardened WHMS-00A verifier. The updated receipt contains sanitized command logs, complete path audits, checksums and reproduction steps. The exact WHMS-00B application is available to the Owner in a local Git bundle. [G-VENDOR verification receipt](evidence/G-VENDOR-28c2112.md)
