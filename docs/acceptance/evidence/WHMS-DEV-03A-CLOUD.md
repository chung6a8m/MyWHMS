# WHMS-DEV-03A cloud script verification

**Script verification only; laptop DEV03-A04/A05 remain NOT_VERIFIED.**

Tested implementation commit: 02a96b6436ae1f96f985f1e7b80d5c3b69e406fd. Git tree: 3b3bb06f85bd28e95e855084cfa3623966299f03. The subsequent delivery change adds this evidence and documentation links only; it does not change executable inputs. Full input and log hashes are in [verification.json](dev03a-script/verification.json).

## Executed checks

| Check | Observed outcome | Scope |
|---|---|---|
| Test-QualificationPaths.ps1 | PASS, 11 checks | Actual resolver behavior on Linux/PowerShell 7.4.13; no directory creation |
| Test-SelectedQualification.ps1 | PASS | Synthetic routing and failure propagation; fake runtime/cache/browser fixtures |
| Test-RequalificationPlan.ps1 | PASS, 41 checks | Plan, provenance and evidence accounting including the MAINT-01 worked example |
| PowerShell parser | PASS, 5 changed/new scripts | Syntax only |
| Registry JSON and workflow YAML | Parsed successfully | Structure only |
| Changed Markdown local targets | PASS, 327 targets existed including this evidence-only addition | External URLs and fragment anchors were not checked |
| git diff --check on source/docs, excluding raw log files | PASS | Whitespace; raw logs preserve the scripts' trailing spaces verbatim |

The routing invocation used Set-Variable -Name IsWindows -Value $true -Force in its separate Linux test process solely to route the synthetic adapters. The production Windows guard was not changed. These results do not establish native Windows, LocalDB, browser or application execution. Simulated full-run output names 15 artifact identities; it did not build 15 applications.

Actual commands used the verified official portable PowerShell 7.4.13 executable with -NoLogo -NoProfile. The path and plan scripts used -File. Routing used -Command with the explicit simulation above and a unique ReportDirectory outside the checkout. The script fixtures retained separate case reports; no application restore, publish, SQL test or benchmark was run here.

## Raw outputs and earlier attempts

- [Path checks](dev03a-script/paths-final.log).
- [Candidate routing RED](dev03a-script/routing-red.log): failed at the new unsupported suite before implementation.
- [Routing GREEN at the tested implementation commit](dev03a-script/routing-final.log).
- [Initial plan failure](dev03a-script/plan-missing-history.log): the shallow checkout lacked the required historical Git object.
- [Plan GREEN at the tested implementation commit](dev03a-script/plan-final.log): Git history was fetched, without a historical application build.

The initial path RED (missing helper) was observed in the tool execution output before the helper was added; no standalone raw log was captured for that attempt. Do not infer a raw archive exists for it.

## Review and remaining evidence

An independent read-only reviewer inspected the code, tests, workflow, policy, laptop prompt and synthetic raw receipts; no actionable finding was reported. The candidate reuses the unchanged runtime assembly/environment checks; this change does not add separate mutation cases for those existing guards.

The existing Windows CI job now runs the small path/routing regressions and uploads their logs. Actual hosted outcomes must be linked at their tested SHA in the PR; this document does not predeclare CI PASS. Native laptop runtime/cache reuse and all-root resource observations remain pending under the [acceptance and handoff](../WHMS-DEV-03A.md).
