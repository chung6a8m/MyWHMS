# WHMS-PG-02 Task 7 — hosted focused result and scoped review (2026-12-14)

**Disposition:** HOSTED / FOCUSED_PASS; Task 7 technical source/evidence review APPROVED in the reviewed scope. No additional actionable remediation identified. This is not Full qualification, whole-PG02 final review, Owner result acceptance or merge authorization. The coordinator must record Task 7 release and grant Task 8's implementation slot; Task 8 has not started.

## Exact reviewed and executed identities

- Branch: v2. Reviewed range: `66c2a96377ac9893a6124f8f19e7eb83986713c9..069a86e5d3cf8658810e91e0f9c859371eb10103` (20 commits). Candidate and fixture source: `069a86e5d3cf8658810e91e0f9c859371eb10103`; candidate tree `f0537beabe07fb4ea7fb9a9f10f8914263377f2f`.
- Prior [Task 7 recovery record](WHMS-PG-02-TASK7-RECOVERY-20261214.md), [review checkpoint](WHMS-PG-02-TASK7-REVIEW-CHECKPOINT-20261214.md) and [CI impact record](WHMS-PG-02-TASK7-CI-20261214.md) retain all original REDs, local green source/fixture identities, limitations and immutable evidence. No historical checkout is claimed recovered, and no prior receipt is relabeled.
- Application publication: Default/Release, 563 files in retained provenance; source and active toolchain source both `069a86e5d3cf8658810e91e0f9c859371eb10103`. .NET SDK 10.0.405, runtime 10.0.16. Actual qualified application DLL SHA-256 `2c82c2c8ec617cc9ca644117cb67ba86e4e9baac4ede0271c09afd0326b5d3bb`; fixture DLL SHA-256 `b00ab948706914f88576a284cf82ff28e117496e2ca89ee557ae8af3350671fa`; original publish manifest SHA-256 `6510cb72663a1544b9657d4adc7066e867bd5c3878a2e95117eadd80c0327a48`. Binary hashes are reconciled from qualified build/fixture receipts; binaries were not downloaded and independently rehashed in this review.
- PostgreSQL configured image `postgres:18.7-bookworm@sha256:e742a2668255221388004f3a42b6150a2103f5054ab3a4a93ae9e4f01e551c35`; observed RepoDigest matches configured digest; observed service health healthy.
- Actual hosted fixture UTC 2026-12-14T14:03:24.0108876+00:00 to 14:04:04.9860620+00:00, run 49303755062 attempt 1, job 151702604987, both fixture and hosted reconciliation succeeded.

