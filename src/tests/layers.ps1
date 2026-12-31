# Process-local controller comparison. The substitute root uses FairyGUI layer ordering.
# Example: .\tests\layers.ps1 -SourceDir path\to\previous\src -ExpectedRetained 0
param(
    [string]$SourceDir = (Join-Path $PSScriptRoot '..'),
    [int]$ExpectedRetained = 18
)
$ErrorActionPreference='Stop'
$source=Get-Content -LiteralPath (Join-Path $SourceDir 'ReplayByCodeMod.cs') -Raw -Encoding UTF8
$rules=Get-Content -LiteralPath (Join-Path $SourceDir 'Rules.cs') -Raw -Encoding UTF8
foreach ($name in 'Profile.cs','ProfileUids.cs','PlayerProfile.cs','ProfileVisit.cs','ReplayHands.cs','SavedPanel.cs','Bookmarks.cs','LocalReplays.cs','RecordMaps.cs','MapSummaries.cs','ReplayOpening.cs') {
    $file = Join-Path $SourceDir $name
    if (Test-Path -LiteralPath $file) {
        $extra = Get-Content -LiteralPath $file -Raw -Encoding UTF8
        $source += [Environment]::NewLine + ($extra -replace '(?m)^using [^;]+;\r?$', '')
    }
}
$mocks=Get-Content -LiteralPath (Join-Path $PSScriptRoot 'OfflineFlow.cs') -Raw -Encoding UTF8
$mocks = ($mocks -split 'namespace ReplayByCodeMod\.Tests',2)[0]
$shortcut=if ($source.Contains('KeyCode.R)') -or $source.Contains('KeyCode.R ')) {'R'} else {'F6'}
$case=@"
namespace ReplayByCodeMod.Tests {
    public static class LayerTest {
        public static int Run(int order) {
            int retained=0;
            // One trial per input. B stands for the button, F for the FairyGUI shortcut.
            foreach (char method in "BFBBBBBBBBBFFFFFFF") {
                FairyGUI.GRoot.inst=new FairyGUI.GRoot();
                FairyGUI.Stage.inst=new FairyGUI.Stage();
                var c=new ReplayController();
                var profile=new UI.AccountInfoWindow{sortingOrder=order};
                profile.Show(); c.OnInitialize();
                for (int n=0;n<8;n++) c.OnUpdate();
                FairyGUI.GTextInput.last=null;
                var host=profile.contentPane.children.Exists(child=>child.name=="ReplayByCodeLauncher")
                    ? profile.contentPane : (FairyGUI.GComponent)profile;
                if (method=='B') host.children.Find(child=>child.name=="ReplayByCodeLauncher").onClick.action();
                else FairyGUI.Stage.inst.onKeyDown.Fire(UnityEngine.KeyCode.$shortcut);
                c.OnUpdate();
                if (FairyGUI.GTextInput.last==null) throw new System.Exception("editor never constructed");
                var field=FairyGUI.GTextInput.last;
                field.text="1234567890123456";
                for (int n=0;n<180;n++) c.OnUpdate();
                var root=FairyGUI.GRoot.inst;
                var legacy=root.GetTopWindow();
                var embedded=host.children.Find(child=>child.name=="ReplayByCodeEditor");
                bool separate=legacy!=null && legacy!=profile && legacy.modal && legacy.isShowing;
                if ((separate || (embedded!=null && embedded.parent==host && embedded.onStage &&
                      embedded.opaque && field.focused && field.onStage && !field.isDisposed &&
                      host.children[host.children.Count-1]==embedded)) &&
                    field.text=="1234567890123456") retained++;
                c.OnUnload();
            }
            return retained;
        }
    }
}
"@
Add-Type -TypeDefinition ($source + [Environment]::NewLine + $rules.Replace('using System;', '') + [Environment]::NewLine + $mocks + [Environment]::NewLine + $case)
foreach($order in 0,1,300,10000) {
    $count=[ReplayByCodeMod.Tests.LayerTest]::Run($order)
    Write-Output "Profile layer $order - retained after 180 updates: $count / 18"
    $expected=if ($order -eq 0) {18} else {$ExpectedRetained}
    if ($count -ne $expected) {throw "Expected $expected, got $count"}
}
