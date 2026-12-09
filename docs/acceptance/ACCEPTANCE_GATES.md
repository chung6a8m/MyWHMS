# Acceptance gates

| Gate | Required evidence |
|---|---|
| G-VENDOR | Serenity public snapshot at the exact pin, redistribution evidence and notices, exclusions and checksum verification. Owner-approved local-only pins for Serenity Docs and Indotalent WHMS, acquisition guidance and verification that neither reference has files, manifests or Git links in the tracked tree. Verify a present local checkout against its pin and allow its absence from a fresh MyWHMS checkout. Verify build exclusion for all vendor sources. |
| G-BOOT | Exact template provenance, clean clone restore/build/run/login, TS and generated code |
| G-MIG | Fresh and upgrade SQL migration receipts |
| G-SEC | Permission/scope positive and negative matrix, revoke, indirect paths |
| G-QTY | Independent ledger quantity vs balance and expected scenario |
| G-VAL | Independent value/cost arithmetic, zero residual, transfer conservation |
| G-RES | Active allocations vs balance, partial/close/cancel and competing confirmation |
| G-NEG | Policy allow/deny, protected allocation, deficit costing |
| G-STATE | Allowed and rejected transitions per document |
| G-IDEMP | Duplicate/lost ACK retry, conflicting replay, one business effect |
| G-TXN | Injected failure rolls back all related changes |
| G-CONC | Real SQL races including first-row creation and lost update |
| G-REV | Immutable original, linked compensation and dependency guards |
| G-UOM | Frozen conversion, rounding/precision and overflow boundaries |
| G-I18N | vi/en, currency, invariant transport, UTC/business date |
| G-REC | Restart, rollback, safe retry and independent reconciliation |
| G-PARITY | Each mapped use case has observed source behavior, approved deviation, passing tests |
| G-DEV-TRIAL | Windows laptop trial workflow, state preservation, verified backup and actual restore, controlled reset and update, business and resource checks. [WHMS-DEV-01 cases](WHMS-DEV-01.md). |
| G-SESSION-UX | Real ticket expiry, same-account re-authentication, draft retention, permission and scope refresh, multitab isolation, SQL reconciliation and no mutation replay. [WHMS-UX-01 cases](WHMS-UX-01.md). |
| G-DEPLOY | Versioned native Linux deploy, production config/security, actual target host, 2 GiB app/support budget, offsite-only timed recovery/restore and rollback against approved Q-11 objectives; [WHMS-06B cases](WHMS-06B-ENTRY.md). NOT_VERIFIED until actual evidence and Owner acceptance; no go-live by implication. |

A gate PASS needs actual evidence anchored to final HEAD and environment; NOT_VERIFIED, BLOCKED and NOT_APPLICABLE are distinct; explain each. Preserve failures. Never infer from a planned test.
