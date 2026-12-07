---
name: serenity-module
description: Use when scaffolding a native Serenity module from a reviewed database table with Sergen.
---

# Workflow

1. Read `AGENTS.md`, the increment, domain, and permission contracts. Apply the reviewed migration to an isolated development database. Point Sergen at that database in local project configuration.
2. Restore the project's local tool and run from the web project. With Sergen 10.12.1, use `dotnet sergen g -prop:Configuration=Release --no-interactive --overwrite:no --connection-key Default --table dbo.<Table> --module <Module> --identifier <Entity> --permission <Permission> --what RSU` after replacing the placeholders.
3. Review Row, Form, Columns, Endpoint, handlers, Page, Grid, Dialog, and navigation. Use the generated `.tsx` entry points. Check authorization on server request paths and apply the approved warehouse scope where required. Keep ledger and balance writes within the approved posting service.
4. For a new module, build with `-p:SkipTSBuild=true` to generate ServerTypes before the first bundle. Then run the full Release build, the native TypeScript check, and the applicable real-SQL regressions. Review generated diffs before committing.

Status **VERIFIED** for table scaffolding, static authorization checks, and build in [WHMS-00C](../../../docs/acceptance/WHMS-00C.md). Warehouse authorization and business behavior have their own increment gates.
