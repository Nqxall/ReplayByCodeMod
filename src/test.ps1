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
Confirm-ReplayTest ($mod.GetName().Version.ToString() -ceq "$($manifest.version).0") 'assembly version'
$tfm = $mod.GetCustomAttributes([Runtime.Versioning.TargetFrameworkAttribute], $false)
Confirm-ReplayTest ($tfm.Count -eq 1 -and $tfm[0].FrameworkName -ceq '.NETStandard,Version=v2.0') 'target framework'
$references = $mod.GetReferencedAssemblies()
$contract = $references | Where-Object Name -ceq 'netstandard'
Confirm-ReplayTest ($contract.Version -eq [version]'2.0.0.0') 'reference assembly contract'
Confirm-ReplayTest (!($references | Where-Object Name -Match '^(mscorlib|System(\..*)?)$')) 'no desktop BCL references'
Confirm-ReplayTest ($manifest.permissions -eq 961 -and !$manifest.PSObject.Properties['enabled']) 'limited permissions and standard sidecar'
Confirm-ReplayTest ($type.GetMethod('OnSceneLoaded').DeclaringType -eq $type -and $type.GetMethod('OnSceneUnloaded').DeclaringType -eq $type) 'scene callbacks'
Confirm-ReplayTest ($type.GetMethod('OnConfigChanged').DeclaringType -eq $type) 'live config callback'
$settings = Get-Content -LiteralPath (Join-Path $ModDir 'config.json') -Raw -Encoding UTF8 | ConvertFrom-Json
Confirm-ReplayTest ($settings.Enabled -eq $true -and $settings.OpenPanelKey -ceq 'R' -and $settings.PageSize -eq 4) 'default settings'
Confirm-ReplayTest ($settings.ShowReplayHands -eq $true -and $settings.ReplayHandRows -eq 2) 'visible double row replay hands by default'
Confirm-ReplayTest ($settings.ShowRecordUid -eq $true) 'match UID display enabled by default'
Confirm-ReplayTest ($settings.ShowRecordMap -eq $true) 'map summary enabled by default'
Confirm-ReplayTest ($settings.OnlineRecordMap -eq $true) 'official replay opening fallback enabled by default'
$mapSource = $type.GetNestedType('MapSource',[Reflection.BindingFlags]'NonPublic')
$snapshot = $mapSource.GetField('Snapshot',[Reflection.BindingFlags]'NonPublic,Static').GetValue($null)
Confirm-ReplayTest ($snapshot -and $snapshot.DeclaringType.FullName -ceq 'GameLogic.BattleShortRecord' -and $snapshot.FieldType.FullName -ceq 'party.protocol.ReplaySnapshotS2C') 'native replay snapshot available'
$finishField=$mapSource.GetField('Finish',[Reflection.BindingFlags]'NonPublic,Static').GetValue($null)
Confirm-ReplayTest ($finishField -and $finishField.DeclaringType -eq $snapshot.DeclaringType -and
    $finishField.FieldType.FullName -ceq 'party.protocol.GameFinishS2C') 'native local settlement available'
$saveFile=$type.GetField('SaveReplayFile',[Reflection.BindingFlags]'NonPublic,Static').GetValue($null)
Confirm-ReplayTest ($saveFile -and $saveFile.DeclaringType.FullName -ceq 'UI.AccountInfoWindow' -and
    $saveFile.ReturnType -eq [void] -and $saveFile.GetParameters()[0].ParameterType -eq $snapshot.DeclaringType) 'original replay save handler'
