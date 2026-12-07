# WHMS-05A commercial returns acceptance

**CLOSED (LOCAL VERIFIED) — 2026-12-07.** The [entry contract](WHMS-05A-ENTRY.md) maps both source workflows, records the Owner decision and defines expected cases. The Owner authorized closeout and merge based on laptop verification.

## Scope

Purchase returns issue stock against posted goods receipt lines. Sales returns receive stock against posted delivery lines. Both use the original line's cost and frozen unit conversion or its base unit. Effective returns consume the original line's quantity and value capacity. A qualifying whole reversal compensates exact signed stock effects and restores return capacity. Orders retain their recorded fulfillment and reservations.

Every workflow path uses functional permission and warehouse scope. The independent review identified an existence disclosure through inconsistent responses for unknown and out-of-scope targets. The follow-up verified scoped preflight before taking lifecycle locks, a transactional recheck for commands, and an HTTP regression comparing response status, code and payload after denial or revocation.

## Inventory evidence

At `63d67f8abb0a8337ee7029a1ba3d94c22d744aa7`, the qualified Release publish passed the full Inventory acceptance runner on SQL Server Express LocalDB `15.0.4382.1`, including populated 1900 → 2000, direct and repeat migrations, independent SQL reconciliation and instance cleanup.

| Inventory assertions | Passed |
|---|---:|
| Prior fresh contract | 964 |
| Prior warehouse hardening | 67 |
| Prior fresh-process replay | 29 |
| Prior historical transfer and count replay | 15 |
| Commercial return fixture, fresh and populated | 81 per catalog |
| Commercial return fixture, separate-process replay | 5 per catalog |

Returns fixtures exercise cumulative original value, precision and frozen UOM, reservation protection, closed-order behavior, dependent-first reversal, warehouse scope, injected rollback, observed stock and source reversal races, command identity and replay. The replay fingerprints include the new return metadata and numbering rows. The only subsequent test delta corrected the HTTP fixture's same-session revocation assertion to retain legitimate grants from earlier fixture groups. [Inventory-to-HTTP test delta](https://github.com/chung6a8m/MyWHMS/compare/63d67f8abb0a8337ee7029a1ba3d94c22d744aa7...10d96c0113aef58e5b05d283505df87b36d85b3d)

## Final candidate evidence

At `10d96c0113aef58e5b05d283505df87b36d85b3d`, locked restore, Release build, TypeScript and Sergen generated-source checks passed. The clean publish contains 538 files. On this qualified publication, fresh and populated LocalDB 15.0.4382.1 each passed 81 return cases, five separate-process replay cases and the independent SQL oracle. Exactly migration 2000 applied to the populated 1900 catalog, preserving 17 historical fingerprint groups. All 19 fingerprint groups matched before and after each replay.

The foundation runner passed 734 grouped HTTP, database and Chrome checks, including 40 return HTTP cases and four return browser groups. Chrome `158.0.8127.108` exercised Vietnamese and English returns, frozen conversion, lost-response recovery and compensation, with zero return console or page errors. Fresh, upgrade, repeat and cleanup checks passed. Foundation Practice, source inventory, vendor isolation and acceptance provenance checks also passed.

| Receipt | SHA-256 |
|---|---|
| Final application DLL | `8251A8A4B3E28EF69E372FA284E4756FA23BAC0132594F25831DC660A23A46C0` |
| Final publish provenance | `F9DE00EB355CFD18E5ADA2F794FE1766CD753C67E9B9B20C8E8F12C698C4C8BA` |
| Full Inventory acceptance | `C22516C9E218BF9E83C2C07201F3B5233C61095111BB08BBEF63688EB07D93DC` |
| Final targeted return SQL receipt | `DB662A883FC7A5C102BA74DC08863BF7CB3385F410CA609A3EFC1BF04A2A6773` |
| Final foundation HTTP/Chrome acceptance | `8E749CA34D6DCF7F81EFE5891633E6ED03694E9DA960873128ADE6CC9B643208` |
| Local raw archive | `703C2D255D80EDB3988ABD5DDD3E3FEEC151FE6797CBB6DB3FBCEE7305DF8447` |

The raw archive is `%LOCALAPPDATA%/MyWHMS/Evidence/05A-local/WHMS-05A-10d96c0-raw-evidence.zip`. All 703 manifest entries were rehashed from the completed ZIP.

The first integrated run caught the missing return sequence expectation in the master-data oracle. It was added behind migration 2000. A second run caught a revocation assertion that expected grants from other suites to disappear. The final run checked the affected purchase receipt and return, including denial of the revoked source line selection. An initial Inventory run also recorded a changed-HEAD failure after a test update. The clean rerun passed at `63d67f8` and final return cases ran again at `10d96c0`.

Hosted CI and a separate main runtime run are outside this closeout basis. Full parity and production readiness remain due in WHMS-06A and WHMS-06B.
