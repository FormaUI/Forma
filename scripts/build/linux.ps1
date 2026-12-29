#!/usr/bin/env pwsh
#Requires -Version 7

<#
.SYNOPSIS
Run the browser checks, a test project or the fast gate on Linux, in a container, from the working tree as it stands.

.DESCRIPTION
The Linux tier, which finds a failure only Linux shows in minutes rather than in CI. It delegates to the Forma.Build
module, which runs browser.ps1, test.ps1 or build.ps1 Fast in a container of Microsoft's Playwright image for .NET at
the tag of the checks' Playwright package, sized as CI's Linux runner, four cores and 16 GB, once the machine has
room. The working tree is copied in, uncommitted changes among it, so nothing is built into the Windows build's
output, and synced into a copy a Docker volume keeps for this working tree with its build output beside it,
the copy made to match the tree exactly, so the build is incremental. The SDK global.json pins is installed into
another volume once and NuGet's packages are kept in a third, so a later run starts from them. The run's progress
shows in this run's progress feed as it goes, and the
browser checks' results are written to artifacts/browser/results, as a Windows run writes them. The container is
removed however the run ends, and the volumes and the image are kept. As a run starts, it removes the build volume of
each working tree git no longer lists, and the .NET volume and the image of each Playwright tag no listed working tree
names. It needs Docker.

.PARAMETER Browser
Runs the browser checks, as browser.ps1 does.

.PARAMETER Project
Runs one test project, named rather than spelled out as a path, as test.ps1 DotNet -Project does. A partial name is
enough where it matches one project.

.PARAMETER Fast
Runs the fast gate, as build.ps1 Fast does.

.PARAMETER Filter
Narrows the browser checks, or the test project's tests, as dotnet test takes a filter.

.PARAMETER Early
Also runs the component checks' early runs, as browser.ps1 -Early does.

.PARAMETER Times
Repeats the browser checks on the hosts the run built once, continuing past a failure, as browser.ps1 -Times does.

.EXAMPLE
./scripts/build/linux.ps1 -Browser -Filter 'FullyQualifiedName~TransferTests'

.EXAMPLE
./scripts/build/linux.ps1 -Browser -Early -Filter 'FullyQualifiedName~InputsTests' -Times 5

.EXAMPLE
./scripts/build/linux.ps1 -Project Forma.Framework.Input.Tests

.EXAMPLE
./scripts/build/linux.ps1 -Fast
#>

[CmdletBinding(SupportsShouldProcess)]
param(
    [Parameter(Mandatory, ParameterSetName = 'Browser')] [switch] $Browser,
    [Parameter(Mandatory, ParameterSetName = 'Project')] [string] $Project,
    [Parameter(Mandatory, ParameterSetName = 'Fast')] [switch] $Fast,
    [Parameter(ParameterSetName = 'Browser')] [Parameter(ParameterSetName = 'Project')] [string] $Filter,
    [Parameter(ParameterSetName = 'Browser')] [switch] $Early,
    [Parameter(ParameterSetName = 'Browser')] [ValidateRange(1, 10000)] [int] $Times = 1
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

Import-Module (Join-Path $PSScriptRoot 'Forma.Build.psd1') -Force

$context = Initialize-BuildContext -RepositoryRoot (Split-Path -Parent (Split-Path -Parent $PSScriptRoot)) -RecordProgress
$run = @{ Context = $context; WhatIf = $WhatIfPreference }

switch ($PSCmdlet.ParameterSetName) {
    'Browser' { $run += @{ Browser = $true; Filter = $Filter; Early = $Early; Times = $Times } }
    'Project' { $run += @{ Project = $Project; Filter = $Filter } }
    'Fast' { $run += @{ Fast = $true } }
}

exit (Write-BuildSummary -Result @(Test-LinuxCheck @run))
