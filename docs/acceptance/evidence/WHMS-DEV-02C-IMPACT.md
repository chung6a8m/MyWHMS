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
| MAINT-01 business and DEV filesystem | `7b9c53dbc88338d3a964f0567f9044978a9d1cd8`, `7de5454f9e2b3f5139456396fc1a52cbd34bb8` | Review exact servicing, build/publish, test-harness and runtime deltas. Historical scope and original proof limits are recorded in the MAINT-01 closeout. |

Original evidence hashes and limits are in the [A](WHMS-DEV-02A-CLOSEOUT.md), [B](WHMS-DEV-02B-CLOSEOUT.md) and [MAINT-01 closeouts](WHMS-MAINT-01-CLOSEOUT.md). The external candidate archive will bind raw logs, effective build inputs, manifest hashes, and exact tested SHA/tree. A documentation-only delivery delta will be enumerated separately.
