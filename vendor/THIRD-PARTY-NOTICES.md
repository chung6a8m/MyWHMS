# Third-party notices and redistribution review

The MyWHMS MIT license applies to original MyWHMS work. The Serenity snapshot retains its upstream terms. See [baseline lock](baselines.lock.json) for the exact source revisions.

## Serenity and Serene

Serenity is attributed to Volkan Ceylan and the Serenity project authors. The pinned Serenity and Serene MIT licenses permit redistribution of the selected source with attribution. The snapshot preserves both texts and the root third-party notices, plus both license and notice files for Domwise and DTS Bundler, SleekGrid's MIT license, the VSIX MIT license, and the TypeScript Apache-2.0 text. The MIT terms for Bootstrap and React are in the root notices. The Cecil assembly resolver source preserves its inline MIT text and Siegfried Pammer attribution. [Serenity MIT license](https://github.com/serenity-is/Serenity/blob/73606a9739c2dd93298fcb658233842421c6c0a4/LICENSE.md) · [Root notices](https://github.com/serenity-is/Serenity/blob/73606a9739c2dd93298fcb658233842421c6c0a4/NOTICE.md) · [Serene MIT license](https://github.com/serenity-is/Serenity/blob/73606a9739c2dd93298fcb658233842421c6c0a4/serene/LICENSE.md)

The manifest records the selection from the original tree. Included files are unchanged upstream blobs. The selection omits binary and packaged web assets, generated outputs, Northwind seed data, reviewed credential candidates, local settings, nested Git attributes, and third-party derivations lacking matching notices in the selection. That last group includes .NET Foundation NodeScriptRunner files and selected adaptations from other projects. Upstream dependencies remain textual references in the selected source. [Serenity manifest](manifests/serenity.json)

## Indotalent WHMS — local-only, public redistribution blocked

The root project license and README declare CC BY 4.0 and specify upstream credit. The pinned application license also names CC BY 4.0, conditions distribution on the Indotalent brand and requires permission for third-party uploads. The later root declaration does not expressly supersede that file or explain its scope across the application. The workstation review found no upstream clarification for public republication of a selected snapshot. [Project license](https://github.com/go2ismail/Asp.Net-Core-Inventory-Order-Management-System/blob/10d2fb5782cc1a371040a88f02de265c455dd643/LICENSE.txt) · [README](https://github.com/go2ismail/Asp.Net-Core-Inventory-Order-Management-System/blob/10d2fb5782cc1a371040a88f02de265c455dd643/README.md#license) · [Application license](https://github.com/go2ismail/Asp.Net-Core-Inventory-Order-Management-System/blob/10d2fb5782cc1a371040a88f02de265c455dd643/Presentation/ASPNET/LICENSE.txt)

Any cleared selection must credit Indotalent, go2ismail and upstream contributors, link the license and pin, identify exclusions, and preserve applicable license texts and credit links. Syncfusion distributions remain excluded. The upstream tree also contains AdminLTE and other packaged web assets with separate terms, and credential-bearing or demo setup paths requiring review before inclusion.

The Owner confirmed private pinned reference as the WHMS-00A deliverable on 2026-12-07. The checkout is Git-ignored and outside build inputs and release packages. A future public snapshot would require a separate scope decision and rights review. See the [local-only acquisition instructions](../scripts/vendor/README.md#serenity-docs-local-only-reference).

## Serenity Docs — local-only (Q-01)

Public redistribution remains blocked. On 2026-12-07 the Owner approved a private local checkout of the pinned source, subject to upstream terms. The [pinned Docs tree](https://github.com/serenity-is/docs/tree/d142056c46af6bc87094173892d2b09ed0f9cd88) contains no conventional license or notice, and GitHub reports no repository license. The [Serenity EULA](https://serenity.is/EULA) supplies no redistribution grant for this snapshot. See the [local-only acquisition instructions](../scripts/vendor/README.md#serenity-docs-local-only-reference).
