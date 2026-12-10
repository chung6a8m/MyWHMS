# DEV-03 — Laptop workflow decision

**Owner approved: 2026-12-10 (UTC+07). Implementation acceptance remains separate.**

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

The existing G-DEV-EFFICIENCY acceptance remains on its DEV-02 evidence. No disk-reduction percentage, SSD endurance improvement, new full business qualification or production readiness is accepted by this decision.

[Operating guide](../engineering/LAPTOP_WORKFLOW.md) · [03A acceptance and laptop handoff](../acceptance/WHMS-DEV-03A.md)
