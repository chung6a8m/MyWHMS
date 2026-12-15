# WHMS-PG-03A Task 2 — Locks qualification and exit review candidate

**Current technical disposition:** IMPLEMENTED_CANDIDATE / CI_VERIFIED for the focused Task 2 scope at `073a728a1dfcf1c8e2b5644482e41b4608bf6910`, 2026-12-15 UTC+07. 38/38 formal Locks rows and 98/98 underlying observations passed; six required hosted jobs succeeded. Separate independent Task 2 exit review and Owner acceptance remain PENDING. PR #41 remains Draft; Task 2 is NOT_CLOSED. PG03A Full, G-TXN/G-CONC, later tasks, consumer admission and production remain unqualified. The earlier sections below are historical records; their pending statements describe the corresponding earlier revisions, not the current technical disposition.

Base v2 `e05289750b8e59a99a7933ab0e89f050ebf05850`: PR #40 merged; Task 1 CLOSED / OWNER_ACCEPTED by the explicitly scoped Owner-approved exception in PR #40, not a separate independent approval. Task 2 has no such exception. Post-merge baseline CI is distinct; at entry G-VENDOR/Foundation success and PG02 workflow still running. Do not infer PASS. The separately prepared Task 1 documentation branch is not merged by this change.

## Candidate scope

- Owner-bound asynchronous PostgreSQL inventory lock primitive: exact captured Npgsql transaction, matching dialect, driver/server ReadCommitted, signed SHA-256 bigint key, shared/exclusive transaction-level advisory locks, typed parameters. Connection-only legacy method rejects non-SQL-Server use; existing SQL Server command and lock owner/timeout unchanged.
- Retain 10-second server lock wait; private unique savepoint, transaction-local timeout, restore prior value on success; rollback/release on failure with independent recovery cancellation budget. Preserve the primary error and attach secondary recovery error/rollback-required disposition in exception Data. No consumer may continue if recovery is not proven. No commit/dispose/retry in helper. Unrecoverable caller boundary proof remains outstanding; no PostgreSQL business consumer admitted.
- Pure candidate comparison to all 22 frozen literal keys plus invalid UTF-16. Real partial diagnostic source uses actual published assembly/native owners, independent sessions and observed pg_locks wait, shared/exclusive/reentry, unrelated progress, timeout/cancellation and restoration, first-row commit/rollback orders and explicit fresh attempt, independent durable facts and cleanup. Scratch relation only in owned disposable DB. No historical migration or capability change.
- Existing exact-SHA Task 1 initial RED receipt and source retained; hosted Task 1 RED switch replaced by explicit candidate diagnostic. Run PG02 Full separately in the same qualified artifact route even after candidate diagnostic failure, preserve raw failure and fail aggregate. PG02 ledger and PG03A planned vector unchanged. The 72 diagnostic checks are not PG03A ledger assertions and cannot qualify Locks or Full. No local runtime or CI verification in this session.

## Outstanding before Task 2 exit

Complete 38-row closed Locks selection and exact per-obligation receipts, actual native owner closed/mismatched and sync/async endpoint callback tests (diagnostic source now includes unbound, committed/rolled-back/async-disposed predecessor, both isolation checks, and legacy PG rejection; actual receipt pending), cross-process determinism/canonical numeric UUID and parameterization proofs, pooled-session/setting leak proof beyond explicit pooled backend reuse (diagnostic source now present; actual receipt still pending), deterministic numeric multi-resource sorting/deduplication and mixed/nested order, all rejected/recovery paths, full requalification and independent review. Review the private recovery failure contract and ensure future consumers cannot commit with unproven recovery. Do not proceed to Task 3 or mark any PG03A case PASS on diagnostic or synthetic evidence.

## Candidate impact and execution

No inherited runtime PASS is claimed at the candidate. Reconcile exact historical base 65cc659b to v2 (177 paths/statuses verified via GitHub at entry), extend for this candidate, check actual final delta again. Living PG02 SQL impact inventory remains the registered runner input, both selected SQL Server suites EXECUTE; changed shared application path affects both. Existing PG02 Full/Http/Browser, foundation Linux/Windows and G-VENDOR Linux/Windows execute via required hosted CI on exact PR HEAD. Keep Default profile and original PG02 tested SHA 40d41f9d, Task 1 RED 3807d7eb and PR40 tested SHA 1ec4718f unchanged. The new diagnostic is not a replacement for any regression. No historical replay or reuse asserted by this partial candidate.

