# WHMS-00A import runbook (initial snapshots only)

Prerequisites: Git and Python 3.10+; network-enabled developer workstation, temporary clones outside MyWHMS; no execution of upstream build scripts or hooks. Keep the PR draft until full evidence.

1. Resolve each upstream default branch HEAD with git ls-remote. Compare to candidate lock; if changed update commit, tree and complete inventory counts together after review; do not mix revisions. Fetch the pinned commit in a disposable local clone (git clone --no-checkout URL TEMP; use --depth 1 only when the pin equals the fetched branch tip). Verify git rev-parse PIN^{tree}; use raw Git objects rather than working tree.
2. Run from MyWHMS root: python scripts/vendor/vendor.py inventory serenity --repo TEMP --review TEMP/review.json (repeat for each source).
3. Review every entry. You can evaluate groups together and must record a reason per entry. Review root and nested licenses, notices, secret or demo credentials, LFS pointers, binaries, generated distributions, third-party assets and size. Exclude Syncfusion distributions, unsafe paths, nested .gitattributes, runtime artifacts and unlicensed assets. Retain applicable notices. Record the reviewer, source URL, branch, UTC retrieval date and concrete rights evidence. Update `license_status` to `CLEARED` only after resolving the applicable terms. If rights are unresolved or conflicting, record `BLOCKED` and keep the raw source outside MyWHMS. An owner-approved policy change is needed for a link or local-only alternative.
4. Import: python scripts/vendor/vendor.py import serenity --repo TEMP --review TEMP/review.json. Repeat for cleared sources only. Tool reads exact blobs, checks full Git tree, raw length and SHA, SHA-256, and records per-path decisions. Initial import refuses overwrite. It does not implement refresh replacement; future dedicated refresh increment must review/replace atomically. No scripts inside snapshot are executed.
5. Stage files explicitly (`git add -f vendor/serenity vendor/manifests/serenity.json vendor/baselines.lock.json`, analogous for other sources). Inspect staged paths for secret or asset leaks and nested Git metadata. On Windows use `git update-index --chmod=+x` where an included entry has mode `100755`. Run `python scripts/vendor/vendor.py verify --ref HEAD` in a clean clone of the candidate commit. The selected ref supplies the lock, manifest, root ignore and attributes policies, and committed snapshot paths, blobs and modes. The verifier also checks that the checkout agrees with that metadata (allowing metadata line-ending conversion by Git) and that snapshot bytes match exactly. Verification without `--ref` covers the working tree only.
6. Run `python scripts/vendor/test_vendor.py -v`. Strict verify checks all required public snapshots and the isolation rules for local-only references. While a required source is blocked, use `verify --ref HEAD --allow-incomplete` to verify available snapshots and expect the strict invocation to exit 1. Record commands, exit codes, SHA, counts, sizes, legal evidence, clean checkout and actual build exclusion. Runtime build exclusion remains NOT_VERIFIED until WHMS-00B has an application to build.
7. Update parity source pin, acceptance and roadmap with real evidence. Never merge or mark closed automatically.

On Windows use PowerShell and a temporary folder outside MyWHMS. Check checkout bytes with `core.autocrlf=true` to exercise the vendor attributes. If a path or case collision cannot be represented safely, stop and document it. The importer reads one Git blob at a time.

## Serenity Docs local-only reference

The Owner approved this Q-01 exception on 2026-12-07. Use it for private development reference where the applicable terms permit local access. Keep the clone private and Git-ignored. Do not use the snapshot importer or force-add the checkout to MyWHMS. Do not copy its files into MyWHMS commits, distributions or application builds, or execute its code.

The Owner confirmed Indotalent WHMS as local-only on 2026-12-07. For Indotalent, set `$sourceId` below to `indotalent-whms`. The checkout stays outside public commits and builds, including any bundled Syncfusion files. Strict verification treats both local-only checkouts as optional and checks that neither is tracked. Public redistribution clearance is outside the approved local-only scope.

If the destination does not already exist, take the URL and exact commit from `vendor/baselines.lock.json`. From the MyWHMS root in PowerShell, check the ignore rule first and stop if any command fails.

```powershell
$sourceId = 'serenity-docs'
$source = (Get-Content vendor/baselines.lock.json -Raw | ConvertFrom-Json).sources |
    Where-Object id -eq $sourceId
$target = "vendor/$sourceId"
if ($source.reference_mode -ne 'LOCAL_ONLY' -or (Test-Path -LiteralPath $target)) {
    throw 'Expected an approved local-only source and a new destination'
}
git check-ignore -- "$target/"
if ($LASTEXITCODE -ne 0) { throw "Missing Git ignore rule for $target" }
git clone --no-checkout --depth 1 --template= -c core.autocrlf=false -c core.longpaths=true $source.url $target
if ($LASTEXITCODE -ne 0) { throw 'Clone failed' }
git -C $target fetch --depth 1 origin $source.commit
if ($LASTEXITCODE -ne 0) { throw 'Pinned commit unavailable' }
$env:GIT_LFS_SKIP_SMUDGE = '1'
git -C $target checkout --detach $source.commit
if ($LASTEXITCODE -ne 0) { throw 'Pinned checkout failed' }
git -C $target rev-parse HEAD 'HEAD^{tree}'
git ls-files -- $target
```

Check that both hashes match the lock and that the final command prints no paths. If the pinned commit is unavailable, stop and report it. A fresh public checkout may omit the local clone. `python scripts/vendor/vendor.py verify --ref HEAD --allow-incomplete` checks that this reference stays out of Git and verifies its pin and cleanliness when present.
