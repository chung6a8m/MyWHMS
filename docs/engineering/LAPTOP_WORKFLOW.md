# Laptop development workflow

[Owner decision](../decisions/DEV-03-LAPTOP-WORKFLOW.md) · [03A acceptance and laptop handoff](../acceptance/WHMS-DEV-03A.md) · [Incremental requalification](INCREMENTAL_REQUALIFICATION.md)

## Choose the execution mode

| Mode | Work to execute | Preparation |
|---|---|---|
| Daily development | Build and check affected behavior while editing | Reuse one development checkout, dependencies and incremental state. Publish only when the task needs a package. |
| PR verification | Review an impact plan, execute affected obligations, inherit justified unaffected evidence | Prepare only selected artifacts, once per compatible effective input set. Use fresh report directories and the shared cache. |
| Extended qualification | Exercise the specific migration, compatibility, shared behavior, build/toolchain or release obligations whose impact requires it | Select required historical artifacts and expensive protocols explicitly. Expand when impact cannot be bounded. |

One coordinator owns heavy build, publish, SQL/browser preparation and benchmark work on the laptop. Other agents may analyze, edit disjoint files and review in parallel; they request heavy execution through that coordinator. A separate source worktree does not require a separate dependency install or publish. Intentional concurrency tests remain possible within their reviewed scope. This is an operating rule, not a machine-wide lock implemented by the scripts.

Resolve known review edits before a formal run where practical. After a new finding, rerun affected checks and record the full delta for inherited proof. Documentation-only closeout and equivalent merge trees do not require publishing solely to obtain a new receipt SHA. Preserve the actual tested revision. Required PR and main CI remain separate.

## Shared paths and selection

Selected and full qualification entry points use the same path resolver. Explicit CacheRoot / BuildsDirectory and ScratchRoot arguments take precedence. A process-scoped WHMS_QUALIFICATION_ROOT may select one absolute short project root; its children are cache and scratch. With no override, the cache is MyWHMS/QualificationCache under the user's LocalApplicationData and scratch is wq under the process temporary directory. Resolve defaults before any run-scoped TEMP/TMP changes. Do not change the user's persistent environment as part of a run.

Path resolution creates no directories. Existing disjoint-path, ownership, reparse-point, lease and publish-validation checks still apply. Old cache roots are not moved, adopted or deleted. An existing suitable cache can continue to be selected explicitly. Cold experiments retain their explicit isolated roots and measured protocol.

The new selected-runtime-candidate suite requires only the candidate artifact. It runs the existing runtime assertions, including their existing SQL migration scope, with the same receipt, environment, manifest and assembly checks. It is not coverage for the historical runtime pair, warehouse/browser suites or all business invariants. Select one runtime scope appropriate to the obligation; do not sum overlapping candidate and pair results as independent coverage.

DEV-03B adds `selected-inventory-current` and `selected-masterdata-current-browser`. Both require only the candidate and may share one preparation. The inventory selection keeps the existing WHMS-06A fresh inventory/current business sequence. The browser selection keeps fresh/repeat, HTTP/security/contracts and every current browser feature. The laptop receipts record historical replay as NOT_EXECUTED. The default full runners and existing historical selections retain their baseline requirements. [Scope contract](WHMS-DEV-03B.md) · [Reviewed laptop evidence](../acceptance/evidence/WHMS-DEV-03B-LAPTOP.md).

## DEV-03C Release profile

[WHMS-DEV-03C](WHMS-DEV-03C.md) is CLOSED (LOCAL VERIFIED / PR CI VERIFIED / MAIN CI VERIFIED / OWNER ACCEPTED). It adds explicit `LaptopWinX64` selection for Windows x64 laptop Release artifacts. It uses the pinned framework-dependent runtime, an isolated restore directory and a committed source-specific lock. Shared runners and CI default to `Default`. Both profiles use the dependency graph with the retired migration runners removed.