Environment blocker: current session has no checkout, no direct Git DNS access and no .NET SDK/Pwsh/PostgreSQL executables. Source inspected and committed via GitHub connector; compilation/runtime checks not performed locally. Candidate PR remains draft for actual hosted results, further implementation and independent review. PG03A IN_PROGRESS / NOT_VERIFIED, later tasks remain planned; no main/production changes.

Static follow-up before PR: use ExecuteNonQueryAsync for the advisory functions' PostgreSQL void return, compare timeout to observed original setting, add unbound/stale/unsupported-isolation/legacy-route and actual single-backend pooling diagnostic source, and require exact 72 named diagnostic checks rather than only a count. No runtime execution yet. Single-backend pool is restricted to the owned disposable diagnostic; the existing regression harness remains nonpooling.

## PR #41 review remediation (2026-12-15)

Original candidate `4093964b823118e5aba3331921b766e39b28af5f`: GitHub Actions reported all six jobs successful (G-VENDOR 49484191038, Foundation 49484190847, PostgreSQL/SQL Server 49484190825). Preserve that SHA; these results do not qualify the subsequent fix or the 38-row Locks contract. F41-PREFLIGHT (P2): provider SQL executed before savepoint creation could fail (including 25P02 or cancellation) without the rollback-required disposition. The two preflight reads now preserve the original exception and conservatively require owner rollback on execution failure. The nonqualifying diagnostic adds a 73rd named check using an actual disposable native transaction: write a sentinel, cause SQLSTATE 22012, observe 25P02 and rollback-required from lock preflight, dispose the owner and independently verify no durable row or advisory lock. Update the runner's exact diagnostic count; official PG03A vector unchanged. No local build/runtime in the review environment; new CI and receipt inspection required. Same historical path/status inventory (four already changed files, no new paths); both selected SQL Server suites still EXECUTE. All 38 formal Locks obligations remain outstanding; no merge or Task 3 authorization.

## Task 2 owner boundary continuation (2026-12-15)

Preserve original round-2 source `6c3dd04a466baa9b2d40b076c05c119bc67ce3da` and review #6348133244, hosted run 49493072805: 73/73 diagnostic, six jobs PASS, nonqualifying. Archive SHA-256 PostgreSQL `6c011d6584c042fe511e8e24092c81c7e2c323759f59d5cb8345d4f51eb4e6eb` (16856772806); SQL Server `cda56dd3f2c7cf681d5e33f52ec7add84e2e62cf4e6b19e1e8d91fb6034fd9b2` (16857918589). Neither is relabeled as current execution.

This continuation latches rollback-required on the creation-bound BusinessUnitOfWork, prevents later RequireActiveConnection and wrapper sync/async commits, and ensures native BusinessServiceEndpoint sync/async completion takes the rollback branch even if an action caught the original error. The original exception is retained and cannot be marked handled in that branch. Existing native Serenity lifecycle and vendor unchanged. New native diagnostic source exercises active-owner commit, actual closed connection, mismatched Npgsql/SQL Server dialect, direct sync/async poisoned commit after a fixture-only outer savepoint restores a committable transaction, and real native endpoint filter callbacks for sync/async commit, rollback and poisoned apparent success. All cases use disposable scratch relation only. Diagnostic count 84; formal vector unchanged. Historical path inventory grows by two shared source paths, both existing current SQL suites EXECUTE; PG02 permission lifecycle, HTTP/Browser and Full re-execute.

No local SDK, PostgreSQL, PowerShell or checkout access. New CI and raw receipts required. This is partial Task 2 continuation, not formal Locks admission or 38-row qualification. Cross-process/canonical formatting, ordered multi-resource/nested acquisition and closed exact receipts remain open. No PG03A case PASS, Task 2 closeout, Task 3 or merge authorization.

## Task 2 deterministic lock order continuation (2026-12-15)

Added narrow typed canonical balance/operation/document resource format and numeric balance-set ordering, distinct from the low-level exact string encoder. Order uses (warehouseId, productId), collapses duplicate requests with exclusive dominance, rejects nested new earlier key and shared-to-exclusive upgrade before acquisition. The owner cannot mix direct and ordered balance routes. Existing held order state is checked against native pg_locks before reuse; if caller savepoint released an earlier lock, require rollback rather than pretending it is held. Partial batch failure after an earlier new acquisition poisons the entire owner. No composed inventory workflows are admitted; broader cross-domain ordering still belongs to the later consumer increment. New child process proofs execute all 22 independent key literals in en-US and ar-SA with exact app/fixture hashes and PID, invalid UTF-16 and document identity negative. Native Unicode locks, independent lower/higher wait observations for opposite inputs, duplicate/mixed modes, nested rejection, route mixing, partial cancellation and prior-lock release probes retained. Lower literal `Inventory:Balance:2:1` = `-7218201831759015982` independently calculated with Python SHA-256 big-endian. Diagnostic count 97. No formal receipts yet; qualification remains NOT_VERIFIED pending new CI. Existing path inventory stays 182; no new paths in this step.

