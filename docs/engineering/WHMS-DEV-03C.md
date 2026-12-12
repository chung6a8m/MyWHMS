# WHMS-DEV-03C — Laptop Windows x64 Release profile

**PLANNED — 2026-12-12 (UTC+07).** The Owner requested adding this increment; no executable change or new verification result is recorded by this contract.

[Owner decision](../decisions/DEV-03C-LAPTOP-RELEASE-PROFILE.md) · [Acceptance and future laptop handoff](../acceptance/WHMS-DEV-03C.md) · [Implementation plan](../superpowers/plans/2026-12-12-whms-dev-03c.md)

## Goal and boundaries

Make current MyWHMS application Release artifacts used on the Windows x64 laptop smaller through explicit RID selection, while retaining the existing framework-dependent runtime contract, meaningful local evidence and current CI behavior. Use the existing shared cache and impact-based workflow.

The initial delivery covers current candidate publication, selected qualification and newly prepared trial releases. Existing historical/default routes stay supported. Historical profile conversion, dependency upgrades, AOT/trimming/single-file changes, new business features, database migrations, production deployment, automated quota/TTL and machine-wide environment changes are outside scope. Do not make this increment a blanket prerequisite for application work.

The SDK/runtime are taken from the current approved pins, not duplicated as a second toolchain policy. At the design baseline they are SDK `10.0.405`, `net10.0`, shared runtimes `10.0.16`, with roll-forward disabled.

## Source mapping at the design baseline

