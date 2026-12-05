#!/usr/bin/env pwsh
#Requires -Version 7

<#
.SYNOPSIS
Checks that every link and anchor the repository's Markdown documents give resolves.

.DESCRIPTION
Each document's links are read outside its fenced code blocks and its inline code, an image's among them, and so are
the targets its reference definitions give. A link to a path, relative to its document, holds where the file or folder
exists, and one with a fragment into a Markdown document where that document has a heading whose slug, as GitHub makes
it, or an explicit anchor, is the fragment; a fragment alone points into the document itself. A link to a web address
is the address's own to keep and isn't read. Every link that doesn't resolve is listed, with its document and line,
and any one fails the check.

The documents are every Markdown file under the folder checked but those under a folder whose name opens with a dot,
git's own and the sandbox among them, and the build's output, node_modules, bin, obj and artifacts.

.PARAMETER Path
The folder whose documents are checked, the repository's root by default.

.EXAMPLE
./scripts/Test-DocumentLink.ps1

.EXAMPLE
./scripts/Test-DocumentLink.ps1 -Path ./docs
#>

[CmdletBinding()]
param(
    [string] $Path = (Split-Path -Parent $PSScriptRoot)
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$root = (Resolve-Path -LiteralPath $Path).Path
$problems = [System.Collections.Generic.List[string]]::new()
$anchorCache = @{}

# The lines of a document outside its fenced code blocks, which hold neither headings nor links, each with its number.
function Get-ProseLine {
    param([string] $File)

    $fence = $null
    $lines = [System.IO.File]::ReadAllLines($File)
    $prose = [System.Collections.Generic.List[System.Tuple[int, string]]]::new()

    for ($index = 0; $index -lt $lines.Count; $index++) {
        $line = $lines[$index]
        $trimmed = $line.TrimStart()

        if ($trimmed.StartsWith('```', [System.StringComparison]::Ordinal) -or $trimmed.StartsWith('~~~', [System.StringComparison]::Ordinal)) {
            $marker = [regex]::Match($trimmed, '^(```+|~~~+)').Value

            if (-not $fence) {
                $fence = $marker
                continue
            }

            if ($marker.Length -ge $fence.Length -and $marker[0] -eq $fence[0] -and $trimmed.Trim().Trim($fence[0]) -eq '') {
                $fence = $null
                continue
            }
        }

        if (-not $fence) {
            $prose.Add([System.Tuple]::Create($index + 1, $line))
        }
    }

    , $prose
}

# The anchors GitHub gives a document: each heading's slug, numbered from the second time it repeats, and each
# explicit id or name.
function Get-Anchor {
    param([string] $File)

    if (-not $anchorCache.ContainsKey($File)) {
        $anchors = [System.Collections.Generic.HashSet[string]]::new([System.StringComparer]::Ordinal)
        $repeats = @{}

        foreach ($line in (Get-ProseLine -File $File)) {
            if ($line.Item2.TrimStart().StartsWith('#', [System.StringComparison]::Ordinal) -and $line.Item2 -match '^\s{0,3}#{1,6}\s+(.+?)\s*#*\s*$') {
                # A link reads as its text, and inline code as its content, a tag within it among it; any other tag isn't text.
                $text = [regex]::Replace(($Matches[1] -replace '!?\[([^\]]*)\]\([^)]*\)', '$1'), '`([^`]*)`|<[^>]+>', { param($match) if ($match.Groups[1].Success) { $match.Groups[1].Value } else { '' } })
                $slug = ($text.ToLowerInvariant() -replace '[^\p{L}\p{Mn}\p{Nd}\p{Pc} -]', '') -replace ' ', '-'
                $count = if ($repeats.ContainsKey($slug)) { $repeats[$slug] } else { 0 }
                $repeats[$slug] = $count + 1
                $null = $anchors.Add($(if ($count -eq 0) { $slug } else { "$slug-$count" }))
            }

            foreach ($match in $(if ($line.Item2.Contains('<a', [System.StringComparison]::Ordinal)) { [regex]::Matches($line.Item2, '<a\s+(?:id|name)="([^"]+)"') })) {
                $null = $anchors.Add($match.Groups[1].Value)
            }
        }

        $anchorCache[$File] = $anchors
    }

    $anchorCache[$File]
}

$excluded = '(^|[\\/])(\.[^\\/]+|node_modules|bin|obj|artifacts)[\\/]'
$documents = @(Get-ChildItem -LiteralPath $root -Filter '*.md' -File -Recurse -ErrorAction SilentlyContinue |
        Where-Object { [System.IO.Path]::GetRelativePath($root, $_.FullName) -notmatch $excluded } |
        Sort-Object FullName)
$linkCount = 0

foreach ($document in $documents) {
    $name = [System.IO.Path]::GetRelativePath($root, $document.FullName).Replace('\', '/')

    foreach ($line in (Get-ProseLine -File $document.FullName)) {
        # A line holding neither a link's closing bracket nor a reference definition gives no link.
        if ($line.Item2.IndexOf('](', [System.StringComparison]::Ordinal) -lt 0 -and $line.Item2.IndexOf(']:', [System.StringComparison]::Ordinal) -lt 0) {
            continue
        }

        # A link written inside inline code is text.
        $prose = $line.Item2 -replace '``[^`]*``|`[^`]*`', ''
        $targets = @(
            foreach ($match in [regex]::Matches($prose, '\]\((?<target><[^>]*>|[^)\s]+)(?:\s+"[^"]*")?\)')) { $match.Groups['target'].Value.Trim('<', '>') }
            if ($prose -match '^\s{0,3}\[[^\]]+\]:\s*(?<target>\S+)') { $Matches['target'].Trim('<', '>') }
        )

        foreach ($target in $targets) {
            $linkCount++

            if ($target -match '^[a-z][a-z0-9+.-]*:') {
                continue
            }

            $linkPath, $fragment = $target -split '#', 2
            $resolved = if ($linkPath) {
                [System.IO.Path]::GetFullPath((Join-Path $document.DirectoryName ([uri]::UnescapeDataString($linkPath))))
            }
            else {
                $document.FullName
            }

            if (-not (Test-Path -LiteralPath $resolved)) {
                $problems.Add("$($name):$($line.Item1) links to $target, and $linkPath doesn't exist")
            }
            elseif ($fragment -and $resolved.EndsWith('.md', [System.StringComparison]::OrdinalIgnoreCase) -and -not (Get-Anchor -File $resolved).Contains([uri]::UnescapeDataString($fragment))) {
                $problems.Add("$($name):$($line.Item1) links to $target, and its document has no heading or anchor #$fragment")
            }
        }
    }
}

foreach ($problem in $problems) {
    Write-Host "  $problem"
}

Write-Host ("Checked {0} documents and the {1} links they give: {2}." -f $documents.Count, $linkCount, $(if ($problems.Count -eq 0) { 'every one resolves' } else { "$($problems.Count) don't resolve" }))

exit $(if ($problems.Count -eq 0) { 0 } else { 1 })
