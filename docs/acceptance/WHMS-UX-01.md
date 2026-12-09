# WHMS-UX-01 session and draft acceptance

**G-SESSION-UX: PASS (LOCAL VERIFIED / OWNER ACCEPTED). WHMS-UX-01: CLOSED (LOCAL VERIFIED / OWNER ACCEPTED) — 2026-12-09.** The Owner accepted reported local qualification and independent static review at `86a9fe4fbcc3189f37b9620efb51726be8035bdb`; PR #28 merged at `4f5e2e31dc8eedb1b2a50f8567c441bc838e746f` with identical Git tree. Main CI: PASS — 4/4 hosted jobs. See [Owner-accepted closeout and evidence boundaries](evidence/WHMS-UX-01-CLOSEOUT.md). This application gate is independent of the security, transaction, recovery and production gates; all twelve case contracts below and applicable regressions remain required for future changes.

| ID | Required observation |
|---|---|
| SES-01 | Native grid, retrieve, lookup, create and save with a valid cookie. Observe request counts and persisted results. |
| SES-02 | Expiry before Save. The draft survives and explicitly saving after recovery writes once. |
| SES-03 | Expiry before Confirm and Post. Denied requests preserve SQL lifecycle, revision, reservation, balance, ledger, valuation and receipts. |
| SES-04 | Expired ticket with an old CSRF token, plus authenticated missing and invalid token controls. Verify token renewal after sign-in. |
| SES-05 | A concurrent burst results in one per-tab recovery dialog. Busy state settles and no mutation replays. |
| SES-06 | Header, detail, line identity, exact values, editing focus and dirty state survive. Explicit save persists the intended figures. |
| SES-07 | Wrong password and deferral preserve the form. Check native rate limiting and eventual recovery. |
| SES-08 | A different account locks the original page and cannot execute requests or persist data from it. |
| SES-09 | Current permissions and warehouse grants take effect after recovery. Cover account deactivation, revision conflicts, grant addition and restoration, and a source change or clearance in each return kind. |
| SES-10 | Lose the network acknowledgement after a real Post commit. Expire the ticket, recover and reconcile. SQL shows the original posting once. |
| SES-11 | Two Chrome tabs preserve separate drafts through same-account recovery and isolate on signout and account change. |
| SES-12 | Verify the default 30-minute ticket, active sliding renewal, idle expiration and non-renewing passive checks. |

## Windows verification

Publish an immutable source export with `scripts/build/Invoke-BuildSmoke.ps1 -Qualification` using the pinned tools. Run `tests/session/Invoke-SessionHttp.ps1 -ExpectedHead <candidate SHA> -ApplicationDirectory <published> -ReportDirectory <new evidence directory> -Browser`. Omit `-Browser` in a separate run to exercise the default login limiter. Run with `-Baseline` and a publish of `f5d4e8a55e888a1eee55fad20a582a969c022942` for characterization. `-ExpectedHead` still identifies the candidate commit that supplies the test fixtures.

The runner checks the checkout and binds the runtime copy to the provenance manifest before creating LocalDB. It builds the HTTP fixture and runs Chrome scripts from the committed source export. `session-qualification.json` records the source commit, publish commit, manifest and runtime hashes, and success or failure. Use `tests/session/Invoke-SessionProvenanceTests.ps1 -ReportDirectory <new evidence directory>` to verify preflight rejection of invalid inputs.

The disposable LocalDB and test-only cookie clock allow real ticket expiry while preserving the 30-minute default. The Chrome profile raises the limit only in the fixture process to fit the compressed test sequence. Keep sanitized HTTP, Chrome, SQL and publish receipts outside this repository.

Use the [test policy](../engineering/TESTING_CI_POLICY.md) for runtime smoke, master data, Warehouse Scope, commercial documents, inventory, operation recovery and the Golden Business Scenario. Verify source SHA, publish fingerprint, toolchain, SQL, Chrome, configuration and executed commands in the evidence manifest. Record each unexecuted requirement as NOT_VERIFIED.
