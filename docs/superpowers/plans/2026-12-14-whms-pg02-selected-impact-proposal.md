# Task9 selected impact delta proposal — fixed recovery snapshot

**2026-12-14 · SOURCE-ONLY · HELD · NOT_FROZEN / NOT_VALIDATED / NOT_EXECUTED**

This proposal classifies only the exact existing **`0b872b75e8d50dd764d50d8e6e594d0b9c97543a` → `66c2a96377ac9893a6124f8f19e7eb83986713c9`** delta. Task7 implementation is active elsewhere; no active worktree or later source was inspected. Task9 release remains held. Root and the later reviewer own the final full plan, final-source refresh, validation/execution, six actual jobs and23 external obligations. Task7 and PG02 remain incomplete; local Browser/Full remains NOT_EXECUTED / NOT_VERIFIED.

## Deliverable and exact observed boundary

`pg02-task9-selected-impact-fragment-draft.json` contains **all65 current paths**, each with the actual A/M status, one allowed category, a specific rationale and a disjoint partition across the two proposed evidence IDs below. It is an existing-plan **changes fragment**, not a complete plan, registry, classifier or result. It contains no future paths, execution results, prefilled PASS, reviewer approval or candidate artifact claim.

| Proposed evidence ID in the fragment | Existing suite |
|---|---|
| `pg02-sql-masterdata-current-browser` | `selected-masterdata-current-browser` |
| `pg02-sql-inventory-current` | `selected-inventory-current` |

These evidence IDs are local proposal labels, not new suite registrations. Root may choose other evidence IDs, but must rename them consistently in the final evidence/suite declarations and every path partition. Both suite obligations remain future EXECUTE, candidate-only, Default/Release, with empty arguments as previously decided.

`changes[0].fromSha` is the authentic fixed recovery entry. `toSha` deliberately contains **`__CANDIDATE_SHA__`**. The path/status list was derived from reading66c2 only; substituting a later SHA without re-enumeration and path-by-path review does **not** make it a valid final template. Even a path already present can change again and require a different rationale/partition. The unchanged production validator later rejects stale/missing/extra/status-mismatched paths.

| Observation | Exact value |
|---|---|
| Recovery base tree | `664863fa87458f1e621955d53690906a0a8ecd6f` |
| Reading source tree | `84850ddef802bf78f822ae820b4a453922133a40` |
| Name-status enumeration | **65 paths:43 A,22 M;0 D/T** using `git diff --name-status --no-renames <base> <reading>` |
| Original name-status stdout SHA256 | `4a1f124cbb43c4b6e4351b5a1b7a8ec35d93f8fd37e16966748060d5dcfb04aa` |
| `git merge-base --is-ancestor <base> <reading>` | Exit0 |
| `git rev-list --count <base>..<reading>` | **37** |
| `git rev-list --first-parent --count <base>..<reading>` | **37** |
| `git rev-list --merges --count <base>..<reading>` | **0** |
| JSON fragment SHA256 | `5cc6f589f0ecca266bc4b7c4e0c42b4fc59997487c9968b6bf7f3828e0494908` |

The observed chain needs38 commit objects including the base and reading commit. The earlier provisional depth128 therefore spans this specific linear range, but **does not establish future final-candidate reachability**. Recheck the actual final source and ancestry in the selected runner under the chosen bounded checkout. No full-history fetch or replacement base is proposed.

## Classification decisions

| Allowed category | Paths | Meaning here |
|---|---:|---|
| `documentation` | 20 | Markdown records, plans and specification; not interpreted by selected runners |
| `generated` | 13 | Retained search/retirement JSON and original evidence ZIP outputs; not consumed by either selected execution |
| `migration` | 2 | Two new PostgresMigration types in the shared application assembly |
| `application` | 22 | Shared entry points, provider branches, catalog handlers/behavior and projected text fields |
| `harness` | 8 | PostgreSQL-only fixture sources, not compiled by the selected SQL fixture projects |

No dependency/toolchain/build/environment/vendor/CI path changes exist in this exact delta. No DefaultDB migration path changes appear. That absence is an observed source delta, not final candidate byte qualification, hosted success or a newly executed historical migration check.

The proposed partitions are **8 paths affecting both suites**, **15 affecting masterdata only**, and **42 affecting neither of these two suites**. Thus masterdata has23 affected paths and inventory8. There are no inventory-only paths in this snapshot. These are source-impact counts, not assertions or passing checks.

The following choices deserve explicit reviewer attention:

