# WHMS-PG-00 — Contracts and source inventory

**Authority:** [OWN-WHMS-PG-01](../decisions/PG-01-POSTGRESQL-CI-FIRST.md), approved 2026-12-13 (UTC+07).

**Implementation:** LOCAL_VERIFIED on `v2`; documentation and static source review Approved for Task 1.

**Audit source:** `03f70f882282daaafd5065207a0a6017d27d3df5`.

**Owner implementation acceptance:** NOT_RECORDED. The separate [PG-01 foundation record](evidence/WHMS-PG-01-IMPLEMENTATION.md) supplies LOCAL_VERIFIED / CI_VERIFIED runtime evidence.

## Scope

Record the approved workstream, baseline and guard obligations before application changes. Produce the [engineering contract](../engineering/WHMS-PG.md), [source map](../engineering/WHMS-PG-SOURCE-MAP.md), [PG-00–PG-06 roadmap](../roadmap/WHMS-PG-ROADMAP.md) and [PG-01 cases](WHMS-PG-01.md). Preserve all prior decisions, accepted receipts, tested SHAs and source identities.

## Cases

| Case | Required evidence | Verified disposition |
|---|---|---|
| PG00-01 | Dated Owner decision records `v2` implementation/commit/push authorization, continued SQL Server support, CI-first fresh PostgreSQL stream and separate main-merge/production/implementation acceptance boundaries. | PASS — documented and independently reviewed; approval is distinct from result acceptance |
| PG00-02 | Reproducible source inventory at the exact baseline: 28 migrations, 24 containing `Execute.Sql`, 92 lexical call sites, 52 distinct historical trigger names; counts distinguished from defects/live schema. | PASS — baseline static inventory reconciled; no runtime inference |
| PG00-03 | Concrete runtime, Row, migration and test mappings, including 31 `CONVERT` expression sites across 11 Rows; database guard families assigned to owning PG milestones. | PASS — source mapping reviewed; later business equivalence remains NOT_VERIFIED |
| PG00-04 | Explicit provider/schema/type/migration/capability contracts and PG01-01–PG01-12 acceptance vector. Future PG-02–PG-06 remain PLANNED and purchasing follows transaction/core qualification. | PASS — contract and acceptance vector reviewed; future increments remain separate |
| PG00-05 | Baseline CI accurately recorded as two two-OS matrices/four job instances without aggregate `validate`; retained SQL Server assertions/profile and added `v2`/PostgreSQL obligations specified. | PASS — baseline workflow contract reviewed; actual added CI belongs to PG01-10/11 |
| PG00-06 | Shared index, roadmap, decision registers and AGENTS guidance link these documents; validate local file/heading links, status consistency, exact pins and a documentation-only diff. | PASS — Task 1 documentation validation and independent review retained; Task 4 and final evidence extension reconcile current statuses without adding a PG-00 runtime claim |

## Validation and evidence boundary

This is a documentation-only increment. Its applicable verification is source/count reconciliation, links, consistency, decision/provenance review and the exact changed-file scope. It needs no application rebuild, database execution or test that merely repeats documentation text. The source-map counts are lexical observations from Git objects at the stated baseline, not candidate PostgreSQL executions.

Task 1 was independently reviewed from `2e02d56f4a7f0455198404afc23461fc47fe7354` through `c54ff1ba4490cfb976dbeb38e3c6cbd0b9194cf5`, with no Critical, Important or Minor findings. Its implementation report and review are retained byte-for-byte as `reviews/task-1-report.md` and `reviews/task-1-review.md` in the [portable archive](evidence/WHMS-PG-01-RAW-EVIDENCE.tar.gz). The [implementation evidence](evidence/WHMS-PG-01-IMPLEMENTATION.md#historical-source-artifact-and-publication-identities) preserves the original review identity and tree-equivalent published history.

No case here grants Owner acceptance of implementation. [PG-01](WHMS-PG-01.md) is the separate runtime/CI gate. Historical SQL Server receipts are not relabeled as PostgreSQL or as executions on this documentation revision.