$spectator=$type.GetMethod('OtherReplayResult',[Reflection.BindingFlags]'NonPublic,Static')
$rankSource=$type.GetNestedType('RankSource',[Reflection.BindingFlags]'NonPublic')
$rankRows=$rankSource.GetField('Rows',[Reflection.BindingFlags]'NonPublic,Static').GetValue($null)
Confirm-ReplayTest ($rankRows -and $rankRows.DeclaringType.FullName -ceq 'UI.AccountInfoWindow' -and
    $rankRows.FieldType.GetGenericTypeDefinition() -eq [System.Collections.Generic.List`1] -and
    $rankRows.FieldType.GetGenericArguments()[0] -eq $asm.GetType('GameLogic.RecordRank',$true)) 'native ordered player records'
# The native row remembers the name from construction even when the source changes later.
$displayRank=$type.GetMethod('CanDisplayRank',[Reflection.BindingFlags]'NonPublic,Static')
$rankPlayer=[party.model.PlayerFightData]::new()
$rankPlayer.PlayerId=100001
$rankPlayer.Name='原来的名字'
$rankRecord=[GameLogic.RecordRank]::new($rankPlayer,'隐藏的玩家')
$rankPlayer.Name='更改后的名字'
Confirm-ReplayTest ($rankRecord.nick -ceq '原来的名字' -and
    $displayRank.Invoke($null,@($rankRecord,$rankRecord.nick))) 'native snapshot keeps the same UID after rename'
Confirm-ReplayTest ($displayRank.Invoke($null,@($rankRecord,'[color=#99ccff]原来的名字[/color]'))) 'late nickname markup'
Confirm-ReplayTest (!$displayRank.Invoke($null,@($rankRecord,'隐藏的玩家'))) 'localised native cover name'
Confirm-ReplayTest (!$displayRank.Invoke($null,@($rankRecord,' '))) 'blank player label'
$rankPlayer.PlayerId=100000
Confirm-ReplayTest (!$displayRank.Invoke($null,@($rankRecord,$rankRecord.nick))) 'renaming does not turn a bot into a real player'
$career=$rankSource.GetField('Career',[Reflection.BindingFlags]'NonPublic,Static').GetValue($null)
Confirm-ReplayTest ($career -and $career.DeclaringType.FullName -ceq 'UI.AccountInfoWindow' -and
    $career.FieldType -eq $asm.GetType('GameLogic.PlayerCareer',$true)) 'native player profile refresh'
$records=$career.FieldType.GetField('Records')
Confirm-ReplayTest ($records -and $records.FieldType.GetGenericTypeDefinition() -eq [System.Collections.Generic.List`1] -and
    $records.FieldType.GetGenericArguments()[0] -eq $asm.GetType('GameLogic.BattleShortRecord',$true)) 'profile carries native battle history'
