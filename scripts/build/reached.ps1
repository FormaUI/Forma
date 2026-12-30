#!/usr/bin/env pwsh
#Requires -Version 7

<#
.SYNOPSIS
Runs the items of the check map's Reached check: what a change reaches of the gate beyond the fast gate, on this machine
and in the Linux tier.

.DESCRIPTION
The check map, .config/checks.json, names this as the Reached check's script. Dev-Workflows' Invoke-AffectedSet runs
it with the items select.ps1 printed for a change, after the fast gate, so it runs on the build the fast gate left. It
runs the items in order up to the first step that fails, as Invoke-ReachedSelection sets out, and fails where one failed.

.PARAMETER Selection
The items, as select.ps1 names them. Without them, every item runs.

.EXAMPLE
./scripts/build/reached.ps1 -Selection format, tests/Forma.Blazor.Integration.Tests

.EXAMPLE
./scripts/build/reached.ps1 -WhatIf
#>

[CmdletBinding(SupportsShouldProcess)]
param([string[]] $Selection)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

Import-Module (Join-Path $PSScriptRoot 'Forma.Build.psd1') -Force

$context = Initialize-BuildContext -RepositoryRoot (Split-Path -Parent (Split-Path -Parent $PSScriptRoot)) -RecordProgress

exit (Write-BuildSummary -Result @(Invoke-ReachedSelection -Context $context -Selection $Selection -WhatIf:$WhatIfPreference))
