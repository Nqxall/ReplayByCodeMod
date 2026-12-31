# Run in a fresh PowerShell 7 process. No game or SDK DLLs required.
$ErrorActionPreference='Stop'
$source=Get-Content -LiteralPath (Join-Path $PSScriptRoot '..\ReplayByCodeMod.cs') -Raw -Encoding UTF8
$rules=Get-Content -LiteralPath (Join-Path $PSScriptRoot '..\Rules.cs') -Raw -Encoding UTF8
foreach ($name in 'Profile.cs','ProfileUids.cs','PlayerProfile.cs','ProfileVisit.cs','ReplayHands.cs','SavedPanel.cs','Bookmarks.cs','LocalReplays.cs','RecordMaps.cs','MapSummaries.cs','ReplayOpening.cs') {
    $file = Join-Path (Join-Path $PSScriptRoot '..') $name
    if (Test-Path -LiteralPath $file) {
        $extra = Get-Content -LiteralPath $file -Raw -Encoding UTF8
        $source += [Environment]::NewLine + ($extra -replace '(?m)^using [^;]+;\r?$', '')
    }
}
$mocks=Get-Content -LiteralPath (Join-Path $PSScriptRoot 'OfflineFlow.cs') -Raw -Encoding UTF8
$mocks+=[Environment]::NewLine+(Get-Content -LiteralPath (Join-Path $PSScriptRoot 'HandsFlow.cs') -Raw -Encoding UTF8)
$mocks+=[Environment]::NewLine+(Get-Content -LiteralPath (Join-Path $PSScriptRoot 'MapFlow.cs') -Raw -Encoding UTF8)
Add-Type -TypeDefinition ($source + [Environment]::NewLine + $rules.Replace('using System;', '') + [Environment]::NewLine + $mocks)
$n=[ReplayByCodeMod.Tests.Flow]::Run()
Write-Output "Offline controller checks passed: $n"
