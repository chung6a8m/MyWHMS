# G-VENDOR verification with WHMS-00B 28c2112

**LOCAL_VERIFIED on Windows, 2026-12-07 (Asia/Bangkok).** Acceptance requires independent verification.

| Revision | Commit | Git tree |
|---|---|---|
| WHMS-00A source tested during the review follow-up | `e29eb4876a672104882b623783d447f07c59f96c` | `89c9bca91da6c42fc76b2c9d982a7e4fb4b7d292` |
| WHMS-00B application | `28c2112b970191b77335dcfbed5491b8fcf6da1e` | `07efaff4715899e64f8d3607c5761c648d29cc70` |
| Direct parent of WHMS-00B | `17472db642e6ca6eab281d485f251cd901747de0` | See the Git history |

The build applies the exact WHMS-00B commit delta to the tested WHMS-00A source in a disposable checkout. Both revisions use Serenity subtree `e98dcaa0ec77c2542d7d7d158481a48d75b10260`. The commit that adds this receipt keeps the tested vendor inputs unchanged. To anchor the receipt to PR HEAD, run the comparison and the strict verifier below against the exact PR revision. The G-VENDOR workflow runs source verification at the PR head on Windows and Linux. The build and publish audit comes from the author’s workstation.

## Observed commands and evidence

The workstation used Git 2.55.0.windows.5, Python 3.14.1, .NET SDK 10.0.404, Node.js 24.23.0 and npm 11.21.3. The smoke script checks native exit codes for locked restore, MSBuild evaluation, Sergen restore and generation, npm ci, Release build, the TypeScript checks and publish.

| Command | Exit | Published log |
|---|---:|---|
| `python scripts/vendor/test_vendor.py -v` | 0 | [Regression log](g-vendor-28c2112/vendor-regression.log) |
| `python -u scripts/vendor/vendor.py verify --ref e29eb48`, fresh checkout | 0 | [Clean checkout log](g-vendor-28c2112/vendor-clean-verify.log) |
| Same strict command with both pinned private clones present | 0 | [Private reference check log](g-vendor-28c2112/vendor-present-verify.log) |
| `git bundle verify`, `git fetch`, `git apply --check`, `git apply` | 0 each | Reproduction commands below |
| `./scripts/build/Invoke-BuildSmoke.ps1 -ReportDirectory <RUN>/proof` with all three vendor trees present | 0 | [Build and publish log](g-vendor-28c2112/build-smoke.log) |

Strict verification matched all 4,858 Serenity files against Git paths, modes, blob IDs and SHA-256. Windows checked the fresh checkout with `core.autocrlf=true`. Both source checks left the checkout clean before the application delta was applied. The private checkouts matched their locked pins.

The [artifact manifest](g-vendor-28c2112/receipt.json) records counts and SHA-256 over the published Git blob bytes. Audit records retain every row. Machine-specific filesystem roots were replaced by tokens, and log line endings and trailing whitespace were normalized.

| Audit | Records or files | Vendor paths |
|---|---:|---:|
| [Compile-associated inputs](g-vendor-28c2112/compiler.txt) | 663 | 0 |
| [TypeScript build inputs](g-vendor-28c2112/typescript.txt) | 324 | 0 |
| [Resolved TypeScript compiler inputs](g-vendor-28c2112/typescript-compiler.txt) | 151 | 0 |
| [Publish inputs](g-vendor-28c2112/publish.txt) | 441 | 0 |
| [Release build outputs](g-vendor-28c2112/build-outputs.txt) | 115 | 0 |
| [Publish outputs](g-vendor-28c2112/publish-outputs.txt) | 397 | 0 |

The [evaluated MSBuild items](g-vendor-28c2112/evaluated-inputs.json) include the evaluated project references. Both dependency manifests listed `MyWHMS.Web/1.0.0` as the sole runtime project. Publish produced 13 application ES modules.

## Replay at the PR head

Use a fresh Windows clone of the exact PR head with `core.autocrlf=true`, PowerShell, and the versions above. The Owner’s local `WHMS-00B-28c2112.bundle` contains the exact application commit and uses the public WHMS-00A parent as a prerequisite. Its SHA-256 is in the artifact manifest. The bundle stays with the Owner. The two private checkouts can be acquired under their applicable upstream terms using the [vendor runbook](../../../scripts/vendor/README.md). Use their pinned commits for the all-vendors-present build.

In Git, the following commands should exit 0. Run the first verifier with the private checkouts absent and repeat it after acquiring them. `git status` should return no paths both times. Stop if any command fails or if the bundle, commit or tree differs from the recorded value.

```powershell
$tested = 'e29eb4876a672104882b623783d447f07c59f96c'
$parent = '17472db642e6ca6eab281d485f251cd901747de0'
$app = '28c2112b970191b77335dcfbed5491b8fcf6da1e'
$headCommit = git rev-parse HEAD
git merge-base --is-ancestor $tested $headCommit
git diff --exit-code $tested $headCommit -- .gitattributes .gitignore vendor scripts/vendor .github/workflows/g-vendor.yml
python scripts/vendor/test_vendor.py -v
python -u scripts/vendor/vendor.py verify --ref $headCommit
git status --porcelain=v1 --untracked-files=all
# Acquire and verify both private pins as described in the vendor runbook.
python -u scripts/vendor/vendor.py verify --ref $headCommit
git status --porcelain=v1 --untracked-files=all

# Set these paths to the Owner's bundle and a directory outside the checkout.
$bundle = 'C:/path/to/WHMS-00B-28c2112.bundle'
$run = 'C:/path/to/audit-output'
New-Item -ItemType Directory -Force $run
Get-FileHash -Algorithm SHA256 $bundle
git bundle verify $bundle
git fetch $bundle refs/heads/codex/whms-00b
git rev-parse FETCH_HEAD 'FETCH_HEAD^{tree}' 'FETCH_HEAD^'
git diff --exit-code $parent $app -- .gitattributes .gitignore vendor scripts/vendor
$patch = Join-Path $run 'whms-00b.patch'
git diff --binary "--output=$patch" $parent $app --
git apply --check $patch
git apply $patch
./scripts/build/Invoke-BuildSmoke.ps1 -ReportDirectory (Join-Path $run 'proof')
git diff --exit-code $headCommit -- .gitattributes .gitignore vendor scripts/vendor
foreach ($output in @('src/MyWHMS.Web/bin/Release/net10.0', (Join-Path $run 'proof/published'))) {
    $directory = (Resolve-Path $output).Path
    Get-ChildItem -LiteralPath $directory -File -Recurse -Force |
        ForEach-Object { [IO.Path]::GetRelativePath($directory, $_.FullName).Replace('\', '/') } |
        Sort-Object
}
```

The exact [smoke script](g-vendor-28c2112/Invoke-BuildSmoke.ps1), [TypeScript check](g-vendor-28c2112/Test-TypeScript.ps1) and [MSBuild audit targets](g-vendor-28c2112/VendorIsolation.targets) are available for inspection. The replay uses the copies from the exact application commit. Compare each generated report as a collection of paths after normalizing machine-specific roots.

See the [WHMS-00A acceptance record](../WHMS-00A.md) and [G-VENDOR criteria](../ACCEPTANCE_GATES.md).
