# WHMS-PG-02 Task 2 — recreated schema evidence, 2026-12-14

## Result and boundary

**Schema: FOCUSED_PASS, 170/170 at the corrected source `7ea73dd2`. Independent Task 2 source review: APPROVED after scoped I1 correction review at `7ea73dd2`. Task 7 and PG-02 remain incomplete.**

This is new execution after the [recovery search](WHMS-PG-02-RECOVERY-SEARCH-20261214.json), under the [reimplementation record](WHMS-PG-02-REIMPLEMENTATION-20261214.md). The original `1dcff9f` checkout/bundle and its raw evidence were not recovered. No historical result or artifact hash is reassigned to this code.

The recreated Task 2 adds two forward PostgreSQL catalog/access migrations, the approved database-owned canonical Name function and eight expression indexes, and a production schema-stage guard. The guard admits only the eight explicit migration prefixes and revalidates the full catalog stage on the supplied live connection. The migration command rejects incompatible state before `MigrateUp` and retains the named compatibility error. The focused fixture covers fresh creation, independent PG01 upgrade, populated repeat/start/restart, direct constraints, canonical Name writes/concurrency and mutated-schema rejection.

## Exact new inputs

| Input | Identity |
|---|---|
| Recovery entry | `0b872b75e8d50dd764d50d8e6e594d0b9c97543a` |
| Task 2 review base | `5828bca7dfe59c6ce4bd3856964815932cf8a3f1` |
| Qualified current application source | `7ea73dd2405c45b43afd5ab1bcbbd647d99b1f19` |
| Final executed fixture source | `7ea73dd2405c45b43afd5ab1bcbbd647d99b1f19` |
| Current application DLL SHA-256 | `3d18837dc0c9c220be8924ae59a201d32352d5bf7f88072a56ae529166dc0476` |
| Current publication manifest SHA-256 | `e65f445e6766f00d00ae429f2538ee79da89e2eea4ead21944dc33f6004e6dd9` |
| Separately rebuilt PG01 source | `65cc659bf12c3a7572edf8b119c77ca340890e1e` |
| New PG01 DLL SHA-256 | `a32b9d931f0a3b7e298e315a8991b9cd7bf488da29f731249f4864c499b11e0d` |
| New PG01 manifest SHA-256 | `80b0d8e413e82fe9835bc47e083b7c530e2e8b701df6265a727d93e6d33b2ec1` |

Both publications use the existing qualified Default/Release flow, SDK 10.0.405, runtime 10.0.16, Node 24.23.0 and npm 11.21.3. The disposable native Linux server is PostgreSQL 18.7, UTF8, with Unicode 16.0 and the qualified built-in `pg_unicode_fast` collation. Both builds have 563-file inventories, zero compiler warnings/errors, clean generated-source/dependency-lock parity and empty stderr. The original historical d667 publication is unavailable and is not used.

The initial valid focused result used application `580ac6c` and fixture `6e9fd681`; that fixture-only delta cloned two retained `JsonElement` values before their manifest documents were disposed. Those identities remain in the original archive. The subsequent I1 correction changes the application and has its own qualified publication and new full Schema execution at `7ea73dd2`.

## Final focused execution

The coordinator invoked the existing `scripts/build/Invoke-PostgresSmoke.ps1` with `-Stage PG02 -CheckSet Schema -DisposableServer`, the exact current source/DLL above, and all five independent baseline arguments: baseline publication directory, authentic source repository, exact baseline SHA, baseline DLL hash and baseline toolchain source ref. The adapter retains the resolved command inputs and both artifact identities in its original receipt.

| Observation | Actual result |
|---|---|
| Fixture compilation / execution | Exit 0 / exit 0 |
| Fixture / adapter final status | `FOCUSED_PASS` / `FOCUSED_PASS` |
| Required / checked assertion vector | 170 / 170, exact membership |
| Failed, missing, duplicate, unexpected assertions | 0 each |
| Completeness errors / cleanup failures / adapter errors | 0 each |
| Owned databases | Fresh and upgrade both created, cleanup attempted and removed |
| Owned processes | Seven, all exited with streams drained |
| Adapter scratch | `REMOVED` using its original ownership token |
| Full / composite eligibility | `false` / `false` |
| Raw fixture SHA-256 | `deefab85cc04679282a420dfbfdfcc02fd7808294743bcba51473d6c944c9244` |
| Adapter receipt SHA-256 | `9f3ed0a54027278fb9292f4ca42db52bc916a325549465d6777e0deb80f57130` |