For selected qualification, use a v2 plan with `"buildProfile": "LaptopWinX64"` on the candidate artifact and reuse the shared cache across suites. A direct build smoke accepts `Invoke-BuildSmoke.ps1 -BuildProfile LaptopWinX64` with its existing report and qualification options. Keep ordinary build-only work when it meets the task.

For a new trial use `Initialize-Dev.ps1 -BuildProfile LaptopWinX64` with the workspace and toolchain options. Add `-Update` to prepare a new release in an initialized workspace. `Start-Dev.ps1` reopens the recorded release. For a verified recovery replacement, `Prepare-DevRecoveryRelease.ps1 -BuildProfile LaptopWinX64` requires the matching committed lock in the backup's source. Select `Default` for approved historical sources that predate the laptop lock.

The measured comparison used both post-cleanup profiles at one candidate SHA. Use the evidence record for publication sizes, trial and recovery scope, and the distinction between local proof, PR CI and Owner acceptance. [DEV-03C evidence](../acceptance/evidence/WHMS-DEV-03C-LAPTOP.md)

## Select expensive checks by impact

| Check | Trigger |
|---|---|
| DEV-02 qualification groups | A change affects the mechanism they qualify; retain small automated regression checks. |
| C04 clean/incremental/publish comparison | Changed build, dependency reuse, generator or publication inputs may change the output. |
| C06 cold plus three warm comparison | A performance change or investigated regression needs comparable measurement. Keep the protocol when selected. |
| Trial restart/recovery | Changed trial release, startup, recovery or related runtime behavior. |
| Full WHMS-06A or historical replay | Applicable acceptance explicitly requires it or business/schema/shared-harness impact cannot be bounded. |

Do not discard regression assertions because an earlier revision passed. Affected ledger, valuation, reservation, transaction, retry, warehouse permission and migration obligations remain required. An unavailable or inapplicable receipt cannot supply a new PASS.

## End the lifetime of temporary outputs

Keep one inventory for the whole task: coordinator and subagent roots, purpose, owner, references, byte kind, retained bytes and retirement reason. Resolved paths in run receipts help identify the actual roots but are not a whole-laptop inventory.

- Keep useful dependency caches and the active checkout's incremental state; avoid routine purge and reinstall cycles.
- Retain required raw results, failure diagnostics, plan and manifest hashes before removing reproducible intermediate source/build copies. Preserve the inputs needed for an unresolved failure.
- Keep accepted evidence outside caches. Do not add all bin/obj/node_modules and every published tree to an evidence ZIP.
- After a completed comparison, keep its proof and any binary needed for an actual re-execution/recovery obligation; retire superseded comparison outputs. Finishing an observation's scratch cleanup does not retire the whole benchmark cache or Release state.
- Inventory cache entries with Get-QualificationCacheStatus.ps1. Preview an exact eligible entry with Clear-QualificationCache.ps1 -EntryId <key> -WhatIf before its scoped retirement. Cache roots and active leases remain protected; no automatic quota/TTL is supplied here.
- Trial releases, backup-referenced artifacts, uploads and SQL data use their own reference-aware lifecycle. A stopped LocalDB instance is not permission to delete its MDF/LDF files.

Use count-based planning before selecting expensive work: one development checkout, one heavy coordinator, one publish per selected effective key and no unselected historical preparations. Record an exception and its reason when the selected proof needs more. Do not claim a fixed whole-laptop GiB limit.

## Observe resource use without a new benchmark campaign

Record selected preparations, cache HIT/MISS, all participating roots and before/after retained storage during ordinary work. Label logical lengths, allocated bytes, sampled peaks and unavailable counters separately; avoid double-counting overlapping roots or hardlinks. Directory size is not disk writes.

Optional SMART host-write snapshots before and after an ordinary session are whole-device observations, including background applications. Missing counters stay unavailable. No SSD stress test, blanket cache purge or new cold/warm campaign is required to close 03A.
