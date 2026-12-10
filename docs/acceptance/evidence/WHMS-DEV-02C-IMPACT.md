# WHMS-DEV-02C laptop impact plan

Review base `f4ba80b59109cea425102ecbd8272b9514a04e3f`. DEV-02B main CI confirmed at `aed32c98b9b8891533f559ab32c6f526216032a8`. Use the existing checkout and export each committed test candidate to a separate disposable tree. Record full SHA, tree, complete deltas, exact SDK 10.0.405, .NET/ASP.NET Core 10.0.16, Node 24.23.0, npm 11.21.3, actual LocalDB and browser versions in the external evidence. Keep the original A/B workload definitions and cache state. Persist failures and raw reports before cleanup.

| Scope | Planned execution / disposition |
|---|---|
| DEV02-C01 | Locked npm CI and validated repeat. Test manifest/lock/config/tool identity, missing and corrupt installed files, and failed install. Record install and inventory identities. |
| DEV02-C02/C03, G-BOOT | Real clean and no-op Release MSBuild, source/content/config/import mutations, deletion or damage of phase outputs, new/renamed/deleted server type consumed by an entry point, and injected generator/C#/TypeScript failures. Verify final generated membership, bundle bytes and manifest. Run exact pin, source/vendor audit and release-generator failure guards. |
| DEV02-C04, B01/B03–B06, G-MIG | Run qualification build and independent published inventory, toolchain, generated source, TypeScript, dependency and vendor audits. Compare outputs from committed clean and incremental Release trees. Supply verified candidate copies to runtime (37 named SQL/HTTP assertions per publish) and an affected browser selection. Run the cache, concurrency, timing, selection and consumer-provenance guards. |
| DEV02-C05, affected G-DEV-TRIAL | Exercise a separate mutable build/run tree and an immutable verified release in a disposable trial workspace. Restart the same release and check payload, source/provenance and rejection of dirty inputs. Preserve original mapped-backup proof at its historical identity. |
| DEV02-C06, A04/A06 | Repeat one cold and three warm observations with candidate, compatible `1af98abf1d0dd4c6066697f10efdf1e033a1c1c3`, and no-op Release control. Retain raw phase timings, comparable cache counts and logical bytes before/after cleanup. External npm/NuGet caches retained. Record any slower observation and unmeasured counters. |
| Business, security, unrelated DEV recovery | Check the complete deltas and asset comparability before deciding coverage. Application/migrations/schema oracles and business fixture inputs are expected to remain identical. Candidate execution covers changed build and publish inputs with real SQL and browser checks. Older accepted business and backup receipts remain historical. Unavailable WHMS-06A archives supply no new inherited PASS. Expand per actual asset, behavior, tools or harness delta. |
| Required PR CI | Record Windows and Linux foundation and vendor jobs at delivery HEAD separately from laptop verification. |
| G-DEPLOY and Owner acceptance | Scope remains separate from the laptop increment. |

## Historical identities and complete delta review

Record binary/full `git diff` and name/status inventories from the following sources to the final tested candidate. The deltas include every change from the original revision, including intervening test, driver and policy updates. Assess them together with clean-versus-incremental outputs and each executed candidate check before claiming applicability.

| Original evidence | Original SHA | Boundary to assess |
|---|---|---|
| A fixed workload | `b137609fae13c1e4c82bf1f8cc9eab78e95d5128` | A remediation and closeout, B selected/cache/recovery path and C build phases. It is a historical measurement control. |
| B fixed workload | `106948e2c3b02dadce2088da9fff4265822280f0` | B subsequent registry/browser/recovery/cache changes and C build phases. Preserve fixed assertions and protocol. |
| B selected, browser, session and laptop regressions | `552c7326c5d05dd6cf17fb059bee51a90da2e8fd` | B restore correction and contention remediation, C source and target changes. Run affected published asset/browser and provenance checks anew. |
| B mapped backup and trial provenance | `6a4af98ab98b5273a6f376bc3b771e3d711a0b55` | B cache contention remediation and C generation and npm phases. Preserve mapped transition and SQL/upload oracle when code and schema remain equivalent. |
| B cache contention and final PR | `30a71c5e30307c2c4eb8f6379eeb1ebac04ffeb1` | Documentation and C build inputs change effective identities. Candidate checks must acquire and verify a new artifact. |
| MAINT-01 business and DEV filesystem | `7b9c53dbc88338d3a964f0567f9044978a9d1cd8`, `7de5454f9e2b3f513945d3224264dc0717c3089c` | Review exact servicing, build/publish, test-harness and runtime deltas. Historical scope and original proof limits are recorded in the MAINT-01 closeout. |

