# WHMS-DEV-03B — implementation and script evidence

**SCRIPT VERIFIED / NATIVE PENDING — 2026-12-10 (UTC+07).** This is an implementation handoff, not an increment closeout. [Contract](../../engineering/WHMS-DEV-03B.md) · [Acceptance and laptop prompt](../WHMS-DEV-03B.md).

## Exact identities

| Identity | Value |
| --- | --- |
| Reviewed base/main | `89d606168bbe0862fe8f83c6a29bbad529fd0602` |
| Published implementation and actual script-tested SHA | `8a50ee52825c1b9dfb814a9658100786d08b40d8` |
| Script-tested Git tree | `98011dc787da5239777107714045123d3bf2da11` |
| Initial PR delivery | `0a030806d94005027c35c85e5a9deea9d6e5722d` |
| Script evidence archive | [WHMS-DEV-03B-SCRIPT-EVIDENCE.tar.gz](WHMS-DEV-03B-SCRIPT-EVIDENCE.tar.gz) |
| Archive SHA-256 | `1ddecbf4c6ed866b4ea5ad605745c3103b3a1016db7deb1f719d584735d0891b` |
| Archive size / payload | 278,452 bytes; 3,789 payload entries plus SHA256SUMS; every payload hash checked after archive creation |

The checkout was clean at the tested implementation SHA. The initial PR delivery adds this record/archive, a documentation link and a clarification that per-suite copies of the same candidate manifest are expected; that initial delta changes no executable/test/registry/workflow input. Subsequent CI exposed the test-only defect recorded below. The PR records the corrective delivery/tested SHA and actual hosted CI separately. Synthetic fixture-repository SHAs inside child reports identify those generated test repositories; `verification.json` identifies the implementation code that ran them.

## Executed verification

Host: Linux, PowerShell 7.4.13. Each command completed with exit code 0 at the published implementation SHA. The archive contains the commands, final logs, generated case reports, original expected RED failures and the verification envelope.

| Command / scope | Observed result |
| --- | --- |
| `Test-CurrentBusinessQualification.ps1` | 123 contract/preflight assertions passed: scoped receipts, exact migration vectors, missing/failed checks, provenance, mutation cases/errors, current feature flags, browser receipt shapes and conflicting inputs. |
| `Test-QualificationPaths.ps1` | 11 path checks passed. |
| `Test-RequalificationPlan.ps1` | 41 cases passed, including duplicate/reused evidence rules. The general evidence validator is unchanged. |
| `Test-SelectedQualification.ps1` | All selected/full routing assertions passed; 39 case reports retained. Two current suites individually prepare only candidate and together share one preparation; malformed scope/check/source/manifest/DLL/cleanup/log/browser proof is rejected. Existing full routes still request all 15 identities and preserve independent historical-build failure blocking. |
| `Test-AcceptanceProvenance.ps1` | Actual publish/provenance guards passed against synthetic publish fixtures. Both new current modes reject wrong effective inputs before SQL setup; existing dirty/stale/mixed/missing-resource/baseline guards remain effective. |

Selected-routing and acceptance-provenance tests temporarily simulate the Windows platform guard so their external-command fixtures can run on Linux. They do not execute native Windows, SQL Server, HTTP or Chrome business behavior. Expected fault-injection FAIL/BLOCKED records are passing negative regression cases, not unresolved real business failures.

The RED contract run failed because the new contract/validator was absent; the RED selected run rejected the unregistered new inventory suite. During implementation, the existing aggregate guard correctly rejected identical diagnostic log hashes. The fix preserves that guard: current raw files are validated and retained in one indexed archive. Empty stderr and identical SQL diagnostic outputs are not counted as separate assertions.

## Source preservation and independent review

Both shared current execution bodies are byte-identical to the reviewed base. The schema expectation helper changes their old implicit dependency on historical observations to an independently reviewed 28-version list; this is a separate, explicit change.

| Shared current body | UTF-8 bytes | SHA-256 |
| --- | ---: | --- |
| Inventory fresh migration through populated-data repeat fingerprints | 5,862 | `3173715b1e91f531aeae8ad9d2b158c34bf643b27b1151990634371f23b53f9f` |
| Master-data fresh migration through current SQL/HTTP/browser/contracts and environment restoration | 7,638 | `6f640738431b5c0fe7ed9592281fb30ac33f63904a031497d7aec3521aa011d1` |

Fresh independent source review found no blocking issue in the complete branch and follow-up scope-parameter/documentation delta. It checked the historical state map, default/full/probe paths, exact migrations, current fixture modes, all twelve browser emitters and feature flags, candidate sharing, provenance and archive binding. It performed no builds or native runs. The new Scope parameter is last in each runner to preserve earlier positional parameter order. No application, migration, fixture business assertion, SQL oracle, vendor, dependency lock, toolchain or full orchestrator was changed.

## Remaining evidence

The laptop must execute the two current suites once through the shared selected coordinator and supply actual preparation, SQL/HTTP/Chrome, cleanup and all-root storage evidence. The [prompt](../WHMS-DEV-03B.md#codex-laptop-prompt) defines the scope and output. Current inventory has 19 named check groups and 35 mutation cases across nine groups; master data has six main groups and twelve browser receipt files. Browser case counts come from the actual receipts, not the synthetic fixture counts.

Historical replay is explicitly NOT_EXECUTED by the new selections. Source/routing preservation does not constitute a new historical qualification. Unavailable earlier full historical archives supply no new rehashed PASS; prior Owner acceptances and original tested SHAs remain unchanged. Hosted PR CI is separate from this local script archive. Main CI, Owner acceptance and merge are not claimed here. No disk-reduction percentage, peak allocation, SSD write/endurance improvement or G-DEPLOY conclusion has been measured or accepted.

## Initial Windows CI failure and scoped correction

At initial delivery `0a030806d94005027c35c85e5a9deea9d6e5722d`, [source CI](https://github.com/chung6a8m/MyWHMS/actions/runs/48479014958) passed 2/2 jobs and [Ubuntu build/runtime](https://github.com/chung6a8m/MyWHMS/actions/runs/48479014849/job/148921621080) passed. The [Windows job](https://github.com/chung6a8m/MyWHMS/actions/runs/48479014849/job/148921621494) failed in the small routing step after paths and the 123 contract assertions passed. The next selected test incorrectly saw a non-Windows host. The failure is retained; this was not a 4/4 green delivery.

The valid-preflight test set `IsWindows=false` inside a child scriptblock. That automatic variable has AllScope behavior, so the value leaked into the subsequent test in the same PowerShell process. Isolated Linux runs started false and therefore did not expose it. The correction saves the caller value, restores it in `finally`, and immediately checks restoration after each probe: the current contract test has 125 assertions. Only the test harness changes; no production runner, fixture or adapter changes in this correction.

The defect was reproduced before the fix with a process starting `IsWindows=true`, then the complete CI order (paths → current contract → selected routing) passed in that same process after the fix. These working-state diagnostics do not replace published-SHA or Windows evidence. Fresh independent fix review found no blocker in the restoration/error paths. The PR records the corrected published SHA, the repeated combined check and subsequent actual CI; the original archive and its 123-check identity remain unchanged.
