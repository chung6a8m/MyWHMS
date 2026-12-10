# MyWHMS

Single-company, multi-warehouse management system built on Serene/Serenity. Business application qualification through WHMS-06A is **CLOSED (LOCAL VERIFIED / OWNER ACCEPTED)** on reported laptop evidence and independent static review. [WHMS-06A closeout](docs/acceptance/evidence/WHMS-06A-CLOSEOUT.md). Linux production readiness and restore qualification (WHMS-06B): [Q-11 design approved](docs/decisions/Q-11-PRODUCTION-READINESS.md), [implementation planned](docs/roadmap/WHMS-06B-ROADMAP.md); G-DEPLOY NOT_VERIFIED. No production or hosted CI acceptance is claimed for WHMS-06A.

Current build SDK: .NET 10.0.405; framework-dependent application: .NET and ASP.NET Core 10.0.16, exact pins (no roll-forward). [WHMS-MAINT-01](docs/acceptance/WHMS-MAINT-01.md) is **CLOSED (LOCAL VERIFIED / PR CI VERIFIED / OWNER ACCEPTED)**; see [closeout](docs/acceptance/evidence/WHMS-MAINT-01-CLOSEOUT.md) and [evidence index](docs/acceptance/evidence/WHMS-MAINT-01-EVIDENCE.md) for qualification and safe trial update.

[WHMS-DEV-02](docs/engineering/WHMS-DEV-02.md) improves the local build and test workflow. [DEV-02A](docs/acceptance/evidence/WHMS-DEV-02A-CLOSEOUT.md) is **CLOSED (LOCAL VERIFIED / PR CI VERIFIED / OWNER ACCEPTED)** for impact-plan validation, composite receipts and laptop resource baselines. [DEV-02B](docs/acceptance/evidence/WHMS-DEV-02B-CLOSEOUT.md) is **CLOSED (LOCAL VERIFIED / PR CI VERIFIED / OWNER ACCEPTED)** for selected qualification, shared publishes and trial recovery. [DEV-02C](docs/acceptance/evidence/WHMS-DEV-02C-CLOSEOUT.md) is **CLOSED (LOCAL VERIFIED / PR CI VERIFIED / OWNER ACCEPTED)** (Main CI 4/4 PASS). WHMS-DEV-02 is CLOSED, all 20 scoped cases accepted; G-DEV-EFFICIENCY is **PASS (LOCAL VERIFIED / OWNER ACCEPTED)**. G-DEPLOY remains NOT_VERIFIED.

See [documentation index](docs/INDEX.md), [owner decisions](docs/decisions/OWNER_DECISIONS.md) and [roadmap](docs/roadmap/ROADMAP.md).

For Windows laptop trials, see the [Vietnamese quick start and walkthrough](docs/guides/LAPTOP-TRIAL-GUIDE.md) and [PowerShell command reference](scripts/dev/README.md).

Original MyWHMS code: MIT. Third-party materials retain their own licenses.
