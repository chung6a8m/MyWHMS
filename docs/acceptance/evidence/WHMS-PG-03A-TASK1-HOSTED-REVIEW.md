# WHMS-PG-03A Task 1 — hosted evidence and exit review candidate

> **Historical Task 1 record.** The later [Owner-accepted closeout](WHMS-PG-03A-TASK1-CLOSEOUT.md) supersedes the earlier pending independent-exit disposition only within Task 1. PG03A runtime remains NOT_VERIFIED; original tested SHAs and observations below are retained.

**Technical Task 1 evidence CI_VERIFIED at `3807d7eb767186897027c14d5769156dc1b06c90`; separate independent exit approval PENDING. PG03A runtime NOT_VERIFIED.** 2026-12-15 UTC+07. This is a coordinator's source/evidence reconciliation, not an independent reviewer who did not author the candidate. No Task 2 runtime admission, merge or Owner acceptance.

## Actual execution and provenance

- Base v2: `62164383fe0e42d4cc8731a6e9be22b5c0c45e28`. Original PG02 accepted implementation remains `40d41f9da5cedc38451eb6f4f3d3ffebab248494`.
- PR40 tested SHA `3807d7eb767186897027c14d5769156dc1b06c90`, app and fixture source identical. Hosted PR execution identity source SHA `8b571993151a30a4762d6904e96267c42a1b3e33` is the GitHub event/merge identity, not the publication source. Run 49472725002 attempt 1.
- Six actual successful jobs: [G-VENDOR 49472725157](https://github.com/chung6a8m/MyWHMS/actions/runs/49472725157), [Foundation 49472724999](https://github.com/chung6a8m/MyWHMS/actions/runs/49472724999), [PG and SQL business 49472725002](https://github.com/chung6a8m/MyWHMS/actions/runs/49472725002). PG Linux job 152296836891, SQL business job 152300787523.
- Downloaded both original ZIPs, recomputed SHA-256 in Python, matched GitHub digest exactly. Original PG archive [16847848774](https://github.com/chung6a8m/MyWHMS/actions/runs/49472725002/artifacts/16847848774), 10917834 bytes, SHA256 `15538f2fafdd67d9aee46b2c146e95df68ea8b42ccdb2a289285b628a68037dd`. SQL archive [16849500926](https://github.com/chung6a8m/MyWHMS/actions/runs/49472725002/artifacts/16849500926), 6919023 bytes, SHA256 `27d47b3e7d78894d7a1dee4b4a5f602740f32f44fb362e8286765fe374e8df6a`. Both expire 2026-12-29 UTC. Preserve original ZIPs outside Actions; do not imply they are checked into Git.

## Real initial RED

Raw exact failure JSON is retained losslessly compressed in [RED receipt](raw/WHMS-PG-03A-TASK1-RED-3807d7eb.json.gz) (gzip SHA256 `5d53cad80f4ccbcb56590117415062ac851c3f59f2f6a2adfea762f82a388aa2`, Git blob `4e4b665bd519c94637302f224b35e5be28c9c1cb`, decompressed 8059 bytes SHA256 `f0ac0c7450d6eea8f9d9425fb915176b8aa7cf2cbed79808f99010ef98dfcda8`). Python rehashed the raw member and reconciled the outer adapter's pg03aInitialRed receipt. The actual stack goes through Dapper/Serenity to InventoryLocks.Acquire line 16. Npgsql.PostgresException inner SQLSTATE 42601, syntax error at or near @; not an injected error. Diagnostic exit 1, EXPECTED_RED, qualificationEligible=false. Original lock blob `8bb5db5479c93234c8f98e1dac0c3cf0a36957f7`. PostgreSQL 180007, driver 10.0.3.0, runtime 10.0.16. Started 2026-12-15T05:44:45.3974395Z, completed 05:44:45.7886116Z. Actual app assembly SHA256 `cc9bdf9f20989d7e2d9131c890ea53d46dd1405b193408818e8cfd2208a7829b`; manifest `b613aa6381d778253d4adbdf4034a9a906367a9e5c71e4f69bfb3f2a4061b34d`; fixture `d64e9c55106e8f8c92754cfd2cdda10959f2d4950f3d7287670e548ddddb08dc`. They match the PG02 Full receipt and execution identity.

| Observation | Expected/actual |
|---|---|
| Live ReadCommitted owner before call | true |
| Expected correct future key | Inventory:Balance:1:23 = -319624917357159075 |
| Desired acquire returns / granted lock | true / 1 |
| Actual acquire returns / granted lock | false / 0 |
| Lock count after owner disposal | 0 |
| Ownership receipt | one owned fresh database created, cleanup attempted, removed; no cleanup failures |
| Other infrastructure failure | null |

The expected RED is verified as a baseline failure. It is not any of the 82 PG03A fixture obligations passing. Its ownership-only receipt is FAIL/ineligible by design, not a PG02 runtime failure.

## Reconciled raw evidence

| Artifact member (relative to PG archive) | SHA256 |
|---|---|
| runtime-full/pg03a-initial-red/red.json | f0ac0c7450d6eea8f9d9425fb915176b8aa7cf2cbed79808f99010ef98dfcda8 |
| runtime-full/pg03a-initial-red/ownership-only.json | d79422e72042fec88ebb72cfdc73f44f3e641a559bebbfdfc9c07e769ac507c9 |
| runtime-full/pg03a-red.stdout.log | 337a0250cb4670285dc176d38006f3776f43f16e12dca34e6bbf2193fb844955 |
| runtime-full/pg03a-red.stderr.log | 7cf7cd386a6281c4fa071886797000c005a9bd36bcd3ac2d4faf4c480397dc10 |
| runtime-full/pg03a-source-scan.log | 24a2c08bfa6bf5b579214e05027f765e7a982d62d37ea69396c162b28a5b3623 |
| runtime-full/pg03a-source-scan.stderr.log | e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855 |
| runtime-full/contract-probe.json | 500fc1834d48db3698e6905cb5fee4b0cae33f8fec8a32ba38cb132e39ad5494 |

Compact ZIP of these exact seven members plus extraction manifest was exported for Owner retention: WHMS-PG-03A-TASK1-RED-3807d7eb.zip (24370 bytes; SHA256 `64319cc8a9988742eda7868ea1f8154a98b5602080360a62b4d671533cbac891`). Git stores the exact compressed RED JSON and this audit, not the full archive. Original scan and all other raw members remain in the downloaded ZIPs.

## Result checks

| Actual suite | Receipt and result |
|---|---|
| PG02 Full | runtime-full/fixture.json, postgres-smoke.json: 591 required and actual successful rows, exact vector equality, no outstanding/missing/duplicate/failure; 8 owned DBs, 23 process facts, scratch REMOVED |
| PG02 Http | runtime/postgres-smoke.json: 128, FOCUSED_PASS, ineligible for Full |
| PG02 Browser | runtime-browser/postgres-smoke.json: 26, FOCUSED_PASS, ineligible for Full |
| Pure | runtime-full/contract-probe.json: 505/505 including 333 PG03A prefixed checks, qualificationEligible=false |
| SQL Server current inventory | selected/inventory.json: 19/19 groups PASS, 0 skipped/failed, same tested SHA |
| SQL Server current masterdata/browser | selected/masterdata.json: 213/213 PASS, 0 skipped/failed, same tested SHA |

Counts are separate (do not add focused rows to Full). The 26 actual schema key observations in Full agree with 25 PK columns, 25 non-PK unique definitions, 16 FKs and 8 CHECKs. Actual generated PK constraint names not emitted by the original oracle; do not infer them or add domain mapping. Native known SQLSTATE treatment preserved. Exact source scan: 288 lines across 77 files (61 C# files/264 lines, 16 TS/TSX files/24 lines), all prefixed with tested SHA. See [reconciled audit](../../engineering/WHMS-PG-03A-SOURCE-AUDIT.md#hosted-source-scan-reconciliation-3807d7eb).

## Exit disposition and delta

Task 1 candidate implementation and hosted evidence reconciliation complete for the bounded primitive scope. All 91 obligation identities remain planned; no PG03A runtime capability admitted. Existing PostgreSQL and SQL Server results remain at `3807d7eb767186897027c14d5769156dc1b06c90`. The follow-up commit is documentation, retained compressed evidence and renewal of the living SQL impact path inventory only, with no application, migration, vendor, dependency, fixture executable, workflow or test-oracle change. Retain actual tested SHA, do not claim new candidate execution. Check any automatically triggered PR CI separately. The new impact plan for Task 2 must be derived from actual primitive/fixture changes, not copied blindly.

Separate independent Task 1 exit review remains pending because the current coordinator authored the prior candidate. Review exact source/receipt identities, raw scan, full composed-order and error-consumer boundary, 91-row ledger and proposed admission, then record disposition. Known cross-order risks of still-unported consumers are explicitly blocked until their own qualification; not an excuse to widen runtime. Do not claim Task 1 CLOSED, PG03A runtime PASS, or begin actual PG03A runtime admission before that review. Owner acceptance of PG03A remains separate.
