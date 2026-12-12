# WHMS-DEV-03C implementation impact plan

Implementation base `acaed2dd4bbeb8b6230efeb66b47de4aafb3470b` in the existing checkout. The complete delta from the design source `0d8cb43bbc07dc875db7d817b110c51c3c4730c4` is PR #38's planning documentation and AGENTS.md. The app, dependency graph, build scripts, CI, fixtures, migrations and toolchain pins are the same at both bases.

| Cases | Planned execution and source mapping |
| --- | --- |
| C01–C02, C09 | Check DataMigrations and Startup registrations, unchanged migration source, both source-specific NuGet locks and resolved graphs. Run the provider routing/rejection fixture and exact SDK locked restores before publication. Compare package versions and archive content hashes to base. |
| C03 | Exercise both BuildSmoke pipelines, generated paths, locked npm projection, cold/warm install and profile switches. Recheck TypeScript, generator failure, machine settings and vendor isolation. |
| C04–C05 | Exercise QualificationBuildIdentity, cache/provenance and plan/runner compatibility with bounded positive and negative regressions, ValidateOnly and native selected execution. |
| C06, C09 | Share one Windows x64 candidate across selected-runtime-candidate, selected-inventory-current and selected-masterdata-current-browser. Exercise fresh/repeat and the fixture's four-migration upgrade, HTTP, real Windows image processing, independent migration oracles, inventory/master-data and browser checks. Keep required Default Windows/Linux CI. |
| C07 | Use one Default comparison and one LaptopWinX64 publication via the shared cache, both from the final candidate. Record logical file/byte and native differences, effective inputs, space before/after and separate cache/build/scratch/diagnostics/trial roots. |
| C08 | Exercise new-release start/stop/reopen using a disposable trial and targeted DEV provenance/recovery guards. Review recovery selection and protected identities after the final diff. |

This was the initial plan with no execution reuse. It selected all three current suites on one LaptopWinX64 candidate. The executed plan at `3c2fc05eb45800638da8b44b2bdb2b86a5619748` kept that selection. After the Unix path correction, the later plan at `ba56d4c3d5567539a3d11a830465cfb7c9591c0f` selected a new runtime execution and reused the earlier inventory and master-data/browser receipts after reviewing the Windows payload and source delta. The [laptop evidence](WHMS-DEV-03C-LAPTOP.md) links both archived plans and distinguishes their executed and reused results.

Candidate runtime exercises the in-process legacy migration vector and new application. Historical business replay was outside the initial selection. A bounded runtime check later ran against an existing historical Default publication to verify the preserved runner path. Required CI, independent review and Owner acceptance retain separate dispositions.

One coordinator uses the existing checkout and existing default cache/scratch roots. Freeze the candidate and record its full delta and exact effective inputs before the native campaign. Keep reference-protected artifacts and raw evidence.

## F39-PROFILE-GATE review fix

Review base `9558b91e9c12c840458b8f683e7cd939cfffba00`. The affected scope is the requalification validator, synthetic plan fixtures and evidence documentation. Execute the plan regressions for v1/v2 C06 routing, candidate versus baseline profile selection, reused manifest binding and unrelated Default compatibility. Revalidate the two archived v2 plans and their receipts with the corrected validator. This checks evidence interpretation at its original tested SHAs. Publication and native assertions retain their original execution identities. The app, dependency locks, build/cache drivers, suite registry, runtime adapters and CI workflows are outside the fix. Check required PR CI at the new head separately.
