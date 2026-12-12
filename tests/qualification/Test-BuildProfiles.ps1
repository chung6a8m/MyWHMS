param(
    [Parameter(Mandatory)][ValidateSet('Profile', 'Pipeline', 'Cache', 'Plan', 'Trial')][string]$Area,
    [Parameter(Mandatory)][string]$ReportDirectory
)

$ErrorActionPreference = 'Stop'
if (Test-Path -LiteralPath $ReportDirectory) { throw 'Choose a fresh report directory.' }
$null = New-Item -ItemType Directory -Path $ReportDirectory
$repository = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$scripts = Join-Path $repository 'scripts/build'
$results = [Collections.Generic.List[string]]::new()

function Assert-Check([bool]$Condition, [string]$Name) {
    if (!$Condition) { throw "Assertion failed: $Name" }
    $results.Add($Name)
}

function Assert-Rejected([scriptblock]$Action, [string]$Pattern, [string]$Name) {
    try { $null = & $Action }
    catch {
        Assert-Check ($_.Exception.Message -match $Pattern) "$Name ($($_.Exception.Message))"
        return
    }
    throw "Expected rejection: $Name"
}

$status = 'FAIL'
try {
    . (Join-Path $scripts 'BuildProfiles.ps1')
    switch ($Area) {
        Profile {
            $default = Get-WhmsBuildProfile
            $explicit = Get-WhmsBuildProfile Default
            Assert-Check (($default | ConvertTo-Json -Compress) -ceq ($explicit | ConvertTo-Json -Compress)) 'Omission selects Default'
            Assert-Check (!$default.targetRuntimeIdentifier -and $default.lockFilePath -ceq 'src/MyWHMS.Web/packages.lock.json') 'Default keeps the original lock and no target RID'
            $laptop = Get-WhmsBuildProfile LaptopWinX64
            Assert-Check ($laptop.configuration -ceq 'Release' -and $laptop.targetFramework -ceq 'net10.0' -and
                $laptop.targetRuntimeIdentifier -ceq 'win-x64' -and $laptop.selfContained -ceq $false -and
                $laptop.lockFilePath -ceq 'src/MyWHMS.Web/packages.laptop-win-x64.lock.json') 'Laptop resolves exact Release target and separate lock'
            Assert-Rejected { Get-WhmsBuildProfile laptopwinx64 } 'Unknown build profile' 'Case-mistyped profile'
            Assert-Rejected { Get-WhmsBuildProfile win-x64 } 'Unknown build profile' 'Unknown profile'
            $base = 'acaed2dd4bbeb8b6230efeb66b47de4aafb3470b'
            $lock = Get-WhmsProfileLockIdentity $repository $base $default
            Assert-Check ($lock.sourceSha -ceq $base -and $lock.sha256 -cmatch '^[0-9a-f]{64}$') 'Historical Default uses its committed lock'
            Assert-Rejected { Get-WhmsProfileLockIdentity $repository $base $laptop } 'no committed.*lock' 'Historical Laptop fails without borrowing a lock'
        }
        Pipeline {
            $laptop = Get-WhmsBuildProfile LaptopWinX64
            $default = Get-WhmsBuildProfile
            $argsForLaptop = @(Get-WhmsBuildProfileProperties $laptop $repository)
            Assert-Check ('-p:RuntimeIdentifier=win-x64' -cin $argsForLaptop -and
                '-p:SelfContained=false' -cin $argsForLaptop -and
                $argsForLaptop -cmatch '^-p:MSBuildProjectExtensionsPath=.*[\\/]whms-laptop-win-x64/$') 'Laptop explicitly isolates restore state and sets RID'
            Assert-Check (@(Get-WhmsBuildProfileProperties $default $repository).Count -eq 0) 'Default CLI needs no new arguments'
            $app = Join-Path $repository 'src/MyWHMS.Web'
            $output = Resolve-WhmsMSBuildPath 'bin\Release/net10.0/' $app
            $expected = Join-Path $app 'bin/Release/net10.0'
            Assert-Check ([IO.Path]::GetRelativePath($expected, $output) -ceq '.') 'Mixed MSBuild separators resolve to the same output on Windows and Unix'
            $defaultAssets = Join-Path $app 'obj/project.assets.json'
            $laptopAssets = Join-Path $app 'obj/whms-laptop-win-x64/project.assets.json'
            $lock = Join-Path $repository $laptop.lockFilePath
            Assert-Rejected { Read-WhmsProfileAssets $defaultAssets $lock 'net10.0/win-x64' } 'locked restore|target graph' 'RID-less restore cannot satisfy laptop'
            Assert-Rejected { Read-WhmsProfileAssets $laptopAssets (Join-Path $repository $default.lockFilePath) 'net10.0/win-x64' } 'lock' 'Laptop restore cannot use the Default lock'
            Assert-Check ((Read-WhmsProfileAssets $laptopAssets $lock 'net10.0/win-x64').targets.Contains('net10.0/win-x64')) 'Actual isolated RID assets agree with selected lock'
            $foreign = Join-Path $ReportDirectory 'project.assets.json'
            Copy-Item -LiteralPath $laptopAssets -Destination $foreign
            Assert-Rejected { Read-WhmsProfileAssets $foreign $lock 'net10.0/win-x64' } 'recorded restore directory' 'Actual graph copied to a foreign assets path fails'
            Assert-Rejected { Read-WhmsProfileAssets $laptopAssets $lock 'net10.0/win-x64' (Join-Path $ReportDirectory 'wrong.csproj') } 'expected project' 'Graph cannot supply an unrelated project'
        }
        Cache {
            . (Join-Path $scripts 'QualificationBuildIdentity.ps1')
            . (Join-Path $PSScriptRoot 'QualificationPublishFixture.ps1')
            $request = @{ Repository = $repository; SourceRef = 'HEAD'; ToolchainSourceRef = 'HEAD'; Configuration = 'Release' }
            $default = Get-QualificationBuildIdentity $request
            $request.BuildProfile = 'Default'
            Assert-Check ((Get-QualificationBuildIdentity $request).key -ceq $default.key) 'Explicit Default shares its omitted cache identity'
            $request.BuildProfile = 'LaptopWinX64'
            $laptop = Get-QualificationBuildIdentity $request
            Assert-Check ($laptop.key -cne $default.key -and $laptop.inputs.profileLock.sha256 -cne $default.inputs.profileLock.sha256) 'Profiles and source locks have different keys'
            Assert-Check ($laptop.inputs.buildDrivers['BuildProfiles.ps1'] -cmatch '^[0-9a-f]{64}$') 'Active resolver is fingerprinted'
            $drivers = Join-Path $ReportDirectory 'driver-fixture'
            $null = New-Item -ItemType Directory -Path $drivers
            foreach ($file in $laptop.inputs.buildDrivers.Keys) { Copy-Item -LiteralPath (Join-Path $scripts $file) -Destination $drivers }
            $script:QualificationBuildDirectory = $drivers
            try {
                Assert-Check ((Get-QualificationBuildIdentity $request).key -ceq $laptop.key) 'Driver location alone does not change the cache key'
                Add-Content -LiteralPath (Join-Path $drivers 'BuildProfiles.ps1') -Value '# fingerprint regression'
                Assert-Check ((Get-QualificationBuildIdentity $request).key -cne $laptop.key) 'Changed active profile resolver invalidates the same source'
            } finally { $script:QualificationBuildDirectory = $scripts }
            $publish = Join-Path $ReportDirectory 'published'
            $null = New-Item -ItemType Directory -Path $publish
            $runtime = @{ tfm = 'net10.0'; rollForward = 'Disable'; frameworks = @(
                @{ name = 'Microsoft.NETCore.App'; version = $laptop.inputs.pins.runtime }
                @{ name = 'Microsoft.AspNetCore.App'; version = $laptop.inputs.pins.runtime }
            ) }
            @{ runtimeOptions = $runtime } | ConvertTo-Json -Depth 8 |
                Set-Content -LiteralPath (Join-Path $publish 'MyWHMS.Web.runtimeconfig.json')
            Add-QualificationFixtureBuildObservation $laptop $publish
            $ridless = @{ runtimeTarget = @{ name = '.NETCoreApp,Version=v10.0' }; targets = @{
                '.NETCoreApp,Version=v10.0' = @{ 'MyWHMS.Web/1.0.0' = @{} }
            } }
            $ridless | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath (Join-Path $publish 'MyWHMS.Web.deps.json')
            $manifest = Join-Path $ReportDirectory 'publish-provenance.json'
            Assert-Rejected { Write-PublishProvenance $manifest $laptop.inputs.sourceSha $publish $laptop } 'observed.*target' 'Laptop-labelled RID-less output is rejected'
            Add-QualificationFixtureBuildObservation $laptop $publish
            Write-PublishProvenance $manifest $laptop.inputs.sourceSha $publish $laptop
            $null = Read-QualifiedPublish $publish $laptop.inputs.sourceSha $laptop
            Assert-Rejected { Read-QualifiedPublish $publish $laptop.inputs.sourceSha $default } 'effective inputs' 'Foreign profile is rejected'
        }
        Plan {
            . (Join-Path $scripts 'RequalificationPlan.ps1')
            $path = Join-Path $ReportDirectory 'plan.json'
            $plan = @{ schemaVersion = 2; artifacts = @(@{ id = 'candidate'; buildProfile = 'LaptopWinX64' }) }
            $plan | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath $path
            Assert-Check ((Read-RequalificationPlan $path).schemaVersion -eq 2) 'Profile-bearing plan uses schema v2'
            $plan.schemaVersion = 1
            $plan | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath $path
            Assert-Rejected { Read-RequalificationPlan $path } 'v1.*buildProfile' 'Legacy plan cannot smuggle a profile'
            $plan.artifacts = @([ordered]@{ id = 'candidate'; BuildProfile = 'LaptopWinX64' })
            $plan | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath $path
            Assert-Rejected { Read-RequalificationPlan $path } 'v1.*buildProfile' 'Legacy plan rejects differently cased profile fields'
            $plan.schemaVersion = 2
            $plan.artifacts = @(@{ id = 'candidate'; buildProfile = 'LaptopWinX64'; selfContained = $true })
            $plan | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath $path
            Assert-Rejected { Read-RequalificationPlan $path } 'Unsupported v2 artifact field' 'v2 rejects ignored override fields'
            $plan.artifacts = @(@{ id = 'candidate' })
            $plan | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath $path
            Assert-Rejected { Read-RequalificationPlan $path } 'v2.*buildProfile' 'Profile is mandatory in v2'
            $plan.artifacts[0].buildProfile = 'laptopwinx64'
            $plan | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath $path
            Assert-Rejected { Read-RequalificationPlan $path } 'Unknown build profile' 'Plan rejects misspelled profile'
            $expected = @{ candidate = 'LaptopWinX64' }
            Assert-Rejected { Assert-RequalificationExecutionProfiles @{ artifacts = @{ candidate = 'sha' } } 2 $expected } 'profile' 'v2 receipt missing profile'
            Assert-Rejected { Assert-RequalificationExecutionProfiles @{ artifactBuildProfiles = @{ candidate = 'Default' } } 2 $expected } 'profile' 'v2 receipt using foreign profile'
            Assert-Rejected { Assert-RequalificationExecutionProfiles @{ artifactBuildProfiles = $expected } 1 $null } 'profile' 'v1 receipt cannot claim target profile'
            Assert-RequalificationExecutionProfiles @{ artifactBuildProfiles = $expected } 2 $expected
            $legacyReader = Join-Path $ReportDirectory 'legacy-plan-reader.ps1'
            git -C $repository show 'acaed2dd4bbeb8b6230efeb66b47de4aafb3470b:scripts/build/RequalificationPlan.ps1' |
                Set-Content -LiteralPath $legacyReader
            $plan.artifacts[0].buildProfile = 'LaptopWinX64'
            $plan | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath $path
            Assert-Rejected { . $legacyReader; Read-RequalificationPlan $path } 'Unsupported requalification plan schema' 'Original reader rejects v2'
        }
        Trial {
            . (Join-Path $repository 'scripts/dev/DevRuntime.ps1')
            Assert-Check ((Get-DevReleaseBuildProfile @{}).name -ceq 'Default') 'Legacy trial keeps Default semantics'
            Assert-Check ((Get-DevReleaseBuildProfile @{ BuildContext = @{ inputs = @{} } }).name -ceq 'Default') 'Earlier effective build context retains Default'
            $release = @{ BuildContext = @{ inputs = @{ buildProfile = (Get-WhmsBuildProfile LaptopWinX64) } } }
            Assert-Check ((Get-DevReleaseBuildProfile $release).name -ceq 'LaptopWinX64') 'New trial launch uses its recorded profile'
            $release.BuildContext.inputs.buildProfile.name = 'Foreign'
            Assert-Rejected { Get-DevReleaseBuildProfile $release } 'Unknown build profile' 'Unrecognized release profile fails'
        }
        default { throw "Test area '$Area' is pending implementation." }
    }
    $status = 'PASS'
} finally {
    [ordered]@{ area = $Area; status = $status; assertions = $results.ToArray() } |
        ConvertTo-Json -Depth 5 | Set-Content -LiteralPath (Join-Path $ReportDirectory 'build-profile-checks.json')
}
