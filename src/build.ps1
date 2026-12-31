param(
    [Parameter(Mandatory=$true)][string]$Game,
    [Parameter(Mandatory=$true)][string]$Toys,
    [string]$Out = (Join-Path $PSScriptRoot '..\ReplayByCodeMod')
)
# PowerShell 7 on Windows includes the Roslyn compiler. References are read only.
$ErrorActionPreference = 'Stop'
$sdk = Join-Path $Game 'AstralParty_ModLoader\sdk\CesiumLoader.SDK.dll'
$proto = Join-Path $Toys 'Protocol'
$project = ([xml](Get-Content -LiteralPath "$PSScriptRoot\ReplayByCodeMod.csproj" -Raw)).Project
if ($project.PropertyGroup.TargetFramework -cne 'netstandard2.0') { throw 'Expected netstandard2.0' }
$version = $project.PropertyGroup.Version
$cache = [IO.Directory]::CreateDirectory("$PSScriptRoot\..\obj").FullName
$package = Join-Path $cache 'netstandard.library.2.0.3.nupkg'
if (!(Test-Path -LiteralPath $package)) {
    Invoke-WebRequest -Uri 'https://api.nuget.org/v3-flatcontainer/netstandard.library/2.0.3/netstandard.library.2.0.3.nupkg' -OutFile $package
}
if ((Get-FileHash -LiteralPath $package -Algorithm SHA256).Hash -ne '3EB87644F79BCFFB3C0331DBDAC3C7837265F2CDF58A7BFD93E431776F77C9BA') {
    throw 'Unexpected NETStandard.Library package. Restore version 2.0.3 from NuGet.'
}
# Use Microsoft's reference contract and its forwarding facades only. The
# game BCL targets the desktop CLR and must never be used as our core library.
$refs = @($sdk)
$zip = [IO.Compression.ZipFile]::OpenRead($package)
try {
    foreach ($entry in $zip.Entries | Where-Object FullName -Match '^build/netstandard2.0/ref/[^/]+\.dll$' | Sort-Object Name) {
        $path = Join-Path $cache $entry.Name
        [IO.Compression.ZipFileExtensions]::ExtractToFile($entry, $path, $true)
        $refs += $path
    }
} finally { $zip.Dispose() }
foreach ($name in $project.ItemGroup.Reference.Include) {
    if ($name -notin 'CesiumLoader.SDK','UnityEngine.IMGUIModule','UnityEngine.UnityWebRequestModule') { $refs += Join-Path $proto "$name.dll" }
}
$metadata = [Microsoft.CodeAnalysis.MetadataReference[]] @(
    foreach ($path in $refs) { [Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile((Get-Item -LiteralPath $path).FullName) }
)
$trees = [Microsoft.CodeAnalysis.SyntaxTree[]] @(
    $attributes = @"
[assembly: System.Runtime.Versioning.TargetFramework(".NETStandard,Version=v2.0", FrameworkDisplayName = ".NET Standard 2.0")]
[assembly: System.Reflection.AssemblyVersion("$version.0")]
[assembly: System.Reflection.AssemblyFileVersion("$version.0")]
[assembly: System.Reflection.AssemblyInformationalVersion("$version")]
"@
    [Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree]::ParseText($attributes, $null, 'AssemblyInfo.g.cs')
    foreach ($item in $project.ItemGroup.Compile.Include) {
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
# Some distributions also omit Unity's web request module. As with IMGUI,
# provide only compiler signatures and resolve the real module in the game.
$netPath = Join-Path $proto 'UnityEngine.UnityWebRequestModule.dll'
if (Test-Path -LiteralPath $netPath) {
    $metadata += [Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile($netPath)
} else {
    $netSource = @'
namespace UnityEngine.Networking {
    public class UnityWebRequestAsyncOperation {}
    public class DownloadHandler { public byte[] data { get; } }
    public class UnityWebRequest : System.IDisposable {
        public static UnityWebRequest Get(string url) => null;
        public int timeout { set {} }
        public int redirectLimit { set {} }
        public void SetRequestHeader(string name, string value) {}
        public UnityWebRequestAsyncOperation SendWebRequest() => null;
        public bool isDone { get; }
        public long responseCode { get; }
        public ulong downloadedBytes { get; }
        public DownloadHandler downloadHandler { get; }
        public void Abort() {}
        public void Dispose() {}
    }
}
'@
    $netTrees = [Microsoft.CodeAnalysis.SyntaxTree[]]@([Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree]::ParseText($netSource))
    $net = [Microsoft.CodeAnalysis.CSharp.CSharpCompilation]::Create('UnityEngine.UnityWebRequestModule', $netTrees, [Microsoft.CodeAnalysis.MetadataReference[]]$metadata, $options)
    $metadata += $net.ToMetadataReference()
}
$compile = [Microsoft.CodeAnalysis.CSharp.CSharpCompilation]::Create('ReplayByCodeMod', $trees, [Microsoft.CodeAnalysis.MetadataReference[]]$metadata, $options)
$analyzer = "$PSScriptRoot\..\refs\CesiumLoader.Analyzers.dll"
if (Test-Path -LiteralPath $analyzer) {
    $assembly = [Reflection.Assembly]::LoadFrom((Get-Item -LiteralPath $analyzer).FullName)
    $rule = $assembly.CreateInstance('CesiumLoader.Analyzers.CesiumModAnalyzer')
    $rules = [Collections.Immutable.ImmutableArray]::Create[Microsoft.CodeAnalysis.Diagnostics.DiagnosticAnalyzer]($rule)
    $check = [Microsoft.CodeAnalysis.Diagnostics.DiagnosticAnalyzerExtensions]::WithAnalyzers($compile, $rules, $null, [Threading.CancellationToken]::None)
    $issues = $check.GetAnalyzerDiagnosticsAsync().GetAwaiter().GetResult()
    if ($issues.Length) { $issues | ForEach-Object { $_.ToString() }; throw 'CesiumModAnalyzer reported issues' }
    Write-Output 'CesiumModAnalyzer passed.'
} else { Write-Warning 'Optional CesiumLoader.Analyzers.dll missing from refs. See BUILD.txt.' }
$buffer = [IO.MemoryStream]::new()
try {
    $result = $compile.Emit($buffer)
    $result.Diagnostics | Where-Object { $_.Severity -ne 'Hidden' } | ForEach-Object { $_.ToString() }
    if (!$result.Success) { throw 'Build failed' }
    $outDir = [IO.Directory]::CreateDirectory([IO.Path]::GetFullPath($Out)).FullName
    $dll = Join-Path $outDir 'ReplayByCodeMod.dll'
    [IO.File]::WriteAllBytes($dll, $buffer.ToArray())
    $releaseDir = [IO.Directory]::CreateDirectory("$PSScriptRoot\bin\Release\netstandard2.0").FullName
    Copy-Item -LiteralPath $dll -Destination $releaseDir -Force
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'ReplayByCodeMod.json') -Destination $outDir -Force
    Copy-Item -LiteralPath "$PSScriptRoot\config.json","$PSScriptRoot\..\README.md" -Destination $outDir -Force
    Write-Output "Built $dll ($($buffer.Length) bytes)"
} finally { $buffer.Dispose() }
