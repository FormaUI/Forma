#!/usr/bin/env pwsh
#Requires -Version 7

<#
.SYNOPSIS
Build the browser checks and their hosts once, and drive them in a browser.

.DESCRIPTION
Inner-loop wrapper that runs the browser check by delegating to the Forma.Build module. This is the same step
build.ps1 runs, headless as the gate runs it unless -Visible opens a window to watch, and on the attached Android
device or emulator too where -Android asks for it.

.PARAMETER Android
Also checks every component in the Android check host's web view, on the attached Android device or emulator.

.PARAMETER Visible
Opens a visible browser window rather than a headless one.

.PARAMETER Early
Also runs the component checks' early runs, server-early and webassembly-early, which hold back the Forma scripts a
component imports as it attaches while the check acts.

.PARAMETER Filter
Narrows the examples' smoke checks and the browser checks, as dotnet test takes a filter, Runtime=server among its
terms narrowing them to one runtime. A filter that selects no check is refused before anything is published, and a
filtered run starts the host and the components host from the one build the run makes, publishing only what the
checks it selects read as published files: the full client for the culture checks, every host, into emptied
folders, for a download check, the example hosts for the smoke checks and every check that opens an example, and
the WebView check host for checks in the web view.

.PARAMETER Times
Repeats the checks on the hosts the run built or published once, continuing past a failure, and lists each check that failed with how
many of the runs that ran it failed it.

.PARAMETER LoadWith
Test projects run over and over while the checks run, so a check that fails only on a busy machine fails here too.
They run from the output already on disk, so they are built first, as compile.ps1 builds them, and a project
that isn't built is refused before anything is built for the checks.

.PARAMETER Publish
Builds the checks and publishes every host an unfiltered run publishes, into emptied folders, archives them with what a
share reads beside them in artifacts/browser/shared-build.tar, and runs nothing: the build that the shares of a run
split across machines run on.

.PARAMETER Shard
Runs one share of the browser checks, as share/shares, such as 2/5, on the checks' build and the hosts' publishes
already on disk, as -Publish leaves them, unpacking its archive first where it is handed over, building and publishing
nothing. Each share takes whole classes of checks, the largest first, each to the share holding the fewest checks so
far, so every machine splits one list the same way; together the shares run every check but the ones opening an
example, which -Examples runs. With -Android, a share builds as a filtered run does, its check host untrimmed, and runs
its share of the Android checks alone on the Android environment's emulator.

.PARAMETER Examples
Packs the solution, publishes the example hosts from its packages, lints their locales where the Blazor Hybrid
examples publish, and runs the examples' smoke checks and the checks of the example hosts, and does no more.

.PARAMETER PackageProperties
The MSBuild arguments the examples' pack of the solution takes, where the run packs it: those Dev-Workflows' release pass
gives to pack each package at the version its release decided, or the one naming the file of each package's baseline
the Linux tier's host writes.

.PARAMETER PackageVersions
The package-versions.json Dev-Workflows' comparison pass wrote, listing each package's version in the release. A
package it lists at another version than the one the repository declares is carried forward: its rebuild is removed
once the packages' files are checked, and the example hosts restore it as it was published. The example hosts restore
each of Forma's packages at the version it lists. Only -Examples takes it.

.EXAMPLE
./scripts/build/browser.ps1

.EXAMPLE
./scripts/build/browser.ps1 -Visible

.EXAMPLE
./scripts/build/browser.ps1 -Android
.EXAMPLE
./scripts/build/browser.ps1 -Filter 'FullyQualifiedName~ComposerTests&Runtime=server'
.EXAMPLE
./scripts/build/browser.ps1 -Early -Filter 'FullyQualifiedName~InputsTests'
.EXAMPLE
./scripts/build/browser.ps1 -Filter 'FullyQualifiedName~ComposerTests' -Times 5
.EXAMPLE
./scripts/build/browser.ps1 -Filter 'FullyQualifiedName~WindowsTests' -Times 10 -LoadWith Forma.Blazor.BUnit.Tests
.EXAMPLE
./scripts/build/browser.ps1 -Publish
.EXAMPLE
./scripts/build/browser.ps1 -Shard 2/5
#>

[CmdletBinding(SupportsShouldProcess)]
param(
    [switch] $Android,
    [switch] $Visible,
    [switch] $Early,
    [string] $Filter,
    [ValidateRange(1, 10000)] [int] $Times = 1,
    [string[]] $LoadWith,
    [switch] $Publish,
    [string] $Shard,
    [switch] $Examples,
    [string[]] $PackageProperties,
    [string] $PackageVersions
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

Import-Module (Join-Path $PSScriptRoot 'Forma.Build.psd1') -Force

$context = Initialize-BuildContext -RepositoryRoot (Split-Path -Parent (Split-Path -Parent $PSScriptRoot)) -RecordProgress

exit (Write-BuildSummary -Result @(Test-BrowserCheck -Context $context -Android:$Android -Visible:$Visible -Early:$Early -Filter $Filter -Times $Times -LoadWith $LoadWith -Publish:$Publish -Shard $Shard -Examples:$Examples -PackageProperties $PackageProperties -PackageVersions $PackageVersions -WhatIf:$WhatIfPreference))
