# PG02-STRING-01 — Approved catalog-name equality

**Decision: APPROVED.** Decision date: 2026-12-13 (Asia/Bangkok). Owner reply in the active MyWHMS v2 implementation session:

> Chốt quy tắc: không phân biệt hoa/thường, có phân biệt dấu; coi Unicode NFC tương đương và bỏ khoảng trắng đầu/cuối khi so trùng; giữ nguyên cách viết để hiển thị.

## Binding rule

For the existing uniquely named catalogs, uniqueness ignores letter case, ignores leading/trailing whitespace, and equates canonically equivalent Unicode text under NFC. Accents remain significant. Preserve the entered letter case and accents for display; retain native input trimming. The rule applies to Warehouse, UnitMeasure, ProductGroup, CustomerGroup, CustomerCategory, VendorGroup, VendorCategory, and Tax, as identified by the current master-data schema. It does not impose unique display names on Products, Customers, Vendors, or Contacts and does not replace normalized username or permission-key identity.

The PG-02 implementation must enforce this invariant for native CRUD and database writes, including concurrent equivalent names. Lookup/equality/search integration must be explicit and tested; database locale defaults are not the policy. No implicit accent removal or compatibility normalization is authorized by NFC. Technical implementation details and the independent Unicode vector belong to the PG-02 engineering/acceptance contract, with a source-defined normalization rule shared by queries and database constraints.

## Status boundary

This reply closes the policy choice only. PG-02 schema, handlers, runtime, UI and CI remain unimplemented/unqualified until their own recorded executions. Existing foundation evidence, old open-question snapshots and historical SQL Server receipts retain their original identities; this decision is prospective and does not relabel them.

## Implementation boundary

This closes the specific PG-02 equality question raised under the [approved PostgreSQL workstream](PG-01-POSTGRESQL-CI-FIRST.md). Implement the rule explicitly for PostgreSQL; retain the existing SQL Server paths and their actual collation-bound behavior unless a separately reviewed shared change is necessary. This record does not assert that every existing SQL Server collation already implements the same Unicode comparison algorithm. Preserve historical migrations and existing evidence.

The rule determines uniqueness. Existing native accent-tolerant interactive lookup/search may remain when it preserves distinct record IDs, correct displayed names and authorization; it must not be mistaken for uniqueness or used to merge distinct accent-sensitive catalog names. The [PG roadmap](../roadmap/WHMS-PG-ROADMAP.md) remains authorized; this decision needs no repeated approval before the dependent implementation.