## Task 2 formal Locks candidate (2026-12-15)

Closed adapter and fixture admission now accepts exact `PG03A/Locks` only, not PG03A Full, Savepoints, ErrorsRetry, Regression, Hosted or arbitrary filters. Exact current source/fixture SHA, no baseline arguments, one Default candidate publication, separate disposable `whms_pg03a_<run>_locks` DB, real provider pins and two child processes. The PG01/PG02 selections retain their original vectors. Added explicit mapping for all 38 PG03A-01–05 formal rows to 98 independently named actual native/child-process observations, with exact-map and admission pure tests, fail-closed receipt validation, actual PG02 capability boundary check and zero downstream connection attempts for denied routes. A Locks result can only be FOCUSED_PASS; 44 other fixture rows and 9 external obligations stay outstanding. No new business capabilities, migrations, dependency or vendor changes. CI still runs all existing six jobs and independent PG02 regressions, with separate runtime-locks receipts and logs uploaded even on failure.

Implementation source candidate only. No local build/runtime; inspect exact new hosted SHA, actual 38 formal rows, underlying 98 observations, artifact/cleanup receipts, retained PG02 Full/Http/Browser and both SQL suites, then independent review. Do not record Task 2 accepted or Task 3 authorized before actual qualification and Owner acceptance. Historical round-2 ZIPs and tested SHA unchanged.


## Task 2 actual hosted qualification and coordinator reconciliation — 2026-12-15

### Execution identity and artifacts

