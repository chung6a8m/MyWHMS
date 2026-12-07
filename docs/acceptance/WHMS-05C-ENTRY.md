# WHMS-05C attachments and personal Todo entry

WHMS-05B closed and merged in [PR #22](https://github.com/chung6a8m/MyWHMS/pull/22). The Owner approved private per-account Todo lists. Attachment authorization uses the existing warehouse and business permission rules. [05B closeout](WHMS-05B.md) · [Owner decision](../decisions/OWNER_DECISIONS.md#whms-05c-todo-placement-approved-2026-12-07) · [Increment contract](../roadmap/INCREMENTS.md)

## Source mapping

Reviewed behavior from the local-only Indotalent pin `10d2fb5782cc1a371040a88f02de265c455dd643`. [Source inventory](../porting/INDOTALENT_SOURCE.tsv) · [Feature parity matrix](../porting/FEATURE_PARITY_MATRIX.md)

| Source paths in the local checkout | Observed behavior |
|---|---|
| `Presentation/ASPNET/BackEnd/Controllers/{FileDocument,FileImage}Controller.cs` and `Core/Application/Features/{FileDocumentManager,FileImageManager}/` | The file routes upload and retrieve documents and images using stored file metadata. Retrieving a file by name uses a path guard. |
| `Tests/E2E/Tests/FileDownloadSecurityTests.cs`, `Tests/Unit/FileStorage/StoragePathGuardTests.cs` | Fixtures cover unsafe names, missing files and storage boundary handling. |
| `Core/Domain/Entities/Todo.cs`, `TodoItem.cs`, `Core/Application/Features/{TodoManager,TodoItemManager}/` and `Presentation/ASPNET/FrontEnd/Pages/{Todos,TodoItems}/` | Named lists contain child items with names and descriptions. Separate source handlers create, list, update and delete each kind of record. |
| `Presentation/ASPNET/FrontEnd/Pages/{Accounts,Profiles,Roles}/`, `Program.cs`, `BackEndConfiguration.cs`, `FrontEndConfiguration.cs` | The source provides membership, account profile and role administration plus application hosting and database setup. MyWHMS uses the existing Serene account, authorization, logging and migration paths for these utilities. |

## Design

- Attach document and image files to existing purchase orders, goods receipts, sales orders, deliveries, returns, warehouse transfers, adjustments and stock counts. Derive the relevant warehouses from the source record on the server. A transfer requires both route grants and an adjustment requires all affected warehouses. Users can open the attachment page from saved documents or search their authorized documents from the navigation menu.
- Warehouse View permits list and download within scope. Upload also requires Warehouse Update, and removal requires Warehouse Delete. The upload commits metadata and bytes together in SQL. Content has a 10 MiB limit, a validated file type and a safe display filename. Download uses an opaque ID and a forced attachment response after reauthorizing the owner. The ordinary stock posting commands stay independent of attachment operations.
- Todo uses the native authenticated account ID for every list, retrieve and mutation. A user manages list names, descriptions and ordered items in one document. Updates and deletion compare the saved revision. The list and its items commit together. English and Vietnamese labels use the existing Serenity text resources.

## Planned acceptance cases

| Case | Expected behavior to verify |
|---|---|
| 05C-FILE-01 | Upload a supported document and image, then retrieve exact stored bytes and metadata through authorized requests. Verify attachment disposition, no caching and scope-filtered document lookup. Reject unsafe names, inconsistent file types, empty content and oversized requests. |
| 05C-FILE-SEC-01 | Verify missing View, Update and Delete permissions independently. Reject access to a different warehouse, an inferred ID, a missing grant on either transfer side, and the same session after grant revocation. Re-authorize file listing, download and deletion. Verify an unauthenticated or antiforgery-free upload makes no durable change. |
| 05C-TODO-01 | Create a private list with items, update its contents and check completion, reopen it after edit and delete it at the saved revision. A stale update or deletion fails without modifying the list. Another account, including one with broad warehouse scope, cannot retrieve or mutate the list. |
| 05C-MIG-UI-01 | Verify fresh schema, populated upgrade from the 05B release, repeat and isolated cleanup. Exercise normal attachment and Todo entry points in the browser and run applicable native account, scoped workflow and reporting regressions. |
