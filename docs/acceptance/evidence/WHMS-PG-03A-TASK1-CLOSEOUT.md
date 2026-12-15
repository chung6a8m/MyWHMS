# WHMS-PG-03A Task 1 — Owner-accepted closeout

**Task 1 CLOSED / OWNER_ACCEPTED; PR CI_VERIFIED.** 2026-12-15 (UTC+07). Scope: contract, source audit, frozen planned vector, pure probes, runtime admission design and actual baseline RED. **PG-03A remains IN_PROGRESS / runtime NOT_VERIFIED.** Tasks 2–5 are not closed. Post-merge CI is recorded independently below.

## Owner decision and technical disposition

Owner instruction (verbatim):

> Tôi chấp nhận kết quả technical review và CI 6/6 tại HEAD 1ec4718fce1839c77b13506c0af425a10c1d5ba2 thay cho separate independent exit approval, chỉ trong phạm vi PG-03A Task 1. Hãy ghi nhận Owner-approved exception, merge PR #40 vào v2, closeout Task 1 và kiểm tra CI sau merge. Không đóng toàn bộ PG-03A.

[Owner approval recorded on PR](https://github.com/chung6a8m/MyWHMS/pull/40#pullrequestreview-6345951521); [follow-up technical review](https://github.com/chung6a8m/MyWHMS/pull/40#pullrequestreview-6345919944). Disposition: OWNER_APPROVED_EXCEPTION (separate independent exit approval replaced for this Task 1 and exact accepted HEAD only). The coordinator authored earlier changes; this is not a fabricated independent approval. F40-01/F40-02 fixed / CI_VERIFIED; no new actionable findings. No general change to the independent review policy, no later gate waived.

## Source and acceptance identity

| Identity | Exact SHA / result |
|---|---|
| PG02 Owner-accepted entry v2 | 62164383fe0e42d4cc8731a6e9be22b5c0c45e28 |
| Original PG02 implementation evidence | 40d41f9da5cedc38451eb6f4f3d3ffebab248494 |
| Original executed Task 1 RED and hosted evidence | 3807d7eb767186897027c14d5769156dc1b06c90 |
| Final reviewed and Owner-accepted PR40 HEAD | 1ec4718fce1839c77b13506c0af425a10c1d5ba2 |
| Merge commit on v2 | e05289750b8e59a99a7933ab0e89f050ebf05850 |
| Approved and merge Git tree (both identical) | 057fe791312a73d0dfd3a9503942e1293d7cb3b2 |

[PR #40](https://github.com/chung6a8m/MyWHMS/pull/40) merged successfully, using exact accepted head with unchanged v2 base. GitHub compare HEAD to merge has zero changed paths. Merge parents are original base and accepted head. Source equivalence is not a new execution. Merge commit message retains Owner approval, technical scope and separate pending v2 CI.

## Original and final PR evidence

[Original hosted evidence](WHMS-PG-03A-TASK1-HOSTED-REVIEW.md) preserves original tested SHA, exact receipt hashes, raw compressed RED and original ZIP digests. Do not relabel old evidence. Final HEAD has fresh 6/6 actual PR jobs (not merely a reused result): [G-VENDOR 49478957547](https://github.com/chung6a8m/MyWHMS/actions/runs/49478957547), [Foundation 49478957124](https://github.com/chung6a8m/MyWHMS/actions/runs/49478957124), [PostgreSQL and selected SQL business 49478957150](https://github.com/chung6a8m/MyWHMS/actions/runs/49478957150). Additional G-VENDOR 49482023567 2/2 PASS is not counted again.

The final technical review rehashed archive 16850677256 (PG SHA256 dd666d322c66d1b0205c739d9fde3a1e12845613631104766bfcbea4ea9f315c) and 16851853436 (SQL SHA256 150958320a62a799e18d67c64ebedd6f9e28bff87c88711c184f569ea1f54c53); verified raw RED SHA256 ec05b801f13ca4c21735e785521f46d969ad5c0b208d60861b09a11fc95f179b, expected native SQLSTATE 42601 in legacy InventoryLocks.Acquire, active ReadCommitted owner, zero expected-key advisory locks after rollback, owned DB removed and no infrastructure/cleanup error. Exact raw evidence and archive references remain in the review; retain archives outside Actions. No claim that a correct PostgreSQL lock primitive has passed.

| Evidence at accepted HEAD | Result |
|---|---|
| Actual initial RED | EXPECTED_RED / VERIFIED, no runtime qualification |
| Pure contract checks | 505/505 (333 PG03A) |
| PG02 Full | 591/591 |
| PG02 Http focused | 128/128 |
| PG02 Browser focused | 26/26 |
| SQL current inventory | 19/19 |
| SQL current masterdata/browser | 213/213 |
| Reference key vectors | 22/22 independently recomputed |
| Planned vector | 91 identities, 82 fixture + 9 external; NOT_EXECUTED runtime |
| Reviewed historical-base impact | 177/177 exact paths/statuses |

Do not aggregate focused counts into Full, treat pure checks as PG03A runtime, or claim historical SQL replay. The same 288-line/77-path source scan was reproduced after replacing only the source SHA. Seven intervening evidence-follow-up paths had no application, fixture executable, workflow or oracle change.

## v2 CI after merge (separate)

Observed on 2026-12-15 after merging exact SHA e05289750b8e59a99a7933ab0e89f050ebf05850 (event push):

| Workflow | Run | Observed outcome |
|---|---|---|
| G-VENDOR | [49482473277](https://github.com/chung6a8m/MyWHMS/actions/runs/49482473277) | PASS 2/2 |
| Foundation Linux/Windows | [49482473329](https://github.com/chung6a8m/MyWHMS/actions/runs/49482473329) | IN_PROGRESS |
| PostgreSQL + selected SQL business | [49482473376](https://github.com/chung6a8m/MyWHMS/actions/runs/49482473376) | IN_PROGRESS |

**Post-merge CI final verdict PENDING**, not PASS. PR CI remains verified. The closeout documentation-only follow-up is prepared separately to avoid a push to v2 cancelling the merge run (workflow concurrency cancel-in-progress). Before integrating the documentation follow-up, verify the actual final merge runs, record job outcomes at the merge SHA and recheck the v2 lease/delta. This staged document records observed status, not a future result. No runtime inputs are intended to change; retain original tested SHAs.

## Remaining scope

Task 2 — Transaction-held Locks is next after post-merge CI reconciliation and a newly reviewed impact plan. Require actual 38-row Locks fixture, owner and provider admission, deterministic signed key, bounded wait, cancellation, release and first-row contention proofs. Remove the temporary mandatory legacy RED invocation only in the first Task 2 implementation commit after preserving actual RED. Tasks 3–5 remain planned; all 91 runtime/external obligations NOT_EXECUTED. PG02 remains CLOSED / OWNER_ACCEPTED. PG03B/C, PG04–PG06 remain planned. No application/migration/vendor/dependency changes in Task 1; no PostgreSQL capability expansion, main merge, production acceptance or waiver of later independent review.