Original evidence hashes and limits are in the [A](WHMS-DEV-02A-CLOSEOUT.md), [B](WHMS-DEV-02B-CLOSEOUT.md) and [MAINT-01 closeouts](WHMS-MAINT-01-CLOSEOUT.md). The external candidate archive will bind raw logs, effective build inputs, manifest hashes, and exact tested SHA/tree. A documentation-only delivery delta will be enumerated separately.

## Review and remediation runs

| Tested or planned revision | Impact disposition |
|---|---|
| `fee7a75e4396082532c6977b6605cd755e5b49bc` | Retain original C01 npm, cache/selection/timing and consumer-provenance checks. The later code preserves the locked npm helper and lockfiles. The interrupted fixed comparison remains a diagnostic attempt. |
| `63406b31e13ce17424abb3fa095b4c1279efa6c4` | Retain the physical same-export C04 inventory comparison. The source delta to the subsequent candidate changes environment isolation/restoration and two regression fixtures. Verify fresh publications, compare asset and managed output, and rerun the browser selection where the prior clean-input guard failed. |
| `9ca821af1b792842cc327314e554299bb836fbce` | Execute the generator, invalidation, TypeScript and no-build matrix and the build-driver timing/environment regression. Repeat the complete fixed cold/warm protocol in an exclusive publish cache and independent LocalDB instances. |
| `c86e63c0b8d7356c2ba048edf5b0e1b7f7e28e56` | The only delta from `9ca821af` is the quick-loop test harness. It gives the transient SQL database explicit owned MDF/LDF paths. Execute C05 and the selected master-data browser suite on the new candidate. Neither fixed workload calls the quick-loop test. Keep their executed results on `9ca821af` and compare the candidate payloads. |

The intermediate imports-task compile failure, Sergen rejection of a commented configuration, leftover process environment keys, browser clean-input guard and LocalDB default-path collision each have a separate failure receipt. The repeated comparison retains its own original observation identities. Keep its cache free of other suites' writes.

## PR #33 Windows scaffold fixture

The original PR head `655444ec1a0e72d96f3fe9f4bd9d5e9978ed30c7` passed build/publish and runtime smoke on Windows. The subsequent WHMS-00C scaffold step failed MSBuild `MSB4019` because the fixture's restricted source archive omitted the new build targets. The delta to `738298aead36f7f7c2ed4a8a3e8cdf29b36d3f97` changes only `tests/foundation/Invoke-FoundationPractice.ps1`. The fixture fingerprints the four additional checkout inputs, checks their Git status, exports them from the selected commit and invokes the archived type checker. The checkout digests reflect checkout line endings. The SQL oracle, source/runtime configuration and accepted scenario stay the same.

Execute the cleanup fault-path tests and complete Windows LocalDB migration/scaffold practice at the remediation SHA, including exact fixture-input checks, SQL fresh/upgrade/repeat, generated types and compiler validation. Recheck all four required jobs on the next delivery HEAD. The fixed benchmark, C01–C06, cache, selected browser and trial scripts never invoke this fixture. Their original executions retain the SHAs and limitations recorded in the laptop closeout.

## PR #33 locked-link and TypeScript review findings

Review base `9b2d97f8e9192a7200c8930218ba5f1651bf19fd`. F33-LOCKED-LINK changes validation of the npm-linked Serenity payload against locked NuGet content. Execute the existing npm fixture and a real-app regression with a disposable NuGet cache, same-length installed drift, source-cache drift, failed stamping and recovery. F33-TS-CONFIG changes TypeScript receipt validity. Execute the Release regression with a transitively shared config and an external package-scope change, both with compiler failure, resumed build and no-op reuse. Verify exact locked and generator inputs with C04 clean and incremental Release outputs and the existing foundation guards. Confirm representative real SQL/runtime and asset behavior. Repeat the selected master-data browser against the candidate verified publication and the compatible warehouse baseline. Compare the 567-file candidate inventory and managed methods with the prior browser candidate and record scratch-path differences.

The npm validation and TypeScript checks are timed Release inputs. Repeat the fixed cold plus three warm comparison and its existing 37-case candidate/baseline runtime pair on the exact pins, with an exclusive cache and declared external cache state. Preserve A/B and the pre-review C06 observations on their original SHAs. Foundation export follows any added build inputs, so verify the Windows scaffold contract and all four required CI jobs on the final delivery SHA.

Recompute the full delta from the original laptop C01–C04, quick-loop trial, fixed workload and Windows foundation receipts. The C05 trial and other business/recovery evidence can retain their original scopes if reviewed payload equivalence, dependency and publication checks hold. The source changes are scoped to development/build tooling. No fresh full WHMS-06A execution is planned. Archive all affected checked outcomes, preserve failed reproductions, and bind actual build origin and final delivery separately.
