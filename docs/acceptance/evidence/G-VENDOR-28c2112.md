# G-VENDOR verification at WHMS-00B 28c2112

| Field | Value |
|---|---|
| Verification date | 2026-12-07, Asia/Bangkok |
| Application commit | `28c2112b970191b77335dcfbed5491b8fcf6da1e` |
| WHMS-00A parent | `17472db642e6ca6eab281d485f251cd901747de0` |
| Environment | Windows, .NET SDK 10.0.404, Node.js 24.23.0, npm 11.21.3 |
| Result | LOCAL_VERIFIED |

The application commit is the direct child of the WHMS-00A evidence base. Both commits use the same vendor tree, lock, ignore rules, byte-preservation attributes and verifier. The Serenity subtree ID is `e98dcaa0ec77c2542d7d7d158481a48d75b10260` in both.

## Source integrity and isolation

- A fresh checkout of the application commit passed all four vendor regression tests. Strict `python -u scripts/vendor/vendor.py verify --ref HEAD` exited 0, verified all 4,858 committed Serenity files against the manifest and Git tree, and accepted the absence of both optional local-only checkouts. The checkout stayed clean.
- A separate checkout at the same commit held both local-only references at their locked pins. The strict verifier exited 0 and confirmed that neither reference had tracked files, manifests or Git links in MyWHMS.

## Release build and publish

The build smoke script ran on the second checkout with all three vendor trees present at their normal paths. Locked dependency restore, Sergen, TypeScript verification, Release build and publish succeeded.

| Audit | Records or files | Vendor paths |
|---|---:|---:|
| Compile-associated inputs | 663 | 0 |
| TypeScript build inputs | 324 | 0 |
| Resolved TypeScript compiler inputs | 151 | 0 |
| Publish inputs | 441 | 0 |
| Release build outputs | 115 | 0 |
| Publish outputs | 397 | 0 |

Publish contained 13 application ES modules. Both dependency manifests listed `MyWHMS.Web/1.0.0` as the sole runtime project. The build checkout stayed clean.

## Evidence scope

The recorded result is for the committed revision pair on the local Windows workstation. The WHMS-00B commit remains local, and PR #1 contains the WHMS-00A source and this evidence summary. Hosted CI and independent PR review are pending. Raw logs are retained locally under the names `vendor-regression.log`, `vendor-clean-verify.log`, `vendor-present-verify.log` and `build-smoke.log`.

See the [WHMS-00A acceptance record](../WHMS-00A.md#committed-g-vendor-verification-on-2026-12-07) and [G-VENDOR criteria](../ACCEPTANCE_GATES.md).
