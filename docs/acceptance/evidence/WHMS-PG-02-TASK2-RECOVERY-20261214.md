# WHMS-PG-02 Task 2 — recreated schema evidence, 2026-12-14

## Result and boundary

**Schema: FOCUSED_PASS, 170/170. Independent task review: PENDING. Task 7 and PG-02 remain incomplete.**

This is new execution after the [recovery search](WHMS-PG-02-RECOVERY-SEARCH-20261214.json), under the [reimplementation record](WHMS-PG-02-REIMPLEMENTATION-20261214.md). The original `1dcff9f` checkout/bundle and its raw evidence were not recovered. No historical result or artifact hash is reassigned to this code.

The recreated Task 2 adds two forward PostgreSQL catalog/access migrations, the approved database-owned canonical Name function and eight expression indexes, and a production schema-stage guard. The guard admits only the eight explicit migration prefixes and revalidates the full catalog stage on the supplied live connection. The migration command rejects incompatible state before `MigrateUp` and retains the named compatibility error. The focused fixture covers fresh creation, independent PG01 upgrade, populated repeat/start/restart, direct constraints, canonical Name writes/concurrency and mutated-schema rejection.

## Exact new inputs

| Input | Identity |
|---|---|
| Recovery entry | `0b872b75e8d50dd764d50d8e6e594d0b9c97543a` |
| Task 2 review base | `5828bca7dfe59c6ce4bd3856964815932cf8a3f1` |
| Qualified current application source | `580ac6c58c2a5dea2bbbdde925de3674fcc1a6cb` |
| Final executed fixture source | `6e9fd681f648964bb255979f2368da276a43ac11` |
| Current application DLL SHA-256 | `ff2983f8d145c7f6fbfa2f895460062184e5d29d8af5f363885c5b5a1ca1021c` |
| Current publication manifest SHA-256 | `1990233a5e11eba51cee23a690ccb308dfa0119d3e6401a4c5d0669adac7f4bc` |
| Separately rebuilt PG01 source | `65cc659bf12c3a7572edf8b119c77ca340890e1e` |
| New PG01 DLL SHA-256 | `a32b9d931f0a3b7e298e315a8991b9cd7bf488da29f731249f4864c499b11e0d` |
| New PG01 manifest SHA-256 | `80b0d8e413e82fe9835bc47e083b7c530e2e8b701df6265a727d93e6d33b2ec1` |

Both publications use the existing qualified Default/Release flow, SDK 10.0.405, runtime 10.0.16, Node 24.23.0 and npm 11.21.3. The disposable native Linux server is PostgreSQL 18.7, UTF8, with Unicode 16.0 and the qualified built-in `pg_unicode_fast` collation. Both builds have 563-file inventories, zero compiler warnings/errors, clean generated-source/dependency-lock parity and empty stderr. The original historical d667 publication is unavailable and is not used.

The final fixture delta from `580ac6c` to `6e9fd681` clones two retained `JsonElement` values before their manifest documents are disposed. Application inputs are unchanged, so the same verified current publication is reused; this is not a new application build or a relabeled source SHA.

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
| Raw fixture SHA-256 | `38e6fec09fef0f7505f1402d698d1921586f006ab51c1bda0747dc4ef6fa6289` |
| Adapter receipt SHA-256 | `443911bab5274df5ebcc11956f5c365fb3120ef487abf83d7cf1e95593999c82` |

The independent reconciliation reads original JSON numbers as decimal values. All 1,411 numeric leaves in the adapter's embedded fixture equal the raw fixture exactly. There are no structural/value projection mismatches. Two timestamp formatting differences are individually retained and represent exactly the same instants. The original fixture remains authoritative; no blanket rounding tolerance is applied.

The 143-check pure fixture contract probe passed earlier at `eecff3b1945af3239929cd5296a2ebabc6aef6e9`, with qualification eligibility false. Its exact probe source and results are retained. Later changes affect only the Task 2 runtime implementation/observations and its dispatcher; the closed contract/probe implementation is unchanged. The new runtime fixture compiles and executes at the final source above. No fresh 143-check execution is claimed for `6e9fd681`.

## Preserved failing attempts and corrections

| Executed source / attempt | Observation and disposition |
|---|---|
| Fixture `6725107`, genuine PG01 publication `65cc659` | Meaningful initial RED: real successful migration applied five IDs; independent PG02 expectation required seven. Two separately verified copies of the same PG01 artifact were used only for this regression demonstration, never as upgrade PASS. |
| Fixture `bc4a161` | Compilation failed with two CS4007 errors from spans across awaited expressions. Fixture-only `eecff3b` materializes the observations before comparison; expectations are unchanged. |
| App `384ceba`, fixture `716c5e7` | 76/170 checked before an observer counted eight expression-index attributes as table columns. The corrected catalog query limits relation kinds and retains the eight actual `:i` index attributes; the forbidden-column rule is unchanged. |
| App `384ceba`, fixture `b488492` | 125/170 checked. The real incompatible-source migration exited 1 without changing schema or the five baseline versions, but a generic wrapper hid `PostgresSchemaIncompatible`. The filtered native rethrow fixes this concrete application defect. |
| App `384ceba`, fixture `1aac1da` | Meaningful grouping RED at 140/170: a regrouped grant CHECK rejected a previously valid all-grant shape with SQLSTATE 23514, while both production guards incorrectly admitted it. State restoration was verified. Exact pinned deparse comparisons now preserve parentheses and reject this change. |
| App/fixture `580ac6c` | All 170 assertions recorded passed, but final receipt serialization threw `ObjectDisposedException` for retained manifest JSON elements. Fixture exit 134, retained status `RUNNING`, adapter `FAIL`; this attempt is not a PASS. The two retained values are now cloned. |
| App `580ac6c`, fixture `6e9fd681` | Final 170/170 `FOCUSED_PASS`, valid terminal receipts and successful cleanup as recorded above. |

Early assertion failures can prevent the separately planned upgrade database from being created; the closed ownership assertion then fails for the missing phase. The original facts distinguish that incompleteness from cleanup failures. Every database actually created in these attempts was removed. The final successful run creates and removes both required databases.

The current-only build before the two application fixes has its own source `384ceba`, DLL `7934da7ce5aa111e66d6a9d93de184ef96c76b3294cb6651a41bb4fb4972e56f` and manifest `8dd068ace503c25f8893d66c17b685b8a3d789b06ba609003f9194e01a1d96ae`. Its raw diagnostics and complete documentary build inputs remain part of the evidence; it is not the final application artifact.

## Evidence and remaining obligations

The [documentary archive](raw/WHMS-PG-02-RECOVERY-TASK2-20261214.zip) contains the original selected build reports, manifests/input hashes, pure probe, failing attempts, final focused receipts, logs and numerical reconciliations. Its `archive-index.json` lists the SHA-256 and size of each original file. It excludes application binaries, credentials and unrelated workspace inventories. The archive has 160 entries, 1,119,160 compressed bytes and SHA-256 `248655753d0b0e349fe7a721ef37c761777ebc33f93796fdc128d85d6a887ea8`. The independent review will be recorded separately against its exact source range.

All 28 historical DefaultDB migration files retain their exact bytes from the recovery entry. This byte comparison is not a SQL Server runtime regression result. Affected SQL Server runtime/hosted obligations remain required.

Scope47, Names134, Uom53, Catalog71 and Http128 must still be recreated/executed on their applicable new candidates. Browser26, complete Full591, hosted qualification and independent whole-branch review remain separate. The four checkpoint HTTP additions and eight ordered Full phases have not been claimed by this Schema result. Owner result acceptance, main merge and production activation are not performed.
