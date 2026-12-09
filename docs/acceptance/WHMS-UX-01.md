# WHMS-UX-01 session and draft acceptance

**G-SESSION-UX** remains **NOT_VERIFIED** until all twelve cases, mandatory regressions and SHA-bound evidence are complete. This application gate is independent of the security, transaction, recovery and production gates.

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
| SES-09 | Current permissions and warehouse grants take effect after recovery. Cover account deactivation and revision conflicts. |
| SES-10 | Lose the network acknowledgement after a real Post commit. Expire the ticket, recover and reconcile. SQL shows the original posting once. |
| SES-11 | Two Chrome tabs preserve separate drafts through same-account recovery and isolate on signout and account change. |
| SES-12 | Verify the default 30-minute ticket, active sliding renewal, idle expiration and non-renewing passive checks. |

## Windows verification

Publish an immutable source export with `scripts/build/Invoke-BuildSmoke.ps1 -Qualification` using the pinned tools. Run `tests/session/Invoke-SessionHttp.ps1 -ApplicationDirectory <published> -ReportDirectory <evidence> -Browser`. Run the candidate again with a fresh report directory and omit `-Browser` to exercise the runtime's default login limiter. Run the base publish with `-Baseline` for characterization. The disposable LocalDB and test-only cookie clock allow real ticket expiry while preserving the 30-minute default. The Chrome profile permits 32 login requests per rate window in its fixture process to fit the compressed test sequence. Keep sanitized HTTP, Chrome, SQL and publish receipts outside this repository.

Use the [test policy](../engineering/TESTING_CI_POLICY.md) for runtime smoke, master data, Warehouse Scope, commercial documents, inventory, operation recovery and the Golden Business Scenario. Verify source SHA, publish fingerprint, toolchain, SQL, Chrome, configuration and executed commands in the evidence manifest. Record each unexecuted requirement as NOT_VERIFIED.
