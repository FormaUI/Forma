#!/usr/bin/env pwsh
#Requires -Version 7

<#
.SYNOPSIS
Rerun the browser checks a filter selects against a components host kept running between runs, building only what changed.

.DESCRIPTION
Inner-loop wrapper that runs the check loop by delegating to the Forma.Build module. Each run builds what the browser
checks and the hosts they start are built from that changed since the loop's last build, nothing where nothing did and
the checks' own project alone where a check alone changed, starts the components host again where its build changed,
and runs the checks against the host it keeps. The host stops itself once it has answered nothing for half an hour, and
-Stop stops it now. A filter selecting a check the loop doesn't serve, one reading a published host, the examples or a
web view, is refused, since browser.ps1 runs it.

.PARAMETER Filter
The checks to run, as dotnet test takes a filter, Runtime=server among its terms narrowing them to one runtime.

.PARAMETER Early
Also runs the component checks' early runs, server-early and webassembly-early.

.PARAMETER Visible
Opens a visible browser window rather than a headless one.

.PARAMETER Times
Repeats the checks on the host kept, continuing past a failure, and lists each check that failed with how many of the
runs that ran it failed it.

.PARAMETER Stop
Stops the components host the loop keeps, and does no more.

.EXAMPLE
./scripts/build/loop.ps1 -Filter 'FullyQualifiedName~MenusTests&Runtime=server'

.EXAMPLE
./scripts/build/loop.ps1 -Early -Filter 'FullyQualifiedName~PickersTests+ComboBox'

.EXAMPLE
./scripts/build/loop.ps1 -Stop
#>

[CmdletBinding(SupportsShouldProcess)]
param(
    [string] $Filter,
    [switch] $Early,
    [switch] $Visible,
    [ValidateRange(1, 10000)] [int] $Times = 1,
    [switch] $Stop
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

Import-Module (Join-Path $PSScriptRoot 'Forma.Build.psd1') -Force

$context = Initialize-BuildContext -RepositoryRoot (Split-Path -Parent (Split-Path -Parent $PSScriptRoot)) -RecordProgress

exit (Write-BuildSummary -Result @(Invoke-CheckLoop -Context $context -Filter $Filter -Early:$Early -Visible:$Visible -Times $Times -Stop:$Stop -WhatIf:$WhatIfPreference))
