param(
    [Parameter(Mandatory)][string]$ProjectPath,
    [string[]]$ProfileProperties
)

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $false
$project = (Resolve-Path -LiteralPath $ProjectPath).Path
$missingTool = 'mywhms-intentionally-missing-sergen'

$output = dotnet msbuild $project -nologo -p:Configuration=Release @ProfileProperties -t:TransformServerTypings "-p:DotNetSergen=dotnet $missingTool" 2>&1
$exitCode = $LASTEXITCODE
if ($exitCode -eq 0 -or ($output | Out-String) -notmatch "MSB3073:.*$missingTool servertypings") {
    $output
    throw 'Release server-type generation must fail MSBuild when its generator fails.'
}
"Release generator failure rejected by MSBuild (exit $exitCode)."
