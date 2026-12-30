#!/usr/bin/env pwsh
#Requires -Version 7

<#
.SYNOPSIS
List the .NET test projects and the browser checks a change set reaches, each with why, and the packages whose files it
can change, and run those test projects, check those packages' files and run the checks through the check loop where
asked.

.DESCRIPTION
Inner-loop wrapper that works out a change set's test projects and browser checks by delegating to the Forma.Build
module. The change set is what HEAD and the working tree hold since their common ancestor with the base.
A .NET test project is reached by a change inside a project it's built from, directly or through another, and by a
change to a file its tests read as source, at or under a path from the repository's root that the code of a test finding
the repository's folder names; a change to what the build reads reaches every test project, which the fast gate and the
landing's affected set run, so -Run runs none of them. A change to a component reaches the
components naming it and each check opening a page that uses any of them; a change that is no one component's reaches
every check opening a host built from it; the root build properties file changed in its version alone, and the list of
each package's files, reach the checks opening the example hosts; a change to what every check reads, or to anything
else the build reads, reaches every check; and a change to the build's own scripts reaches none.
The checks the loop doesn't serve, the web view's rows among them, are named with the browser.ps1 command that runs them.
A change set whose checks hold more than 50 facts and theories, or that reaches every check, has them run by the
landing's affected set, through the check map's Reached check, and -Run runs none of them.
A package of the solution's whose project file or one of its own properties or targets files changed, whose project
gained, lost or renamed any other file but code that compiles, or whose files in eng/package-files.txt changed, is
named too, and -Run packs it alone and checks its files against that list first, whether or not the checks run on one
machine.

.PARAMETER Base
The commit or branch the change set left, dev by default.

.PARAMETER Run
Runs the test projects named through test.ps1, checks the files of the packages named, then runs the checks chosen
through the check loop, loop.ps1, with the component checks' early runs, each once the one before it passes.

.PARAMETER Visible
Opens a visible browser window rather than a headless one, for the checks run.

.PARAMETER Times
Repeats the checks run, continuing past a failure.

.EXAMPLE
./scripts/build/affected.ps1

.EXAMPLE
./scripts/build/affected.ps1 -Base integration/28 -Run
#>

[CmdletBinding(SupportsShouldProcess)]
param(
    [string] $Base = 'dev',
    [switch] $Run,
    [switch] $Visible,
    [ValidateRange(1, 10000)] [int] $Times = 1
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

Import-Module (Join-Path $PSScriptRoot 'Forma.Build.psd1') -Force

$context = Initialize-BuildContext -RepositoryRoot (Split-Path -Parent (Split-Path -Parent $PSScriptRoot)) -RecordProgress

exit (Write-BuildSummary -Result @(Invoke-AffectedCheck -Context $context -Base $Base -Run:$Run -Visible:$Visible -Times $Times -WhatIf:$WhatIfPreference))
