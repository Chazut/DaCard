[CmdletBinding()]
param(
    [Parameter(Mandatory)][ValidateSet('4.1','5.0')][string]$SPTVersion,
    [Parameter(Mandatory)][string]$SptGameDir,
    [Parameter(Mandatory)][string]$AssetArchive,
    [string]$OutputDirectory = (Join-Path $PSScriptRoot 'artifacts')
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
Add-Type -AssemblyName System.IO.Compression.FileSystem

# Use the clean upstream archive for Unity bundles, exported dashboard assets
# and Node. Never read a live DaCard installation or package its collection.
$archive = (Resolve-Path -LiteralPath $AssetArchive).Path
if ((Get-FileHash -LiteralPath $archive -Algorithm SHA256).Hash -ne 'D0C98F81A5A650C0B197FC5636B508466FF91F0A6ADCAF9F0825D889C858328D') {
    throw 'Expected the original Guro-DaCard-2.1.0.zip.'
}
$game = (Resolve-Path -LiteralPath $SptGameDir).Path
$props = [xml](Get-Content -LiteralPath (Join-Path $PSScriptRoot 'Directory.Build.props') -Raw)
$version = $props.SelectSingleNode('/Project/PropertyGroup/Version').InnerText
$stage = Join-Path $PSScriptRoot "artifacts/staging/$SPTVersion"
$server = 'SPT_Runtime/user/mods/Guro-DaCard'
$dest = [IO.Directory]::CreateDirectory($OutputDirectory).FullName
$output = Join-Path $dest "DaCard-$version-SPT-$SPTVersion.zip"
$pending = "$output.$([guid]::NewGuid()).tmp"

dotnet build (Join-Path $PSScriptRoot 'DaCard.slnx') -c Release --nologo "-p:SPTVersion=$SPTVersion" "-p:SptGameDir=$game"
if ($LASTEXITCODE) { throw "Build failed for SPT $SPTVersion." }

# Check the exact client going into the ZIP, including the shared Fika codec.
dotnet run --project (Join-Path $PSScriptRoot 'src/DaCard.Client.SPT5.Tests') -c Release -- $game (Join-Path $stage 'BepInEx/plugins/DaCard/DaCard.Client.dll')
if ($LASTEXITCODE) { throw "Client checks failed for SPT $SPTVersion." }

# Reuse the published file list. Only excluded binary assets come from the old release.
$static = "^$server/(bundles/dacard/.+\.bundle|dashboard/(node/(LICENSE|node\.exe)|web/creator/(pack/template_\w+\.png|binder_(band|front)\.(mjs|png)|binder_model\.mjs|pack_model\.mjs|card-font\.css)))$"
$level = [IO.Compression.CompressionLevel]::Optimal
function Add-BuildFile([string]$Path, [string]$Name) {
    if (!(Test-Path -LiteralPath $Path -PathType Leaf)) { throw "Missing $Path" }
    [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($package, $Path, $Name, $level)
}

try {
    $source = [IO.Compression.ZipFile]::OpenRead($archive)
    try {
        $package = [IO.Compression.ZipFile]::Open($pending, [IO.Compression.ZipArchiveMode]::Create)
        try {
            foreach ($entry in $source.Entries) {
                $name = $entry.FullName
                if ($name -notmatch $static) {
                    Add-BuildFile (Join-Path $stage $name) $name
                    continue
                }
                $read = $entry.Open()
                try {
                    $write = $package.CreateEntry($name, $level).Open()
                    try { $read.CopyTo($write) } finally { $write.Dispose() }
                } finally { $read.Dispose() }
            }
            Add-BuildFile (Join-Path $PSScriptRoot 'LICENSE') "$server/LICENSE.txt"
            Add-BuildFile (Join-Path $PSScriptRoot 'NOTICE.txt') "$server/NOTICE.txt"
            Add-BuildFile (Join-Path $PSScriptRoot 'DaCardFixes-LICENSE.txt') "$server/DaCardFixes-LICENSE.txt"
        } finally { $package.Dispose() }
    } finally { $source.Dispose() }
    Move-Item -LiteralPath $pending -Destination $output -Force
    Get-Item -LiteralPath $output
} finally {
    if (Test-Path -LiteralPath $pending) { Remove-Item -LiteralPath $pending }
}
