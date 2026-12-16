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
The asset is written compact unless -Format asks for it indented.
.PARAMETER NaturalEarthVersion
The Natural Earth release to read, such as 5.1.2.
.PARAMETER CldrVersion
The CLDR release to read, such as 49.0.0.
.PARAMETER Format
Writes the asset indented, for a person reviewing it.
.EXAMPLE
./scripts/Update-WorldMapData.ps1
.EXAMPLE
./scripts/Update-WorldMapData.ps1 -NaturalEarthVersion 5.1.2 -CldrVersion 49.0.0 -Format
.LINK
docs/world-map-design.md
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

if (-not $PSCmdlet.ShouldProcess($outputs -join ', ', "Write the countries of Natural Earth $NaturalEarthVersion and CLDR $CldrVersion")) {
    return
}

$workspace = Join-Path $repositoryRoot '.sandbox' 'tmp' "forma-world-map-$([guid]::NewGuid().ToString('N'))"
$naturalEarthFolder = Join-Path $workspace 'natural-earth'
$cldrFolder = Join-Path $workspace 'cldr'
New-Item -ItemType Directory -Path $naturalEarthFolder, $cldrFolder | Out-Null

try {
    foreach ($file in $naturalEarthFiles) {
        $url = "$naturalEarth/$file.geojson"
        Write-Host "Reading $url"
        Invoke-WebRequest -Uri $url -OutFile (Join-Path $naturalEarthFolder "$file.geojson")
    }

    foreach ($package in $cldrPackages) {
        $url = "$registry/$package/-/$package-$CldrVersion.tgz"
        Write-Host "Reading $url"

        $archive = Join-Path $cldrFolder "$package.tgz"
        Invoke-WebRequest -Uri $url -OutFile $archive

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
