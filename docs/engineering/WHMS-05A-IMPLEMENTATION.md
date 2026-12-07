# WHMS-05A implementation plan

**Goal.** Enable scoped purchase and sales returns from effective commercial stock documents.

**Design.** Extend stock documents with managed return metadata. Persist each return's original ledger reference and frozen source conversion. Use the shared valuation, compensation and operation identity paths.

**Contract.** [Entry cases and Owner-approved policies](../acceptance/WHMS-05A-ENTRY.md)

## Workflow and storage

- [ ] Register real SQL return fixtures in `tests/inventory-core/Contracts/CommercialReturnContracts.cs` and exercise the entry cases for line binding, exact amounts, dependencies and replay.
- [ ] Add the CommercialReturn metadata table, transaction-bound source checks and migration assertions. Preserve all unbound internal stock document paths and qualify the populated 1900 upgrade.
- [ ] Implement `CommercialReturns` and managed confirmation in `InventoryDocuments` using exact frozen factors. Keep return state, value and quantity in the caller's unit of work. Exercise commercial and warehouse regressions plus the fresh and populated return fixtures.

## Services and interface

- [ ] Add Serenity list, retrieve, source selection and transition endpoints in `Modules/Returns`. Keep IDs and decimals exact at the transport boundary. Apply warehouse scope to list and source queries before filtering or paging output. Validate scope on every command and exact retry.
- [ ] Add the native grid and dialog, English and Vietnamese texts, and browser checks for both workflows. Regenerate TypeScript and review the generated diff.

## Release

- [ ] Verify pinned builds, code generation, release publish, real SQL fresh and upgrade, restart and HTTP/Chrome. Record command results and archive raw evidence.
- [ ] Close 05A from the evidence, push and open its own PR. Verify the exact head and merged tree before starting 05B from updated `main`.
