# G-DEV-TRIAL — Windows laptop acceptance

This gate qualifies the Windows laptop workflow. The [Golden Business Scenario](GOLDEN_BUSINESS_SCENARIO.md) supplies independent expected quantities, reservations and valuation. [WHMS-06B](WHMS-06B-ENTRY.md) supplies the separate production deployment and recovery criteria.

| Case | Scenario and evidence type | Verification |
|---|---|---|
| DEV-01 | Windows, prerequisites and exact version pins, automated | NOT_VERIFIED |
| DEV-02 | Fresh workspace, locked build, publish, SQL migrate and HTTP probe, real SQL | NOT_VERIFIED |
| DEV-03 | Repeat initialize retains selected release and database, real SQL | NOT_VERIFIED |
| DEV-04 | Login, ESM, schema, ready, loopback and Chrome, real SQL/browser | NOT_VERIFIED |
| DEV-05 | Repeat Start uses the same PID, automated | NOT_VERIFIED |
| DEV-06 | Stop drains the owned app and LocalDB and leaves other resources, automated/real SQL | NOT_VERIFIED |
| DEV-07 | Draft, confirmed and posted data across independent PowerShell sessions, real SQL | NOT_VERIFIED |
| DEV-08 | Demo profiles and business invariants, real SQL | NOT_VERIFIED |
| DEV-09 | Replay keeps existing rows and operation IDs, real SQL | NOT_VERIFIED |
| DEV-10 | Interrupted seed and recovery, real SQL | NOT_VERIFIED |
| DEV-11 | Scoped accounts allow and deny native operations, real SQL/HTTP | NOT_VERIFIED |
| DEV-12 | SQL FULL and upload checkpoint, real SQL | NOT_VERIFIED |
| DEV-13 | T1 to T2, then staged restore of T1, real SQL | NOT_VERIFIED |
| DEV-14 | Tampered, missing and incompatible artifacts fail before activation, real SQL | NOT_VERIFIED |
| DEV-15 | Reset dry run and refused confirmation leave data, real SQL | NOT_VERIFIED |
| DEV-16 | Controlled reset, retained generation and actual safety-backup restore, real SQL | NOT_VERIFIED |
| DEV-17 | Port, process, database and LocalDB ownership conflict, automated/real SQL | NOT_VERIFIED |
| DEV-18 | Update advances release and preserves data, real SQL | NOT_VERIFIED |
| DEV-19 | Build and migration failure leave activation unchanged, real SQL | NOT_VERIFIED |
| DEV-20 | Workspace lock denies conflicting commands, automated | NOT_VERIFIED |
| DEV-21 | Stale state, interrupted restore and reboot, automated/real SQL/manual laptop | NOT_VERIFIED |
| DEV-22 | Golden scenario and Owner UI journey, real SQL/browser | NOT_VERIFIED |
| DEV-23 | Ten cycles and resource measurements, automated/manual laptop | NOT_VERIFIED |
| DEV-24 | Owner replays runbook without IDE, manual laptop | NOT_VERIFIED |

The test entry points are [Test-DevLifecycle.ps1](../../tests/dev/Test-DevLifecycle.ps1) and [Test-DevBusiness.ps1](../../tests/dev/Test-DevBusiness.ps1). Run them only on synthetic data under a dedicated LocalDB instance. The [laptop guide](../guides/LAPTOP-TRIAL-GUIDE.md) has the manual reboot and walkthrough cases. Record build and tested commits, actual observations and laptop OS, exact toolchain, published hashes, elapsed time and resource use in a private external evidence bundle.
