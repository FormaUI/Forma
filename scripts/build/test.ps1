#!/usr/bin/env pwsh
#Requires -Version 7

<#
.SYNOPSIS
Run the tests — the solution's, the browser scripts', or both.

.DESCRIPTION
Inner-loop wrapper that runs the tests by delegating to the Forma.Build module. Narrowing to one project
is what makes the loop fast: the whole gate is about two and a half minutes, of which the format check
alone is half, while one project is a few seconds.

Repeating a run is for hunting a test that fails sometimes. Every iteration runs whatever the ones before
it did and the run continues past a failure, so an intermittent failure surfaces as a rate rather than as
a single result that happened to go either way. Other test projects running beside it load the machine, as
a busy build agent is.

Shuffling the script tests is for finding a test that passes only after the one written before it: each
file's tests run in an order of the seed's, which the runner reports, and the same seed runs them in the
same order again.

.PARAMETER Target
Which tests to run: DotNet, Scripts, or All (default). -Project, -Filter, -NoBuild, -Times and -LoadWith
shape the .NET run, so they have nothing to say about the script tests, and -Shuffle and -Seed shape the
script run, so they have nothing to say about the .NET tests.

.PARAMETER Project
The test projects to run instead of the solution, each named rather than spelled out as a path. A partial
name is enough where it matches one project.

.PARAMETER Filter
Narrows which tests run, as dotnet test takes it. A filter that runs no test fails the run.

.PARAMETER NoBuild
Runs against the output already on disk rather than building first. For a run that follows a build, such
as one straight after compile.ps1 or build.ps1.

.PARAMETER Times
Repeats the run, continuing past a failure, so that a test failing sometimes shows as a rate.

.PARAMETER LoadWith
Test projects run over and over while the runs last, so a test that fails only on a busy machine fails
here too. They run from the output already on disk, so this takes -NoBuild after a build, and a project that
isn't built is refused before any run.

.PARAMETER Shuffle
Runs the tests of each script test file in a shuffled order, on the seed -Seed names or on one the runner
picks and reports.

.PARAMETER Seed
The seed a shuffled run orders each file's tests by, such as one a shuffled run reported, which runs them in
that run's order again. It takes -Shuffle.

.EXAMPLE
./scripts/build/test.ps1

.EXAMPLE
./scripts/build/test.ps1 -Project Forma.Framework.Sanitization.Tests

.EXAMPLE
./scripts/build/test.ps1 DotNet -Project Forma.Framework.Sanitization.Tests, Forma.Blazor.BUnit.Tests

.EXAMPLE
./scripts/build/test.ps1 -Filter 'FullyQualifiedName~Glyph' -NoBuild -Times 40

.EXAMPLE
./scripts/build/test.ps1 -Project DataView -NoBuild -Times 30 -LoadWith Forma.Blazor.Tests, Blazor.Explorer

.EXAMPLE
./scripts/build/test.ps1 -Target Scripts

.EXAMPLE
./scripts/build/test.ps1 -Target Scripts -Shuffle -Seed 4
#>

[CmdletBinding(SupportsShouldProcess)]
param(
    [Parameter(Position = 0)]
    [ValidateSet('All', 'DotNet', 'Scripts')]
    [string] $Target = 'All',

    [string[]] $Project,

    [string] $Filter,

    [switch] $NoBuild,

    [ValidateRange(1, 10000)]
    [int] $Times = 1,

    [string[]] $LoadWith,

    [switch] $Shuffle,

    [ValidateRange(0, [long]::MaxValue)]
    [Nullable[long]] $Seed
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

# An argument the chosen target never reads is refused rather than ignored, so a run narrowed by something
# that has no say in it does not quietly test everything instead.
if ($Target -eq 'Scripts' -and ($Project -or $Filter -or $NoBuild -or $Times -gt 1 -or $LoadWith)) {
    throw '-Project, -Filter, -NoBuild, -Times and -LoadWith have nothing to say about the script tests.'
}

if ($Target -eq 'DotNet' -and ($Shuffle -or $null -ne $Seed)) {
    throw '-Shuffle and -Seed have nothing to say about the .NET tests.'
}

if ($null -ne $Seed -and -not $Shuffle) {
    throw '-Seed orders a shuffled run, so it takes -Shuffle.'
}

Import-Module (Join-Path $PSScriptRoot 'Forma.Build.psd1') -Force

$context = Initialize-BuildContext -RepositoryRoot (Split-Path -Parent (Split-Path -Parent $PSScriptRoot)) -RecordProgress
$results = [System.Collections.Generic.List[psobject]]::new()

if ($Target -in 'All', 'DotNet') {
    $results.Add((Test-Solution -Context $context -Project $Project -Filter $Filter -NoBuild:$NoBuild -Times $Times -LoadWith $LoadWith -WhatIf:$WhatIfPreference))
}

if ($Target -in 'All', 'Scripts') {
    $results.AddRange([psobject[]]@(Test-BrowserScript -Context $context -Shuffle:$Shuffle -Seed $Seed -WhatIf:$WhatIfPreference))
}

exit (Write-BuildSummary -Result @($results))
