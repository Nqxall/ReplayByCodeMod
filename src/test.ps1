param(
    [Parameter(Mandatory=$true)][string]$Game,
    [Parameter(Mandatory=$true)][string]$Toys,
    [string]$ReplayFolder,
    [string]$ModDir = (Join-Path $PSScriptRoot '..\ReplayByCodeMod')
)
# Offline test. Does not start the mod, enter a match, or modify a replay.
$ErrorActionPreference = 'Stop'
foreach ($name in 'UnityEngine.CoreModule','Google.Protobuf.Runtime','UniTask','AstralParty.Runtime') {
    $asm = [Reflection.Assembly]::LoadFrom((Join-Path $Toys "Protocol\$name.dll"))
}
$sdk = [Reflection.Assembly]::LoadFrom((Join-Path $Game 'AstralParty_ModLoader\sdk\CesiumLoader.SDK.dll'))
$mod = [Reflection.Assembly]::LoadFrom((Join-Path $ModDir 'ReplayByCodeMod.dll'))
$manifest = Get-Content -LiteralPath (Join-Path $ModDir 'ReplayByCodeMod.json') -Raw -Encoding UTF8 | ConvertFrom-Json
$script:tests = 0
function Confirm-ReplayTest([bool]$pass, [string]$testName) {
    if (!$pass) { throw "Failed $testName" }
    $script:tests += 1
}
$type=$mod.GetType('ReplayByCodeMod.ReplayController',$true)
Confirm-ReplayTest ($type.BaseType.Name -eq 'ModBase') 'ModBase'
Confirm-ReplayTest ($null -ne $mod.GetType("ReplayByCodeMod.ModEntry",$true).GetMethod('Main',[Reflection.BindingFlags]'Public,Static')) 'ModEntry.Main'
$attr = $mod.GetCustomAttributes($sdk.GetType("CesiumLoader.SDK.Manifests.ModManifestAttribute"),$false)[0]
Confirm-ReplayTest ($attr.Version -eq $manifest.version -and $attr.Name -ceq $manifest.name) 'manifest'
Confirm-ReplayTest ($attr.Author -ceq $manifest.author) 'author'
Confirm-ReplayTest ($attr.Description -ceq $manifest.description) 'description'
Confirm-ReplayTest ([int]$attr.Permissions -eq $manifest.permissions) 'permissions'
Confirm-ReplayTest ([int]$attr.Platforms -eq 3 -and ($manifest.platforms -join ',') -ceq 'windows,android') 'desktop and mobile platform labels'
Confirm-ReplayTest ($attr.SdkVersion -eq $manifest.sdkVersion) 'SDK'
Confirm-ReplayTest ($mod.GetName().Name -ceq $manifest.id) 'id'
$rules = $mod.GetType('ReplayByCodeMod.Rules',$true)
$parse = $rules.GetMethod('Parse',[Reflection.BindingFlags]'NonPublic,Static')
$exact = $rules.GetMethod('SameVersion',[Reflection.BindingFlags]'NonPublic,Static')
$trial = $type.GetMethod('CheckLegacy',[Reflection.BindingFlags]'NonPublic,Static')
$reject = $rules.GetMethod('CheckHeader',[Reflection.BindingFlags]'NonPublic,Static')
foreach ($item in @('', ' ', '0', '0000', '../1', '12 34', '12/34', '12.0', '-7', '+7', '1e4', '对局码:123', '１２３', '123456789012345678901234567890123')) {
    Confirm-ReplayTest ($null -eq $parse.Invoke($null, [object[]]@($item))) 'reject invalid input'
}
foreach ($item in @('1','00123','9999999999999999','12345678901234567890123456789012')) {
    Confirm-ReplayTest ($item -ceq $parse.Invoke($null,[object[]]@("  $item "))) 'preserve decimal strings'
}
Confirm-ReplayTest ($null -eq $reject.Invoke($null, @('123','123','3.3.0-2.0.0','3.3.0','2.0.0'))) 'exact version'
Confirm-ReplayTest ($null -ne $reject.Invoke($null, @('123','124','3.3.0-2.0.0','3.3.0','2.0.0'))) 'different ID'
Confirm-ReplayTest (!$exact.Invoke($null, @('3.3.0-1.0.0','3.3.0','2.0.0'))) 'resource mismatch'
Confirm-ReplayTest (!$exact.Invoke($null, @('3.2.0-2.0.0','3.3.0','2.0.0'))) 'app mismatch'
Confirm-ReplayTest ($null -ne $reject.Invoke($null, @('123','123','','3.3.0','2.0.0'))) 'no version'
Write-Output "DLL, manifest and validation checks passed: $script:tests"
if (!$ReplayFolder) { return }
$settle = $asm.GetType('GameLogic.Replay.ReplayLoader',$true).GetMethod('TryParseReplaySettlementOnly',[Reflection.BindingFlags]'Public,Static')
$readAll = $asm.GetType('GameLogic.Replay.ReplayLoader',$true).GetMethod('LoadServerPackStream',[Reflection.BindingFlags]'Public,Static')
$sampleCount = 0
foreach ($folder in Get-ChildItem -LiteralPath $ReplayFolder -Directory) {
    if ($folder.Name -notmatch '^[0-9]{1,32}$') { continue }
    $path = Join-Path $folder.FullName $folder.Name
    if (!(Test-Path -LiteralPath $path -PathType Leaf)) { continue }
    $hash=(Get-FileHash -Algorithm SHA256 -LiteralPath $path).Hash
    $readRaw = $asm.GetType('GameLogic.Replay.ReplayLoader',$true).GetMethod('LoadFromLocalFile',[Reflection.BindingFlags]'Public,Static')
    $bytes=$readRaw.Invoke($null,@([string]$path))
    $result=$settle.Invoke($null,(,[object]$bytes))
    $end=$result.Item1
    Confirm-ReplayTest ($null -ne $end -and $null -ne $result.Item2) 'settlement and snapshot'
    $code=$parse.Invoke($null,@($folder.Name))
    Confirm-ReplayTest ($end.ReplayId -ceq $code) 'sample ID'
    $app,$res=$end.Version.Split('-')
    Confirm-ReplayTest ($null -eq $reject.Invoke($null,@($code,$end.ReplayId,$end.Version,$app,$res))) 'sample same version'
    Confirm-ReplayTest (!$exact.Invoke($null,@($end.Version,$app,'other'))) 'sample other version'
    Confirm-ReplayTest ($exact.Invoke($null,@($end.Version,$app,$res))) 'exact version comparison'
    $checkArgs=[object[]]@($bytes,$code,$end.Version,$null)
    $errorText=$trial.Invoke($null, $checkArgs)
    Confirm-ReplayTest ($null -eq $errorText -and $checkArgs[3]) "native trial preflight $errorText"
    Write-Output "Cross-version preflight OK - $($checkArgs[3])"
    $checkArgs[1]='0'
    Confirm-ReplayTest ($null -ne $trial.Invoke($null,$checkArgs)) 'mismatch blocked by full parser'
    $parsed = $readAll.Invoke($null,(,[object]$bytes))
    Confirm-ReplayTest ($parsed.Success) "native full load $($parsed.ErrorCode)"
    Confirm-ReplayTest ($parsed.GameFinish.ReplayId -ceq $code) 'full load ID'
    Confirm-ReplayTest ($parsed.Package.TurnNodes.Count -gt 0) 'playable turn nodes'
    Write-Output "Parsed $($parsed.Package.Frames.Count) frames and $($parsed.Package.TurnNodes.Count) turn nodes"
    Confirm-ReplayTest ((Get-FileHash -Algorithm SHA256 -LiteralPath $path).Hash -ceq $hash) 'source file unchanged'
    $sampleCount++
    Write-Output "Sample $sampleCount version $($end.Version) - OK"
}
Write-Output "Checked $sampleCount local replays. Total checks passed: $script:tests"