Baseline: [main `0d8cb43bbc07dc875db7d817b110c51c3c4730c4`](https://github.com/chung6a8m/MyWHMS/tree/0d8cb43bbc07dc875db7d817b110c51c3c4730c4). Refresh the mapping against the implementation base before edits.

| Area | Existing behavior and required integration |
| --- | --- |
| `scripts/build/ToolchainPins.ps1` and `src/MyWHMS.Web/MyWHMS.Web.csproj` | Framework-dependent runtime guards already exist. The pin parser rejects RID/self-contained property nodes in the project. Keep pins/project defaults; use the explicit profile at invocation. |
| `scripts/build/Invoke-BuildSmoke.ps1` | Locked restore, Release build and no-build publish omit RID; build and incremental-receipt paths assume `net10.0` without RID. Resolve effective paths and pass one profile consistently, including evaluation/probes. |
| `src/MyWHMS.Web/packages.lock.json` | Only `net10.0` is recorded. Qualify a separate laptop lock/target graph with the pinned SDK before enabling locked RID restore. |
| `scripts/build/IncrementalBuild.targets`, `RestoreLockedNpm.mjs` | Build settings already include RuntimeIdentifier; account for self-contained mode and the selected lock/assets input. Preserve correct generation, vendor isolation and dependency reuse. |
| `QualificationBuildIdentity.ps1`, `QualificationCache.ps1`, `QualificationProvenance.ps1`, `AcceptancePublish.ps1` | Current identity has frameworkDependent=true and host platform RID, but no explicit target profile. Extend requests, keys, observations and expected-context validation together. |
| `scripts/build/RequalificationPlan.ps1`, `tests/qualification/Invoke-Requalification.ps1` | v1 artifact validation does not consume a profile, and preparation only forwards configuration. A new field on v1 can be silently ignored by the old runner. Use a versioned contract. |
| `scripts/dev/Initialize-Dev.ps1`, `DevCommands.ps1`, `DevRuntime.ps1` | New releases use the verified cache; launch uses the checked dotnet executable plus MyWHMS.Web.dll. Carry explicit profile through preparation; preserve existing release startup. |
| `scripts/dev/Prepare-DevRecoveryRelease.ps1`, `DevRecoveryTransition.ps1` | Recovery binds source/build/manifest identities. Preserve old mappings; new profile artifacts get new identities. |
| `scripts/build/runtime/RuntimeFixture.cs` | Existing SkiaSharp native smoke is Linux-only. Windows RID adoption needs actual affected native behavior, not only startup/login. |
| `.github/workflows/whms-00b-smoke.yml` | Windows/Ubuntu use the shared default build runner. Retain the workflow and its default behavior. |

## Profile and CLI contract

| Property | `Default` | `LaptopWinX64` |
| --- | --- | --- |
| Configuration / framework | Existing Release / net10.0 | Release / net10.0 |
| Target RID | No additional RID argument; preserve existing behavior | `win-x64` |
| Deployment | Existing framework-dependent behavior | Explicit `SelfContained=false` |
| Lock | Existing default lock | Reviewed laptop lock for the selected source |
| Selection | Omitted profile on existing shared callers; legacy plans | Explicit `-BuildProfile LaptopWinX64` or v2 artifact field |
| Native execution | Existing platform behavior | Windows x64 host with the approved shared runtimes |

Introduce one resolver in `scripts/build/BuildProfiles.ps1`: `Get-WhmsBuildProfile([string]$Name = 'Default')`, returning a validated profile definition. Extend shared build/qualification requests with `BuildProfile`; omission means `Default`. Unknown values fail before preparation. Keep the Default CLI behavior unchanged, including on Windows CI. Do not use OS, Release configuration, persistent environment variables or an untracked project override to select the laptop profile.

The laptop operating guide must choose the new profile explicitly for new current Release artifacts after qualification. Preserve ordinary build-only work where a package is unnecessary; the profile does not require every edit or every test helper to publish. Application RID selection must not accidentally create extra fixture publications.

For the laptop profile, restore, MSBuild evaluation, Release build, publish and applicable generator/content probes use the same Configuration, TargetFramework, RuntimeIdentifier, SelfContained and selected lock inputs. `--no-build`/`--no-restore` can reuse only compatible prior outputs. Resolve `OutputPath`, `IntermediateOutputPath`, assets and generator-state paths from effective MSBuild inputs; never read a stale RID-less directory to qualify the new output. Keep profile outputs isolated and retain existing compile/generator/vendor/content assertions.

Observe the effective properties, `.deps.json` target/runtime assets, runtimeconfig and inventory. A request labeled LaptopWinX64 with RID-less output must fail validation even if the app starts. Reject incompatible host/process architecture or conflicting ambient inputs for laptop native qualification with an actionable reason; do not silently choose another profile or runtime.

## Locked dependencies

Keep `src/MyWHMS.Web/packages.lock.json` and Default restore behavior intact. The intended current-source addition is `src/MyWHMS.Web/packages.laptop-win-x64.lock.json`, selected using `NuGetLockFilePath` only for LaptopWinX64. Its final validity must be demonstrated with the pinned SDK; this document does not assert a successful RID restore on the design baseline.

Generate/review the profile lock during implementation, then require locked mode for ordinary preparation. Compare shared resolved package versions and content hashes with the source's existing lock; explain every RID-specific closure change. Do not accept an incidental direct/transitive package upgrade. Preserve frontend lockfiles and the direct Linux dependency required by existing CI.

Bind the selected lock path/content hash to effective input identity, restore arguments, dependency reuse and observed receipts. Do not mutate tracked lockfiles during verification. If a source lacks a compatible committed/reviewed profile graph, stop before publishing. Do not borrow a current candidate lock for an older source. Existing Default historical preparation remains available through an explicit impact-plan choice; do not rebuild or convert all historical sources to introduce this profile.

## Versioned plans and evidence

New profile-bearing impact plans use **schemaVersion=2**. Each artifact has required `buildProfile` equal to `Default` or `LaptopWinX64`, alongside the existing `id`, `role`, `sourceSha` and `configuration`. The schema version makes old runners reject the plan before preparation.

The new reader continues to accept original v1 plans as Default. In the new reader, a v1 plan containing profile fields is rejected rather than ignored. For v2, missing/unknown profiles and unsupported fields fail validation. `-ValidateOnly` resolves and reports profile requirements without restore, publish, cache creation or native execution. Existing suite IDs, case assertions, baseline roles and selection limits remain unchanged.

Carry the resolved profile through selected preparation, expected contexts, manifest references, raw-execution correlation and composite acceptance. Use v2 normalized/composite receipts for v2 plans; include `execution.artifactBuildProfiles` keyed by artifact ID and validate it against the plan and each manifest. Preserve v1 reading for original Default evidence. Existing child SQL/browser receipts may retain their format when their source/manifest/assembly links are checked against the expected profile-bearing context. Do not relabel old evidence as a new profile execution.

Reused evidence retains its original artifact profile, including Default for legacy v1 evidence. A reuse disposition may justify applicability to a bounded candidate obligation; it does not rewrite the original execution profile or satisfy newly required LaptopWinX64 packaging/native proof.

The build key includes the profile name, target RID, self-contained value, configuration/framework, selected lock identity and existing source/toolchain/driver/generator inputs. Host RID, OS architecture and process architecture remain separate fields. Requested values must agree with observed properties and output. Version build-context/manifest formats wherever an old reader could otherwise accept a new profile without checking its semantics; retain old read/validation paths for their original evidence.

Same effective input/profile may HIT and share one preparation across compatible suites. Changing profile or selected lock changes identity. Missing target-profile proof, mismatched metadata/output, invalid hashes or a foreign-profile cache entry cannot satisfy LaptopWinX64. Keep leases, immutable publications, copy verification and cleanup guards. Driver edits can make old keys cold; prepare only the artifacts selected by the impact plan.

## Trial and historical compatibility

Add explicit BuildProfile selection to new-release preparation through Initialize-Dev and its internal calls. Keep the omitted selection compatible with existing callers; document LaptopWinX64 for new current laptop releases. Start-Dev reopens the existing recorded release without building, converting or choosing a profile again.

Keep the existing dotnet-plus-DLL launch contract and verify the actual launched process is x64 with the pinned shared frameworks for the laptop artifact. Preserve release, backup and recovery source/build/manifest identities. Reopening an old release is not a profile migration. Preparing a replacement recovery artifact requires its own source/profile lock and new provenance; missing historical support is an explicit blocker, with no silent fallback.

Record an impact disposition for trial restart and recovery behavior. Exercise new-release start/stop/reopen on a disposable trial and retain the prior-release/reference protection checks. Execute actual recovery transitions or historical runtime pairs only when changed code or an applicable contract requires them; retain the available Default route and supported upgrade semantics.

## Qualification and resource evidence

Use [incremental requalification](INCREMENTAL_REQUALIFICATION.md). The implementation changes shared tooling, so unchanged business source alone does not justify reuse. Map affected obligations and refresh full deltas after review fixes.

The native qualification uses one LaptopWinX64 candidate for `selected-runtime-candidate`, `selected-inventory-current` and `selected-masterdata-current-browser`, with all existing assertions and independent migration vectors retained. Add a bounded Windows image/native check only where the existing selected paths do not exercise a pruned dependency; prove a real operation/output, not merely DLL presence. Record observed host/runtime, SQL/browser versions, failed attempts and actual counts. Historical execution remains NOT_EXECUTED unless separately selected. Cross-profile equivalence is demonstrated by behavior; assemblies are not required to be byte-identical across different build inputs.

Resource comparison: build exactly one Default and one LaptopWinX64 publication on the same candidate and effective toolchain, with unchanged shared package versions/content hashes and only the reviewed RID-specific closure differences, using the final profile-aware drivers. Reuse these artifacts for applicable checks instead of creating a separate benchmark cache. Record Default as an explicit comparison exception to normal laptop selection. A valid existing exact-input cache entry can supply either artifact after validation; disclose HIT/MISS and cache state. Do not recreate retired directories or purge machine caches.

Measure publication file count/logical bytes and the changed large/native groups; separately measure cache entries and all participating retained roots, including development Release state, scratch, reports and trial copies. Retire only eligible comparison/intermediate outputs after keeping proof. Distinguish logical, allocated, transient/peak and SSD writes; unavailable observations stay unavailable. Different-profile output paths can coexist during transition, so per-publication reduction and net task retention are separate results.

DEV03-C07 requires an observed smaller comparable laptop publication and honest task-retention accounting; no minimum percentage is invented. If reduction is absent, record FAIL for the resource objective and investigate the inventory. Do not remove required assets, weaken assertions or report a saving solely because measurement completed. A repeated full cold/three-warm campaign or full historical suite requires a concrete additional question under the existing workflow.

## Delivery

Complete [DEV03-C01–C08](../acceptance/WHMS-DEV-03C.md), obtain independent review and retain each actual source/build/test/CI identity. CI workflow semantics stay unchanged; required PR CI is checked at its executed SHA and main CI only after an authorized merge. Record code, local verification, measured resource outcome and Owner acceptance separately. Planning/documentation checks do not qualify the future profile or change earlier gate statuses.

## Primary references

- [.NET runtime-specific framework-dependent defaults](https://learn.microsoft.com/en-us/dotnet/core/compatibility/sdk/8.0/runtimespecific-app-default).
- [.NET publishing and matching build/publish options](https://learn.microsoft.com/en-us/dotnet/core/deploying/).
- [SDK properties, output paths and self-contained settings](https://learn.microsoft.com/en-us/dotnet/core/project-sdk/msbuild-props).
- [NuGet locked restore and lockfile path](https://learn.microsoft.com/en-us/nuget/consume-packages/package-references-in-project-files).

These references explain the mechanics. Repository qualification must use the actual pinned toolchain and actual produced artifacts.
