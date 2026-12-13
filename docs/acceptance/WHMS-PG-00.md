# WHMS-PG-00 — Contracts and source inventory

**Authority:** [OWN-WHMS-PG-01](../decisions/PG-01-POSTGRESQL-CI-FIRST.md), approved 2026-12-13 (UTC+07).

**Implementation:** IMPLEMENTED_CANDIDATE on `v2`; documentation and static source review only.

**Audit source:** `03f70f882282daaafd5065207a0a6017d27d3df5`.

**Owner implementation acceptance:** NOT_RECORDED. PostgreSQL runtime and CI remain NOT_VERIFIED.

## Scope

Record the approved workstream, baseline and guard obligations before application changes. Produce the [engineering contract](../engineering/WHMS-PG.md), [source map](../engineering/WHMS-PG-SOURCE-MAP.md), [PG-00–PG-06 roadmap](../roadmap/WHMS-PG-ROADMAP.md) and [PG-01 cases](WHMS-PG-01.md). Preserve all prior decisions, accepted receipts, tested SHAs and source identities.

## Cases

| Case | Required evidence | Initial disposition |
|---|---|---|
| PG00-01 | Dated Owner decision records `v2` implementation/commit/push authorization, continued SQL Server support, CI-first fresh PostgreSQL stream and separate main-merge/production/implementation acceptance boundaries. | DOCUMENTED; review pending |
| PG00-02 | Reproducible source inventory at the exact baseline: 28 migrations, 24 containing `Execute.Sql`, 92 lexical call sites, 52 distinct historical trigger names; counts distinguished from defects/live schema. | Static inventory recorded in source map; no runtime inference |
| PG00-03 | Concrete runtime, Row, migration and test mappings, including 31 `CONVERT` expression sites across 11 Rows; database guard families assigned to owning PG milestones. | Static inventory recorded in source map; business equivalence NOT_VERIFIED |
| PG00-04 | Explicit provider/schema/type/migration/capability contracts and PG01-01–PG01-12 acceptance vector. Future PG-02–PG-06 remain PLANNED and purchasing follows transaction/core qualification. | DOCUMENTED; implementation NOT_VERIFIED |
| PG00-05 | Current CI accurately recorded as two two-OS matrices/four job instances without aggregate `validate`; retained SQL Server assertions/profile and added `v2`/PostgreSQL obligations specified. | Baseline workflow review recorded; new CI NOT_VERIFIED |
| PG00-06 | Shared index, roadmap, decision registers and AGENTS guidance link these documents; validate local file/heading links, status consistency, exact pins and a documentation-only diff. | Required Task 1 validation; retain actual check outcome in implementation report |

## Validation and evidence boundary

This is a documentation-only increment. Its applicable verification is source/count reconciliation, links, consistency, decision/provenance review and the exact changed-file scope. It needs no application rebuild, database execution or test that merely repeats documentation text. The source-map counts are lexical observations from Git objects at the stated baseline, not candidate PostgreSQL executions.

The Task 1 implementation report records the actual documentation checks and commit. A subsequent closeout may promote only the checks actually reviewed; no case here grants Owner acceptance of implementation. [PG-01](WHMS-PG-01.md) remains the runtime/CI gate. Historical SQL Server receipts are not relabeled as PostgreSQL or as executions on this documentation candidate.
