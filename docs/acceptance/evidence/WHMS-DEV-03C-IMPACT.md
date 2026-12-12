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

No previous execution receipts are selected for reuse. Historic routes and original acceptance retain their scope. Candidate runtime exercises the in-process legacy migration vector and new application; old-binary historical replay is outside the planned selection because migration bodies/IDs, stock logic, schema, tools and original binaries remain untouched. Revisit this disposition if shared historical preparation or effective applies differently. No production qualification, new non-SQL-Server business qualification or provider-pruning byte estimate is planned. Required PR checks, independent review and Owner acceptance have separate dispositions.

One coordinator uses the existing checkout and existing default cache/scratch roots. Freeze the candidate and record its full delta and exact effective inputs before the native campaign. Keep reference-protected artifacts and raw evidence.
