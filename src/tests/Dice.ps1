param(
    [Parameter(Mandatory=$true)][string]$Toys,
    [Parameter(Mandatory=$true)][string]$ReplayFolder
)
$proto=Join-Path $Toys 'Protocol'
$ErrorActionPreference='Stop'; foreach($n in 'UnityEngine.CoreModule','Google.Protobuf.Runtime','UniTask','AstralParty.Runtime') {$asm=[Reflection.Assembly]::LoadFrom("$proto\$n.dll")};$loader=$asm.GetType('GameLogic.Replay.ReplayLoader',$true);$pt=$asm.GetType('party.protocol.protocol',$true)
foreach($folder in (Get-ChildItem -LiteralPath $ReplayFolder -Directory)) {
 if ($folder.Name -notmatch '^\d{1,32}$') {continue}
 $file=Join-Path $folder.FullName $folder.Name
 if (!(Test-Path -LiteralPath $file -PathType Leaf)) {continue}
 $hash=(Get-FileHash -LiteralPath $file).Hash; $bytes=[IO.File]::ReadAllBytes($file)
 $pack=$loader::LoadServerPackStream($bytes)
 $pack.GameFinish.Version
 foreach($name in 'ThrowDice','BattleThrowDice','EventThrowDice','ThrowDiceResult','BombThrowDice') {
  $field=$pt.GetField($name+'FieldNumber').GetRawConstantValue()
  $frames=@($pack.Package.Frames|Where-Object CmdId -eq $field)
  if ($frames.Count -lt 1) {continue}
  $t=$asm.GetType('party.protocol.'+$name+'S2C',$true);$valid=0;$decoded=0
  foreach($frame in $frames) {
    try { $msg=$t::Parser.ParseFrom([byte[]]$frame.Payload);$decoded++;
      if ($name -eq 'ThrowDice' -and ($msg.Vals.Count -gt 0 -or $msg.MovePoint -gt 0)){$valid++}elseif ($name -eq 'BattleThrowDice' -and $msg.Val -gt 0){$valid++}elseif($msg.Point -gt 0){$valid++}
    }catch{}
  }
  "$name $($frames.Count) frames / $decoded decoded / $valid with result"
 }
 if ((Get-FileHash -LiteralPath $file).Hash -ne $hash) {throw 'Replay changed'}
}