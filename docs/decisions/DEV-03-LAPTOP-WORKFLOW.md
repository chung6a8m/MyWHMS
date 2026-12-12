# DEV-03 — Laptop workflow decision

**Workflow policy approved: 2026-12-10 (UTC+07). The separate DEV-03A and DEV-03B implementation acceptances are recorded below; the delivery-boundary text retains the earlier policy/request stages.**

The Owner accepted the proposal to reduce repeated build/publish work and retained outputs after the PR #33 laptop inventory. The reported 29.68 GiB is retained allocated storage in two inspected roots, not SSD writes or a replacement for the narrower historical benchmark measurements.

## Decision

- Use three execution modes: daily development, selected PR verification and impact-triggered extended qualification.
- One coordinator schedules heavy laptop work across all agents. Parallel analysis and review do not authorize independent restores, publishes, benchmark caches or historical builds.
- Reuse the development workspace and useful dependency/build state. Prepare one qualified publish for each selected effective input set, and share it through the existing verified cache.
- Completed DEV-02 qualification, C04 publish comparison, C06 cold/warm measurement and the full historical chain are selected by actual impact, not repeated for every PR or documentation-only closeout.
- Keep accepted evidence and its original tested identities. Retire reproducible intermediate outputs after preserving required proof and failure diagnostics. Inventory every participating root.
- Preserve trial releases, backup references, databases and recovery routes. This approval does not authorize blanket deletion of Owner data or change supported upgrade paths.

Owner update on 2026-12-10 (UTC+07): the Owner reported manually deleting C:\MyData\wd2c and C:\MyData\wd2r to reclaim disk space. Their retirement preview is no longer part of the laptop handoff. Measure DEV-03A from the remaining state, preserve the distinction between unavailable prior contents and current observations, and do not recreate old outputs for measurement. This manual deletion does not establish a measured DEV-03A resource saving.

## Delivery boundary

WHMS-DEV-03A supplies the operating guide, shared default paths, a candidate-only runtime selection and scoped regression/handoff evidence. The coordinator and retention rules are operating policy; 03A does not implement a machine-wide scheduler, an automatic quota or TTL.

WHMS-DEV-03B is planned separately to split current business checks from historical upgrade replay. Replacing old application behavior with fixtures requires an explicit equivalence argument. Narrowing upgrade support requires a separate decision after inventorying retained trial data and backups.

Follow-up on 2026-12-10: the Owner requested continuation with DEV-03B. The [implementation contract](../engineering/WHMS-DEV-03B.md) keeps both existing full historical routes and introduces candidate-only current inventory and complete master-data/browser selections. Script regression and source review are distinct from the pending native run and Owner acceptance; the request does not authorize merge or accept an SSD saving.

The existing G-DEV-EFFICIENCY acceptance remains on its DEV-02 evidence. No disk-reduction percentage, SSD endurance improvement, new full business qualification or production readiness is accepted by this decision.

[Operating guide](../engineering/LAPTOP_WORKFLOW.md) · [03A acceptance and laptop handoff](../acceptance/WHMS-DEV-03A.md)

## DEV-03A implementation acceptance — 2026-12-10

The Owner explicitly accepted the reviewed DEV-03A results and authorized PR #34 to merge, requesting main CI verification and original-SHA closeout. DEV03-A01–A05 are accepted within their documented scopes. PR #34 merged at `0c285c915c480b636eb8e0cbe95f34632415b918`; the reviewed delivery and merge have identical Git trees, and separate PR/main CI each passed 4/4 jobs. DEV-03A is **CLOSED (LOCAL VERIFIED / PR CI VERIFIED / MAIN CI VERIFIED / OWNER ACCEPTED)**. [Owner-accepted closeout](../acceptance/evidence/WHMS-DEV-03A-LAPTOP.md#owner-accepted-closeout).

The accepted result includes the observed cache reuse and the stated retention/measurement limits. The original laptop execution remains at `473ce7252ac20d0126c7306ba8d1fbcaad6921ed`; source equivalence and hosted CI do not relabel it. DEV-03B remains independently planned, and the upgrade-support, data-preservation and production boundaries above remain applicable.

## DEV-03B implementation acceptance — 2026-12-10

The Owner explicitly accepted DEV03-B01–B06 within their documented current-business scope and authorized PR #35 to merge, with main CI and original-SHA closeout. Final reviewed PR `db363a75fc234195dc0c32d0148c232f304a14c3` merged as `3965ff87f9a80b60052ab1d50b5ea56588804ad6`, both with tree `07f9a4ca8862ed6bc8261f7bcba1022028882a25`. Native SQL/HTTP/Chrome evidence remains at `db8c7270517fd04acbbbf60f932da7fc289e18dd`. Final PR CI passed 4/4; independent main push CI is 4/4 PASS at the merge. DEV-03B is **CLOSED (LOCAL VERIFIED / PR CI VERIFIED / MAIN CI VERIFIED / OWNER ACCEPTED)**. [Owner-accepted closeout](../acceptance/evidence/WHMS-DEV-03B-LAPTOP.md#owner-accepted-closeout).

The acceptance includes the reported 3,382,127,431-byte retained logical increase across four attempts, predominantly candidate cache entries, and the unavailable allocated/peak/SSD-write measurements. Current-only receipts retain historicalUpgrade = NOT_EXECUTED. Prior historical acceptance, upgrade support, protected data and the production boundary remain unchanged. This later implementation acceptance supersedes the pending status of the earlier request; it does not relabel original evidence.

## DEV-03C roadmap addition — 2026-12-12

The Owner requested adding the next bounded increment for laptop Release artifacts with target RID win-x64 and SelfContained=false while keeping CI unchanged. The same-day follow-up adds shared removal of FluentMigrator.Runner.Firebird/MySql/Oracle, their retired registrations and unreachable transitive dependencies. CI workflow, matrix and build/publish profile stay unchanged; its application dependency inventory receives the same cleanup as the laptop. [OWN-WHMS-DEV03-02](DEV-03C-LAPTOP-RELEASE-PROFILE.md) defines the planning decision; [engineering](../engineering/WHMS-DEV-03C.md), [acceptance](../acceptance/WHMS-DEV-03C.md) and the [implementation plan](../superpowers/plans/2026-12-12-whms-dev-03c.md) define the future work. Current publication is already framework-dependent. Compare both profiles on the same post-cleanup candidate to measure RID effects; do not attribute that comparison to package-removal savings.

DEV-03C is **PLANNED**; DEV03-C01–C09 are **NOT_VERIFIED**. This addition preserves closed 03A/03B results and does not activate a new CLI/profile, remove runtime packages, qualify a new artifact, promise a disk percentage or authorize merge. Current scripts and operational commands remain in use until the implementation is qualified.
