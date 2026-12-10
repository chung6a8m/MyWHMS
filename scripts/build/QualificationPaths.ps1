# Resolve orchestration storage only. No directory creation, cache mutation or build-input changes.
function Get-QualificationPaths([string]$CacheRoot, [string]$ScratchRoot) {
    $needCache = [string]::IsNullOrWhiteSpace($CacheRoot)
    $needScratch = [string]::IsNullOrWhiteSpace($ScratchRoot)
    if ($needCache -or $needScratch) {
        $projectRoot = $env:WHMS_QUALIFICATION_ROOT
        if ($projectRoot -and ![IO.Path]::IsPathFullyQualified($projectRoot)) {
            throw 'WHMS_QUALIFICATION_ROOT must be an absolute path when a default is needed.'
        }
        if ($needCache) {
            if ($projectRoot) { $CacheRoot = Join-Path $projectRoot 'cache' }
            else {
                $local = [Environment]::GetFolderPath([Environment+SpecialFolder]::LocalApplicationData)
                if ([string]::IsNullOrWhiteSpace($local)) { throw 'LocalApplicationData is unavailable; supply CacheRoot or an absolute WHMS_QUALIFICATION_ROOT.' }
                $CacheRoot = Join-Path $local 'MyWHMS/QualificationCache'
            }
        }
        if ($needScratch) {
            $ScratchRoot = if ($projectRoot) { Join-Path $projectRoot 'scratch' }
                else { Join-Path ([IO.Path]::GetTempPath()) 'wq' }
        }
    }
    @{ cacheRoot = [IO.Path]::GetFullPath($CacheRoot); scratchRoot = [IO.Path]::GetFullPath($ScratchRoot) }
}
