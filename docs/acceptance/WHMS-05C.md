# WHMS-05C attachments and personal Todo acceptance

**CLOSED (LOCAL VERIFIED) — 2026-12-07.** [Source mapping and entry cases](WHMS-05C-ENTRY.md) · [Owner decision](../decisions/OWNER_DECISIONS.md#whms-05c-todo-placement-approved-2026-12-07)

The application stores attachments in SQL with one immutable owner binding and provides scoped lookup, upload, download and removal. The normal saved document dialogs link to their attachments. The upload accepts PDF, PNG, JPEG, DOCX and XLSX within 10 MiB and validates the filename and corresponding content before storage. Todo stores private lists and ordered checklist items per active account, with revision checks for edits and deletion.

## Local verification

Exact Release revision `4785f8ca2d2fb6867b29680bb3688e3b7273b831` passed locked restore, Release build, TypeScript, Sergen drift and a qualified clean publish of 526 files. Native SQL Server Express LocalDB `15.0.4382.1` passed fresh installation, the populated 2000 → 2100/2200 upgrade and repeat. Nine historical fingerprints matched, covering stock, warehouse grants and commercial facts. Schema and constraint probes checked exact BLOB persistence, immutable ownership, required owner references, bounded content and Todo revision and child rules. Repeat preserved the new test attachment, list and both items. All disposable databases and instances were cleaned.

- The foundation runner recorded 1,056 passing grouped HTTP, SQL and Chrome checks, including 83 attachment HTTP/SQL assertions, 30 Todo HTTP/SQL assertions and seven new Chrome groups. Prior commercial, warehouse, returns and reports groups ran in the same suite.
- Attachments verified byte equality for PNG and a PDF larger than 8 KiB, Unicode filenames, rejection of unsafe names and mismatched content, uncached forced downloads, warehouse and action scope, and same-session revocation. An authorized user's multipart upload without native antiforgery returned HTTP 400 and created no attachment.
- Todo verified owner isolation even across administrator access, stale revisions, simultaneous edit protection, line persistence and cascading deletion. Chrome exercised Vietnamese and English, the native Change Password page and private access denial after sign-out. Both new browser suites used Chrome `158.0.8127.108` and recorded zero console or page errors.
- Independent review checked all eight attachment entry points, file-owner authorization and component access. Review also found and corrected an active-account gap in the Todo list and count. The preliminary Todo browser run identified an unresolved module specifier. The final build uses the generated ESM path verified by Chrome.
- Foundation Practice, acceptance-provenance, pinned source inventory and build/vendor isolation checks passed.

| Receipt | SHA-256 |
|---|---|
| Final application DLL | `90B055E8F20C93153B17786A46A3125C079077A8394CFC5C799C60D74CB592A2` |
| Final publish provenance | `B641ACB2BFD4AF719D7B8663FADE0785C5247E1E3361BC0D97A3190C3997B9C6` |
| Populated/fresh/repeat migration receipt | `A998B8CF838CB61E9337CF6CEB1ECD4566537C589E7A4B60F4DC711DCAF00F39` |
| Foundation HTTP/Chrome acceptance | `946226A8A6944CA6A574C78782CB95B76830C7F6BA5DCE5AC8D9D4E251F1592B` |
| Local raw archive | `A0FD531B0211EFFB15DD6254B1AC2BC717307A1E52C63BBD6476238A9474415B` |

All 105 manifest entries were rehashed from `%LOCALAPPDATA%/MyWHMS/Evidence/05C-local/WHMS-05C-4785f8c-raw-evidence.zip`. Hosted CI completion is outside the Owner-approved closeout basis. Full cross-module parity and production readiness remain due in WHMS-06A and WHMS-06B.
