#!/usr/bin/env pwsh
#Requires -Version 7

<#
.SYNOPSIS
Prints the items of the check map's Reached check that the paths given reach, as its select command.

.DESCRIPTION
The check map, .config/checks.json, names this as the Reached check's select command, which Dev-Workflows'
Get-AffectedSet and Invoke-AffectedSet run with a change's paths. It prints one line of JSON:

- selection, the items Get-ReachedSelection names for the paths, in the order the check runs them;
- whole, false, since the selection places every path it's given;
- count, the number of items.

It gives no digest of each item's inputs, so an item's pass counts only where nothing the repository holds changed
since it was recorded. The root build properties file's version is compared at the common ancestor with the remote's
dev, the base the affected set is counted from.

.PARAMETER Path
The changed paths, relative to the repository's root.

.EXAMPLE
./scripts/build/select.ps1 -Path src/Blazor/Forma.Blazor/Components/Inputs/FormaTextBox.razor
#>

[CmdletBinding()]
param([Parameter(Mandatory)] [AllowEmptyCollection()] [string[]] $Path)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

Import-Module (Join-Path $PSScriptRoot 'Forma.Build.psd1') -Force

$context = Initialize-BuildContext -RepositoryRoot (Split-Path -Parent (Split-Path -Parent $PSScriptRoot))
$selection = @(Get-ReachedSelection -Context $context -ChangedPath $Path -Base 'origin/dev' | ForEach-Object Name)

ConvertTo-Json -InputObject ([ordered]@{ selection = $selection; whole = $false; count = $selection.Count }) -Compress

exit 0
