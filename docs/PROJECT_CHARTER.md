# Project charter

Build MyWHMS as a native Serenity WMS for one company and multiple warehouses. Port all relevant Indotalent business use cases, not its technical architecture. Correct defects and implement owner-approved enhancements. Use fresh SQL Server schema, standard Serenity administration, MVC/TypeScript UI, and a single deployable web application. No multi-tenancy, legacy DB migration, independent SPA/API, accounting ledger or unrelated advanced features without owner approval.

Success: traceable feature parity, real SQL inventory invariants and independent reconciliation, secure warehouse scope, reproducible build and documented Linux readiness. Application-first; defer production infrastructure until qualification. Current status: WHMS-06A closed on Owner-accepted local business qualification; WHMS-06B design approved, implementation planned and G-DEPLOY NOT_VERIFIED. [Q-11 ADR](decisions/Q-11-PRODUCTION-READINESS.md).