The independent reconciliation reads original JSON numbers as decimal values. All 1,417 numeric leaves in the corrected adapter's embedded fixture equal the raw fixture exactly. There are no structural/value projection mismatches. Two timestamp formatting differences are individually retained and represent exactly the same instants. The original fixture remains authoritative; no blanket rounding tolerance is applied.

The 143-check pure fixture contract probe passed earlier at `eecff3b1945af3239929cd5296a2ebabc6aef6e9`, with qualification eligibility false. Its exact probe source and results are retained. Later changes affect only the Task 2 runtime implementation/observations and its dispatcher; the closed contract/probe implementation is unchanged. The new runtime fixture compiles and executes at the final source above. No fresh 143-check execution is claimed for a later source.

## Preserved failing attempts and corrections

| Executed source / attempt | Observation and disposition |
|---|---|
| Fixture `6725107`, genuine PG01 publication `65cc659` | Meaningful initial RED: real successful migration applied five IDs; independent PG02 expectation required seven. Two separately verified copies of the same PG01 artifact were used only for this regression demonstration, never as upgrade PASS. |
| Fixture `bc4a161` | Compilation failed with two CS4007 errors from spans across awaited expressions. Fixture-only `eecff3b` materializes the observations before comparison; expectations are unchanged. |
| App `384ceba`, fixture `716c5e7` | 76/170 checked before an observer counted eight expression-index attributes as table columns. The corrected catalog query limits relation kinds and retains the eight actual `:i` index attributes; the forbidden-column rule is unchanged. |
| App `384ceba`, fixture `b488492` | 125/170 checked. The real incompatible-source migration exited 1 without changing schema or the five baseline versions, but a generic wrapper hid `PostgresSchemaIncompatible`. The filtered native rethrow fixes this concrete application defect. |
| App `384ceba`, fixture `1aac1da` | Meaningful grouping RED at 140/170: a regrouped grant CHECK rejected a previously valid all-grant shape with SQLSTATE 23514, while both production guards incorrectly admitted it. State restoration was verified. Exact pinned deparse comparisons now preserve parentheses and reject this change. |
| App/fixture `580ac6c` | All 170 assertions recorded passed, but final receipt serialization threw `ObjectDisposedException` for retained manifest JSON elements. Fixture exit 134, retained status `RUNNING`, adapter `FAIL`; this attempt is not a PASS. The two retained values are now cloned. |
| App `580ac6c`, fixture `6e9fd681` | Initial valid 170/170 `FOCUSED_PASS`, valid terminal receipts and successful cleanup; predates I1 review. Raw fixture SHA-256 `38e6fec09fef0f7505f1402d698d1921586f006ab51c1bda0747dc4ef6fa6289`; adapter `443911bab5274df5ebcc11956f5c365fb3120ef487abf83d7cf1e95593999c82`. |
| App `580ac6c`, fixture `0659f9f` | I1 prerequisite failure, 140/170: altered-index construction evaluated recently deleted proof rows and raised `22P02` before the guard test. This is not the intended RED. |
| App `580ac6c`, fixture `6ff3263` | Meaningful I1 RED, 140/170: independently reconstructed empty relation accepts the altered index; it rejects `Each` with `22P02` and merges `01`/`1` with `23505`. The independent observer rejects it but both production guards admit it. State is unchanged and restored after rollback. |
| App/fixture `7ea73dd2` | Corrected 170/170 `FOCUSED_PASS`. Both guards reject the altered index with named `PostgresSchemaIncompatible`; all approved schema, upgrade, Name and startup checks still pass. |

Early assertion failures can prevent the separately planned upgrade database from being created; the closed ownership assertion then fails for the missing phase. The original facts distinguish that incompleteness from cleanup failures. Every database actually created in these attempts was removed. The final successful run creates and removes both required databases.

The current-only build before the two application fixes has its own source `384ceba`, DLL `7934da7ce5aa111e66d6a9d93de184ef96c76b3294cb6651a41bb4fb4972e56f` and manifest `8dd068ace503c25f8893d66c17b685b8a3d789b06ba609003f9194e01a1d96ae`. Its raw diagnostics and complete documentary build inputs remain part of the evidence; it is not the final application artifact.

## Evidence and remaining obligations

