# MyWHMS

Single-company, multi-warehouse management system built on Serene/Serenity. Business application qualification through WHMS-06A is **CLOSED (LOCAL VERIFIED / OWNER ACCEPTED)** on reported laptop evidence and independent static review. [WHMS-06A closeout](docs/acceptance/evidence/WHMS-06A-CLOSEOUT.md). Linux production readiness and restore qualification (WHMS-06B): [Q-11 design approved](docs/decisions/Q-11-PRODUCTION-READINESS.md), [implementation planned](docs/roadmap/WHMS-06B-ROADMAP.md); G-DEPLOY NOT_VERIFIED. No production or hosted CI acceptance is claimed for WHMS-06A.

Current build SDK: .NET 10.0.405; framework-dependent application: .NET and ASP.NET Core 10.0.16, exact pins (no roll-forward). [WHMS-MAINT-01](docs/acceptance/WHMS-MAINT-01.md) is **CLOSED (LOCAL VERIFIED / PR CI VERIFIED / OWNER ACCEPTED)**; see [closeout](docs/acceptance/evidence/WHMS-MAINT-01-CLOSEOUT.md) and [evidence index](docs/acceptance/evidence/WHMS-MAINT-01-EVIDENCE.md) for qualification and safe trial update.

[WHMS-DEV-02](docs/engineering/WHMS-DEV-02.md) plans faster local build/test workflows through [impact-based incremental requalification](docs/engineering/INCREMENTAL_REQUALIFICATION.md), selected historical baselines and verified shared artifacts. The Owner approved [one current exact .NET 10 toolchain](docs/decisions/DEV-02-SINGLE-TOOLCHAIN.md) for preproduction builds; the [DEV-02A/B/C implementation roadmap](docs/roadmap/WHMS-DEV-02-ROADMAP.md) is **PLANNED**, G-DEV-EFFICIENCY **NOT_VERIFIED**. Existing runners and retained-release recovery behavior have not changed in this documentation update.

See [documentation index](docs/INDEX.md), [owner decisions](docs/decisions/OWNER_DECISIONS.md) and [roadmap](docs/roadmap/ROADMAP.md).

For Windows laptop trials, see the [Vietnamese quick start and walkthrough](docs/guides/LAPTOP-TRIAL-GUIDE.md) and [PowerShell command reference](scripts/dev/README.md).

Original MyWHMS code: MIT. Third-party materials retain their own licenses.
