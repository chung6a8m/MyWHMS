# G-DEV-TRIAL — Windows laptop acceptance

This gate qualifies the Windows laptop workflow. The [Golden Business Scenario](GOLDEN_BUSINESS_SCENARIO.md) supplies independent expected quantities, reservations and valuation. [WHMS-06B](WHMS-06B-ENTRY.md) supplies the separate production deployment and recovery criteria.

| Case | Scenario and evidence type | Verification |
|---|---|---|
| DEV-01 | Windows, prerequisites and exact version pins, automated | **PASS**. Exact SDK/runtime, Node/npm and LocalDB observed. Wrong Node was rejected before SQL provisioning. |
| DEV-02 | Fresh workspace, locked build, publish, SQL migrate and HTTP probe, real SQL | **PASS**. Fresh build and native migrations on `a0695b8`; 28 applied versions and HTTP/ESM probe. |
| DEV-03 | Repeat initialize retains selected release and database, real SQL | **PASS**. Repeated initialization kept the release and database. |
| DEV-04 | Login, ESM, schema, ready, loopback and Chrome, real SQL/browser | **PASS**. Native LocalDB checks, loopback, Chrome 158 login, dashboard and ESM. Two captures reported zero console and page errors. |
| DEV-05 | Repeat Start uses the same PID, automated | **PASS**. Repeated Start returned the same PID during all ten cycles. |
| DEV-06 | Stop drains the owned app and LocalDB and leaves other resources, automated/real SQL | **PASS**. Owned app and SQL exited. A second private SQL instance kept its PID and 25 product rows. |
| DEV-07 | Draft, confirmed and posted data across independent PowerShell sessions, real SQL | **PASS**. Draft was reopened and edited, outstanding goods were delivered, transfer was received and linked PNG bytes survived. |
| DEV-08 | Demo profiles and business invariants, real SQL | **PASS**. All three profiles ran. MasterDataOnly posted zero movements; Golden SQL matched 62 and 28 units, VND 900,000 and no reservation. |
| DEV-09 | Replay keeps existing rows and operation IDs, real SQL | **PASS**. Seed replay returned `ALREADY_SEEDED` for a populated database after further business operations. |
| DEV-10 | Interrupted seed and recovery, real SQL | **PASS**. Interrupted seed exposed pending recovery, and the verified pre-seed backup was restored to a new generation. |
| DEV-11 | Scoped accounts allow and deny native operations, real SQL/HTTP | **PASS**. Two scoped demo users retrieved their own warehouse and were denied the other warehouse and unauthorized purchase requests. |
| DEV-12 | SQL FULL and upload checkpoint, real SQL | **PASS**. Native FULL `CHECKSUM`, `VERIFYONLY`, SHA-256, manifest and consistent upload checkpoint. |
| DEV-13 | T1 to T2, staged restore and offline recovery, real SQL | **PASS**. Restored T1 and preserved distinct T2. Reconciled SQL and linked PNG, copied the upload, and continued posting on restored T1. F27 also checks the case of an offline active generation with no pending update. |
| DEV-14 | Tampered, missing and incompatible artifacts fail before activation, real SQL | **PASS**. Tampered, missing and schema-incompatible backup rejections preserved the active generation. |
| DEV-15 | Reset dry run and refused confirmation leave data, real SQL | **PASS**. Dry run and declined confirmation preserved data and identity. |
| DEV-16 | Controlled reset, retained generation and actual safety-backup restore, real SQL | **PASS**. Reset selected a fresh generation, kept the safety backup and restored the original Draft. |
| DEV-17 | Port, process, database and LocalDB ownership conflict, automated/real SQL | **PASS**. Port collision, existing instance and unverifiable live PID were rejected. Isolated SQL instance stayed unchanged. |
| DEV-18 | Update advances release and preserves data, real SQL | **PASS**. Update selected a new release and retained the database ID. Explicit restore selected the retained source release and isolated database. |
| DEV-19 | Build and migration failure leave activation unchanged, real SQL | **PASS**. Injected real build failure, failed pinned-toolchain preflight and offline SQL migration failure. Prior release remained selected. Exact safety backup recovered. |
| DEV-20 | Workspace lock denies conflicting commands, automated | **PASS**. Concurrent Stop and Reset were rejected while the workspace lock was held. |
| DEV-21 | Stale state, interrupted restore and reboot, automated/real SQL/manual laptop | **NOT_VERIFIED**. Stale PID and interrupted restore passed, including retry of pre-update recovery and the F27 case with no pending update. Owner reboot remains open. |
| DEV-22 | Golden scenario and Owner UI journey, real SQL/browser | **PASS**. Golden completed with two app/LocalDB resume checkpoints and independent persisted totals. Chrome captured the native trial journey. Owner walkthrough remains open under DEV-24. |
| DEV-23 | Ten cycles and resource measurements, automated/manual laptop | **PASS**. Ten cycles plus measured business working set and verified force stop. Each controlled stop released the app and its LocalDB. |
| DEV-24 | Owner replays runbook without IDE, manual laptop | **NOT_VERIFIED**. Owner replay of the Vietnamese runbook without an IDE remains open. |