The [independent Task 2 review](WHMS-PG-02-TASK2-RECOVERY-REVIEW-20261214.md) covers `5828bca7dfe59c6ce4bd3856964815932cf8a3f1..6e9fd681f648964bb255979f2368da276a43ac11`. It confirms the retained focused result and identifies one Important gap: production index-expression comparison erases semantic numeric/text casts. Fix round 1 adds a real altered-cast regression before changing the production comparison. The corrected guard accepts only the two exact approved qualified/unqualified PostgreSQL expression forms, retaining all other casts and grouping as significant. The child remains under the existing parent, so Schema still requires exactly 170 rows. Corrected execution passes. The [independent scoped re-review](WHMS-PG-02-TASK2-RECOVERY-REREVIEW-I1-20261214.md) of `6e9fd681..7ea73dd2` closes I1 and records Approved, with no new Critical/Important issue. This is Task 2 source-review approval, not Owner acceptance or PG02 qualification.

The [original documentary archive](raw/WHMS-PG-02-RECOVERY-TASK2-20261214.zip) contains the selected initial build reports, manifests/input hashes, pure probe, failing attempts, initial valid focused receipts, logs and numerical reconciliations. Its `archive-index.json` lists the SHA-256 and size of each original file. It excludes application binaries, credentials and unrelated workspace inventories. This unchanged archive has 160 entries, 1,119,160 compressed bytes and SHA-256 `248655753d0b0e349fe7a721ef37c761777ebc33f93796fdc128d85d6a887ea8`.

The separate [I1 correction archive](raw/WHMS-PG-02-TASK2-REVIEW-FIX-20261214.zip) preserves the three I1 runs, corrected build reports, exact numeric reconciliations, environment replacement report and superseded build-1 retirement receipt. It has 67 entries, 592,504 compressed bytes and SHA-256 `38d6cd7c9376e418c6149089947b614147a59a638f8d6c2fa5d38c9251789878`. No initial evidence was rewritten.

The original PostgreSQL process session became unavailable before the I1 regression. The correction runs use a newly owned PostgreSQL 18.7 cluster on loopback port 55433 with the same verified binary and qualified Unicode/collation properties. The unavailable prior target was left untouched; its earlier executions are not reassigned to the new environment. The separately verified PG01 baseline and build-2 publication retained their identities. Superseded build 1 was retired only after documentary copies and hashes were verified, using its original ownership token; its source, manifest, DLL and retirement facts remain in the archives.

After I1 review approval and completion of its consumers, superseded build 2 was also retired with its original ownership object. Its 17 documentary reports were copied and rehashed before removing the 838,334,055-byte, 563-file publication; the baseline and corrected build 3 remain. The [original retirement receipt](raw/WHMS-PG-02-TASK2-BUILD2-RETIREMENT-20261214.json) has SHA-256 `07bb8e04f539ecada6e16c803ed2b4d961f9a35876e7cfe339c2a433e2d81f9b`. A final console sentence retained an incorrect build label; the original receipt, verified path absence and retained build-3/baseline paths establish the actual action.

All 28 historical DefaultDB migration files retain their exact bytes from the recovery entry. This byte comparison is not a SQL Server runtime regression result. Affected SQL Server runtime/hosted obligations remain required.

### Existing hosted workflow observation

At source `6e9fd681f648964bb255979f2368da276a43ac11`, the existing [foundation build/runtime workflow](https://github.com/chung6a8m/MyWHMS/actions/runs/49204480581) and [vendor verification](https://github.com/chung6a8m/MyWHMS/actions/runs/49204480615) concluded success. This records their hosted workflow status, without assigning new business assertion counts or PG02 qualification.

The existing [PostgreSQL foundation workflow](https://github.com/chung6a8m/MyWHMS/actions/runs/49204480573) concluded failure. Its original fixture receipt is explicitly `Stage=PG01`, `CheckSet=Full`: `PG01-02/postgres-selection` expected the five PG01 migration IDs but selected the seven actual PG02 IDs, before database work. The missing planned fresh database also makes its closed cleanup assertion fail; no database was created in that run. This is not a PG02 Full execution or CI PASS. Task 9 must replace the hosted stage invocation with the complete PG02 contract and its separate exact baseline; no temporary weakening of the existing check is applied.

The [original hosted artifact](raw/WHMS-PG-02-RECOVERY-PG01-CI-6e9fd681.zip), GitHub artifact ID `16713273555`, is retained byte-for-byte with SHA-256 `32a0324b1c17622878b12f15784cb31dd302debac1b139dc4f7b4dbfe3f3177c`, matching GitHub's artifact digest. This failure remains distinct from the new local Schema result.

Scope47, Names134, Uom53, Catalog71 and Http128 must still be recreated/executed on their applicable new candidates. Browser26, complete Full591, hosted qualification and independent whole-branch review remain separate. The four checkpoint HTTP additions and eight ordered Full phases have not been claimed by this Schema result. Owner result acceptance, main merge and production activation are not performed.
