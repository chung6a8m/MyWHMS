# WHMS-PG-02 Task 7 — review / remediation checkpoint (2026-12-14)

**Status: REVIEW_IN_PROGRESS / REMEDIATION_CANDIDATE / NOT_EXECUTED.** Task 7 is not complete, Task 8 remains held, and PG02 is not qualified or closed. This is an incremental review checkpoint, not the fresh independent whole-task approval.

## Immutable identities

- Review range starts at `66c2a96377ac9893a6124f8f19e7eb83986713c9`; branch read at `94ac90933c08a638daac34d77359e27a999e6ed2`.
- Previously tested application source: `93036173fb3a972d34e884ac189e8d2a46aa4085`, DLL SHA-256 `97f4169fa3782cef539e1cda76aecb93f236a5ada8046101d2e5ba72db773736`.
- Previously tested fixture source: `639a8c6edf288b22c7977146d6bd5e0b9cc598bb`. Its focused result remains attached to this SHA, not to the remediation.
- New fixture-only source commits: `f9ec397774dcfa356ab6dbb00d73427c69c5cc89` and `8122b101f56f558f5b505c6a05769510c9c2c393`. No application source or migration changed.
- Prior recovery record: [checkpoint](WHMS-PG-02-RECOVERY-CHECKPOINT-20261214.md). The lost historical checkout is not claimed recovered.

## Independent archive-byte reconciliation in this session

Read the archived original ZIP directly from GitHub; independently decoded, extracted and computed SHA-256 on its bytes and indexed payloads. The SHA-256 implementation was checked against the standard abc digest. Results:

| Check | Observed |
|---|---|
| Archive SHA-256 | `039e5a757cdea20bc45b7bc6c0e72d0b410ad5636b342c551ac2318caf5591b9` |
| Archive bytes / entries / total uncompressed bytes | 6162484 / 5733 / 48132314 |
| Indexed payloads | 5732, exact membership, all lengths and SHA-256 matched; 47081876 payload bytes |
| Original successful native HTTP bodies | 1991, exact index membership and hashes matched |
| Original child ledger vs observations | Exact required/actual child-step set; 301 children, 1546 observations, all passed, none missing or duplicated |
| Group children / observations | C 96/597; L 11/33; S 50/201; N 144/715 |
| Original parent counts | 128 required, 128 checked, 128 assertion records passed; 463 Full rows outstanding |
| Original fixture receipt SHA-256 | `22d240b7f70e051ee5146c715ea61a18b898ece2bb25aa5864ad889484e40943` |
| Original adapter receipt SHA-256 | `a56d59d40628546f0b41eee8ede04ff019560305f4146d713ea49f54a29c9684` |
| Original fixture/adapter state | FOCUSED_PASS; compile/fixture exit 0; no reported primary, cleanup, completeness or undrained-log failure; scratch removed; qualification and composite qualification false |

Exact decimal lexeme reconciliation of 8478 numeric leaves found zero missing numeric values and one value difference, already disclosed in the recovery record: `/facts/httpNumberCounterSetup/4/holderRow/UnitPrice`, original `9999999999999.123456`, adapter projection `9999999999999.123`. Original bytes are authoritative. No old receipt was rewritten.

Limits: this session did not execute the application/fixture or independently re-hash all 34 fixture source inputs, did not reconcile the exact parent-ID set against the source vector or re-audit all timestamps, and did not repeat the existing 143-row pure probe. The source manifest's original identities remain unchanged. The integrity check is not proof of assertion semantic completeness.

## Source review and finding

Reviewed the capability allowlist and middleware, role-cache invalidation, account-bound session refresh, SQL Server role-companion test, HTTP context, case book, and relevant warehouse-scope, CRUD, name, value, evidence and workbook-oracle paths. This was a bounded source review, not complete independent approval of the whole review range.

### PG02-T7-R1 — P2: missing-entity disclosure oracle

At tested fixture SHA `639a8c6e`, [CatalogHttpScopeCases.cs](../../../tests/postgres/CatalogHttpScopeCases.cs) `Missing` requires 400/EntityNotFound, no disclosed entity and no mutation; [CatalogHttpContract.cs](../../../tests/postgres/CatalogHttpContract.cs) requires disclosure behavior for the six hidden/nonexistent Retrieve/Update/Delete requests. However, [CatalogHttpContext.cs](../../../tests/postgres/CatalogHttpContext.cs) `Error` only required status, code, expected Arguments and absence of Details. A synthetic 400 response containing the expected Error and a top-level Entity with a hidden warehouse would pass that predicate while database snapshots remained unchanged. This is an oracle gap, not evidence of a production information leak.

Remediation candidate: require the native EntityNotFound response to be an error-only envelope, allow only native Code/Message members and reject duplicate properties, preserving the existing expected status/code/arguments checks. The same guard applies to other existing EntityNotFound callers; it does not alter application responses, permissions, IDs, or business rules. Add one positive synthetic response and five negative disclosure/duplicate-envelope counterexamples through the real predicate; wire the guard into the existing closed HTTP completeness assertion. This is an intentionally strict fixture choice; actual native error envelope compatibility must be verified, not silently relaxed.

Disposition: **REMEDIATION_CANDIDATE / NOT_EXECUTED**. New source is committed, but not compiled or run in this session. No fresh runtime result is claimed. The previous 128-parent/301-child/1546-observation evidence remains historical and cannot prove the strengthened condition. The pure negative guards are source only until executed.

## Required continuation

1. Run the existing Task 7 focused HTTP workflow against the updated fixture source, reuse the exact verified application publication only where the unchanged application input and impact record permit; otherwise rebuild with the existing provenance contract. Verify the new predicate, negative guards, exact closed parent and child vectors, archive original responses, SQL before/after snapshots, artifact identities and cleanup.
2. Complete fresh independent whole-Task-7 review including this remediation, original focused evidence, missing source-input/parent-vector reconciliation, role-cache fix and SQL companion obligations. No Task 7 completion without the prescribed review and coordinator release.
3. Implement Task 8 according to [browser native UI addendum](../../superpowers/plans/2026-12-14-whms-pg02-browser-native-ui-addendum.md) only after that release. Browser/Full and Task 9 SQL Server and hosted gates remain NOT_VERIFIED. No Owner acceptance, main merge, PG02 completion or production claim.

Environment limitation: this session has GitHub repository access but no usable local checkout, .NET SDK or PostgreSQL test environment. All new changes are fixture/documentation only; no actual CI result was observed for them.