- PR #41 base v2 `e05289750b8e59a99a7933ab0e89f050ebf05850`; tested application and fixture source `073a728a1dfcf1c8e2b5644482e41b4608bf6910`; tested Git tree `80ff8984f8b0e45fc97b80dbfdc59001d23dc451`. Hosted event/merge identity `3116ed7b8c5f24fba9d1f523818749a783ecef9c` is retained separately, not relabeled as the tested application SHA.
- Required CI at the tested implementation: [G-VENDOR 49512414716](https://github.com/chung6a8m/MyWHMS/actions/runs/49512414716), jobs 152430299650 and 152430300567; [Foundation 49512414714](https://github.com/chung6a8m/MyWHMS/actions/runs/49512414714), jobs 152430527360 and 152430527986; [PostgreSQL and SQL Server 49512414799](https://github.com/chung6a8m/MyWHMS/actions/runs/49512414799), attempt 1, jobs 152430359725 and 152437033783. All six completed successfully; explicit PG03A Locks step executed, not skipped.
- Current Default/Release PostgreSQL application SHA-256 `323484f3d864ad48b5a50d76c73261f2adde0f643f9bc4a365eabe247d1f3e16`, publication manifest `127e4215dff1a56b505a94d142a4ff2285bd0387ad202a021195ac694d2d6ead`; Locks fixture assembly `38ad322d8fe0ed5f850107f1a1461cf82237173bf2c9f3eaf1be68d9eb73d553`. Runtime 10.0.16, Npgsql 10.0.3.0, PostgreSQL server version 180007. Locks requires no baseline; PG02 Full independently rebuilds exact PG01 source `65cc659bf12c3a7572edf8b119c77ca340890e1e`.

Both complete original archives were downloaded and Python independently recomputed SHA-256 equal to the GitHub artifact digest. ZIP CRC checks found no bad member. Preserve original archives outside Actions before expiration on 2026-12-29; the full ZIPs are not checked into Git.

| Original artifact | Bytes | SHA-256 |
|---|---:|---|
| [PostgreSQL 16866276697](https://github.com/chung6a8m/MyWHMS/actions/runs/49512414799/artifacts/16866276697) | 10947461 | `e222ab4334f3c3b3e0cac2472e42b5523bcd3ee7296efcc251b782ce8a0314ed` |
| [SQL Server 16866593820](https://github.com/chung6a8m/MyWHMS/actions/runs/49512414799/artifacts/16866593820) | 6917825 | `7fcc0040bef8eac5ed3631b17190a873e2dae0278b846b3f16aed0f887db30a4` |

### Raw receipt verification

| Archive member | SHA-256 |
|---|---|
| PG: runtime-locks/fixture.json | `44fe8f43900d6f0b05c60537d9e8722e311010043d660b9f576d24e8a789e03e` |
| PG: runtime-locks/postgres-smoke.json | `8ba6efe472e7c043960e1c41c17f21810d9158da2c2e30c58177c0a111cfcc26` |
| PG: runtime-locks/artifact-plan.json | `0739d117b91c2ee2c880df3fd47401d6d4159c11f5c1e1979f9136b8b36060bc` |
| PG: runtime-locks/contract-probe.json | `01fd5a1199db10f215fd8a318b0f5c4bbe5ddd0e43e0fe145c2e3877df9ef012` |
| PG: runtime-locks/lock-key-en-US.stdout.log | `f6dc62b44775d488a31e3cdf1b14e02330486a17f2dc8e832bdb47b4f74ba1e1` |
| PG: runtime-locks/lock-key-ar-SA.stdout.log | `40f408a4c3519309270113353d96be4c08905f4ad8559e7f659374931a3b45a1` |
| PG: runtime-full/fixture.json | `fb19544d4657b1e4a5bac81065bf7b44512133bb8f73fb7974b2dec72d1706bc` |
| PG: runtime/fixture.json | `611d8c6326dde75b41aebaf3cc19d99274b0d12995b293021193ab2b252e3bf3` |
| PG: runtime-browser/fixture.json | `6d6bd22919feadc1771eadc9cd025532a38906c0a2ddd1825a1d25e9e2b9db89` |
| SQL: selected/inventory.json | `522e18015f659d92dfeb5e36652addf97067db9b67eb6ef19edfe5ae8eef1d91` |
| SQL: selected/masterdata.json | `5617e02944ff0cc397ce8101f6669f82ac3fda6aa7712ac4079f4850ec2f4204` |
| SQL: selected/requalification.json | `708edb84fa7b3660a920e950fdfa293f74ed4fe888d54dcd2a8501e2956ff8a7` |

Recomputed the four PG fixture and artifact-plan hashes against their wrappers, matched embedded fixture objects, verified candidate and manifest identities, 88 complete wrapper log hashes and both explicitly partial fault-injection log hashes, and verified all eight selected SQL evidence log references. PG02 Full's two partial logs are intentional failed/stalled-drain negative scenarios with passing required checks, not silent unexpected skips or drained-log claims. No primary, cleanup or completeness error in the four top-level PG receipts; adapter scratch REMOVED in all four. Locks DB created/removed, independent existence check confirmed absence, two key processes exited 0 with drained streams and no cleanup failures. No local rerun, direct execution of assemblies, or independent rehash of published DLL bytes claimed; those bytes are not in the downloaded evidence. Artifact identities are reconciled using actual source-bound manifests and receipts.

### Focused Task 2 results and proof coverage

| Formal group | Required / passed |
|---|---:|
| PG03A-01 native owner | 10/10 |
| PG03A-02 key and reentry | 7/7 |
| PG03A-03 contention and recovery | 11/11 |
| PG03A-04 first-row contention | 4/4 |
| PG03A-05 order and boundary | 6/6 |
| Task 2 total | **38/38** |

The Locks fixture reports FOCUSED_PASS, qualificationEligible=false and compositeQualificationEligible=false. All 38 required IDs are unique, checked exactly once and successful; source map and raw per-row observation objects reconcile, all 98 diagnostic observations passed (96 referenced by formal rows, plus two required supplementary provider-pin and aborted-preflight checks). No missing/failed/duplicate/unexpected formal rows. Independently reconstructed the complete 91-identity frozen fingerprint `6ab5c62e7b19b06e166d10a6e215cfb431359d7a9a89f285883ba1c60ec51a3f` from the 38 required, 44 outstanding fixture and nine hosted IDs with their selection/owner partition. The source-authored formal vector SHA-256 (LF joined Case/Id) is `d5ac5b1c54692985f693abaa9da65fefb7b2253014fdb4f979038212313c9fc6`. Expected diagnostic ID vector SHA-256 is `68c8007168226cf0f203acd8e81d2445a78bc1599c8f2b1638fcb6215621f9e7`. Independent Python SHA-256 signed-big-endian calculation matched all 22 literals per process, en-US PID 25140 and ar-SA PID 25153; both actual process hashes match published app/fixture identities. No new expected values derived from candidate output.

Actual observed proof highlights: direct sync/async poisoned commits reject (zero commit callbacks, one rollback callback, zero durable effects), native sync/async poisoned endpoints preserve error and roll back while callback successor remains usable; order/partial-cancellation observes real contention, rejects commit, leaves zero durable effects; released earlier lock rejected. Both first-row commit orders finish with one row/value 3; rollback A leaves one row/value 2 and rollback B one row/value 1, explicit fresh owner retry in each case restores one row/value 3. The opposed inputs acquire in numeric tuple order; independent server wait on expected key `-7218201831759015982`. Mixed duplicate plan yields (2,1,shared), (12,3,exclusive). Native timeout 55P03 elapsed 10002.7252 ms, cancellation 57014 elapsed 27.6645 ms; prior 3s lock_timeout restored. Same pooled PID 14838 after commit and rollback, original/observed timeout 0, no advisory locks retained. 101 future actions checked, zero available; five explicit denied route observations 503, zero downstream/database-factory calls. These observations do not prove admitted business workflows.

### Affected regressions and reviewed delta

| Coverage | Result at tested implementation |
|---|---|
| PG02 Full | 591/591 PASS, all seven exact PostgreSQL migration versions observed |
| PG02 Http | 128/128 FOCUSED_PASS |
| PG02 Browser | 26/26 FOCUSED_PASS |
| Pure contracts | 539/539 PASS in Full and Locks routes; same contract repeated, not 1078 independent checks |
| SQL Server selected inventory | 19/19 groups PASS, 0 skipped/failed |
| SQL Server selected masterdata/browser | 213/213 PASS, 0 skipped/failed |
| SQL selected requalification | PASS, both suites executed, no reuse/unmet requirements |
| Historical DefaultDB migrations | 28 blobs/modes; identical migration subtree `d6b19ae4e774507d45ff42e23ef34c48fa9e624a` at historical baseline and candidate, verified via GitHub tree and hosted source.json |

Actual historical-base-to-candidate compare 182/182 path/status entries against `tests/qualification/pg02-impact.json` (blob `e4ae39bff261ec6dd68ec27a6457285c5606067f`), no missing/extra. Both selected SQL suites EXECUTE; no old runtime receipt substituted for these executions. SQL requalification plan SHA-256 `46713fda7544eb87a425ff27c059da2f30f59e43602d89d8c69884cb9d5b52e5`. PG02 Full and focused counts overlap; do not add them as independent business assertions. No whole historical binary replay or full application parity claimed.

### Documentation follow-up and exit checklist

This follow-up changes only this evidence document, the runtime-admission document and the implementation plan, all already in the historical impact path inventory. No application, test, dependency, migration, vendor, generated source, build input or workflow change. Retain original tested SHA `073a728a1dfcf1c8e2b5644482e41b4608bf6910`; verify full follow-up delta and any separately triggered CI rather than relabeling the prior runtime execution. The 182-path historical plan remains valid only if the actual new compare confirms exact status inventory. Preserve round-2 archives and Task 1 RED at original SHAs.

Coordinator reconciliation is not independent exit review: this coordinator participated in candidate implementation. Request a separate reviewer to inspect the complete PR delta against v2, exact 38-row/98-observation proof mapping, native transaction and callback semantics, server error recovery, canonical/ordered resource boundary, admission/cleanup, historical migration/SQL regressions and evidence hashes. Pay particular attention to same-owner ordering, shared-to-exclusive rejection, actual release of earlier locks after savepoint rollback, and preserved original/secondary errors; full savepoint failure injection remains Task 3. No global composed consumer ordering proof or new capability is claimed. Record independent findings, remediation and any affected requalification. Task-1-only exception does not extend to Task 2.

| Exit item | Disposition |
|---|---|
| Task 2 implementation / hosted focused qualification | IMPLEMENTED_CANDIDATE / CI_VERIFIED at `073a728a1dfcf1c8e2b5644482e41b4608bf6910` |
| Technical source/evidence reconciliation | COMPLETED by implementation coordinator |
| Documentation-only final revision | Reviewed delta required; new CI separately tracked |
| Independent exit review | PENDING |
| Owner acceptance and merge authorization | PENDING |
| Task 2 closeout | NOT_CLOSED |
| PG03A remaining 44 runtime / 9 external obligations | NOT_VERIFIED |
| Task 3 implementation and merge | Not started / not authorized by this record |

Keep PR #41 Draft until independent review disposition and Owner acceptance. Do not change PG03A Full, G-TXN/G-CONC, inventory/purchasing, production or main status.