- Both migrations are conservatively affected for both suites because they add migration types to the shared application assembly. Both SQL suites require exact28 DefaultDB fresh/repeat selection and must exclude these PostgreSQL types. Their PostgreSQL DDL remains owned by PG Full; SQL suite success cannot qualify it.
- Shared `DataMigrations`, `InventoryMasterData`, `ProductSaveHandler`, `DocumentNumberAllocator`, `ProductUnitSnapshots` and `WarehouseScope` affect both suites. Masterdata exercises native number/UOM/scope paths; inventory exercises posting, frozen snapshots, workflow numbering and durable Product/Company history. Retained SQL branches still need execution at the final candidate.
- `SessionContext`, eight catalog List adapters, three Name helpers/behavior and three projected numeric-text Row changes affect masterdata. The inventory current fixture runs direct native service/SQL contracts, not catalog List/session-choice/browser paths or those projected text reads. Its native Product/Company history saves do not target the eight eligible Name catalog rows. The application changes are narrowly classified by their observed call path; this is not a claim that all application changes are automatically harmless to inventory.
- `PostgresSchemaContract` is unaffected for these SQL execution routes because all current calls occur in PostgresMigration or provider-guarded DataMigrations/InventoryMasterData branches. The shared callers are separately affected. Its actual PostgreSQL queries/admission and PG-only harness additions remain required under hosted PG obligations.
- Generated evidence bytes are **not** mislabeled `documentation`: the validator permits that category only for Markdown paths matching its rule. The generated category means retained observational output here, not an automatic category for every JSON/ZIP file. A future executable impact-plan JSON must be reviewed separately because the selected runner consumes it.
- Marking a path unaffected for these two suite IDs does not mark it NOT_APPLICABLE globally, accept/reuse its old results or remove a PG/browser/CI/review obligation. All original archives retain their original tested sources; no archive contents were executed or revalidated in this preparation.

Source inspection used fixed Git objects only. Relevant existing authority: `RequalificationPlan.ps1:312–357` (allowed categories and exact both-ID partition), `suite-registry.json` current candidate-only suites, `MigrationStream.cs:19–29` (SQL excludes PostgresMigration), the changed application diffs, and current masterdata/inventory contract entry points. A bounded source search of current inventory contracts found no eligible catalog Save/List handlers, SessionContext or projected UnitPriceText/FactorText/PercentageText use; its history fixture uses native ProductSaveHandler/CompanySettingsSaveHandler. Final review should refresh these premises if later source changes them.

## Future paths — unclassified pending; excluded from this fragment

This is a watch list from approved plans and coordinator handoff, **not** a predicted final delta. No A/M status, category, evidence partition or result is assigned to any future change. Existing listed paths can also change again.

| Owner | Pending source surface | Refresh requirement |
|---|---|---|
| Task7 | `src/MyWHMS.Web/Modules/Common/AppServices/DatabaseCapabilities.cs`, `DatabaseCapabilityMiddleware.cs`, `DatabaseCapabilityTexts.cs`; `Modules/Administration/User/UserDataScript.cs`; `Modules/Common/Dashboard/DashboardIndex.cshtml`; `texts/resources/database-capability.texts.vi-VN.json` under the web project | Inspect actual restricted-PG capability/UI/permission delta and native SQL callers; do not infer impact from the intended provider gate |
| Task7 | `src/MyWHMS.Web/Modules/Administration/Role/RequestHandlers/RoleSaveHandler.cs`; `tests/masterdata/Http/WarehouseSecurityMatrix.cs` | Review actual cache repair and native SQL RoleRename companion, with warm same-cookie List/durable Update and exact UserRoles + RolePermissions tuple identities |
| Task7 | `tests/postgres/CatalogHttpCases.cs`, `ProviderCases.cs`, `HttpCases.cs`, `CatalogContract.cs`, and any actual additional HTTP fixture files; existing `tests/postgres/Program.cs` may change further | Enumerate exact real files/statuses and four parent additions after Approved implementation; no synthetic historical child-vector reuse |
| Task7/8 integration | `tests/postgres/CatalogBrowserCases.cs`, `CatalogWorkbookOracle.cs`, `Browser/catalog-scope.mjs`; existing Program/CatalogContract/PostgresDatabase and affected ownership/receipt/harness sources; `scripts/build/Invoke-PostgresSmoke.ps1` | Shared HTTP/workbook helpers may land under Task7 ownership before Task8 consumes them. Review actual single Full/Browser integration and original evidence interfaces after Approved Task8; enumerate implementation-chosen files rather than predicting them |
| Task8 | `tests/masterdata/Browser/exact-decimal.mjs`, `master-grid-excel.mjs`, and any actual shared browser caller changes | These scripts are shared with the selected SQL route; inspect their final changes and preserved SQL input/lifecycle semantics before assigning impact |
| Task9 | `.github/workflows/whms-postgres.yml`; the actual committed candidate-neutral impact-template JSON path (not yet selected here) | Review the separate Windows job, checkout/default-directory/browser/artifact behavior and real consumed plan inputs. An executable JSON is not covered by the generated archive rationale |
| Task7/8/9 | Actual new evidence/review/raw archive paths; existing recovery documents may change; planned `WHMS-PG-02-IMPLEMENTATION.md`, composite/raw manifest paths, acceptance/impact/source-map/roadmap/index closeout | Enumerate actual paths and bytes. Keep Markdown and non-Markdown output distinctions; source-only plans do not prove execution. Unknown paths stay unclassified until reviewed |

The existing source-field/materialization decisions are unchanged: actual checked-out candidate SHA is substituted only into the agreed identity slots after the final explicit path review; environment, workload, required jobs, final review metadata and two EXECUTE declarations belong to the complete root-owned plan. This fragment deliberately supplies none of those missing declarations.

## Stop condition and boundary

The manually authored list was compared with the fixed name-status enumeration to avoid omitted, extra or reordered entries; this is document inventory accounting only. **No Invoke-Requalification, ValidateOnly, project tests, builds/restores, SQL/browser/application execution, CI probe/dispatch, tracked edits, Git mutation or nested delegation occurred.** Only this note and its JSON fragment were written in sibling scratch.

Current transparent source coverage is complete for the65 observed paths. Stop here pending the finalsource refresh and independent review; Task9 release remains HELD.
