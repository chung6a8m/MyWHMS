param([Parameter(Mandatory)][string]$ReportDirectory)

$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$report = [IO.Path]::GetFullPath($ReportDirectory)
[void][IO.Directory]::CreateDirectory($report)
$app = Join-Path $root 'src/MyWHMS.Web'
$project = Join-Path $app 'MyWHMS.Web.csproj'
$solution = Join-Path $root 'MyWHMS.slnx'
$publish = Join-Path $report 'published'
$targets = Join-Path $PSScriptRoot 'VendorIsolation.targets'
$properties = @("-p:CustomAfterMicrosoftCommonTargets=$targets", "-p:MyWhmsVendorAuditPath=$report")
$vendorPattern = '(?i)(^|[\\/])vendor([\\/]|$)'

function Assert-NativeSuccess([int]$Code, [string]$Step) {
    if ($Code -ne 0) { throw "$Step failed with exit $Code" }
}

Push-Location $root
try {
    $package = Get-Content -Raw -LiteralPath (Join-Path $app 'package.json') | ConvertFrom-Json
    $expectedNode = (Get-Content -Raw -LiteralPath '.node-version').Trim()
    if ((node --version) -ne "v$expectedNode" -or (npm --version) -ne $package.engines.npm) {
        throw "Use Node $expectedNode and npm $($package.engines.npm)"
    }

    dotnet restore $solution --locked-mode
    Assert-NativeSuccess $LASTEXITCODE 'NuGet restore'
    $items = dotnet msbuild $project -nologo -p:Configuration=Release '-getItem:Compile,Content,None,EmbeddedResource,AdditionalFiles,ProjectReference'
    Assert-NativeSuccess $LASTEXITCODE 'MSBuild evaluation'
    $items | Set-Content -Encoding utf8 (Join-Path $report 'evaluated-inputs.json')
    $evaluated = $items | Out-String | ConvertFrom-Json
    foreach ($group in $evaluated.Items.PSObject.Properties) {
        $vendorItems = $group.Value | Where-Object { "$($_.FullPath) $($_.DefiningProjectFullPath)" -match $vendorPattern }
        if ($vendorItems) { throw "Vendor path in evaluated $($group.Name) items" }
    }

    Push-Location $app
    try {
        dotnet tool restore
        Assert-NativeSuccess $LASTEXITCODE 'Sergen restore'
        dotnet msbuild $project -nologo -t:RestoreNodeTypes -p:RestoreLockedMode=true
        Assert-NativeSuccess $LASTEXITCODE 'RestoreNodeTypes'
        npm ci --registry=https://registry.npmjs.org/
        Assert-NativeSuccess $LASTEXITCODE 'npm ci'
        dotnet sergen mvct -p $project -prop:Configuration=Release
        Assert-NativeSuccess $LASTEXITCODE 'Sergen MVC/client types'
    } finally { Pop-Location }

    dotnet build $solution -c Release --no-restore --tl:off @properties
    Assert-NativeSuccess $LASTEXITCODE 'Release build'

    Push-Location $app
    try {
        dotnet sergen servertypings -p $project -prop:Configuration=Release
        Assert-NativeSuccess $LASTEXITCODE 'Sergen server types'
        & (Join-Path $PSScriptRoot 'Test-TypeScript.ps1') -ProjectPath $project -ListFiles |
            Set-Content -Encoding utf8 (Join-Path $report 'typescript-compiler.txt')
        npm run build
        Assert-NativeSuccess $LASTEXITCODE 'TypeScript bundling'
    } finally { Pop-Location }

    dotnet publish $project -c Release --no-build --no-restore --tl:off -o $publish @properties
    Assert-NativeSuccess $LASTEXITCODE 'Release publish'

    foreach ($name in 'compiler.txt','typescript.txt','typescript-compiler.txt','publish.txt') {
        $paths = @(Get-Content -LiteralPath (Join-Path $report $name))
        if ($paths.Count -eq 0 -or ($paths -match $vendorPattern)) { throw "Empty or vendor-containing audit report: $name" }
        "$name - $($paths.Count) records, 0 vendor paths"
    }

    foreach ($directory in @((Join-Path $app 'bin/Release/net10.0'), $publish)) {
        $output = @(Get-ChildItem -LiteralPath $directory -File -Recurse -Force |
            ForEach-Object { [IO.Path]::GetRelativePath($directory, $_.FullName) })
        if ($output.Count -eq 0 -or ($output -match "$vendorPattern|(?i)indotalent|syncfusion|serenity-docs")) {
            throw "Empty or vendor-containing output: $directory"
        }
        if ($output -match '(?i)(^|[\\/])appsettings[^\\/]*\.machine\.json$') {
            throw "Machine-local configuration found in output: $directory"
        }
        $deps = Get-Content -Raw -LiteralPath (Join-Path $directory 'MyWHMS.Web.deps.json') | ConvertFrom-Json
        $projects = @($deps.libraries.PSObject.Properties | Where-Object { $_.Value.type -eq 'project' } |
            ForEach-Object Name)
        if ($projects.Count -ne 1 -or $projects[0] -notlike 'MyWHMS.Web/*') {
            throw "Unexpected project dependencies in $directory"
        }
        "$directory - $($output.Count) files, runtime project $($projects[0])"
    }

    $modules = @(Get-ChildItem -LiteralPath (Join-Path $publish 'wwwroot/esm') -File -Recurse -Filter '*.js')
    if ($modules.Count -eq 0) { throw 'Publish is missing application ES modules' }
    "Published ES modules: $($modules.Count)"
} finally { Pop-Location }
