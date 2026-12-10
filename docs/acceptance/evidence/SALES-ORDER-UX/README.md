# Sales Order warehouse labels and save feedback

The [WHMS-03B source mapping](../../WHMS-03B-DESIGN.md) applies. The Sales Order grid reads the joined warehouse name. The edit dialog separately requested Serenity 10.12.1's ID-only projection and created options from missing names. Use the existing scoped lookup projection for Sales Order and Purchase Order, whose duplicate call had the same defect. The Sales Order Save Draft action now uses localized Serenity success notifications after the shared Create/Update path returns the saved ID and revision.

## Laptop evidence

The application tree under BEFORE fixture commit `319f03892c4e69ce35cb76659fa38bfef20fa3be` matches main `481acca4441b5b861a7f37a73779838227abf7ea`. The browser observed all 10 names missing from the warehouse list response, an empty selected caption despite the saved warehouse, and no success toast after the Create response. The new assertion failed on both discrepancies.

The Release artifact tested on Windows was built from `1ff84bc03848ee44020ff01fd8a489a62758a372` with .NET SDK 10.0.405/runtime 10.0.16, Node 24.23.0/npm 11.21.3 and Serenity 10.12.1. Chrome 158.0.8127.108 exercised fresh disposable SQL Server Express LocalDB 15.0.4382.1. The build manifest SHA-256 is `2521DED7F5CCCDE2E3F9DE1E5031004F5A3986E2BC94F3E2DB50F2CFCCEC2622`. Sales and Purchasing browser receipts passed with zero uncaught page errors. Their expected console errors come from negative cases and match the fixture's explicit expectations.

| Case | Observed result |
| --- | --- |
| UX-01 | Reopened saved order shows Kho tổng and the stored ID. |
| UX-02 | Ten eligible warehouse names rendered in the native dropdown. The available width fits the longest fixture label. |
| UX-03 | Keyboard selection changed the caption to Kho hàng dự phòng. |
| UX-04 | Update and close/reopen preserved the new WarehouseId and name, verified with Retrieve. |
| UX-05 | Both Vietnamese fixture names displayed with their exact diacritics. |
| UX-06 | The one-grant account saw only Kho tổng. The existing scoped HTTP check also passed. |
| UX-07 | Create displayed one Vietnamese success toast. |
| UX-08 | Update displayed one success toast and the dialog stayed open until closed. |
| UX-09 | Two successive successful clicks displayed two toasts, one per save. Both expired. |
| UX-10 | Zero quantity failed validation and retained the input and revision with zero success toasts. |
| UX-11 | Aborted Update and real stale-revision rejection kept the typed values and yielded no success toast. Holding a committed response produced no toast until acknowledgement. |
| UX-12 | Exact English and Vietnamese messages rendered. |
| UX-13 | Customer, Product, and Unit selected captions rendered. |
| UX-14 | Save and Confirm used the latest revision and reserved six base units. Delivery and reversal regression checks also passed. |

## Screenshots

- [BEFORE — empty selected warehouse in the saved draft](before-warehouse.png)
- [AFTER — selected warehouse](after-selected-warehouse.png)
- [AFTER — opened native dropdown](after-warehouse-dropdown.png)
- [AFTER — Save Draft toast](after-save-draft.png)

The images use synthetic fixture data. These documentation files were added after the laptop execution, so the tested SHA stays associated with the original build. The test plan ran current Windows/LocalDB assertions. Historical replay was outside its scope and no historical PASS was carried forward. Hosted PR CI and Owner acceptance are separate.