| Workflow at exact candidate | Result | Run |
|---|---|---|
| Vendor, Ubuntu and Windows | 2/2 success | [49303755011](https://github.com/chung6a8m/MyWHMS/actions/runs/49303755011) |
| SQL Server foundation build/runtime, Ubuntu and Windows | 2/2 success | [49303755114](https://github.com/chung6a8m/MyWHMS/actions/runs/49303755114) |
| PostgreSQL PG02/Http focused | 1/1 success | [49303755062](https://github.com/chung6a8m/MyWHMS/actions/runs/49303755062) |

The Ubuntu foundation job's existing platform-selected qualification-routing and WHMS-00C practice steps are skipped, while the Windows job succeeds; this is not a missing PostgreSQL check. All five actual jobs concluded success. SQL Server smoke does not establish the affected native role/catalog/browser/history regressions.

## Independent byte and source reconciliation

The original [hosted ZIP artifact 16761655398](https://github.com/chung6a8m/MyWHMS/actions/runs/49303755062/artifacts/16761655398) was downloaded and independently inspected, using Python SHA-256/ZIP/JSON and a separate checked source-byte SHA-256 calculation, not merely the workflow's green header or its reconciliation script. Original archive SHA-256 `68d13891455a2883490d20dd13747891b496228a8c6b8a5a826853603d64f1f6`, exactly matching GitHub metadata; 1,546,589 bytes, 2,027 files, 12,781,423 uncompressed bytes, CRC check clean. Artifact expires 2026-12-28T14:04:08Z; preserve the original downloaded ZIP separately before expiration. The raw ZIP is not added to Git in this review.

| Raw check | Result |
|---|---|
| Parent required/checked/assertion sets, unique and passed; independently reconstructed from source literal and lifecycle vectors | 128/128, exact; sorted newline-joined ID SHA-256 `16893c98b9d328d04a4533bf8716f2c36f1f2cdc6f7a4b11a835bd04d526f5de` |
| Child declarations versus source CatalogHttpContract.cs; observation key vectors | 301 children / 1546 observations, exact, no missing, unexpected, duplicate or failed rows; sorted newline-joined observation-key SHA-256 `76d5df1b5742ea8151f16960dcf64e704f4553c04a9f0b4f88d09bc21b76ec34` |
| Groups C / L / S / N | 96/597, 11/33, 50/201, 144/715 children/observations |
| Committed fixture file bytes versus adapter source hashes | 34/34 exact SHA-256; sorted path/hash inventory digest `4c1b949eee283aa9ce873dcef12e154127002700f51a64a2930e7ba54191c586` |
| Original adapter source bytes | SHA-256 `efdc84bbbb9a53f7332fcb8265fe8fb3318e9eb885e484878d1c0fc6fe9579bd` matches receipt |
| Body index membership / lengths / SHA-256 | 1991/1991 (1825 JSON, 90 XLSX, 59 JS, 17 raw body; 959025 bytes); 1649 retained body references matched index hashes |
| Raw log digests | Adapter 10/10; fixture 8/8 |
| Reconciliation raw-file digests | 5/5 |
| Compilation / execution | 0 warnings, 0 errors; compileExit=0, fixtureExit=0 |
| Cleanup | One owned disposable database created/removed; three owned processes with drained stdout/stderr; migrate exits 0, two servers intentionally fixture-stopped exit 137; build scratch cleaned and fixture scratch REMOVED; no undrained logs, errors, primary or cleanup failures |
| Hosted flags | FOCUSED_PASS; qualificationEligible=false; compositeQualificationEligible=false; 463 Full assertions outstanding; PG02-12/13 PENDING and composite PG02-14 PENDING_COMPOSITE |

Key raw byte SHA-256 values:

- fixture.json: `df9178883418702e65987c65b6ea4d14b3920b7ef9d9598c4a4605415c850203`
- postgres-smoke.json: `a1a88e65c565086c9e4678152c2f542000672c513f0933507f95fbfe4474eb3c`
- http-child-ledger.json: `e4c4478dfcec0d0d5b9a7ec64c0d23ad70b803e46ca608c0f294be5537b8b034`
- http-child-observations.jsonl: `92cb524ddb97b3719a710add31bf3b9819e6289560ab524ecce2c7fe1ab0ebeb`
- http-business-index.json: `456d38d697d39742b2033bcc4ccf45052719ca80c6f23a77cf24c807edd538ae`
- pg02-task7-hosted-reconciliation.json: `02a3abfdcce3394eebbb67890c3b1d9a36531c5ed9480b99b9f1b3a0d94cf0d4`

**Known projection limitation:** exact Decimal parsing reconciled 8478 numeric leaves with zero missing and one value difference: `/facts/httpNumberCounterSetup/4/holderRow/UnitPrice` original `9999999999999.123456`, PowerShell adapter projection `9999999999999.123`. Of 56158 scalar leaves, 67 timestamp representation differences identify equal instants; the decimal difference is not equivalent. The original fixture, JSONL and original body bytes, not the adapter projection, are authoritative for exact-value evidence. No raw byte is rewritten; retain this explicit non-equivalence in Task 9 composite reconciliation. This is the already disclosed adapter projection limitation, not a failed native business value assertion. There is no need to widen the current fix to shared adapter serialization solely for this independently verified focused run.

## Scoped technical review dispositions

- Capability boundary: explicit controller/action/method admission for 17 added catalog/settings/grant pages and 97 added POST actions, 34 Form/Columns entries, 13 lookups, 12 permitted admin keys including two existing foundation keys. Restricted PostgreSQL UserData keeps IsAdmin=false, filters native authorized permissions; future/unimplemented paths, query ambiguity and account-bound session checks remain constrained. SQL Server unrestricted branch preserved. Source anchors: DatabaseCapabilities.cs, DatabaseCapabilityMiddleware.cs, UserDataScript.cs, SessionContext.cs; native capability, cookie/antiforgery, transport and exact allowlist assertions passed. No broad business-prefix admission or new Owner policy.
- CRUD/value/number and Name paths: reviewed fixture source anchors CatalogHttpCrudCases, CatalogHttpValueCases, CatalogHttpNumberCases, CatalogHttpNameCases and CatalogWorkbookOracle; typed before/after rows, counters, fixed literal expected values, independent workbook/SQL observations, negative behavior and native Name/criteria versus accent-tolerant search are distinguished. Hosted C/N children passed; native browser interaction is not inferred from HTTP export.
- Live stage: CatalogHttpStageCases creates precisely one committed fixture-only version marker, not an actual later migration, tests native Product/CompanySettings meaning changes through the same live process/cookie, confirms unchanged business data/counters and exact restored VersionInfo/relation inventory. L children pass. Fixture-owned marker and all database/process resources cleaned.
- Scope and RoleSaveHandler: source adds commit-time UserRoleRow.Fields cache generation invalidation, preserving native cache/transaction lifecycle. CatalogHttpRoleCases warms a real cookie, preserves full role/membership binding tuples, performs native role rename, checks immediate native scoped List/Retrieve/committed Update before separate refresh, and tests revocation, reactivation, dependency deletion and cleanup. Raw post-rename List returned 200 with the same initial cookie; native Update storage changed only the intended warehouse Description; bindings and subsequent refresh observations passed. SQL Server companion in WarehouseSecurityMatrix.RunNativeRoleLifecycle/Program is present, source-reviewed for same-cookie rename and SQL binding/warehouse observations, but remains NOT_EXECUTED under Task 9.
- PG02-T7-R1 (P2): FIXED / hosted verified. Error requires native error-only envelope with allowed Code/Message, rejects duplicate properties and retains status/code/arguments/details constraints. CompletenessGuards calls positive and five negative disclosure counterexamples through the real predicate; PG02-14/closed-required-ledger passed. Independently observed six hidden/nonexistent Retrieve/Update/Delete original HTTP400 bodies are identical bytes containing only native Error Code/Message; observations preserve rows. The contract does not require localized message byte equality in general.
- F-PG02-CI-01: FIXED / hosted verified. Correct PG02/Http invocation, seven-version selection and original evidence upload/reconciliation. F-PG02-CI-02: RESOLVED as secondary cleanup symptom; fresh run completed actual owned database/process cleanup.
- Evidence safety: reviewed CatalogHttpEvidence and session safe-evidence path. Indexed bodies exclude Account authentication, RemoteData.UserData and User/Create credential bodies; scan of retained JSON/JS/raw bodies found no obvious credential/token/cookie field keys. This is a scoped evidence-safety review, not a claim of exhaustive secret scanning.
- No new actionable code finding in the reviewed scope. The old 143/143 pure contract probe remains bound to fixture `639a8c6e` and original tested application `93036173`; it was not rerun as a separate standalone probe on the candidate. The new R1 guard and focused harness actually executed on `069a86e5d3cf8658810e91e0f9c859371eb10103`, so no old probe result is relabeled. Earlier source review and archives are referenced at their original identities, not replayed.

Review limitations: this review is a separate static/source and artifact audit of Task 7's changed scope and the earlier bounded review findings, not an additional independent human reviewer or a new local execution. The CI orchestration was authored in a preceding assistant turn; raw evidence checks here were performed independently of that script. No full repository or all historical failure attempts were re-executed, no application binaries were independently rebuilt, and the historical candidate archive was not re-downloaded in this session (earlier byte reconciliation remains at its own checkpoint). No other business gate is inferred from green CI. The documentation-only record after the tested SHA adds no application, migration, fixture, workflow or toolchain input change; its commit and any subsequent CI result are distinct from `069a86e5d3cf8658810e91e0f9c859371eb10103`.

## Handoff boundary

Task 7 technical scoped review is approved, existing actionable findings are resolved in the stated scope, and the coordinator can release Task 8 using the tested identity plus the documentation-only delta. Do not mark Task 7 closed before the coordinator's release is recorded. Task 8 Browser, Task 9 actual PG02/Full with exact rebuilt 65cc659 baseline, browser, affected SQL Server native/browser/history regressions, external PG02-12/13/14 and whole-branch review remain pending. PG02 NOT_QUALIFIED; PG03–PG06 not implemented by this review; Owner acceptance NOT_RECORDED; main merge/production NOT_AUTHORIZED.
