#Requires -Version 7.0
param(
    [Parameter(Mandatory=$true)][string]$Game,
    [Parameter(Mandatory=$true)][string]$Toys
)
$ErrorActionPreference = 'Stop'
$src = Join-Path $PSScriptRoot 'src'
$pwsh = Join-Path $PSHOME 'pwsh.exe'
$manifest = Get-Content -Raw -LiteralPath (Join-Path $src 'ReplayByCodeMod.json') -Encoding utf8 | ConvertFrom-Json
if ($manifest.id -cne 'ReplayByCodeMod' -or $manifest.version -notmatch '^[0-9]+\.[0-9]+\.[0-9]+$') {
    throw 'Unexpected mod ID or version.'
}
$Game = (Get-Item -LiteralPath $Game).FullName
$Toys = (Get-Item -LiteralPath $Toys).FullName
foreach ($script in 'build.ps1','test.ps1','tests\BookmarksCheck.ps1','tests\flow.ps1','tests\layers.ps1') {
    $path = Join-Path $src $script
    if ($script -in 'build.ps1','test.ps1') {
        & $pwsh -NoProfile -NonInteractive -File $path -Game $Game -Toys $Toys
    } else {
        & $pwsh -NoProfile -NonInteractive -File $path
    }
    if ($LASTEXITCODE -ne 0) { throw "Failed: $script" }
}

# Only ship the two player-facing files. Never recursively zip a game directory.
$id = $manifest.id
$release = "$id-$($manifest.version).zip"
$dist = [IO.Directory]::CreateDirectory((Join-Path $PSScriptRoot 'dist')).FullName
$target = Join-Path $dist $release
$buffer = [IO.MemoryStream]::new()
try {
    $zip = [IO.Compression.ZipArchive]::new($buffer, [IO.Compression.ZipArchiveMode]::Create, $true)
    try {
        foreach ($extension in 'dll','json') {
            $name = "$id.$extension"
            $entry = $zip.CreateEntry("$id/$name", [IO.Compression.CompressionLevel]::Optimal)
            $entry.LastWriteTime = [DateTimeOffset]::new(2026,12,22,0,0,0,[TimeSpan]::Zero)
            $data = [IO.File]::ReadAllBytes((Join-Path $PSScriptRoot "$id\$name"))
            $stream = $entry.Open()
            try { $stream.Write($data, 0, $data.Length) } finally { $stream.Dispose() }
        }
    } finally { $zip.Dispose() }
    [IO.File]::WriteAllBytes($target, $buffer.ToArray())
} finally { $buffer.Dispose() }
$hash = (Get-FileHash -Algorithm SHA256 -LiteralPath $target).Hash.ToLowerInvariant()
Set-Content -LiteralPath "$target.sha256" -Value "$hash  $release" -Encoding ascii
Write-Output "$hash  $release"
