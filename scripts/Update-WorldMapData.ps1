#!/usr/bin/env pwsh
#Requires -Version 7
<#
.SYNOPSIS
Regenerates the world map's countries from Natural Earth and CLDR.
.DESCRIPTION
Reads one Natural Earth release's 1:110m map units and 1:10m countries and map units, and one CLDR release's
territories and their names, and writes what Forma.Blazor.Maps carries: each country's shape or label point in
the Equal Earth projection, the dots and clusters for each width, the English names as FormaWorldMap's lookups,
and the Hebrew and Spanish names in their language packs. scripts/cs/BuildWorldMapData.cs does the work, and
fails unless the countries are exactly CLDR's territories that carry an ISO numeric code, Antarctica aside.
Each download is read only where its SHA-256 is the one this script pins for it, so a release whose files aren't
pinned here is refused, and so is a file that differs from its pin.
The asset is written compact unless -Format asks for it indented.
.PARAMETER NaturalEarthVersion
The Natural Earth release to read, such as 5.1.2, whose files this script pins.
.PARAMETER CldrVersion
The CLDR release to read, such as 49.0.0, whose packages this script pins.
.PARAMETER Format
Writes the asset indented, for a person reviewing it.
.EXAMPLE
./scripts/Update-WorldMapData.ps1
.EXAMPLE
./scripts/Update-WorldMapData.ps1 -NaturalEarthVersion 5.1.2 -CldrVersion 49.0.0 -Format
.LINK
docs/proposals/world-map-design.md
#>
[CmdletBinding(SupportsShouldProcess)]
param(
    [ValidatePattern('^\d+\.\d+\.\d+$')]
    [string] $NaturalEarthVersion = '5.1.2',

    [ValidatePattern('^\d+\.\d+\.\d+$')]
    [string] $CldrVersion = '49.0.0',

    [switch] $Format
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$repositoryRoot = Split-Path -Parent $PSScriptRoot
$outputs = @(
    Join-Path 'src' 'Blazor' 'Forma.Blazor.Maps' '_assets' 'world.json'
    Join-Path 'src' 'Blazor' 'Forma.Blazor.Maps' 'FormaWorldMap.Countries.cs'
    Join-Path 'src' 'Locales' 'Forma.Blazor.Locales.Hebrew' 'Forma.Blazor.Maps' 'he.json'
    Join-Path 'src' 'Locales' 'Forma.Blazor.Locales.Spanish' 'Forma.Blazor.Maps' 'es.json'
)
$program = Join-Path $PSScriptRoot 'cs' 'BuildWorldMapData.cs'

# Natural Earth publishes its GeoJSON in its repository, at a tag for each release; CLDR publishes its JSON as one
# package per area, which the registry serves as one archive for each release.
$naturalEarth = "https://raw.githubusercontent.com/nvkelso/natural-earth-vector/v$NaturalEarthVersion/geojson"
$naturalEarthFiles = 'ne_110m_admin_0_map_units', 'ne_10m_admin_0_countries', 'ne_10m_admin_0_map_units'
$registry = 'https://registry.npmjs.org'
$cldrPackages = 'cldr-core', 'cldr-localenames-full'

# The SHA-256 of each download, by its address. A release's tag can move, so a new release's files are pinned here once
# they are checked, before the data is built from them.
$pinnedHashes = @{
    'https://raw.githubusercontent.com/nvkelso/natural-earth-vector/v5.1.2/geojson/ne_110m_admin_0_map_units.geojson' = '718ac51d68ed2bf5de4f563fff2e2e045db706c1d3222805f3e317140a64213b'
    'https://raw.githubusercontent.com/nvkelso/natural-earth-vector/v5.1.2/geojson/ne_10m_admin_0_countries.geojson' = '239eec57ac17f100a11e2536cffc56752c318b50ae765b0918ff7aab4ce8f255'
    'https://raw.githubusercontent.com/nvkelso/natural-earth-vector/v5.1.2/geojson/ne_10m_admin_0_map_units.geojson' = '57da82be755f4afccd8f3b14251bb2752f5df1395f47d2d86f817470c4a48862'
    'https://registry.npmjs.org/cldr-core/-/cldr-core-49.0.0.tgz' = '085b1c7d83f00692505c79d575c21eea89534466eb3e70b455688851a45c87bc'
    'https://registry.npmjs.org/cldr-localenames-full/-/cldr-localenames-full-49.0.0.tgz' = 'd00bafb534848f142b3645d6046be81a1094fb00e809cd2c519f5e031198ba11'
}

$downloads = @(
    foreach ($file in $naturalEarthFiles) { "$naturalEarth/$file.geojson" }
    foreach ($package in $cldrPackages) { "$registry/$package/-/$package-$CldrVersion.tgz" }
)
$unpinned = @($downloads | Where-Object { -not $pinnedHashes.ContainsKey($_) })
if ($unpinned.Count -gt 0) {
    throw "Each download is pinned by its SHA-256 before the data is built from it, and these aren't: $($unpinned -join ', '). Check the release, then pin each file's SHA-256 in this script."
}

# Downloads a pinned file, refusing it where its SHA-256 isn't its pin.
function Save-PinnedDownload([string] $Url, [string] $Path) {
    Write-Host "Reading $Url"
    Invoke-WebRequest -Uri $Url -OutFile $Path

    $hash = (Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash.ToLowerInvariant()
    if ($hash -ne $pinnedHashes[$Url]) {
        throw "$Url has the SHA-256 $hash where this script pins $($pinnedHashes[$Url]), so it isn't the file the pin names."
    }
}

if (-not $PSCmdlet.ShouldProcess($outputs -join ', ', "Write the countries of Natural Earth $NaturalEarthVersion and CLDR $CldrVersion")) {
    return
}

$workspace = Join-Path $repositoryRoot '.sandbox' 'tmp' "forma-world-map-$([guid]::NewGuid().ToString('N'))"
$naturalEarthFolder = Join-Path $workspace 'natural-earth'
$cldrFolder = Join-Path $workspace 'cldr'
New-Item -ItemType Directory -Path $naturalEarthFolder, $cldrFolder | Out-Null

try {
    foreach ($file in $naturalEarthFiles) {
        Save-PinnedDownload -Url "$naturalEarth/$file.geojson" -Path (Join-Path $naturalEarthFolder "$file.geojson")
    }

    foreach ($package in $cldrPackages) {
        $archive = Join-Path $cldrFolder "$package.tgz"
        Save-PinnedDownload -Url "$registry/$package/-/$package-$CldrVersion.tgz" -Path $archive

        $target = Join-Path $cldrFolder $package
        New-Item -ItemType Directory -Path $target | Out-Null
        $file = [System.IO.File]::OpenRead($archive)
        try {
            $content = [System.IO.Compression.GZipStream]::new($file, [System.IO.Compression.CompressionMode]::Decompress)
            [System.Formats.Tar.TarFile]::ExtractToDirectory($content, $target, $false)
        }
        finally {
            $file.Dispose()
        }
    }

    $arguments = @($naturalEarthFolder, $cldrFolder, $repositoryRoot, $NaturalEarthVersion, $CldrVersion)
    if ($Format) {
        $arguments += '--format'
    }

    dotnet run $program -- @arguments
    if ($LASTEXITCODE -ne 0) {
        throw 'Building the world map data failed.'
    }
}
finally {
    Remove-Item -LiteralPath $workspace -Recurse -Force -ErrorAction SilentlyContinue
}