The test entry points include [Test-DevLifecycle.ps1](../../tests/dev/Test-DevLifecycle.ps1), [Test-DevBusiness.ps1](../../tests/dev/Test-DevBusiness.ps1) and [Test-DevOfflineRecovery.ps1](../../tests/dev/Test-DevOfflineRecovery.ps1). The offline recovery fixture covers interrupted retry, missing registered files and refusal of an unknown identity, mismatched paths or a reparse point. Run these tests only on synthetic data under a dedicated LocalDB instance. The [laptop guide](../guides/LAPTOP-TRIAL-GUIDE.md) has the manual reboot and walkthrough cases. Record build and tested commits, actual observations and laptop OS, exact toolchain, published hashes, elapsed time and resource use in a private external evidence bundle.

## Evidence recorded on 2026-12-08

**IMPLEMENTED_CANDIDATE.** Independent review findings on process ownership and recovery were exercised on disposable LocalDB targets. The Owner reboot and runbook replay are open. G-DEPLOY retains its existing classification.

The inherited WHMS-06A qualification ran at `a0695b8d6630f9e7ab783eb0ffa5fb1dcc995490`, with 22 verified groups. It covers locked publish, exact migration history, inventory and Golden SQL assertions, master data, warehouse security, browser and attachment regressions, source provenance and vendor integrity. The final recovery follow-up updates only the trial coordinator. Its exact source was tested while the inherited checkout stayed clean. The combined fault kept the old database Offline, interrupted the first recovery restore after journaling, then activated the verified checkpoint on retry.

| Measurement | Disposable laptop observation |
|---|---:|
| Fresh initialize, including locked build and publish | 76.11 s |
| Ten starts from stopped | 7.22–9.84 s |
| Repeat Start with the app already running | 4.53–6.48 s |
| Ten graceful stops | 1.18–2.21 s |
| Average app working set / private memory over cycles | 147 / 80 MiB |
| Average LocalDB working set | 275 MiB |
| Observed app peak while navigating the sample in Chrome | 184 MiB |
| One release / allocated database during business probe | 801 / 80 MiB |

The ten-cycle receipt is from `b7ee9e01216b1fedd60cf93dd952d84413aace00`. Fresh initialize and repeat cycles were checked again with the application published at `a0695b8`. The separate Chrome/business receipt maps its preserved publish to `a1517651c803346e8876e0b03298e3eb375f2399` and the same application source as `a0695b8`. Golden profile verification also used the earlier trial publish with the same inherited business handlers. The private evidence ZIP under `%LOCALAPPDATA%\MyWHMS\Evidence\WHMS-DEV-01` names these revisions and contains the version pins, publish inventories, structured SQL and lifecycle receipts, backup manifests, test logs, and screenshots. The SHA-256 sidecar identifies the exact ZIP.
