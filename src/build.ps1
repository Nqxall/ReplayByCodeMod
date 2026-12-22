param(
    [Parameter(Mandatory=$true)][string]$Game,
    [Parameter(Mandatory=$true)][string]$Toys,
    [string]$Out = (Join-Path $PSScriptRoot '..\ReplayByCodeMod')
)
# PowerShell 7 on Windows includes the Roslyn compiler. References are read only.
$ErrorActionPreference = 'Stop'
$sdk = Join-Path $Game 'AstralParty_ModLoader\sdk\CesiumLoader.SDK.dll'
$proto = Join-Path $Toys 'Protocol'
$std = Get-ChildItem "$env:WINDIR\Microsoft.NET\assembly\GAC_MSIL\netstandard\*\netstandard.dll" |
    Where-Object { [Reflection.AssemblyName]::GetAssemblyName($_.FullName).Version -eq [Version]'2.0.0.0' } |
    Select-Object -First 1
if (!$std) { throw 'Missing .NET Framework netstandard 2.0 facade' }
$refs = @($std.FullName, $sdk)
foreach ($name in 'mscorlib','System','System.Core','UnityEngine.CoreModule','UniTask','Google.Protobuf.Runtime','AstralParty.Runtime'){
    $refs += Join-Path $proto "$name.dll"
}
$metadata = [Microsoft.CodeAnalysis.MetadataReference[]] @(
    foreach ($path in $refs) { [Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile((Get-Item -LiteralPath $path).FullName) }
)
$trees = [Microsoft.CodeAnalysis.SyntaxTree[]] @(
    foreach ($item in 'Rules.cs','ReplayByCodeMod.cs','Profile.cs','SavedPanel.cs','Bookmarks.cs','LocalReplays.cs') {
        $source = [IO.File]::ReadAllText((Join-Path $PSScriptRoot $item))
        [Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree]::ParseText($source, $null, $item)
    }
)
$options = [Microsoft.CodeAnalysis.CSharp.CSharpCompilationOptions]::new([Microsoft.CodeAnalysis.OutputKind]::DynamicallyLinkedLibrary)
$options = $options.WithOptimizationLevel([Microsoft.CodeAnalysis.OptimizationLevel]::Release).WithDeterministic($true)
# The tool's protocol directory omits Unity's IMGUI reference DLL. Reference
# the public IMGUI members used by the native copy and FairyGUI paste paths.
# The compiler consumes this signature in memory. No substitute ships in the ZIP.
$guiPath = Join-Path $proto 'UnityEngine.IMGUIModule.dll'
if (Test-Path -LiteralPath $guiPath) {
    $metadata += [Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile($guiPath)
} else {
    $guiSource = @'
namespace UnityEngine {
    public static class GUIUtility { public static string systemCopyBuffer { set {} } }
    public class TextEditor {
        public string text {get; set;}
        public bool multiline;
        public bool Paste() { return false; }
    }
}
'@
    $guiTrees = [Microsoft.CodeAnalysis.SyntaxTree[]]@([Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree]::ParseText($guiSource))
    $gui = [Microsoft.CodeAnalysis.CSharp.CSharpCompilation]::Create('UnityEngine.IMGUIModule', $guiTrees, $metadata, $options)
    $metadata += $gui.ToMetadataReference()
}
$compile = [Microsoft.CodeAnalysis.CSharp.CSharpCompilation]::Create('ReplayByCodeMod', $trees, [Microsoft.CodeAnalysis.MetadataReference[]]$metadata, $options)
$buffer = [IO.MemoryStream]::new()
try {
    $result = $compile.Emit($buffer)
    $result.Diagnostics | Where-Object { $_.Severity -ne 'Hidden' } | ForEach-Object { $_.ToString() }
    if (!$result.Success) { throw 'Build failed' }
    $outDir = [IO.Directory]::CreateDirectory([IO.Path]::GetFullPath($Out)).FullName
    $dll = Join-Path $outDir 'ReplayByCodeMod.dll'
    [IO.File]::WriteAllBytes($dll, $buffer.ToArray())
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'ReplayByCodeMod.json') -Destination $outDir -Force
    Write-Output "Built $dll ($($buffer.Length) bytes)"
} finally { $buffer.Dispose() }