$self=$asm.GetType('GameLogic.AccountLogic',$true).GetMethod('IsSelf',[type[]]@([long]))
Confirm-ReplayTest ($self -and $self.ReturnType -eq [bool]) 'same profile visibility check as the game'
$matchBlock = $type.GetMethod('MatchBlockReason',[Reflection.BindingFlags]'NonPublic,Static')
$matchData = [GameLogic.MatchData]::new()
foreach ($state in [Enum]::GetValues($matchData.GetType().GetProperty('MatchStatus').PropertyType)) {
    $team = [party.model.MatchTeamInfo]::new()
    $team.Id = 17L
    $team.State = $state
    $matchData.UpdateMatchInfo($team)
    if ($state -eq [party.model.MatchTeamInfo+Types+State]::Matching) {
        Confirm-ReplayTest ($null -ne $matchBlock.Invoke($null,@($matchData))) 'match in progress before roster synchronization'
    }
    $matchData.Dispose()
    $previousStatus = $matchData.MatchStatus
    Confirm-ReplayTest (!$matchData.InTeam -and $matchData.TeamId -eq 0 -and $null -eq $matchBlock.Invoke($null,@($matchData)) -and
        $matchData.MatchStatus -eq $previousStatus) "release after native team disposal ($state)"
}
# Exercise the game's own detached session in this process. No live manager
# is loaded, and no room, UI, or server request is involved.
$sessionType = $asm.GetType('GameLogic.Replay.ReplaySession',$true)
$session = [Activator]::CreateInstance($sessionType)
$sessionState = $sessionType.GetProperty('State')
$transition = $sessionType.GetMethod('SetState',[Reflection.BindingFlags]'Instance,NonPublic')
$replayBusy = $type.GetMethod('ReplayBusy',[Reflection.BindingFlags]'NonPublic,Static')
foreach ($state in [Enum]::GetValues($sessionState.PropertyType)) {
    $transition.Invoke($session,@($state))
    $active = $state.ToString() -notin 'None','Finished','Error'
    Confirm-ReplayTest ($replayBusy.Invoke($null,@($session,$false)) -eq $active) "replay without room ($state)"
    Confirm-ReplayTest ($replayBusy.Invoke($null,@($session,$true)) -eq ($state.ToString() -ne 'None')) "replay with room ($state)"
}
foreach ($key in 'Enabled','OpenPanelKey','PageSize','ShowReplayHands','ReplayHandRows','ShowRecordUid','ShowRecordMap','OnlineRecordMap') {
    Confirm-ReplayTest (![string]::IsNullOrWhiteSpace($settings._comments.$key.'zh-Hans')) "config doc $key"
}
Confirm-ReplayTest (Test-Path -LiteralPath (Join-Path $ModDir 'README.md') -PathType Leaf) 'included instructions'
$meta = [IO.File]::ReadAllBytes((Join-Path $ModDir 'ReplayByCodeMod.dll'))
$reader = [Reflection.PortableExecutable.PEReader]::new([IO.MemoryStream]::new($meta,$false))
try {
    $md = [Reflection.Metadata.PEReaderExtensions]::GetMetadataReader($reader)
    $types = foreach ($handle in $md.TypeReferences) {
        $ref = $md.GetTypeReference($handle)
        $md.GetString($ref.Namespace) + '.' + $md.GetString($ref.Name)
    }
    Confirm-ReplayTest (!($types -match '^System\.IO\.(FileStream|StreamReader|StreamWriter|FileInfo|DirectoryInfo)$')) 'no stripped IO types'
    Confirm-ReplayTest ($types -cnotcontains 'UnityEngine.Time') 'no engine time dependency'
    $calls = foreach ($handle in $md.MemberReferences) {
        $ref = $md.GetMemberReference($handle)
        if ($ref.Parent.Kind -ne 'TypeReference') { continue }
        $owner = $md.GetTypeReference([Reflection.Metadata.TypeReferenceHandle]$ref.Parent)
        $md.GetString($owner.Name) + '.' + $md.GetString($ref.Name)
    }
    Confirm-ReplayTest ($calls -ccontains 'Stage.add_beforeUpdate' -and $calls -ccontains 'Stage.remove_beforeUpdate') 'attach and release profile pre-draw event'
    Confirm-ReplayTest (!($calls -match '^PlayerPrefs\.(?!GetString$)')) 'legacy preference is read-only'
    Confirm-ReplayTest ($calls -ccontains 'File.WriteAllBytes' -and $calls -ccontains 'File.Move') 'temporary replay writes'
    Confirm-ReplayTest ($calls -ccontains 'SdkManifest.ExportSidecar' -and $calls -ccontains 'FairyGuiHelper.IsAnyTextInputFocused') 'SDK integration'
} finally { $reader.Dispose() }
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
$mapType = $mod.GetType('ReplayByCodeMod.MapSummary',$true)
$mapRead = $mapType.GetMethod('FromFile',[Reflection.BindingFlags]'NonPublic,Static')
$inputRead = $mapType.GetMethod('FromInputFile',[Reflection.BindingFlags]'NonPublic,Static')
$readOpening = $mapType.GetMethod('ReadOpening',[Reflection.BindingFlags]'NonPublic,Static')
$isPve = $mapType.GetMethod('IsPve',[Reflection.BindingFlags]'NonPublic,Static')
$mapFields = @('Map','Mode','Difficulty') | ForEach-Object { $mapType.GetField($_,[Reflection.BindingFlags]'NonPublic,Instance') }
$pvp = [party.protocol.ReplaySnapshotS2C]::new()
$pvp.Room = [party.model.Room]::new()
$pvp.Room.MapId = 81003
$pvp.Room.MapType = [int][MapModeType]::Standard
$pvp.Room.Difficulty = 0
$summary = $mapType.GetMethod('Read',[Reflection.BindingFlags]'NonPublic,Static').Invoke($null,@($pvp))
Confirm-ReplayTest ($null -eq $summary) 'leave PVP to the native UI'
$settle = $asm.GetType('GameLogic.Replay.ReplayLoader',$true).GetMethod('TryParseReplaySettlementOnly',[Reflection.BindingFlags]'Public,Static')
$readAll = $asm.GetType('GameLogic.Replay.ReplayLoader',$true).GetMethod('LoadServerPackStream',[Reflection.BindingFlags]'Public,Static')
$sampleCount = 0
$session = [Activator]::CreateInstance($sessionType)
$loadSession = $sessionType.GetMethod('LoadBytes')
$clearSession = $sessionType.GetMethod('Clear')
$profileData=[party.protocol.GetShowPlayerS2C]::new()
$profileData.ShowData=[party.protocol.ShowPlayer]::new()
$profileData.ShowData.IsShowFight=$true
foreach ($folder in Get-ChildItem -LiteralPath $ReplayFolder -Directory) {
    if ($folder.Name -notmatch '^[0-9]{1,32}$') { continue }
    $path = Join-Path $folder.FullName $folder.Name
    if (!(Test-Path -LiteralPath $path -PathType Leaf)) { continue }
    $hash=(Get-FileHash -Algorithm SHA256 -LiteralPath $path).Hash
    $readRaw = $asm.GetType('GameLogic.Replay.ReplayLoader',$true).GetMethod('LoadFromLocalFile',[Reflection.BindingFlags]'Public,Static')
    $bytes=$readRaw.Invoke($null,@([string]$path))
    Confirm-ReplayTest ($loadSession.Invoke($session,(,[object]$bytes)) -and $replayBusy.Invoke($null,@($session,$false))) 'protect native loading session'
    $clearSession.Invoke($session,$null)
    Confirm-ReplayTest (!$replayBusy.Invoke($null,@($session,$false))) 'next replay available after native exit'
    $result=$settle.Invoke($null,(,[object]$bytes))
    $end=$result.Item1
    Confirm-ReplayTest ($null -ne $end -and $null -ne $result.Item2) 'settlement and snapshot'
    $code=$parse.Invoke($null,@($folder.Name))
    Confirm-ReplayTest ($end.ReplayId -ceq $code) 'sample ID'
    $row=[party.protocol.ShowPlayerShortFight]::new()
    $row.Time=$end.FinishTime
    $row.MapType=$end.MapType
    $row.ReplayId=$end.ReplayId
    $row.Version=$end.Version
    $profileData.ShowData.Record.Add($row)
    $map = $mapRead.Invoke($null,@([string]$code,[string]$path))
    $room = $result.Item2.Room
    if ($room.Players.Count -gt 0) {
        $participant = [long]$room.Players[0].Id
        Confirm-ReplayTest ($null -eq $spectator.Invoke($null,@($participant,$code,$end,$result.Item2))) 'preserve participant summary'
        $viewer = [long]::MaxValue
        $caption = $spectator.Invoke($null,@($viewer,$code,$end,$result.Item2))
        $placements = @($end.Rank.Values | Where-Object { $_ -gt 0 } | Sort-Object -Unique)
        if ($isPve.Invoke($null,@($end.MapType)) -and $placements.Count -eq 1 -and $end.Rank.Count -eq $room.Players.Count) {
            $expected = if ($placements[0] -eq 1) { 'WIN' } else { 'LOSE' }
            Confirm-ReplayTest ($caption -ceq $expected) 'spectated team result from the settlement'
        }
        Confirm-ReplayTest ($null -eq $spectator.Invoke($null,@($viewer,'0',$end,$result.Item2))) 'reject stale selection'
    }
    $prefix = [byte[]]::new([Math]::Min(32768,$bytes.Length))
    [array]::Copy($bytes,$prefix,$prefix.Length)
    $opening = $readOpening.Invoke($null,@($prefix,$room.MapType))
    $inputMap = $inputRead.Invoke($null,@([string]$code,[string]$path))
    $inputOpening = $readOpening.Invoke($null,@($prefix,0))
    foreach ($candidate in @($inputMap,$inputOpening)) {
        Confirm-ReplayTest ($candidate -and $mapFields[0].GetValue($candidate) -eq $room.MapId -and
            $mapFields[1].GetValue($candidate) -eq $room.MapType -and
            (!$isPve.Invoke($null,@($room.MapType)) -or $mapFields[2].GetValue($candidate) -eq $room.Difficulty)) 'code-only preview matches native room'
    }
    if ($isPve.Invoke($null,@($room.MapType))) {
        Confirm-ReplayTest ($map -and $mapFields[0].GetValue($map) -eq $room.MapId -and
            $mapFields[1].GetValue($map) -eq $room.MapType -and $mapFields[2].GetValue($map) -eq $room.Difficulty) 'summary matches native room'
        Confirm-ReplayTest ($opening -and $mapFields[0].GetValue($opening) -eq $room.MapId -and
            $mapFields[1].GetValue($opening) -eq $room.MapType -and $mapFields[2].GetValue($opening) -eq $room.Difficulty) 'opening matches native settlement'
    } else {
        Confirm-ReplayTest ($null -eq $map -and $null -eq $opening) 'leave other modes untouched'
    }
    Confirm-ReplayTest ($null -eq $mapRead.Invoke($null,@('0',[string]$path))) 'ignore a different replay ID'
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
if ($sampleCount) {
    # The native profile update builds the history before any tab or row exists.
    $profileModel=[GameLogic.PlayerCareer]::new()
    $profileModel.UpdateData($profileData)
    Confirm-ReplayTest ($profileModel.isShowFight -and $profileModel.Records.Count -eq $sampleCount) 'profile history ready without opening the list'
    $lastTime=[long]::MaxValue
    foreach ($item in $profileModel.Records) {
        $match=$profileData.ShowData.Record | Where-Object ReplayId -CEQ $item.ReplayId | Select-Object -First 1
        Confirm-ReplayTest ($match -and $item.Type -eq [GameLogic.BattleShortRecordType]::Battle -and
            $item.MapType -eq $match.MapType -and $item.Time -le $lastTime) 'native profile history newest first, with mode and code'
        $lastTime=$item.Time
    }
}
Write-Output "Checked $sampleCount local replays. Total checks passed: $script:tests"
