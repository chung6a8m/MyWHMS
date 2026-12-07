# WHMS-01R local evidence manifest

The [PR #8 review follow-up](WHMS-01R-REVIEW.md) records the transaction ownership and publish provenance changes. This manifest retains evidence from the initial implementation replay.

The clean implementation commit `c9f301cce13c4ac582b75d1cb7449d5b9e5a9a9b` was tested against the reviewed `main` baseline `1895730b2871fe2f5acf100dbc4c08e8c034fd17`. The published `MyWHMS.Web.dll` SHA-256 is `2FD54F38CF15FFAE8AC23EB965527139B1C7FEDAE4461124B2DF8D73D01E3250`. This receipt is added by a documentation-only commit. The PR records the separate local replay at its exact head.

The local environment was Windows 10.0.26300, SQL Server Express LocalDB 15.0.4382.1, PowerShell 7.7.0, .NET SDK 10.0.404 and ASP.NET Core/.NET runtime 10.0.15, Sergen 10.12.1, Node 24.23.0, npm 11.21.3, Python 3.14.1, Chrome 158.0.8127.108 and Playwright 1.65.1. The wrapped-transaction and UI/code-generation APIs were checked against their blobs in [Serenity 10.12.1](https://github.com/serenity-is/Serenity/tree/1ff34a2e903ae8c06a76a7d2699fe62137633873).

## Reproductions

Paths are relative to `%USERPROFILE%\.codex\evidence\MyWHMS\WHMS-01R\mywhms-01r-1b366743aa994153abb5f30d2c376f7c` on the verification machine. The independent reviewer can request the retained raw files and compare the fingerprints.

| Raw receipt | Finding and input | SHA-256 |
|---|---|---|
| `baseline-regressions/scope.log` | F01-01. Published review baseline `C5FF336A0857647BBEAA0E7BFE0BCA1BB0C891941AB7F5D3BBD73E504ABF5E78`. Internal scope evaluation accepted a transactionless connection. | `485CB8F33CA3E59FC3600D32EC9C0569D87F1900AFA31FD9A9386544441DF7FB` |
| `baseline-regressions/uom.log` | F01-02. Published WHMS-01C assembly `46601E901BDF7F58EF2EF392E71C72BD68C0A92B9A4208663D5E4177C8743C39`. A factor of 12.5 was captured with `@@TRANCOUNT = 0`. A second session immediately stored factor 8 and the next capture used it. | `B36B7D5391B1BD56705D48F9BA4ABDDEDCAE7EDE42274E46AF010018D3874C0C` |
| `baseline-regressions/account-deactivation.log` | F01-04. The reviewed baseline with the scope fix applied and original cookie handling produced assembly `E2D0A6975E485817D32C929B067A53158E0C26B7606CE168C6B813CD29FEFB3D`. After native account deactivation, the prior session was still authenticated. | `10A43A21826709A6230FCB899642D9D29E0A22633E1914C577EC41D4E51CA14F` |
| `baseline-regressions/decimal.json` | F01-05. Published WHMS-01C assembly `46601E901BDF7F58EF2EF392E71C72BD68C0A92B9A4208663D5E4177C8743C39`. A Vietnamese product create entered through Chrome received `InvalidDecimal`. The reproduction used Node 26.13.1. | `70E1A19A4ABE21E171B6671DA82D14FFD454206A8B96FB1329891E9A26784DBE` |

All four reproduction instances were disposable and removed. F01-03 is a contract gap. F01-06 is an evidence requirement.

## Candidate raw receipts

The complete file index, including the SQL schema streams, tool versions, build audit inputs, and six browser screenshots, is `candidate/SHA256.json` with SHA-256 `F4892C641B9F0544FA59BF0E5E7B2EC76C34566BB8701171555E7883FD18F982`.

| Raw receipt | Observed result | SHA-256 |
|---|---|---|
| `candidate/build-smoke.log` | Locked restore, Release compile, Sergen, TypeScript, publish and no generated drift. Vendor audit counted zero paths in compiler, TypeScript and publish inputs. | `26F86C3AC69960B2FE2642C6FB966043AD346731BE55FE716EF76882B1C120FC` |
| `candidate/build/machine-settings.json` | Both synthetic machine-local files excluded, normal appsettings retained. | `B9CCE5AABF29D6B0D41CE9FBD1FCE7A3B053F3844946ADF642710C3FBCF6942E` |
| `candidate/acceptance/master-data-acceptance.json` | Application and test inputs matched HEAD. Upgrade, fresh and repeat passed. Oracle rejected WHMS-01B with 51020 before upgrade. Database and temporary instance cleanup passed. | `29F9C2F63C153F7A9A00CB1864823A9E2F42A11D29CBE946AB17F10E809C3510` |
| `candidate/acceptance/master-data-http.log` | 312 HTTP assertions and 39 Chrome checks passed. | `3BC309CBF98C9F19BF8DC5689D270F9B9927953C6DD231AD076BF9ED930A2375` |
| `candidate/acceptance/master-data-contracts.log` | 45 real SQL UOM and numbering assertions passed. | `97B88C03D720C24B9B2F754921084A170D335CC45DB118D4459726E2F3530CE3` |
| `candidate/acceptance/warehouse-security-contracts.log` | 37 real SQL scope assertions passed. | `74E53AE646E193D4F7943DA5CDCE19A3C841D984BDA79AB32D07CFD272BD4890` |
| `candidate/acceptance/browser/exact-decimal-browser.json` | 39 browser checks passed across vi-VN and en-US. | `02A3D4103424F7DE2A8260B0E23FFA45EBFE74945C039FCF48DE842B69D17C57` |
| `candidate/verification/baseline-01a/master-data-acceptance.json` | The WHMS-01A database was rejected by the later schema oracle with 51010. Disposable DB cleanup passed. | `77F4EFE1EBDA9B80D057F2792E491809A6AC1E89FCF905309C903D23CE6A4B1A` |
| `candidate/verification/01a-source-inventory.log` | The tracked source inventory matched the pinned local Git objects. | `11D3B4DEA33BA117E133DBEC9265062D9ED541D22A7B4EEDF574FDB50B92833C` |
| `candidate/verification/vendor-integrity.log` | 4,858 committed Serenity files and both local-only pins verified. | `A7CAA32BF38517D5B02E4B79A61E10B4ED12DC36091C90AF38F6A34A8E617E44` |
| `candidate/verification/vendor-regression.log` | Four vendor tooling regressions passed. | `DC80EAA41F5DB848DBBDEFA19AC061B8328B657C1B678AAEAB7C31D0879F5A24` |

`git diff --check origin/main...HEAD` exited zero. The [acceptance record](../WHMS-01R.md) ties these receipts to the findings, expected and actual results, dependent gates and limitations. The local archive contains verification logs and screenshots. The release binaries, disposable SQL data and vendor sources stay outside the archive.
