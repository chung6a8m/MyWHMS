# WHMS-PG-02 · Task 8 technical closeout

**CLOSED · CI_VERIFIED** on [21fe07a4bddf0a6c594e202e78a3918cfe5654ff](https://github.com/chung6a8m/MyWHMS/commit/21fe07a4bddf0a6c594e202e78a3918cfe5654ff), 2026-12-15. [PG02-11-B](../../decisions/PG02-11-B-NATIVE-CONSOLE.md) applies prospectively. The [7098624e failure](WHMS-PG-02-TASK8-FULL-20261215.md) and edb78a28 failure remain FAIL. This closes the native UI, XLSX and integrated fixture task only. Task 9 owns the external composite.

## Source and execution

[Run 49450657294, job 152222990886](https://github.com/chung6a8m/MyWHMS/actions/runs/49450657294/job/152222990886), attempt 1, Ubuntu 24.04. [Original ZIP 16839120356](https://github.com/chung6a8m/MyWHMS/actions/runs/49450657294/artifacts/16839120356) contains 4,330 files, 10,876,561 bytes, SHA-256 `888f214d1edea2b8b32201c645db93c03b4e97b97f3613889b004358f8b6a7b2`, retention through 2026-12-29. SHA-256, CRC, unique paths, service health and pinned digest checked. SDK 10.0.405, runtime 10.0.16, Chrome 158.0.8127.88, Playwright 1.65.1, Node v24.23.0, npm 11.21.3. No application, UI, vendor, lock or database migration changes in the decision delta.

| Default Release, 563 files each | Web DLL SHA-256 | Provenance SHA-256 |
|---|---|---|
| Candidate | `721b662ba55e7ed9887f0cf17ab25967e4a1f1673bed1d88f39cb721e1272bde` | `3651a568e7d6c209112581de28e54c2f39b8a3b59344f6170a217f2d584e6e25` |
| Rebuilt PG01 `65cc659bf12c3a7572edf8b119c77ca340890e1e` | `be50de24cfa077f50ba82ec1815e1f6c1a1fe6f75a1c1cd67fb5b550eb2f4b1e` | `dfbcda95033c9996abdbf3f4a3334aef367ab58102447d59e32a4ca996d1272e` |

| Independent invocation | Result | Original fixture.json SHA-256 |
|---|---|---|
| Http | FOCUSED_PASS 128/128 | `bf4d52a2335eab83e781a8f2e692d87d87b40a67b37e76e709b2c2ba5d5df2b8` |
| Browser | FOCUSED_PASS 26/26 | `68c1d3dd3008859a6cedec36be572aa0caa59745dc2a123087398dbd91c306b6` |
| Full | PASS 591/591 | `06e6476265a1c8bd2daa13b79702a177ed85f8028b34acf567d0b8cff476a857` |

The adapters retained the original fixtures including exact decimal values. Required vectors matched with no missing, unexpected, duplicate or failed rows. All 170 pure probes passed, including 25 console controls. Full executed its own seven groups and terminal checks. Only Full is fixture-eligible. All three composite flags are false by design.

## Raw review

Both browser executions independently passed PG02-11 **17/17** with four real Chrome drivers. For each, checked vi/en decimal edits and stored values, 14/14 lookup observations and 2/2 parents, 14/14 scope observations and 3/3 parents. Reopened and compared all 42 XLSX files to the 16 SQL grids and expected cases, with four additional denied cases. Matched all three native Save actions using Playwright, Chromium and SQL. No hidden controls or substitute requests.

| Ordinary actor Save | Browser request ID | Full request ID | Observed response and durable state |
|---|---|---|---|
| Specific grant revoked | 11919.235 | 23049.235 | 400 EntityNotFound, description unchanged and row excluded |
| Warehouse deleted | 11919.490 | 23049.490 | 400 EntityNotFound, row absent |
| Account inactive | 11919.934 | 23049.934 | 401 NotLoggedIn, AccountInactive, unchanged description, original browser context remains locked and unauthenticated after reactivation, authentication cookie absent |

Each invocation recorded **3 console errors**, literal zero false, zero unaccounted events, zero page and JS runtime errors. Single POST per click to `/Services/MasterData/Warehouse/Update`, original actor page, row, error text, request identity and visible outcome agree. Both event counters advanced 0 → 1 → 2 → 3. All recorded events remain in the archives.

- Http and Full each reconciled 301 children, 1,546 observations and 1,991 original HTTP bodies by exact key, length and SHA-256. The two expected failure probes in Full retained SQLSTATE 42703, two separate drain failures and both partial log hashes. All 23 parent processes drained, all 12 owned databases across the invocations and probes were removed and all three scratch retirements succeeded.
- [Foundation](https://github.com/chung6a8m/MyWHMS/actions/runs/49450657325) and [G-VENDOR](https://github.com/chung6a8m/MyWHMS/actions/runs/49450657261) passed on both platforms. Runtime ZIPs 16835934853 and 16836804648 each passed 84/84, including 28/28/4/28 and all four bounded lifecycle observations. Only the four Windows-specific routing/practice steps were inapplicable on Ubuntu. All five jobs passed.
- Local JS syntax, listener and correlation checks exercised the decision. Local application, Chrome, PostgreSQL and SQL Server execution remain NOT_EXECUTED here. No local runtime qualification, PG02 Owner result acceptance, main merge or production authorization follows.

## Task 9 handoff

Repeat the existing Full workflow and both matrices on the Task 9 candidate. Bind its complete Git delta from hosted PG01 to the two registered Windows current-business suites in a single sequential slot. Retain the Default preparation, exact source trees, 28 historical SQL migration blobs, original fixture and browser files, raw ZIPs and guarded retirement. Join the six jobs, 23 external rows and independent review separately.

## Independent review follow-up

The scoped review of edb78a28 to 21fe07a4 confirmed the source/fixture and archive identities, native Save traces, SQL observations, 42 workbooks per browser run and 25 console probes. It identified a gap for failed JavaScript assertions on other pages. It also corrected the cookie description above. The original browser context was checked after removal of its authentication cookie.

The correction shares a Playwright listener across all four journeys. Preserve failed assertions from every page, including popups, and require the literal event type to match before any attribution. A controlled listener test failed in both contexts with two recorded events where four were required. It passed after the fix. Bind the extra driver input by hash and reject even a failed assertion with identical resource text. The prior ZIPs and results are unchanged. Require fresh hosted Browser, Full and selected SQL Server execution for this delta.
