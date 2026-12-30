#!/usr/bin/env pwsh
#Requires -Version 7

<#
.SYNOPSIS
Checks that the build entry point and its wrappers do what each of them says it does.

.DESCRIPTION
The build decides what runs, and nothing else checks that decision. A step that quietly ran nothing and
reported success would look exactly like a step that passed, which is how the task programs came to be
unbuilt for weeks while the gate said it was building them.

Every case runs one of the scripts with -WhatIf, so the actions describe themselves without doing anything, and
asserts what the run named and what it left out. The cases that expect a refusal assert that too, since
an argument silently ignored is a run narrowed in a way nobody asked for.

.PARAMETER Detailed
Prints each case's output, including the ones that passed.

.PARAMETER ReportPath
Writes each check's outcome to this CTRF report, which the nightly report reads to name a check that failed.

.EXAMPLE
./scripts/build/build.tests.ps1

.EXAMPLE
./scripts/build/build.tests.ps1 -Detailed

.EXAMPLE
./scripts/build/build.tests.ps1 -ReportPath artifacts/gate/build-cases.json
#>

[CmdletBinding()]
param(
    [switch] $Detailed,
    [string] $ReportPath
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$repositoryRoot = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)

# What this machine can run decides what a full run does, so the cases ask the build's own probe rather than
# deciding it for themselves.
Import-Module (Join-Path $PSScriptRoot 'Forma.Build.psd1') -Force
$platformContext = Initialize-BuildContext -RepositoryRoot $repositoryRoot

# The trees the cases below make for the purpose go where a run's temporary folders go.
$temporaryFolder = $platformContext.TemporaryFolder
$platforms = @(Get-PlatformCheck -Context $platformContext)
$webView = $platforms | Where-Object { $_.Name -eq 'webview' }
$android = $platforms | Where-Object { $_.Name -eq 'android' }
$androidEnvironment = Get-AndroidEnvironment -Context $platformContext

# The seed the gate's shuffled run of the script tests takes, the first eight hexadecimal digits of the commit checked.
$commitSeed = [Convert]::ToInt64("$(git -C $repositoryRoot rev-parse HEAD)".Substring(0, 8), 16)

# The Linux tier's image, Playwright's for .NET at the checks' Playwright version, and the SDK global.json pins.
[xml] $packageVersions = Get-Content -LiteralPath (Join-Path $repositoryRoot 'Directory.Packages.props') -Raw
$linuxImage = "mcr.microsoft.com/playwright/dotnet:v$($packageVersions.SelectSingleNode("//PackageVersion[@Include='Microsoft.Playwright']").Version)-noble"
$linuxSdk = (Get-Content -LiteralPath (Join-Path $repositoryRoot 'global.json') -Raw | ConvertFrom-Json).sdk.version
$linuxNode = [regex]::Match((Get-Content -LiteralPath (Join-Path $repositoryRoot '.github' 'workflows' 'fast.yml') -Raw), "node-version:\s*'?(?<major>\d+)").Groups['major'].Value
$devWorkflowsTag = "v$((Get-Content -LiteralPath (Join-Path $repositoryRoot '.claude' 'dev-workflows.json') -Raw | ConvertFrom-Json).release)"

# Each case names the script it runs, the arguments it runs it with, whether the run should succeed, and
# what its output must and must not mention. Adding a case is adding a row.
$cases = @(
    @{ Name = 'the gate runs every step'; Script = 'build.ps1'; Arguments = @(); Expect = @('-- documents', '-- build', '-- test', '-- format', '-- tasks', '-- tooling', '-- locales', '-- scripts', '-- shuffle', '-- browser') }
    @{ Name = 'the gate checks the documents through the Dev-Workflows release the repository follows, against the documentation standard, each document a package ships pinned at the release the repository declares'; Script = 'build.ps1'; Arguments = @('Fast'); Expect = @('-- documents', 'and the documents against the documentation standard', "each of the $(@(Get-ShippedDocument -RepositoryRoot $repositoryRoot).Count) documents the packages ship linking into FormaUI/Forma at v$($platformContext.Version)", "through the documents check of Dev-Workflows $devWorkflowsTag") }
    @{ Name = 'the gate runs the tests on the build it has just made'; Script = 'build.ps1'; Arguments = @('DotNet'); Expect = @('dotnet test, on the build already on disk') }
    @{ Name = 'the gate narrowed to .NET leaves the script tests and the browser out'; Script = 'build.ps1'; Arguments = @('DotNet'); Expect = @('-- documents', '-- build', '-- tasks', '-- tooling', '-- locales'); Reject = @('-- scripts', '-- shuffle', '-- browser') }
    @{ Name = 'the gate narrowed to scripts leaves the solution out'; Script = 'build.ps1'; Arguments = @('Scripts'); Expect = @('-- scripts'); Reject = @('-- documents', '-- build', '-- format', '-- browser') }
    @{ Name = 'the gate runs the script tests in their order, then shuffled on the seed of the commit checked'; Script = 'build.ps1'; Arguments = @('Scripts'); Expect = @('-- scripts', '-- shuffle', "each file's tests shuffled on seed $commitSeed") }
    @{ Name = 'the gate narrowed to the browser runs the browser check alone'; Script = 'build.ps1'; Arguments = @('Browser'); Expect = @('-- browser', 'drive them in a browser'); Reject = @('-- build', '-- scripts', '-- shuffle') }
    @{ Name = 'a clean on its own does not run the gate'; Script = 'build.ps1'; Arguments = @('-Clean'); Expect = @('-- clean'); Reject = @('-- build', '-- test') }
    @{ Name = 'a clean with a target cleans and then gates'; Script = 'build.ps1'; Arguments = @('All', '-Clean'); Expect = @('-- clean', '-- build', '-- scripts') }
    @{ Name = 'a target that does not exist is refused'; Script = 'build.ps1'; Arguments = @('Everything'); Fails = $true }
    @{ Name = 'the fast gate builds the solution and the task programs, runs the unit and bUnit suites from that build, the script tests and the task programs tests, and does no more'; Script = 'build.ps1'; Arguments = @('Fast'); Expect = @('-- documents', "check every link and anchor the repository's Markdown documents give", '-- build', '-- test', 'the unit and bUnit suites, on the build already on disk', '-- scripts', '-- tasks', 'dotnet build, each entry point, then dotnet run, each test program'); Reject = @('-- format', '-- tooling', '-- locales', '-- browser', '-- shuffle', 'not run') }
    @{ Name = 'the gate runs the build cases with the scripts contracts'; Script = 'build.ps1'; Arguments = @(); Expect = @('-- tooling', "then run the build's own cases") }
    if ($android.CanRun) {
        @{ Name = 'the gate drives Android on its environment''s emulator where the environment is installed'; Script = 'build.ps1'; Arguments = @(); Expect = @("then the components on the Android environment's emulator, $($androidEnvironment.Serial)", '-- mobile'); Reject = @('android    not run') }
    }
    else {
        @{ Name = 'the gate names the Android checks it could not run, with the command that runs them'; Script = 'build.ps1'; Arguments = @(); Expect = @('android    not run', $android.Reason, 'platform check'); Reject = @('-- mobile') }
    }
    if ($webView.CanRun) {
        @{ Name = 'the gate runs the WebView2 checks on Windows'; Script = 'build.ps1'; Arguments = @(); Reject = @('webview    not run') }
    }
    else {
        @{ Name = 'the gate names the WebView2 checks it could not run away from Windows'; Script = 'build.ps1'; Arguments = @(); Expect = @('webview    not run', $webView.Reason) }
    }

    @{ Name = 'compile builds and does no more'; Script = 'compile.ps1'; Arguments = @(); Expect = @('-- build'); Reject = @('-- test', '-- format') }
    @{ Name = 'compile builds nothing where the build on disk is the solution''s passing build of what the working tree holds'; Script = 'compile.ps1'; Arguments = @(); Expect = @('dotnet build, unless the build on disk is the solution''s build of what the working tree holds, which passed') }
    @{ Name = 'format checks formatting and does no more'; Script = 'format.ps1'; Arguments = @(); Expect = @('-- format'); Reject = @('-- build', '-- test') }
    @{ Name = 'tasks builds the task programs and does no more'; Script = 'tasks.ps1'; Arguments = @(); Expect = @('-- tasks'); Reject = @('-- build', '-- test') }
    @{ Name = 'tasks runs each test program once every entry point has built'; Script = 'tasks.ps1'; Arguments = @(); Expect = @('then dotnet run, each test program') }
    @{ Name = 'browser drives the browser check and does no more'; Script = 'browser.ps1'; Arguments = @(); Expect = @('-- browser'); Reject = @('-- build', '-- test', 'in a visible browser window', 'Android', 'early runs') }
    @{ Name = 'a visible browser check says so'; Script = 'browser.ps1'; Arguments = @('-Visible'); Expect = @('-- browser', 'in a visible browser window') }
    @{ Name = 'an early browser check runs the component checks'' early runs'; Script = 'browser.ps1'; Arguments = @('-Early'); Expect = @('-- browser', "with the component checks' early runs") }
    @{ Name = 'browser runs the examples smoke checks and the locale file format checks ahead of the browser check'; Script = 'browser.ps1'; Arguments = @(); Expect = @('-- browser', "then run the examples' smoke checks and the locale file format checks and drive them in a browser") }
    @{ Name = 'a browser check on Android builds the Android check host and drives the components on the environment''s emulator'; Script = 'browser.ps1'; Arguments = @('-Android'); Expect = @('-- browser', 'dotnet build the Android check host', "then the components on the Android environment's emulator, $($androidEnvironment.Serial), in a run of their own"); Reject = @('untrimmed') }
    @{ Name = 'a filtered browser check on Android builds the Android check host untrimmed'; Script = 'browser.ps1'; Arguments = @('-Android', '-Filter', 'Runtime=android'); Expect = @('dotnet build the Android check host untrimmed, with no ReadyToRun images, as a plain package') }
    @{ Name = 'a filtered browser check says what it is filtered by'; Script = 'browser.ps1'; Arguments = @('-Filter', 'FullyQualifiedName~ComposerTests'); Expect = @('-- browser', 'filtered by FullyQualifiedName~ComposerTests') }
    @{ Name = 'a repeated browser check says how many times'; Script = 'browser.ps1'; Arguments = @('-Times', '3'); Expect = @('-- browser', '3 times') }
    @{ Name = 'the browser check builds its checks and hosts once and publishes the hosts from that build'; Script = 'browser.ps1'; Arguments = @(); Expect = @('dotnet build the browser checks, the examples'' smoke checks, the locale file format checks and the hosts they start, once', 'dotnet publish the host and the components host from that build, and the full client'); Reject = @('start the host and the components host from that build') }
    @{ Name = 'a filtered browser check starts its hosts from the one build, publishing only what its checks read as files'; Script = 'browser.ps1'; Arguments = @('-Filter', 'FullyQualifiedName~ComposerTests'); Expect = @('start the host and the components host from that build', 'dotnet publish the full client where a check selected serves it as files'); Reject = @('dotnet publish the host and the components host from that build') }
    @{ Name = 'a browser check under load names the projects loading it'; Script = 'browser.ps1'; Arguments = @('-LoadWith', 'Blazor.Explorer'); Expect = @('under load from Forma.Blazor.Explorer.BUnit.Tests') }
    @{ Name = 'a browser check under load from a project that matches nothing is refused'; Script = 'browser.ps1'; Arguments = @('-LoadWith', 'NoSuchProject'); Fails = $true; Expect = @('No test project matches') }
    @{ Name = 'a browser check repeated no times is refused'; Script = 'browser.ps1'; Arguments = @('-Times', '0'); Fails = $true }
    if ($IsWindows) {
        @{ Name = 'the browser check publishes the WebView check host on Windows'; Script = 'browser.ps1'; Arguments = @(); Expect = @('and the WebView check host') }
        @{ Name = 'the browser check publishes the Blazor Hybrid example hosts on Windows'; Script = 'browser.ps1'; Arguments = @(); Expect = @('the Blazor Hybrid ones among them') }
        @{ Name = 'the browser check lints the examples'' locales on Windows once it has published every example'; Script = 'browser.ps1'; Arguments = @(); Expect = @("the Blazor Hybrid ones among them, and dotnet locali over the examples' solution, then run the examples' smoke checks") }
    }
    else {
        @{ Name = 'the browser check leaves the WebView check host out where WebView2 cannot run'; Script = 'browser.ps1'; Arguments = @(); Reject = @('WebView check host') }
        @{ Name = 'the browser check leaves the Blazor Hybrid example hosts out where WebView2 cannot run'; Script = 'browser.ps1'; Arguments = @(); Reject = @('Blazor Hybrid') }
        @{ Name = 'the browser check leaves the examples'' locale lint out where the Blazor Hybrid examples do not publish'; Script = 'browser.ps1'; Arguments = @(); Reject = @('dotnet locali') }
    }
    @{ Name = 'a filtered browser check leaves the examples'' locale lint out'; Script = 'browser.ps1'; Arguments = @('-Filter', 'FullyQualifiedName~ComposerTests'); Expect = @('-- browser'); Reject = @('dotnet locali') }
    @{ Name = 'a browser check that publishes alone builds and publishes every host into emptied folders, and runs nothing'; Script = 'browser.ps1'; Arguments = @('-Publish'); Expect = @('dotnet publish the host and the components host from that build, and the full client', 'into emptied folders, archive them with the checks'' build', 'for the shares, and run nothing'); Reject = @('dotnet pack', "then run the examples' smoke checks", 'drive them') }
    @{ Name = 'a browser check that publishes alone refuses a filter'; Script = 'browser.ps1'; Arguments = @('-Publish', '-Filter', 'FullyQualifiedName~ComposerTests'); Fails = $true; Expect = @('runs no check') }
    @{ Name = 'a share of the browser check runs on what is on disk, building and publishing nothing'; Script = 'browser.ps1'; Arguments = @('-Shard', '2/5'); Expect = @('run share 2 of 5 of the browser checks', 'building and publishing nothing'); Reject = @('dotnet build the browser checks', 'dotnet publish', 'dotnet pack') }
    @{ Name = 'a share past the number of shares is refused'; Script = 'browser.ps1'; Arguments = @('-Shard', '6/5'); Fails = $true; Expect = @("doesn't exist") }
    @{ Name = 'a share written as anything but share/shares is refused'; Script = 'browser.ps1'; Arguments = @('-Shard', 'two'); Fails = $true }
    @{ Name = 'the examples'' part packs the solution and runs the examples'' checks alone'; Script = 'browser.ps1'; Arguments = @('-Examples'); Expect = @('dotnet pack the solution', 'publish the example hosts from it', "then run the examples' smoke checks, the locale file format checks and the checks of the example hosts"); Reject = @('dotnet publish the host and the components host', 'the components in Playwright') }
    @{ Name = 'two parts of a split browser check at once are refused'; Script = 'browser.ps1'; Arguments = @('-Publish', '-Examples'); Fails = $true; Expect = @('give one') }
    @{ Name = 'a release''s package versions outside the examples'' part are refused'; Script = 'browser.ps1'; Arguments = @('-PackageVersions', 'package-versions.json'); Fails = $true; Expect = @('which only -Examples packs') }
    @{ Name = 'a release''s package versions that can''t be read are refused before anything builds'; Script = 'browser.ps1'; Arguments = @('-Examples', '-PackageVersions', 'missing-package-versions.json'); Fails = $true; Expect = @("can't be read"); Reject = @('dotnet pack the solution') }
    @{ Name = 'a share on Android builds its check host untrimmed and runs its share of the Android checks alone'; Script = 'browser.ps1'; Arguments = @('-Shard', '1/2', '-Android'); Expect = @('dotnet build the Android check host untrimmed', 'then run share 1 of 2 of the Android checks'); Reject = @('building and publishing nothing') }
    @{ Name = 'a publish alone on Android is refused'; Script = 'browser.ps1'; Arguments = @('-Publish', '-Android'); Fails = $true; Expect = @('neither -Publish nor -Examples takes') }
    @{ Name = 'the loop builds what changed and runs the checks a filter selects against the host it keeps'; Script = 'loop.ps1'; Arguments = @('-Filter', 'FullyQualifiedName~MenusTests'); Expect = @('-- loop', "changed since the loop's last build", 'keep it running between runs', 'filtered by FullyQualifiedName~MenusTests'); Reject = @('early runs', 'visible') }
    @{ Name = 'an early loop with its window says so'; Script = 'loop.ps1'; Arguments = @('-Filter', 'Runtime=server', '-Early', '-Visible', '-Times', '3'); Expect = @("with the component checks' early runs", 'in a visible browser window', '3 times') }
    @{ Name = 'a loop with no filter is refused'; Script = 'loop.ps1'; Arguments = @(); Fails = $true; Expect = @('browser.ps1 runs them all') }
    @{ Name = 'the loop stops the host it keeps and does no more'; Script = 'loop.ps1'; Arguments = @('-Stop'); Expect = @('-- loop', 'stop the components host the check loop keeps'); Reject = @('run the checks') }
    @{ Name = 'a stop given a run to make is refused'; Script = 'loop.ps1'; Arguments = @('-Stop', '-Filter', 'Runtime=server'); Fails = $true; Expect = @('nothing to say about a run') }
    @{ Name = 'affected lists the checks a change set reaches and runs none'; Script = 'affected.ps1'; Arguments = @(); Expect = @('-- affected', 'since dev reaches, each with why'); Reject = @('-- loop') }
    @{ Name = 'affected names the base the change set left'; Script = 'affected.ps1'; Arguments = @('-Base', 'main'); Expect = @('since main reaches') }
    @{ Name = 'affected runs the test projects it lists, checks the files of the packages it lists, then runs what it lists through the loop, with the early runs'; Script = 'affected.ps1'; Arguments = @('-Run', '-Times', '2'); Expect = @('-- affected', 'and the packages whose files it can change', "then run those test projects, check those packages' files against eng/package-files.txt", 'and run the checks through the check loop', '-- test', 'the test projects the change set reaches', '-- loop', "with the component checks' early runs", '2 times') }
    @{ Name = 'a window asked of affected without a run is refused'; Script = 'affected.ps1'; Arguments = @('-Visible'); Fails = $true; Expect = @('which -Run asks for') }
    @{ Name = 'mobile builds the MAUI example host for the platform named and does no more'; Script = 'mobile.ps1'; Arguments = @('-Platform', 'Android'); Expect = @('-- mobile', 'for Android'); Reject = @('-- build', '-- test', '-- browser') }
    if ($androidEnvironment.IsReady) {
        @{ Name = 'mobile drives the Android build on the environment''s emulator'; Script = 'mobile.ps1'; Arguments = @('-Platform', 'Android'); Expect = @("then drive it on the Android environment's emulator, $($androidEnvironment.Serial)") }
        @{ Name = 'mobile reports each of the MAUI example''s smoke checks as it finishes and lists what failed'; Script = 'mobile.ps1'; Arguments = @('-Platform', 'Android'); Expect = @('each smoke check reported as it finishes and what failed listed once they have run') }
    }
    else {
        @{ Name = 'mobile builds the Android build and says why it does not drive it'; Script = 'mobile.ps1'; Arguments = @('-Platform', 'Android'); Expect = @('and not drive it, since', $androidEnvironment.Reason); Reject = @('then drive it') }
    }
    @{ Name = 'mobile builds for iOS when asked, which nothing drives'; Script = 'mobile.ps1'; Arguments = @('-Platform', 'iOS'); Expect = @('-- mobile', 'for iOS'); Reject = @('drive it') }
    @{ Name = 'a platform mobile does not build for is refused'; Script = 'mobile.ps1'; Arguments = @('-Platform', 'Tizen'); Fails = $true }
    @{ Name = 'clean stops the host the check loop keeps, deletes build output and does no more'; Script = 'clean.ps1'; Arguments = @(); Expect = @('-- clean', 'stop the components host the check loop keeps'); Reject = @('-- build') }
    @{ Name = 'a clean says when it reaches past the repository'; Script = 'clean.ps1'; Arguments = @('-All'); Expect = @('-- clean', 'the SDK left in the temp directory') }
    @{ Name = 'an ordinary clean says it does not'; Script = 'clean.ps1'; Arguments = @(); Reject = @('the SDK left in the temp directory') }

    @{ Name = 'test runs both suites by default'; Script = 'test.ps1'; Arguments = @(); Expect = @('-- test', '-- scripts'); Reject = @('-- build', '-- format') }
    @{ Name = 'test narrowed to .NET leaves the script tests out'; Script = 'test.ps1'; Arguments = @('DotNet'); Expect = @('-- test'); Reject = @('-- scripts') }
    @{ Name = 'test narrowed to scripts leaves the solution out'; Script = 'test.ps1'; Arguments = @('Scripts'); Expect = @('-- scripts'); Reject = @('-- test') }
    @{ Name = 'a named project is what the tests run against'; Script = 'test.ps1'; Arguments = @('DotNet', '-Project', 'Sanitization'); Expect = @('Forma.Framework.Sanitization.Tests.csproj') }
    @{ Name = 'a named project beside what it tests in eng is found too'; Script = 'test.ps1'; Arguments = @('DotNet', '-Project', 'Analyzers'); Expect = @('Forma.Analyzers.Tests.csproj') }
    @{ Name = 'several named projects run through a solution filter written over the solution'; Script = 'test.ps1'; Arguments = @('DotNet', '-Project', 'Sanitization,Examples.Tests'); Expect = @('the projects Forma.Examples.Tests, Forma.Framework.Sanitization.Tests', 'Forma.Test.slnf') }
    @{ Name = 'a repeated run says how many times'; Script = 'test.ps1'; Arguments = @('DotNet', '-Times', '3'); Expect = @('3 times') }
    @{ Name = 'a project that matches nothing is refused'; Script = 'test.ps1'; Arguments = @('DotNet', '-Project', 'NoSuchProject'); Fails = $true; Expect = @('No test project matches') }
    @{ Name = 'a .NET argument given to the script tests is refused'; Script = 'test.ps1'; Arguments = @('Scripts', '-Times', '5'); Fails = $true; Expect = @('nothing to say about') }
    @{ Name = 'a run under load names the projects loading it'; Script = 'test.ps1'; Arguments = @('DotNet', '-NoBuild', '-Times', '3', '-LoadWith', 'Blazor.Explorer'); Expect = @('under load from Forma.Blazor.Explorer.BUnit.Tests') }
    @{ Name = 'a run under load that would build first is refused'; Script = 'test.ps1'; Arguments = @('DotNet', '-LoadWith', 'Blazor.Explorer'); Fails = $true; Expect = @('takes -NoBuild') }
    @{ Name = 'a shuffled script run orders each file''s tests by the seed it is given'; Script = 'test.ps1'; Arguments = @('Scripts', '-Shuffle', '-Seed', '4'); Expect = @('-- shuffle', 'each file''s tests shuffled on seed 4'); Reject = @('-- test', '-- scripts') }
    @{ Name = 'a shuffled script run without a seed leaves the seed to the runner, which reports it'; Script = 'test.ps1'; Arguments = @('Scripts', '-Shuffle'); Expect = @('shuffled on a seed the runner picks and reports') }
    @{ Name = 'a shuffle given to the .NET tests is refused'; Script = 'test.ps1'; Arguments = @('DotNet', '-Shuffle'); Fails = $true; Expect = @('nothing to say about the .NET tests') }
    @{ Name = 'a seed without a shuffle is refused'; Script = 'test.ps1'; Arguments = @('Scripts', '-Seed', '4'); Fails = $true; Expect = @('takes -Shuffle') }

    @{ Name = 'the Linux tier runs the browser checks in a container of the image the Playwright package names, once the machine has room'; Script = 'linux.ps1'; Arguments = @('-Browser', '-Filter', 'FullyQualifiedName~TransferTests'); Expect = @('-- linux', 'once the machine has room', "a container of $linuxImage", "four cores and 16 GB as CI's Linux runner", "browser.ps1 -Filter 'FullyQualifiedName~TransferTests'", 'install Google Chrome', 'results to artifacts/browser/results', 'then remove the container'); Reject = @('-- browser') }
    @{ Name = 'the Linux tier''s browser checks pack the examples against the file of each package''s baseline its host writes from the latest release'; Script = 'linux.ps1'; Arguments = @('-Browser'); Expect = @("with the file of each package's baseline, written here from the latest release, mounted for the examples' pack", "'-PackageProperties:-p:FormaPackageBaselines=/baselines/package-baselines.props'") }
    @{ Name = 'the Linux tier installs the SDK global.json pins into its volume once and keeps NuGet''s packages'; Script = 'linux.ps1'; Arguments = @('-Fast'); Expect = @("the .NET SDK $linuxSdk installed once into the volume forma-linux-dotnet-", "NuGet's packages kept in forma-linux-nuget") }
    @{ Name = 'the Linux tier removes, as it starts, the volumes of working trees git no longer lists and the volumes and images of tags no listed working tree names'; Script = 'linux.ps1'; Arguments = @('-Fast'); Expect = @('remove the build volume of each working tree git no longer lists', 'the .NET volume and the image of each Playwright tag no listed working tree names') }
    @{ Name = 'the Linux tier copies the working tree in, uncommitted changes among it, into the copy it builds incrementally';Script = 'linux.ps1'; Arguments = @('-Fast'); Expect = @('copy the working tree in, uncommitted changes among it, into the copy its build output is kept beside in forma-linux-build-', 'changing what changed and deleting what the tree no longer holds') }
    @{ Name = 'the Linux tier runs the early runs and repeats them where asked'; Script = 'linux.ps1'; Arguments = @('-Browser', '-Early', '-Times', '3'); Expect = @('browser.ps1 -Early -Times 3') }
    @{ Name = 'the Linux tier runs a test project as test.ps1 does, and installs no browser for it'; Script = 'linux.ps1'; Arguments = @('-Project', 'Sanitization', '-Filter', 'Name~Html'); Expect = @("test.ps1 DotNet -Project Sanitization -Filter 'Name~Html'"); Reject = @('Google Chrome', 'artifacts/browser/results', 'package-baselines') }
    @{ Name = 'the Linux tier runs the fast gate, on the Node the fast workflow sets up'; Script = 'linux.ps1'; Arguments = @('-Fast'); Expect = @('build.ps1 Fast', "with Node $linuxNode for the script tests"); Reject = @('Google Chrome') }
    @{ Name = "the Linux tier's fast gate mounts the checkout of the Dev-Workflows release the repository follows, for the documents check"; Script = 'linux.ps1'; Arguments = @('-Fast'); Expect = @("$devWorkflowsTag mounted for the documents check") }
    @{ Name = "the Linux tier's fast gate fetches the repository's history into the container, for the documents check's links at a tag or a commit"; Script = 'linux.ps1'; Arguments = @('-Fast'); Expect = @('.git fetched for it') }
    @{ Name = 'the Linux tier asked to run nothing is refused'; Script = 'linux.ps1'; Arguments = @(); Fails = $true; Expect = @('Parameter set cannot be resolved') }
    @{ Name = 'the Linux tier refuses early runs of a test project'; Script = 'linux.ps1'; Arguments = @('-Project', 'Sanitization', '-Early'); Fails = $true; Expect = @('Parameter set cannot be resolved') }
    @{ Name = 'the Linux tier refuses a filter on the fast gate'; Script = 'linux.ps1'; Arguments = @('-Fast', '-Filter', 'Name~Html'); Fails = $true; Expect = @('Parameter set cannot be resolved') }
    @{ Name = 'the Linux tier refuses a test project that matches nothing'; Script = 'linux.ps1'; Arguments = @('-Project', 'NoSuchProject'); Fails = $true; Expect = @('No test project matches') }
)

function Invoke-Case {
    [CmdletBinding()]
    [OutputType([psobject])]
    param(
        [Parameter(Mandatory)] [hashtable] $Case,
        [Parameter(Mandatory)] [string] $RepositoryRoot
    )

    $script = if ($Case['Script'] -eq 'build.ps1') {
        Join-Path $RepositoryRoot 'build.ps1'
    }
    else {
        Join-Path $RepositoryRoot 'scripts' 'build' $Case['Script']
    }

    $arguments = @($Case['Arguments']) + '-WhatIf'
    $output = (& pwsh -NoProfile -File $script @arguments 2>&1 | Out-String)
    $succeeded = $LASTEXITCODE -eq 0

    # An error is drawn at the width of the console it runs in, each line it wraps continued under the error
    # view's gutter where the console draws one and at the line's start where it doesn't, as a CI runner's, so what the
    # run said is read with every line rejoined, whatever the width.
    $said = $output -replace '[ \t]*\r?\n[ \t]*(\|[ \t]+)?', ' '

    $shouldFail = [bool]$Case['Fails']

    # Each expectation speaks when it is missed and says nothing when it is met, so the problems are what
    # was said.
    $problems = @(
        if ($shouldFail -and $succeeded) { 'the run succeeded where it should have been refused' }
        if (-not $shouldFail -and -not $succeeded) { 'the run failed' }
        foreach ($text in @($Case['Expect'])) { if ($text -and $said -notmatch [regex]::Escape($text)) { "nothing said '$text'" } }
        foreach ($text in @($Case['Reject'])) { if ($text -and $said -match [regex]::Escape($text)) { "something said '$text', which this action does not do" } }
    )

    [pscustomobject]@{
        Name     = $Case['Name']
        Passed   = $problems.Count -eq 0
        Problems = $problems
        Output   = $output
    }
}

Write-Host ''
Write-Host ("Checking the build in {0} ways" -f $cases.Count)
Write-Host ''

# Each case runs a script of its own in a process of its own, so the cases run side by side and are reported in the
# order they are listed.
$caseDefinition = ${function:Invoke-Case}.ToString()
$throttle = [Math]::Max(2, [Environment]::ProcessorCount / 2)
$caseResults = @(0..($cases.Count - 1) | ForEach-Object -ThrottleLimit $throttle -Parallel {
    ${function:Invoke-Case} = $using:caseDefinition
    $result = Invoke-Case -Case ($using:cases)[$_] -RepositoryRoot $using:repositoryRoot
    $result | Add-Member -NotePropertyName Index -NotePropertyValue $_ -PassThru
}) | Sort-Object Index

$results = foreach ($result in $caseResults) {
    $mark = if ($result.Passed) { 'ok  ' } else { 'FAIL' }
    Write-Host ("  {0} {1}" -f $mark, $result.Name)

    foreach ($problem in $result.Problems) {
        Write-Host ("        {0}" -f $problem)
    }

    if ($Detailed -or -not $result.Passed) {
        foreach ($line in ($result.Output -split "`r?`n" | Where-Object { $_.Trim() })) {
            Write-Host ("        | {0}" -f $line)
        }
    }

    $result
}

# The step that builds the task programs once reported success on an empty folder, which is the failure a
# gate exists to prevent rather than one it may contain, so it is asserted here against a folder with
# nothing in it rather than left to be noticed again.
$empty = Join-Path $temporaryFolder ("forma-gate-" + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $empty | Out-Null

try {
    $context = Initialize-BuildContext -RepositoryRoot $repositoryRoot
    $context.TaskPrograms = $empty
    $step = Build-TaskProgram -Context $context 6>$null

    # A folder whose one entry point tests nothing, which the step refuses before it builds anything.
    $untested = Join-Path $empty 'untested'
    New-Item -ItemType Directory -Path $untested | Out-Null
    Set-Content -LiteralPath (Join-Path $untested 'Tool.cs') -Value @('#!/usr/bin/env dotnet', 'System.Console.WriteLine();')
    $context.TaskPrograms = $untested
    $testsStep = Build-TaskProgram -Context $context 6>$null

    $guard = [pscustomobject]@{
        Name     = 'building no task program at all, or running no test program, is a failure'
        Passed   = -not $step.Passed -and -not $testsStep.Passed
        Problems = @(
            if ($step.Passed) { 'the step passed on a folder holding no program' }
            if ($testsStep.Passed) { 'the step passed on a folder holding no test program' }
        )
        Output   = ''
    }
}
catch {
    # Setting the check up is part of the check. Letting this escape would end the run on a variable that
    # was never assigned, naming neither the check nor what actually went wrong.
    $guard = [pscustomobject]@{
        Name     = 'building no task program at all, or running no test program, is a failure'
        Passed   = $false
        Problems = @("the check could not be made: $($_.Exception.Message)")
        Output   = ''
    }
}
finally {
    Remove-Item -LiteralPath $empty -Recurse -Force -ErrorAction SilentlyContinue
}

# Every case above describes a run without making it, which is what -WhatIf is for and also what it cannot
# see past: a step whose body is wrong describes itself perfectly and fails only when something actually
# runs it. Cleaning is therefore done here for real, against a tree made for the purpose, because the one
# bug this step has had was inside its body and every described run passed while it was there.
$tree = Join-Path $temporaryFolder ("forma-clean-" + [guid]::NewGuid().ToString('N'))

foreach ($folder in 'src/Thing/bin', 'src/Thing/obj', 'scripts/cs',
    'tests/Scripts/node_modules/some-package/bin', '.sandbox/benchmarks/Thing/bin', '.sandbox/android/jdk/bin',
    '.sandbox/tmp/forma-test-run') {
    New-Item -ItemType Directory -Path (Join-Path $tree $folder) -Force | Out-Null
}

Set-Content -LiteralPath (Join-Path $tree 'src/Thing/bin/output.dll') -Value 'build output'
Set-Content -LiteralPath (Join-Path $tree 'tests/Scripts/node_modules/some-package/bin/tool') -Value 'an installed package'
Set-Content -LiteralPath (Join-Path $tree '.sandbox/benchmarks/Thing/bin/result') -Value "someone's own work"
Set-Content -LiteralPath (Join-Path $tree '.sandbox/android/jdk/bin/java') -Value 'an installed environment'
Set-Content -LiteralPath (Join-Path $tree '.sandbox/tmp/forma-test-run/results.trx') -Value 'a stopped run''s results'

try {
    $cleaned = Initialize-BuildContext -RepositoryRoot $repositoryRoot
    $cleaned.RepositoryRoot = $tree
    $cleaned.TaskPrograms = Join-Path $tree 'scripts'
    $cleaned.TemporaryFolder = Join-Path $tree '.sandbox' 'tmp'
    $cleaned.LoopOutput = Join-Path $tree 'artifacts' 'loop'

    $step = Clear-BuildOutput -Context $cleaned 6>$null

    $wrong = @(
        if (-not $step.Passed) { 'the step failed' }
        if (Test-Path (Join-Path $tree 'src/Thing/bin')) { 'build output was left behind' }
        if (Test-Path (Join-Path $tree '.sandbox/tmp')) { 'a run''s temporary folder was left behind' }
        if (-not (Test-Path (Join-Path $tree 'tests/Scripts/node_modules/some-package/bin/tool'))) { 'an installed package was deleted' }
        if (-not (Test-Path (Join-Path $tree '.sandbox/benchmarks/Thing/bin/result'))) { 'work belonging to a person was deleted' }
        if (-not (Test-Path (Join-Path $tree '.sandbox/android/jdk/bin/java'))) { 'an environment a check installed was deleted' }
    )

    $cleaning = [pscustomobject]@{
        Name     = 'cleaning deletes build output and the runs'' temporary folders, and nothing else'
        Passed   = $wrong.Count -eq 0
        Problems = $wrong
        Output   = ''
    }
}
catch {
    $cleaning = [pscustomobject]@{
        Name     = 'cleaning deletes build output and the runs'' temporary folders, and nothing else'
        Passed   = $false
        Problems = @("the check could not be made: $($_.Exception.Message)")
        Output   = ''
    }
}
finally {
    Remove-Item -LiteralPath $tree -Recurse -Force -ErrorAction SilentlyContinue
}

# Whether the build on disk is the solution's passing build of what the working tree holds decides whether a build runs
# and whether a test run builds first, so it is read for real here, off a repository made for the purpose: a record that
# holds, one of another SDK, one the working tree changed since, one an assembly written since outdates, and none.
$recordName = "the solution's build record holds where the working tree, the SDK and every project's assembly are those it recorded, and fails for another SDK, a changed file, an assembly written since and no record"
$recordTree = Join-Path $temporaryFolder ("forma-record-" + [guid]::NewGuid().ToString('N'))

try {
    $null = New-Item -ItemType Directory -Path (Join-Path $recordTree 'Thing' 'obj' 'Debug' 'net11.0') -Force
    Set-Content -LiteralPath (Join-Path $recordTree 'Forma.slnx') -Value '<Solution><Project Path="Thing/Thing.csproj" /></Solution>'
    Set-Content -LiteralPath (Join-Path $recordTree 'Thing' 'Thing.csproj') -Value '<Project Sdk="Microsoft.NET.Sdk" />'
    Set-Content -LiteralPath (Join-Path $recordTree '.gitignore') -Value 'obj/', 'artifacts/'
    git -C $recordTree init --quiet
    git -C $recordTree add --all
    git -C $recordTree -c user.name=case -c user.email=case@example.invalid -c commit.gpgsign=false commit --quiet -m 'a tree'
    $assembly = Join-Path $recordTree 'Thing' 'obj' 'Debug' 'net11.0' 'Thing.dll'
    Set-Content -LiteralPath $assembly -Value 'an assembly'

    $module = Get-Module Forma.Build
    $holds = & $module {
        param($Root)

        $context = Initialize-BuildContext -RepositoryRoot $Root
        $writeRecord = {
            param($BuiltAt)
            $state = Get-WorkingTreeState -Context $context
            $null = New-Item -ItemType Directory -Path (Split-Path -Parent $context.SolutionBuild) -Force
            [ordered]@{ head = $state.Head; files = $state.Files; sdk = '11.0.101'; builtAt = $BuiltAt } | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath $context.SolutionBuild
        }
        $test = { param($Sdk = '11.0.101') Test-SolutionBuildRecord -Context $context -Current (Get-WorkingTreeState -Context $context) -Sdk $Sdk }

        $none = & $test
        & $writeRecord ([DateTime]::UtcNow.Ticks)
        $result = [ordered]@{ None = $none; Holds = & $test; OtherSdk = & $test '11.0.200' }
        Set-Content -LiteralPath (Join-Path $Root 'Thing' 'Program.cs') -Value 'a change'
        $result.Changed = & $test
        Remove-Item -LiteralPath (Join-Path $Root 'Thing' 'Program.cs')
        $result.Restored = & $test
        & $writeRecord ([DateTime]::UtcNow.AddMinutes(-1).Ticks)
        $result.Outdated = & $test
        $result
    } $recordTree

    $wrong = @(
        if ($holds.None) { 'the record held where there was none' }
        if (-not $holds.Holds) { 'the record of the tree as it stands did not hold' }
        if ($holds.OtherSdk) { 'the record held for another SDK' }
        if ($holds.Changed) { 'the record held with a file added since' }
        if (-not $holds.Restored) { 'the record did not hold once the tree was as it recorded again' }
        if ($holds.Outdated) { 'the record held with an assembly written since the build it recorded' }
    )
    $record = [pscustomobject]@{ Name = $recordName; Passed = $wrong.Count -eq 0; Problems = $wrong; Output = '' }
}
catch {
    $record = [pscustomobject]@{ Name = $recordName; Passed = $false; Problems = @("the check could not be made: $($_.Exception.Message)"); Output = '' }
}
finally {
    Remove-Item -LiteralPath $recordTree -Recurse -Force -ErrorAction SilentlyContinue
}

# The solution's build is skipped where its record holds and made where it doesn't, so it is made for real here, off a
# one-project tree made for the purpose: a first build, a second that builds nothing, one that fails, and one after a
# file is put back with a time before the build that passed, as a copy keeping its source's time leaves it, and one with the environment
# naming another configuration, then a test run on the build the record holds for and one after a change, which builds,
# and a build after a file is put back with a time between the recorded build and the test run's. A build that passes
# writes the time it ended into the record, and one the record holds for says so.
$solutionBuildName = "the solution builds where its record doesn't hold, giving a changed file dated before the build on disk the current time, and builds nothing where it holds, the Debug configuration whatever the environment names, and a test run takes that build where it holds"
$solutionBuildTree = Join-Path $temporaryFolder ("forma-solution-build-" + [guid]::NewGuid().ToString('N'))
$buildEnvironment = @{ MSBUILDDISABLENODEREUSE = '1'; DOTNET_CLI_USE_MSBUILD_SERVER = '0'; UseSharedCompilation = 'false' }
$savedEnvironment = @{}

try {
    foreach ($name in $buildEnvironment.Keys) {
        $savedEnvironment[$name] = [Environment]::GetEnvironmentVariable($name)
        [Environment]::SetEnvironmentVariable($name, $buildEnvironment[$name])
    }

    $null = New-Item -ItemType Directory -Path (Join-Path $solutionBuildTree 'Thing') -Force
    Copy-Item -LiteralPath (Join-Path $repositoryRoot 'global.json') -Destination $solutionBuildTree
    Set-Content -LiteralPath (Join-Path $solutionBuildTree 'Directory.Build.props') -Value '<Project />'
    # Every build of a project marks it, so a test run that builds first is told from one that runs on the build on disk.
    Set-Content -LiteralPath (Join-Path $solutionBuildTree 'Directory.Build.targets') -Value '<Project><Target Name="MarkBuild" AfterTargets="Build"><Touch Files="$(MSBuildProjectDirectory)/obj/built.mark" AlwaysCreate="true" /></Target></Project>'
    Set-Content -LiteralPath (Join-Path $solutionBuildTree 'Directory.Packages.props') -Value '<Project><PropertyGroup><ManagePackageVersionsCentrally>false</ManagePackageVersionsCentrally></PropertyGroup></Project>'
    Set-Content -LiteralPath (Join-Path $solutionBuildTree '.editorconfig') -Value 'root = true'
    Set-Content -LiteralPath (Join-Path $solutionBuildTree '.gitignore') -Value 'obj/', 'bin/', 'artifacts/'
    Set-Content -LiteralPath (Join-Path $solutionBuildTree 'Forma.slnx') -Value '<Solution><Project Path="Thing/Thing.csproj" /></Solution>'
    # A test project dotnet test builds and starts, which needs no package: it runs no test, and its run fails for that.
    Set-Content -LiteralPath (Join-Path $solutionBuildTree 'Thing' 'Thing.csproj') -Value '<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net11.0</TargetFramework><OutputType>Exe</OutputType><IsTestProject>true</IsTestProject><IsTestingPlatformApplication>true</IsTestingPlatformApplication></PropertyGroup></Project>'
    Set-Content -LiteralPath (Join-Path $solutionBuildTree 'Thing' 'Program.cs') -Value 'namespace Probe; public static class Program { public static int Main() => 0; }'
    $valueFile = Join-Path $solutionBuildTree 'Thing' 'Value.cs'
    Set-Content -LiteralPath $valueFile -Value 'namespace Probe; public static class Value { public const string Text = "first-value"; }'
    git -C $solutionBuildTree init --quiet
    git -C $solutionBuildTree -c core.autocrlf=false add --all
    git -C $solutionBuildTree -c user.name=case -c user.email=case@example.invalid -c commit.gpgsign=false commit --quiet -m 'a tree'

    $built = & (Get-Module Forma.Build) {
        param($Root, $ValueFile)

        $context = Initialize-BuildContext -RepositoryRoot $Root
        $assembly = Join-Path $Root 'Thing' 'obj' 'Debug' 'net11.0' 'Thing.dll'
        $holds = { Test-SolutionBuildRecord -Context $context -Current (Get-WorkingTreeState -Context $context) -Sdk "$(dotnet --version)".Trim() }
        $compiled = { param($Text) $bytes = [System.IO.File]::ReadAllBytes($assembly); [System.Text.Encoding]::Unicode.GetString($bytes).Contains($Text) -or [System.Text.Encoding]::Unicode.GetString($bytes, 1, $bytes.Length - 1).Contains($Text) }
        $builtAt = { if (Test-Path -LiteralPath $context.SolutionBuild) { (Get-Content -LiteralPath $context.SolutionBuild -Raw | ConvertFrom-Json).builtAt } }

        # Each build's outcome, whether it ran dotnet build and passed, as the record's end time moving shows, and what it
        # said.
        $build = {
            $before = & $builtAt
            $output = @(Build-Solution -Context $context 6>&1)
            $step = @($output | Where-Object { $_.PSObject.Properties['Passed'] }) | Select-Object -Last 1
            [pscustomobject]@{ Passed = [bool]$step.Passed; Built = (& $builtAt) -ne $before; Said = @($output | ForEach-Object { "$_" }) -join "`n" }
        }

        $result = [ordered]@{ First = & $build; FirstHolds = & $holds; FirstText = & $compiled 'first-value' }
        $result.Second = & $build

        # A build that fails leaves a record that doesn't hold, still naming the build that passed before it.
        Set-Content -LiteralPath $ValueFile -Value 'namespace Probe; public static class Value { public const string Text = "broken-value" }'
        $result.Broken = & $build
        $result.BrokenHolds = & $holds

        # A copy keeps its source's time, so the file it puts back is dated before the recorded build.
        $copy = Join-Path $Root 'Value.copy'
        Set-Content -LiteralPath $copy -Value 'namespace Probe; public static class Value { public const string Text = "copied-value"; }'
        (Get-Item -LiteralPath $copy).LastWriteTimeUtc = [DateTime]::UtcNow.AddHours(-1)
        Copy-Item -LiteralPath $copy -Destination $ValueFile -Force
        Remove-Item -LiteralPath $copy
        $result.Copied = & $build
        $result.CopiedText = & $compiled 'copied-value'
        $result.CopiedHolds = & $holds

        # The environment naming another configuration leaves the build and its record the Debug configuration's.
        Set-Content -LiteralPath $ValueFile -Value 'namespace Probe; public static class Value { public const string Text = "configured-value"; }'
        $configuration = $env:Configuration
        $env:Configuration = 'Release'

        try {
            $result.Configured = & $build
        }
        finally {
            $env:Configuration = $configuration
        }

        $result.ConfiguredText = & $compiled 'configured-value'
        $result.ConfiguredHolds = & $holds
        $result.ConfiguredRelease = Test-Path -LiteralPath (Join-Path $Root 'Thing' 'obj' 'Release')

        # A test run takes the build where the record holds and builds first where it doesn't, which the build's mark tells.
        $mark = Join-Path $Root 'Thing' 'obj' 'built.mark'
        $testRun = {
            Remove-Item -LiteralPath $mark -Force -ErrorAction SilentlyContinue
            $said = @(Test-Solution -Context $context 6>&1 | ForEach-Object { "$_" }) -join "`n"
            [pscustomobject]@{ Built = Test-Path -LiteralPath $mark; Said = $said }
        }
        $result.OnBuild = & $testRun
        Set-Content -LiteralPath $ValueFile -Value 'namespace Probe; public static class Value { public const string Text = "tested-value"; }'
        $result.Unbuilt = & $testRun

        # A test run that builds writes no record, so a file put back dated between the recorded build and that test run's
        # build is older than what it was built into, and is given the current time too.
        $recordedAt = [long] (& $builtAt)
        $testBuiltAt = (Get-Item -LiteralPath $assembly).LastWriteTimeUtc.Ticks
        $result.TestBuiltAfter = $testBuiltAt -gt $recordedAt
        Set-Content -LiteralPath $ValueFile -Value 'namespace Probe; public static class Value { public const string Text = "between-value"; }'
        (Get-Item -LiteralPath $ValueFile).LastWriteTimeUtc = [DateTime]::new($recordedAt + [long] (($testBuiltAt - $recordedAt) / 2), [DateTimeKind]::Utc)
        $result.Between = & $build
        $result.BetweenText = & $compiled 'between-value'
        $result
    } $solutionBuildTree $valueFile

    $wrong = @(
        if (-not $built.First.Passed -or -not $built.First.Built) { "the first build didn't pass: $($built.First.Said)" }
        if (-not $built.FirstHolds) { 'the record of the first build did not hold' }
        if (-not $built.FirstText) { 'the first build did not compile the file' }
        if ($built.Second.Built -or $built.Second.Said -notmatch 'so nothing builds') { "the build where the record held built: $($built.Second.Said)" }
        if ($built.Broken.Passed) { "the build of a file that doesn't compile passed: $($built.Broken.Said)" }
        if ($built.Broken.Built) { 'the build that failed left no record of the build that passed before it' }
        if ($built.BrokenHolds) { 'the record held after a build that failed' }
        if (-not $built.Copied.Built) { "the build after the copy did not run: $($built.Copied.Said)" }
        if ($built.Copied.Said -notmatch 'is dated before the build on disk: Thing/Value\.cs') { "the build after the copy didn't say it gave the copied file the current time: $($built.Copied.Said)" }
        if (-not $built.CopiedText) { 'the build after the copy left the file dated before the recorded build uncompiled' }
        if (-not $built.CopiedHolds) { 'the record of the build after the copy did not hold' }
        if (-not $built.Configured.Built -or -not $built.ConfiguredText) { "the build with the environment naming the Release configuration didn't build the Debug one: $($built.Configured.Said)" }
        if ($built.ConfiguredRelease) { 'the build with the environment naming the Release configuration built it' }
        if (-not $built.ConfiguredHolds) { 'the record of the build with the environment naming another configuration did not hold' }
        if ($built.OnBuild.Built -or $built.OnBuild.Said -notmatch 'so the tests run on it') { "the test run where the record held built first: $($built.OnBuild.Said)" }
        if (-not $built.Unbuilt.Built -or $built.Unbuilt.Said -match 'so the tests run on it') { "the test run after a change didn't build first: $($built.Unbuilt.Said)" }
        if (-not $built.TestBuiltAfter) { 'the test run after a change wrote no assembly after the recorded build' }
        if (-not $built.Between.Built -or -not $built.BetweenText) { "the build after a file put back dated between the recorded build and a test run's build left it uncompiled: $($built.Between.Said)" }
    )
    $solutionBuild = [pscustomobject]@{ Name = $solutionBuildName; Passed = $wrong.Count -eq 0; Problems = $wrong; Output = '' }
}
catch {
    $solutionBuild = [pscustomobject]@{ Name = $solutionBuildName; Passed = $false; Problems = @("the check could not be made: $($_.Exception.Message)"); Output = '' }
}
finally {
    foreach ($name in $savedEnvironment.Keys) {
        [Environment]::SetEnvironmentVariable($name, $savedEnvironment[$name])
    }

    Remove-Item -LiteralPath $solutionBuildTree -Recurse -Force -ErrorAction SilentlyContinue
}
# The rates are read off the results files each run writes, so they are read for real here off two runs' files made
# for the purpose: a check that passed and then failed, one this machine skipped in both, a theory's two rows, one
# failing with a message over several lines, and a test whose results carry no runtime.
$rateFolder = Join-Path $temporaryFolder "forma-rates-$([guid]::NewGuid().ToString('N'))"

try {
    $null = New-Item -ItemType Directory -Path $rateFolder
    $first = @'
{ "results": { "summary": { "tests": 4 }, "tests": [
  { "name": "Checks.A", "status": "passed" },
  { "name": "Checks.Skipped", "status": "skipped" },
  { "name": "Checks.Row(runtime: \"server\")", "status": "passed", "labels": { "Runtime": "server" } },
  { "name": "Checks.Row(runtime: \"webview\")", "status": "failed", "labels": { "Runtime": "webview" }, "message": "\n  The page never rendered.\nCall log:" }
] } }
'@
    $second = @'
{ "results": { "summary": { "tests": 4 }, "tests": [
  { "name": "Checks.A", "status": "failed", "message": "Expected 1 but was 2" },
  { "name": "Checks.Skipped", "status": "skipped" },
  { "name": "Checks.Row(runtime: \"server\")", "status": "passed", "labels": { "Runtime": "server" } },
  { "name": "Checks.Row(runtime: \"webview\")", "status": "failed", "labels": { "Runtime": "webview" }, "message": "A later message" },
  { "name": "Checks.Row(runtime: \"android\")", "status": "failed", "labels": { "Runtime": "android" }, "message": "Forma.Tests.Hosts.AndroidDeviceUnreachableException : adb shell couldn't reach the device: device offline." }
] } }
'@
    Set-Content -LiteralPath (Join-Path $rateFolder 'first.json') -Value $first
    Set-Content -LiteralPath (Join-Path $rateFolder 'second.json') -Value $second

    $module = Get-Module Forma.Build
    $rates = @(& $module { param($Path) Get-CheckRate -Path $Path } @((Join-Path $rateFolder 'first.json'), (Join-Path $rateFolder 'second.json')))
    $byName = @{}

    foreach ($rate in $rates) {
        $byName[$rate.Name] = $rate
    }

    $a = $byName['Checks.A']
    $skipped = $byName['Checks.Skipped']
    $server = $byName['Checks.Row(runtime: "server")']
    $webView = $byName['Checks.Row(runtime: "webview")']
    $android = $byName['Checks.Row(runtime: "android")']

    $wrong = @(
        if ($rates.Count -ne 5) { "the runs read as $($rates.Count) checks rather than 5" }
        if (-not $a -or $a.Executed -ne 2 -or $a.Failed -ne 1 -or $a.Error -ne 'Expected 1 but was 2') { 'a check that passed and then failed did not read as one failure in two runs with its message' }
        if (-not $a -or $null -ne $a.Runtime) { 'a test whose results carry no runtime read as naming one' }
        if (-not $skipped -or $skipped.Executed -ne 0 -or $skipped.Failed -ne 0) { 'a skipped check counted as run' }
        if (-not $server -or $server.Executed -ne 2 -or $server.Failed -ne 0 -or $server.Runtime -ne 'server') { "a theory's row that passed did not read as its own check, with its runtime" }
        if (-not $webView -or $webView.Failed -ne 2 -or $webView.Error -ne 'The page never rendered.') { "a theory's failing row did not keep the first line of its first failure" }
        if (-not $android -or $android.Interrupted -ne 1 -or $android.Executed -ne 0 -or $android.Failed -ne 0) { 'a check its unreachable device interrupted counted as run or failed' }
    )

    $checkRates = [pscustomobject]@{
        Name     = "each check's rate is read across the runs, a theory's rows apart, a skipped check counted in neither and an interrupted one apart"
        Passed   = $wrong.Count -eq 0
        Problems = $wrong
        Output   = ''
    }
}
catch {
    $checkRates = [pscustomobject]@{
        Name     = "each check's rate is read across the runs, a theory's rows apart, a skipped check counted in neither and an interrupted one apart"
        Passed   = $false
        Problems = @("the check could not be made: $($_.Exception.Message)")
        Output   = ''
    }
}
finally {
    Remove-Item -LiteralPath $rateFolder -Recurse -Force -ErrorAction SilentlyContinue
}

# The gate's own steps write their outcomes as CTRF reports the nightly report reads as it reads the browser checks', so
# a test the testing platform's TRX holds and one Vitest's JSON holds read back as checks with their failures named.
$reportFolder = Join-Path $temporaryFolder "forma-reports-$([guid]::NewGuid().ToString('N'))"
$reportName = "the gate's tests, script tests and build cases are written as reports the nightly report names each failure from"

try {
    $null = New-Item -ItemType Directory -Path (Join-Path $reportFolder 'trx' 'Forma.Tests')
    Set-Content -LiteralPath (Join-Path $reportFolder 'trx' 'Forma.Tests' 'Forma.Tests.trx') -Value @'
<?xml version="1.0" encoding="utf-8"?>
<TestRun xmlns="http://microsoft.com/schemas/VisualStudio/TeamTest/2010">
  <Results>
    <UnitTestResult testName="Forma.Tests.Passes" outcome="Passed" />
    <UnitTestResult testName="Forma.Tests.Fails" outcome="Failed"><Output><ErrorInfo><Message>Expected 1 but was 2</Message></ErrorInfo></Output></UnitTestResult>
    <UnitTestResult testName="Forma.Tests.Skipped" outcome="NotExecuted" />
  </Results>
</TestRun>
'@
    $scriptRoot = Join-Path $reportFolder 'scripts'
    $vitest = Join-Path $reportFolder 'vitest.json'
    $vitestReport = [ordered]@{
        testResults = @(
            [ordered]@{ name = (Join-Path $scriptRoot 'Scroll.test.js'); status = 'failed'; message = ''; assertionResults = @(
                    [ordered]@{ fullName = 'Scroll steps by a page'; status = 'passed'; failureMessages = @() }
                    [ordered]@{ fullName = 'Scroll stops at the end'; status = 'failed'; failureMessages = @("expected 3 to be 4`n    at Scroll.test.js:9") }
                ) }
            [ordered]@{ name = (Join-Path $scriptRoot 'Broken.test.js'); status = 'failed'; message = 'SyntaxError: Unexpected token'; assertionResults = @() }
        )
    }
    Set-Content -LiteralPath $vitest -Value ($vitestReport | ConvertTo-Json -Depth 8)

    $module = Get-Module Forma.Build
    $testsReport = Join-Path $reportFolder 'gate' 'tests.json'
    $scriptsReport = Join-Path $reportFolder 'gate' 'scripts.json'
    $casesReport = Join-Path $reportFolder 'gate' 'build-cases.json'
    & $module { param($Trx, $Path) Write-CheckReport -Path $Path -Tool 'dotnet test' -Outcome @(Read-TrxOutcome -ResultsDirectory $Trx) } (Join-Path $reportFolder 'trx') $testsReport
    & $module { param($Vitest, $Root, $Path) Write-CheckReport -Path $Path -Tool 'vitest' -Outcome @(Read-VitestOutcome -Path $Vitest -Root $Root) } $vitest $scriptRoot $scriptsReport
    Write-CheckReport -Path $casesReport -Tool 'build.tests.ps1' -Outcome @([pscustomobject]@{ Name = 'a case'; Status = 'failed'; Message = "nothing said 'build'`nnothing said 'test'" })

    $byName = @{}

    foreach ($rate in @(Get-CheckRate -Path @($testsReport, $scriptsReport, $casesReport))) {
        $byName[$rate.Name] = $rate
    }

    $passes = $byName['Forma.Tests.Passes']
    $fails = $byName['Forma.Tests.Fails']
    $skipped = $byName['Forma.Tests.Skipped']
    $steps = $byName['Scroll.test.js > Scroll steps by a page']
    $stops = $byName['Scroll.test.js > Scroll stops at the end']
    $broken = $byName['Broken.test.js']
    $case = $byName['a case']

    $wrong = @(
        if ($byName.Count -ne 7) { "the reports read as $($byName.Count) checks rather than 7" }
        if (-not $passes -or $passes.Executed -ne 1 -or $passes.Failed -ne 0) { 'a test the TRX holds as passed did not read as a passed check' }
        if (-not $fails -or $fails.Failed -ne 1 -or $fails.Error -ne 'Expected 1 but was 2') { "a test the TRX holds as failed did not read as a failed check with its message" }
        if (-not $skipped -or $skipped.Executed -ne 0) { 'a test the TRX holds as not run counted as run' }
        if (-not $steps -or $steps.Failed -ne 0 -or $steps.Executed -ne 1) { "a test Vitest passed did not read as a passed check named by its file and full name" }
        if (-not $stops -or $stops.Failed -ne 1 -or $stops.Error -ne 'expected 3 to be 4') { "a test Vitest failed did not read as a failed check with its failure's first line" }
        if (-not $broken -or $broken.Failed -ne 1 -or $broken.Error -ne 'SyntaxError: Unexpected token') { 'a script test file that failed with no test failing did not read as a failed check of its own' }
        if (-not $case -or $case.Failed -ne 1 -or $case.Error -ne "nothing said 'build'") { "a build case that failed did not read as a failed check with its first problem" }
    )

    $checkReports = [pscustomobject]@{ Name = $reportName; Passed = $wrong.Count -eq 0; Problems = $wrong; Output = '' }
}
catch {
    $checkReports = [pscustomobject]@{ Name = $reportName; Passed = $false; Problems = @("the check could not be made: $($_.Exception.Message)"); Output = '' }
}
finally {
    Remove-Item -LiteralPath $reportFolder -Recurse -Force -ErrorAction SilentlyContinue
}

# The progress is read off the results each project writes, each in a folder named for it, so it runs for real
# here on two projects of three finishing, one with a failed test whose name holds a space, beside the lines
# the testing platform prints as the projects run: what it runs, each failure, each project's summary, where
# it wrote the results and the run's summary.
$progressFolder = Join-Path $temporaryFolder "forma-progress-$([guid]::NewGuid().ToString('N'))"

try {
    $null = New-Item -ItemType Directory -Path $progressFolder
    $trx = @'
<?xml version="1.0" encoding="utf-8"?>
<TestRun xmlns="http://microsoft.com/schemas/VisualStudio/TeamTest/2010">
  <Times creation="2026-10-01T10:00:00.000+00:00" start="2026-09-30T10:00:00.000+00:00" finish="{0}" />
  <Results>{1}</Results>
  <ResultSummary outcome="{2}">
    <Counters total="{3}" executed="{3}" passed="{4}" failed="{5}" error="0" notExecuted="{6}" />
  </ResultSummary>
</TestRun>
'@
    $failure = '<UnitTestResult testName="Forma.B.Tests.Thing.Should_work(text: &quot;a b&quot;)" outcome="Failed" />'
    $first = Join-Path $progressFolder 'Forma.A.Tests' 'net11.0_x64' 'a.trx'
    $second = Join-Path $progressFolder 'Forma.B.Tests' 'net11.0_x64' 'b.trx'
    $null = New-Item -ItemType Directory -Path (Split-Path $first), (Split-Path $second)
    Set-Content -LiteralPath $first -Value ($trx -f '2026-10-01T10:00:00.052+00:00', '', 'Completed', 26, 26, 0, 0)
    Set-Content -LiteralPath $second -Value ($trx -f '2026-10-01T10:00:01.000+00:00', $failure, 'Failed', 13, 10, 1, 2)
    (Get-Item -LiteralPath $first).LastWriteTimeUtc = [datetime]::UtcNow.AddSeconds(-2)

    # A third project's results file the runner has created and not yet written, as a reader on Linux can see it.
    $third = Join-Path $progressFolder 'Forma.C.Tests' 'net11.0_x64' 'c.trx'
    $null = New-Item -ItemType Directory -Path (Split-Path $third)
    $null = New-Item -ItemType File -Path $third

    $module = Get-Module Forma.Build
    $runnerLines = @(
        'Running tests from C:\tests\Forma.A.Tests\bin\Debug\net11.0\Forma.A.Tests.dll (net11.0|x64)'
        'Running tests from C:\tests\Forma.B.Tests\bin\Debug\net11.0\Forma.B.Tests.dll (net11.0|x64)'
        ''
        'failed Forma.B.Tests.Thing.Should_work(text: "a b") (12ms)'
        '  Assert.Equal() Failure: Values differ'
        'C:\tests\Forma.A.Tests\bin\Debug\net11.0\Forma.A.Tests.dll (net11.0|x64) passed [+26/x0/?0] (52ms)'
        'C:\tests\Forma.B.Tests\bin\Debug\net11.0\Forma.B.Tests.dll (net11.0|x64) failed [+10/x1/?2] (1s 000ms)'
        '  In process file artifacts produced:'
        "    - $second"
        'Test run summary: Failed!'
        '  total: 13'
        '  failed: 1'
        '  succeeded: 10'
        '  skipped: 2'
        '  duration: 1s 052ms'
    )
    $shown = @($runnerLines | & $module { param($Folder) $input | Write-TestProgress -ProjectCount 3 -ResultsDirectory $Folder -Estimate ([timespan]::FromMinutes(5)) } $progressFolder 6>&1 | ForEach-Object { "$_" })
    $counted = & $module { param($Target) Get-TestProjectCount -Target $Target } (Initialize-BuildContext -RepositoryRoot $repositoryRoot).Solution
    $executedCount = & $module { param($Folder) Get-TestExecutionCount -ResultsDirectory $Folder } $progressFolder
    $emptyFolder = Join-Path $progressFolder 'Forma.D.Tests'
    $null = New-Item -ItemType Directory -Path $emptyFolder
    $executedNoneCount = & $module { param($Folder) Get-TestExecutionCount -ResultsDirectory $Folder } $emptyFolder

    $wrong = @(
        if ($shown -match '^Running tests from|In process file artifacts produced|\.trx$') { 'the runner''s announcements were shown' }
        if ($shown -match '\.dll \(net[^)]*\) (passed|failed) \[|^Test run summary|^\s+(total|failed|succeeded|skipped|duration): ') { 'the runner''s summaries were shown' }
        if (-not ($shown -match '^\s+\[1/3\] passed Forma\.A\.Tests, 26 tests in 52 ms .*left\)$')) { 'the first project finishing was not shown with its count and the time left' }
        if (-not ($shown -match '^\s+\[2/3\] FAILED Forma\.B\.Tests, 1 of 13 failed in 1 s')) { 'the failing project was not shown as failed with its counts' }
        if (-not ($shown -match '^failed Forma\.B\.Tests\.Thing\.Should_work') -or -not ($shown -match '^\s+Assert\.Equal\(\) Failure: Values differ$')) { 'a failed test and its message were not passed through' }
        if (-not ($shown -match '^\s+36 passed, 1 failed, 2 skipped, across 2 of 3 projects')) { 'the totals were not added up across the projects' }
        if (-not ($shown -match '^\s+1 project gave no result$')) { 'the project that gave no result was not reported' }
        if (-not ($shown -match '^\s+Forma\.B\.Tests\.Thing\.Should_work\(text: "a b"\)$')) { 'the failed test was not listed by name' }
        if ($counted -lt 2) { "the solution counted $counted test projects" }
        if ($executedCount -ne 39) { "the run's executed tests were counted as $executedCount rather than 39" }
        if ($executedNoneCount -ne 0) { "a run that wrote no results counted $executedNoneCount executed tests" }
    )

    $progress = [pscustomobject]@{
        Name     = 'a test run shows each project as it finishes, adds up the totals and counts what it executed'
        Passed   = $wrong.Count -eq 0
        Problems = $wrong
        Output   = ''
    }
}
catch {
    $progress = [pscustomobject]@{
        Name     = 'a test run shows each project as it finishes, adds up the totals and counts what it executed'
        Passed   = $false
        Problems = @("the check could not be made: $($_.Exception.Message)")
        Output   = ''
    }
}
finally {
    Remove-Item -LiteralPath $progressFolder -Recurse -Force -ErrorAction SilentlyContinue
}

# The packages' files are compared with the list the repository keeps of them, so it runs for real here on packages
# made for the purpose: one as the list names it, with a fingerprinted stylesheet bundle, one holding a file the list
# doesn't name and lacking one it does, one the list doesn't name, and a package the list names that the pack didn't
# make.
$packageFolder = Join-Path $temporaryFolder "forma-packages-$([guid]::NewGuid().ToString('N'))"

try {
    $null = New-Item -ItemType Directory -Path $packageFolder
    $newPackage = {
        param($Id, [string[]] $Files)

        $archive = [System.IO.Compression.ZipFile]::Open((Join-Path $packageFolder "$Id.1.0.0.nupkg"), 'Create')

        try {
            foreach ($name in @("$Id.nuspec", '[Content_Types].xml', '_rels/.rels', 'package/services/metadata/core-properties/a.psmdcp') + $Files) {
                $writer = [System.IO.StreamWriter]::new($archive.CreateEntry($name).Open())
                $writer.Write($(if ($name -like '*.nuspec') { "<package><metadata><id>$Id</id><version>1.0.0</version></metadata></package>" } else { $name }))
                $writer.Dispose()
            }
        }
        finally {
            $archive.Dispose()
        }
    }

    & $newPackage 'Forma.A' @('lib/net11.0/Forma.A.dll', 'staticwebassets/Forma.A.zfk2ozwrg0.bundle.scp.css', 'README.md')
    & $newPackage 'Forma.B' @('lib/net11.0/Forma.B.dll', 'lib/net11.0/Forma.B.stray.dll')
    & $newPackage 'Forma.C' @('lib/net11.0/Forma.C.dll')

    $list = Join-Path $packageFolder 'package-files.txt'
    $found = Join-Path $packageFolder 'found' 'package-files.txt'
    [System.IO.File]::WriteAllText($list, (@(
                '# A comment line.', '', 'Forma.A', '    README.md', '    lib/net11.0/Forma.A.dll',
                '    staticwebassets/Forma.A.{fingerprint}.bundle.scp.css', '', 'Forma.B', '    lib/net11.0/Forma.B.dll',
                '    README.md', '', 'Forma.D', '    lib/net11.0/Forma.D.dll'
            ) -join "`n"))

    $module = Get-Module Forma.Build
    $differences = @(& $module { param($Directory, $List, $Found) Test-PackageFile -Directory $Directory -ListPath $List -FoundPath $Found } $packageFolder $list $found)
    $written = if (Test-Path -LiteralPath $found) { [System.IO.File]::ReadAllText($found) } else { '' }
    $namedDifferences = @(& $module { param($Directory, $List, $Found) Test-PackageFile -Directory $Directory -ListPath $List -FoundPath $Found -PackageId 'Forma.B', 'Forma.D' } $packageFolder $list (Join-Path $packageFolder 'named' 'package-files.txt'))
    $namedExpected = @(
        'Forma.B lacks README.md'
        "Forma.B holds lib/net11.0/Forma.B.stray.dll, which the list doesn't name"
        'Forma.D is in the list, and the pack made no such package'
    )
    $expected = @(
        'Forma.B lacks README.md'
        "Forma.B holds lib/net11.0/Forma.B.stray.dll, which the list doesn't name"
        "Forma.C isn't in the list"
        'Forma.D is in the list, and the pack made no such package'
    )

    $wrong = @(
        foreach ($line in $expected) {
            if ($differences -cnotcontains $line) { "the difference '$line' wasn't found" }
        }

        foreach ($line in $differences) {
            if ($expected -cnotcontains $line) { "a difference was found where there is none: $line" }
        }

        if ($written -notmatch '(?m)^Forma\.C$' -or $written -notmatch '(?m)^    staticwebassets/Forma\.A\.\{fingerprint\}\.bundle\.scp\.css$') { 'the files the pack made weren''t written in the list''s form' }
        if (($namedDifferences -join ' | ') -cne ($namedExpected -join ' | ')) { "the packages named alone differed as '$($namedDifferences -join ' | ')' rather than '$($namedExpected -join ' | ')'" }
        if ($written -match 'nuspec|_rels|psmdcp|Content_Types') { 'the parts every package carries were written as its files' }
    )

    $packageFiles = [pscustomobject]@{
        Name     = 'the packages'' files are compared with the list kept of them, every package or the ones named'
        Passed   = $wrong.Count -eq 0
        Problems = $wrong
        Output   = ''
    }
}
catch {
    $packageFiles = [pscustomobject]@{
        Name     = 'the packages'' files are compared with the list kept of them, every package or the ones named'
        Passed   = $false
        Problems = @("the check could not be made: $($_.Exception.Message)")
        Output   = ''
    }
}
finally {
    Remove-Item -LiteralPath $packageFolder -Recurse -Force -ErrorAction SilentlyContinue
}

# Clearing a version from the examples' packages folder is run for real, against an examples folder made for the
# purpose whose NuGet configuration names a packages folder beside it, holding Forma's packages at the version
# cleared and at another, and another package at the version cleared.
$exampleFolder = Join-Path $temporaryFolder "forma-examples-$([guid]::NewGuid().ToString('N'))"

try {
    $examplesRoot = Join-Path $exampleFolder 'examples'
    $restored = Join-Path $exampleFolder 'restored'
    $null = New-Item -ItemType Directory -Path $examplesRoot

    foreach ($package in @('formaui-net.a/1.0.0-preview.1', 'formaui-net.a/0.9.0', 'formaui-net.b/1.0.0-preview.1', 'other.c/1.0.0-preview.1')) {
        $null = New-Item -ItemType Directory -Path (Join-Path $restored $package)
    }

    # A machine's own packages folder, which the examples' properties hold their folder over, holds the same packages.
    $machinePackages = Join-Path $exampleFolder 'machine'
    $null = New-Item -ItemType Directory -Path (Join-Path $machinePackages 'formaui-net.a/1.0.0-preview.1')
    [System.IO.File]::WriteAllText((Join-Path $examplesRoot 'Directory.Build.props'), '<Project><PropertyGroup><RestorePackagesPath>$(MSBuildThisFileDirectory)../restored/</RestorePackagesPath></PropertyGroup></Project>')

    $module = Get-Module Forma.Build
    $previousPackages = $env:NUGET_PACKAGES
    $env:NUGET_PACKAGES = $machinePackages

    try {
        & $module { param($Examples, $Version) Clear-ExamplePackage -Examples $Examples -Version $Version } $examplesRoot '1.0.0-preview.1'
    }
    finally {
        $env:NUGET_PACKAGES = $previousPackages
    }

    $wrong = @(
        foreach ($package in @('formaui-net.a/1.0.0-preview.1', 'formaui-net.b/1.0.0-preview.1')) {
            if (Test-Path -LiteralPath (Join-Path $restored $package)) { "$package was left in the examples' packages folder" }
        }

        foreach ($package in @('formaui-net.a/0.9.0', 'other.c/1.0.0-preview.1')) {
            if (-not (Test-Path -LiteralPath (Join-Path $restored $package))) { "$package was removed, which isn't Forma's at the version cleared" }
        }

        if (-not (Test-Path -LiteralPath (Join-Path $machinePackages 'formaui-net.a/1.0.0-preview.1'))) { "the machine's packages folder, which NUGET_PACKAGES names, was cleared" }
    )

    $examplePackages = [pscustomobject]@{
        Name     = 'a version is cleared from the packages folder the examples'' properties name, whatever NUGET_PACKAGES names'
        Passed   = $wrong.Count -eq 0
        Problems = $wrong
        Output   = ''
    }
}
catch {
    $examplePackages = [pscustomobject]@{
        Name     = 'a version is cleared from the packages folder the examples'' properties name, whatever NUGET_PACKAGES names'
        Passed   = $false
        Problems = @("the check could not be made: $($_.Exception.Message)")
        Output   = ''
    }
}
finally {
    Remove-Item -LiteralPath $exampleFolder -Recurse -Force -ErrorAction SilentlyContinue
}

# The examples' packages folder is held to the path MSBuild reads for real, against an examples folder made for the
# purpose whose properties name a packages folder beside it: a package's file at a path Windows takes passes, and one
# past it fails, naming it, where long paths aren't enabled, as MSBuild would skip it; elsewhere both pass.
$pathFolder = Join-Path $temporaryFolder "forma-example-paths-$([guid]::NewGuid().ToString('N'))"
$pathName = "the examples' packages folder holding a file past the path MSBuild reads fails, naming it, where long paths aren't enabled"

try {
    $examplesRoot = Join-Path $pathFolder 'examples'
    $restored = Join-Path $pathFolder 'restored'
    $null = New-Item -ItemType Directory -Path $examplesRoot
    [System.IO.File]::WriteAllText((Join-Path $examplesRoot 'Directory.Build.props'), '<Project><PropertyGroup><RestorePackagesPath>$(MSBuildThisFileDirectory)../restored/</RestorePackagesPath></PropertyGroup></Project>')
    $packageFolder = [System.IO.Directory]::CreateDirectory((Join-Path $restored 'other.c' '1.0.0' 'buildTransitive')).FullName
    [System.IO.File]::WriteAllText((Join-Path $packageFolder 'other.c.targets'), '<Project />')

    $module = Get-Module Forma.Build
    $assertPath = { param($Examples) Assert-ExamplePackagePath -Examples $Examples }
    $shortRefusal = $null

    try {
        & $module $assertPath $examplesRoot
    }
    catch {
        $shortRefusal = $_.Exception.Message
    }

    $longFile = Join-Path $packageFolder ('a' * [Math]::Max(1, 260 - $packageFolder.Length - 9) + '.targets')
    [System.IO.File]::WriteAllText($longFile, '<Project />')
    $longRefusal = $null

    try {
        & $module $assertPath $examplesRoot
    }
    catch {
        $longRefusal = $_.Exception.Message
    }

    $isLongPathRead = -not $IsWindows -or (Get-ItemPropertyValue -LiteralPath 'HKLM:\SYSTEM\CurrentControlSet\Control\FileSystem' -Name 'LongPathsEnabled' -ErrorAction Ignore) -eq 1
    $wrong = @(
        if ($shortRefusal) { "a packages folder whose every path Windows takes was refused: $shortRefusal" }
        if (-not $isLongPathRead -and ($null -eq $longRefusal -or -not $longRefusal.StartsWith("$longFile is $($longFile.Length) characters long", [StringComparison]::Ordinal))) { "a file $($longFile.Length) characters long was not refused by its path: $longRefusal" }
        if ($isLongPathRead -and $longRefusal) { "a file MSBuild reads where long paths are enabled was refused: $longRefusal" }
    )

    $examplePaths = [pscustomobject]@{ Name = $pathName; Passed = $wrong.Count -eq 0; Problems = $wrong; Output = '' }
}
catch {
    $examplePaths = [pscustomobject]@{ Name = $pathName; Passed = $false; Problems = @("the check could not be made: $($_.Exception.Message)"); Output = '' }
}
finally {
    Remove-Item -LiteralPath $pathFolder -Recurse -Force -ErrorAction SilentlyContinue
}

# The browser check's outcome is read for real off results made for the purpose: two runs, the second of which
# wrote no checks, a check failing in one run and another in both, and one an unreachable device interrupted; ten
# runs, a check failing in the second and the tenth, which a listing by name reads first; and a run in which every
# check was skipped, which is refused, unless a result is missing.
$outcomeFolder = Join-Path $temporaryFolder "forma-outcome-$([guid]::NewGuid().ToString('N'))"
$outcomeName = "the browser check's runs are read together in the order they ran, a missing result named, a step that ran no check refused, and what failed listed"

try {
    $runFolders = @('mixed/run-1', 'mixed/run-2', 'skipped/run-1', 'unwritten/run-1') | ForEach-Object { Join-Path $outcomeFolder $_ }

    foreach ($folder in $runFolders) {
        $null = New-Item -ItemType Directory -Path $folder
    }

    Set-Content -LiteralPath (Join-Path $runFolders[0] 'examples.json') -Value '{ "results": { "tests": [ { "name": "Smoke.Page", "status": "passed" } ] } }'
    Set-Content -LiteralPath (Join-Path $runFolders[0] 'checks.json') -Value @'
{ "results": { "tests": [
  { "name": "Checks.B", "status": "failed", "message": "B failed first" },
  { "name": "Checks.A", "status": "failed", "message": "A failed" },
  { "name": "Checks.C", "status": "passed" }
] } }
'@
    Set-Content -LiteralPath (Join-Path $runFolders[1] 'examples.json') -Value @'
{ "results": { "tests": [
  { "name": "Smoke.Page", "status": "passed" },
  { "name": "Checks.B", "status": "failed", "message": "B failed again" },
  { "name": "Checks.D", "status": "failed", "message": "Forma.Tests.Hosts.AndroidDeviceUnreachableException : device offline" }
] } }
'@
    Set-Content -LiteralPath (Join-Path $runFolders[2] 'checks.json') -Value '{ "results": { "tests": [ { "name": "Checks.A", "status": "skipped" } ] } }'

    foreach ($run in 1..10) {
        $folder = Join-Path $outcomeFolder 'ordered' "run-$run"
        $null = New-Item -ItemType Directory -Path $folder
        $status = if ($run -in 2, 10) { "`"status`": `"failed`", `"message`": `"B failed in run $run`"" } else { '"status": "passed"' }
        Set-Content -LiteralPath (Join-Path $folder 'checks.json') -Value "{ `"results`": { `"tests`": [ { `"name`": `"Checks.B`", $status } ] } }"
    }

    $module = Get-Module Forma.Build
    $readOutcome = { param($Path, $RunCount, $ExpectedResult, $Filter) Get-BrowserCheckOutcome -Path $Path -RunCount $RunCount -ExpectedResult $ExpectedResult -Filter $Filter }
    $mixed = & $module $readOutcome (Join-Path $outcomeFolder 'mixed') 2 @('examples.json', 'checks.json') $null
    $unwritten = & $module $readOutcome (Join-Path $outcomeFolder 'unwritten') 1 @('checks.json') $null
    $ordered = & $module $readOutcome (Join-Path $outcomeFolder 'ordered') 10 @('checks.json') $null
    $refusal = $null

    try {
        $null = & $module $readOutcome (Join-Path $outcomeFolder 'skipped') 1 @('checks.json') 'Runtime=android'
    }
    catch {
        $refusal = $_.Exception.Message
    }

    $failingNames = @($mixed.FailingChecks | ForEach-Object { $_.Name })
    $listing = & { & $module { param($Outcome) Write-CheckOutcome -Outcome $Outcome -RunCount 2 } $mixed } 6>&1 | Out-String
    $passedListing = & { & $module { param($Outcome) Write-CheckOutcome -Outcome $Outcome -RunCount 10 } ([pscustomobject]@{ MissingResults = @(); FailingChecks = @(); InterruptedChecks = @(); ExecutionCount = 10 }) } 6>&1 | Out-String

    $wrong = @(
        if ($listing -notmatch 'run 2 wrote no checks\.json' -or $listing -notmatch 'failed, in how many of the runs that ran it:\s+2 of 2\s+Checks\.B\s+B failed first\s+1 of 1\s+Checks\.A\s+A failed') { "the steps' listing did not name the missing result and each failing check behind how many runs failed it: $listing" }
        if ($listing -notmatch 'not run, the Android device unreachable, in how many runs:\s+1\s+Checks\.D' -or $listing -match 'every check passed') { "the steps' listing did not set the interrupted check apart: $listing" }
        if ($passedListing -notmatch 'every check passed in every run that ran it, 10 executions across 10 runs') { "the steps' listing did not say every check passed: $passedListing" }
        if ((@($mixed.MissingResults) -join '|') -ne 'run 2 wrote no checks.json') { "the missing results read as '$(@($mixed.MissingResults) -join '|')' rather than run 2's checks" }
        if (($failingNames -join '|') -ne 'Checks.B|Checks.A') { "the failing checks read as '$($failingNames -join '|')' rather than the one failing twice ahead of the one failing once" }
        if ($mixed.FailingChecks.Count -gt 0 -and $mixed.FailingChecks[0].Error -ne 'B failed first') { "a check failing twice kept '$($mixed.FailingChecks[0].Error)' rather than its first error" }
        if (@($ordered.FailingChecks).Count -ne 1 -or $ordered.FailingChecks[0].Error -ne 'B failed in run 2') { "a check failing in the second and the tenth of ten runs kept '$(@($ordered.FailingChecks | ForEach-Object { $_.Error }) -join '|')' rather than the second's error" }
        if ((@($mixed.InterruptedChecks | ForEach-Object { $_.Name }) -join '|') -ne 'Checks.D') { 'the check an unreachable device interrupted was not read apart' }
        if ($mixed.ExecutionCount -ne 6) { "the runs read as $($mixed.ExecutionCount) executions rather than 6" }
        if ((@($unwritten.MissingResults) -join '|') -ne 'run 1 wrote no checks.json' -or $unwritten.ExecutionCount -ne 0) { 'a run that wrote nothing was refused or read as having run' }
        if ($refusal -ne 'No check ran: every check the filter Runtime=android selects is one this machine skips.') { "a step whose every check was skipped was not refused with the filter named: $refusal" }
    )

    $checkOutcome = [pscustomobject]@{
        Name     = $outcomeName
        Passed   = $wrong.Count -eq 0
        Problems = $wrong
        Output   = ''
    }
}
catch {
    $checkOutcome = [pscustomobject]@{
        Name     = $outcomeName
        Passed   = $false
        Problems = @("the check could not be made: $($_.Exception.Message)")
        Output   = ''
    }
}
finally {
    Remove-Item -LiteralPath $outcomeFolder -Recurse -Force -ErrorAction SilentlyContinue
}

# A run's progress feed is written as its steps run, so a step runs for real here, into a progress folder made for the
# purpose, reading a runner's report: a host's line among its messages, a timing the checks' process wrote, a check that
# passed, one that failed and one skipped, each named by its class and its runtime; the feed is then removed, as a clean removes the artifacts, and the
# next event starts it again. A context made without recording leaves the feed alone.
$feedFolder = Join-Path $temporaryFolder "forma-feed-$([guid]::NewGuid().ToString('N'))"
$feedName = "a run's feed records its steps, the checks' process's timings and its checks by class and runtime, starts again once removed, and the console names each check"

try {
    $module = Get-Module Forma.Build
    $class = 'Forma.Blazor.Browser.Tests.Components.InputsTests+RadioGroup'
    $report = @(
        'info: Now listening on: http://127.0.0.1:5123'
        '{"$type":"discovery-complete","TestCasesToRun":3}'
        'forma-timing {"name":"launching Chrome","seconds":1.5}'
        foreach ($index in 1..3) {
            '{"$type":"test-case-starting","TestCaseUniqueID":"c' + $index + '","TestClassName":"' + $class + '","TestMethodName":"Should_move_' + $index + '","Traits":{"Runtime":["webkit"]}}'
            '{"$type":"test-starting","TestCaseUniqueID":"c' + $index + '","TestUniqueID":"t' + $index + '","TestDisplayName":"' + $class + '.Should_move_' + $index + '"}'
        }
        # A runner writing to a console that takes color, as a CI runner's, wraps its lines in color codes.
        "`e[0m`e[37m" + '{"$type":"test-passed","TestUniqueID":"t1","ExecutionTime":1.5}' + "`e[0m"
        '{"$type":"test-case-finished","TestCaseUniqueID":"c1"}'
        '{"$type":"test-failed","TestUniqueID":"t2","ExecutionTime":4.25,"ExceptionTypes":["Microsoft.Playwright.PlaywrightException"],"Messages":["Locator expected to be checked"],"StackTraces":["   at Checks.Should_move_2()"]}'
        '{"$type":"test-case-finished","TestCaseUniqueID":"c2"}'
        '{"$type":"test-skipped","TestUniqueID":"t3","Reason":"WebView2 runs on Windows alone"}'
        '{"$type":"test-case-finished","TestCaseUniqueID":"c3"}'
        '{"$type":"test-assembly-finished","TestsTotal":3,"TestsFailed":1,"TestsSkipped":1,"ExecutionTime":6}'
    )

    $run = & $module {
        param($Folder, $Report, $Root)

        $script:ProgressFolder = $Folder
        $script:ProgressPath = $null

        try {
            $convert = ${function:ConvertFrom-XunitReport}
            $command = { $Report | & $convert -Suite 'checks' }.GetNewClosure()
            $output = & {
                $null = Invoke-BuildStep -Name 'browser' -Target 'a report' -Description 'read a report' -Command $command
            } 6>&1 | Out-String
            $first = @(Get-ChildItem -LiteralPath $Folder -Filter '*.ndjson' -File)
            $events = @(foreach ($file in $first) { Get-Content -LiteralPath $file.FullName | ConvertFrom-Json })

            Remove-Item -LiteralPath $Folder -Recurse -Force
            Write-BuildProgress -ProgressEvent @{ type = 'phase'; name = 'after the clean' }
            $restarted = @(Get-ChildItem -LiteralPath $Folder -Filter '*.ndjson' -File -ErrorAction SilentlyContinue)
            $restartedEvents = @(foreach ($file in $restarted) { Get-Content -LiteralPath $file.FullName | ConvertFrom-Json })

            $script:ProgressFolder = $null
            $script:ProgressPath = $null
            $null = Initialize-BuildContext -RepositoryRoot $Root
            $isRecordingUnasked = [bool]$script:ProgressFolder
        }
        finally {
            $script:ProgressFolder = $null
            $script:ProgressPath = $null
        }

        [pscustomobject]@{ Output = $output; Files = $first.Count; Events = $events; Restarted = $restartedEvents; IsRecordingUnasked = $isRecordingUnasked }
    } $feedFolder $report $repositoryRoot

    $checks = @($run.Events | Where-Object { $_.type -eq 'check' -and $_.state -ne 'started' })
    $failedCheck = $checks | Where-Object { $_.state -eq 'failed' }
    $wrong = @(
        if ($run.Files -ne 1) { "the run wrote $($run.Files) feeds rather than one" }
        if ($run.Events.Count -eq 0 -or $run.Events[0].type -ne 'run' -or $run.Events[0].state -ne 'started') { 'the feed did not open with the run' }
        if (-not ($run.Events | Where-Object { $_.type -eq 'step' -and $_.name -eq 'browser' -and $_.state -eq 'started' })) { "the step's start was not recorded" }
        if (-not ($run.Events | Where-Object { $_.type -eq 'step' -and $_.name -eq 'browser' -and $_.state -eq 'passed' })) { "the step's end was not recorded" }
        if (-not ($run.Events | Where-Object { $_.type -eq 'suite' -and $_.state -eq 'started' -and $_.total -eq 3 })) { 'the suite and its count were not recorded' }
        if (($checks.state -join ',') -ne 'passed,failed,skipped') { "the checks were recorded as '$($checks.state -join ',')'" }
        if (@($checks | Where-Object { $_.class -ne 'InputsTests+RadioGroup' -or $_.runtime -ne 'webkit' }).Count -gt 0) { 'a check was not recorded by its class and runtime' }
        if (-not $failedCheck -or $failedCheck.message -ne 'Microsoft.Playwright.PlaywrightException : Locator expected to be checked') { "the failure's message was not recorded with its exception" }
        if ($run.Output -notmatch 'Now listening on') { "the host's line was not shown" }
        if ($run.Output -notmatch '\[\s*0%\] passed\s+InputsTests\+RadioGroup\.Should_move_1 \[webkit\]' -or $run.Output -notmatch '\[\s*67%\] skipped') { 'the checks were not named with their class and runtime behind the share of the test cases finished' }
        if (-not ($run.Events | Where-Object { $_.type -eq 'cases' -and $_.finished -eq 3 -and $_.total -eq 3 })) { 'the test cases finished were not recorded' }
        if (-not ($run.Events | Where-Object { $_.type -eq 'timing' -and $_.name -eq 'launching Chrome' -and $_.seconds -eq 1.5 -and $_.suite -eq 'checks' })) { "a timing the checks' process wrote was not recorded" }
        if ($run.Output -notmatch 'launching Chrome, 1[.,]5 s' -or $run.Output -match 'forma-timing') { "a timing the checks' process wrote was not shown as what took how long" }
        if ($run.Output -notmatch 'FAILED\s+InputsTests\+RadioGroup\.Should_move_2' -or $run.Output -notmatch 'at Checks\.Should_move_2') { 'the failed check was not shown with its stack' }
        if ($run.Restarted.Count -lt 2 -or $run.Restarted[0].type -ne 'run' -or $run.Restarted[-1].name -ne 'after the clean') { 'an event after the feed was removed did not start it again' }
        if ($run.IsRecordingUnasked) { 'a context made without recording records the run' }
    )

    $feed = [pscustomobject]@{ Name = $feedName; Passed = $wrong.Count -eq 0; Problems = $wrong; Output = $run.Output }
}
catch {
    $feed = [pscustomobject]@{ Name = $feedName; Passed = $false; Problems = @("the check could not be made: $($_.Exception.Message)"); Output = '' }
}
finally {
    Remove-Item -LiteralPath $feedFolder -Recurse -Force -ErrorAction SilentlyContinue
}

# A run is followed through a log teeing every stream it writes, so a step runs for real here and what its command writes,
# a line and an object alike, has to reach those streams.
$stepOutputName = "a step's command writes what it prints to the streams a log of the run records"

try {
    $module = Get-Module Forma.Build
    $recorded = & {
        & $module {
            $null = Invoke-BuildStep -Name 'probe' -Target 'a command' -Description 'write a line and an object' -Command {
                'a line the command wrote'
                [pscustomobject]@{ Name = 'an object the command wrote' }
            }
        }
    } *>&1 | Out-String

    $wrong = @(
        if ($recorded -notmatch 'a line the command wrote') { "the command's line didn't reach the streams" }
        if ($recorded -notmatch 'an object the command wrote') { "the command's object didn't reach the streams" }
    )

    $stepOutput = [pscustomobject]@{ Name = $stepOutputName; Passed = $wrong.Count -eq 0; Problems = $wrong; Output = $recorded }
}
catch {
    $stepOutput = [pscustomobject]@{ Name = $stepOutputName; Passed = $false; Problems = @("the check could not be made: $($_.Exception.Message)"); Output = '' }
}

# The documents a package ships are read off the projects: the README and the third-party notices beside each packable
# project, and each Markdown file a project packs, the root README among them, each by its path from the root.
$shippedName = "the documents the packages ship are each packable project's README and notices and each Markdown file a project packs, never a project's that doesn't pack"

try {
    $shippedDocuments = @(Get-ShippedDocument -RepositoryRoot $repositoryRoot)
    $wrong = @(
        foreach ($expected in 'README.md', 'src/Blazor/Forma.Blazor.Charts/README.md', 'src/Framework/Forma.Framework.Localization/THIRD-PARTY-NOTICES.md') {
            if ($shippedDocuments -cnotcontains $expected) { "$expected isn't listed" }
        }
        foreach ($unexpected in 'src/Blazor/Forma.Blazor.Showcase/README.md', 'CHANGELOG.md') {
            if ($shippedDocuments -ccontains $unexpected) { "$unexpected is listed" }
        }
        foreach ($document in $shippedDocuments) {
            if (-not (Test-Path -LiteralPath (Join-Path $repositoryRoot $document) -PathType Leaf)) { "$document names no file" }
            if ($document -match '\\') { "$document isn't written with forward slashes" }
        }
        if (@($shippedDocuments | Select-Object -Unique).Count -ne $shippedDocuments.Count) { 'a document is listed twice' }
    )

    $shipped = [pscustomobject]@{ Name = $shippedName; Passed = $wrong.Count -eq 0; Problems = $wrong; Output = ($shippedDocuments -join "`n") }
}
catch {
    $shipped = [pscustomobject]@{ Name = $shippedName; Passed = $false; Problems = @("the check could not be made: $($_.Exception.Message)"); Output = '' }
}

# The gate's shuffled run of the script tests reaches the runner with the commit's seed once the tests pass in their own
# order, and is skipped where they fail there, which a stand-in for the runner, saying what it was given, shows.
$shuffleName = "the gate shuffles the script tests on the commit's seed once they pass in their order, and only then"
$standIn = Join-Path $temporaryFolder ("forma-scripts-" + [guid]::NewGuid().ToString('N'))

try {
    New-Item -ItemType Directory -Path (Join-Path $standIn 'node_modules') -Force | Out-Null
    $context = Initialize-BuildContext -RepositoryRoot $repositoryRoot
    $context.ScriptTests = $standIn
    $context.Timings = Join-Path $standIn 'timings.json'
    $manifest = Join-Path $standIn 'package.json'

    Set-Content -LiteralPath $manifest -Value '{ "scripts": { "test": "node -e \"console.log(''given:'', ...process.argv.slice(1))\" --" } }'
    $passing = (Invoke-Gate -Context $context -Target Scripts *>&1 | Out-String)

    Set-Content -LiteralPath $manifest -Value '{ "scripts": { "test": "node -e \"process.exit(1)\"" } }'
    $failing = (Invoke-Gate -Context $context -Target Scripts *>&1 | Out-String)

    $wrong = @(
        if ($passing -notmatch [regex]::Escape("given: --sequence.shuffle.tests --sequence.seed=$commitSeed")) { "the shuffled run didn't reach the runner with seed $commitSeed" }
        if ($passing -notmatch [regex]::Escape("-Shuffle -Seed $commitSeed runs the tests in this order again")) { "the shuffled run didn't say how to replay it" }
        if ($failing -match '-- shuffle') { 'the shuffled run ran after the script tests failed in their order' }
        if ($failing -notmatch 'Skipped the shuffled run') { "the skipped shuffled run wasn't named" }
    )

    $shuffle = [pscustomobject]@{ Name = $shuffleName; Passed = $wrong.Count -eq 0; Problems = $wrong; Output = $passing + $failing }
}
catch {
    $shuffle = [pscustomobject]@{ Name = $shuffleName; Passed = $false; Problems = @("the check could not be made: $($_.Exception.Message)"); Output = '' }
}
finally {
    Remove-Item -LiteralPath $standIn -Recurse -Force -ErrorAction SilentlyContinue
}

# Which checks open an example is read off the checks' sources for real: the browser checks themselves, where a filter
# selecting the example hosts' check alone opens the examples as the Blazor Hybrid examples' check does and a component
# check opens none, and checks made for the purpose, where a check reaching the examples through a helper of its own opens
# them and one naming another of the host's members, which a doc comment of the examples' folder names, doesn't.
$openerFolder = Join-Path $temporaryFolder "forma-example-checks-$([guid]::NewGuid().ToString('N'))"
$openerName = 'a filtered browser check publishes the examples for each check that opens one, as the checks'' sources read'

try {
    $null = New-Item -ItemType Directory -Path $openerFolder
    [System.IO.File]::WriteAllText((Join-Path $openerFolder 'BrowserHost.cs'), @'
public sealed class BrowserHost
{
    private readonly string _examples = System.Environment.GetEnvironmentVariable("FORMA_BROWSER_EXAMPLES");

    public string Address => "http://localhost";

    /// <summary>The folder <c>_examples</c> holds, which <see cref="Address"/> serves nothing from.</summary>
    public string ExamplesFolder => _examples;
}
'@)
    [System.IO.File]::WriteAllText((Join-Path $openerFolder 'ExampleOpener.cs'), 'public static class ExampleOpener { public static string Open(BrowserHost host) => host.ExamplesFolder; }')
    [System.IO.File]::WriteAllText((Join-Path $openerFolder 'WrappedTests.cs'), 'public sealed class WrappedTests { public string Should_open(BrowserHost host) => ExampleOpener.Open(host); }')
    [System.IO.File]::WriteAllText((Join-Path $openerFolder 'AddressTests.cs'), 'public sealed class AddressTests { public string Should_read(BrowserHost host) => host.Address; }')

    $module = Get-Module Forma.Build
    $opensExample = { param($Checks, $Selected) Test-ExampleCheck -Checks $Checks -SelectedChecks $Selected }
    $browserChecks = Join-Path $repositoryRoot 'tests/e2e/Forma.Blazor.Browser.Tests/Forma.Blazor.Browser.Tests.csproj'
    $madeChecks = Join-Path $openerFolder 'Checks.csproj'
    $wrong = @(
        if (-not (& $module $opensExample $browserChecks @('Forma.Blazor.Browser.Tests.ExampleHostTests.Should_switch_each_runtime_alone_under_an_independent_client_culture'))) { "the example hosts' check alone didn't open the examples" }
        if (-not (& $module $opensExample $browserChecks @('Forma.Blazor.Browser.Tests.WebViewExampleTests.Should_start_in_the_culture_its_last_run_saved'))) { "the Blazor Hybrid examples' check didn't open the examples" }
        if (& $module $opensExample $browserChecks @('Forma.Blazor.Browser.Tests.Components.ExplorerTests+ExplorerKeyboard.Should_enter_and_leave_the_details_at_one_tab_stop_and_run_an_item_s_actions_and_open_it_from_the_keyboard(runtime: "server")')) { 'a component check opened the examples' }
        if (-not (& $module $opensExample $madeChecks @('Checks.WrappedTests.Should_open'))) { 'a check reaching the examples through a helper of its own didn''t open them' }
        if (& $module $opensExample $madeChecks @('Checks.AddressTests.Should_read')) { 'a check naming another of the host''s members opened the examples' }
    )

    $exampleOpeners = [pscustomobject]@{ Name = $openerName; Passed = $wrong.Count -eq 0; Problems = $wrong; Output = '' }
}
catch {
    $exampleOpeners = [pscustomobject]@{ Name = $openerName; Passed = $false; Problems = @("the check could not be made: $($_.Exception.Message)"); Output = '' }
}
finally {
    Remove-Item -LiteralPath $openerFolder -Recurse -Force -ErrorAction SilentlyContinue
}

# A share of the browser checks is worked out from the listing of them every machine makes alike, so it runs for real here
# on a listing made for the purpose: classes of several sizes, a theory's rows, an Android row, an early row, an example
# host's check and a line the runner writes about itself.
$sharesName = "the browser checks split into shares by whole classes, the largest first, the same way from one listing, the examples' and Android's left out"

try {
    $module = Get-Module Forma.Build
    $listing = @(
        'xUnit.net v3 In-Process Runner'
        foreach ($index in 1..5) { "Checks.Big.Should_$index(runtime: `"server`")" }
        foreach ($index in 1..3) { "Checks.Middle+Nested.Should_$index" }
        'Checks.Middle+Nested.Should_9(runtime: "android")'
        'Checks.Small.Should_1(runtime: "server-early")'
        'Checks.Small.Should_2'
        'Checks.Small.Should_3'
        'Checks.Tiny.Should_1'
        'Forma.Blazor.Browser.Tests.ExampleHostTests.Should_open'
    )
    $shares = @(& $module { param($Check) Get-CheckShare -Check $Check -ExampleClass @('ExampleHostTests') -Count 2 } $listing)
    $sharesEarly = @(& $module { param($Check) Get-CheckShare -Check $Check -ExampleClass @('ExampleHostTests') -Count 2 -Early } $listing)
    $sharesAgain = @(& $module { param($Check) Get-CheckShare -Check $Check -ExampleClass @('ExampleHostTests') -Count 2 } @($listing | Sort-Object -Descending))
    $sharesAndroid = @(& $module { param($Check) Get-CheckShare -Check $Check -ExampleClass @('ExampleHostTests') -Count 2 -Android } $listing)
    $wrong = @(
        if ($shares.Count -ne 2) { "the checks were split into $($shares.Count) shares rather than 2" }
        if (($shares[0].Classes -join ',') -ne 'Checks.Big,Checks.Tiny') { "the first share took $($shares[0].Classes -join ', ') rather than the largest class and, the shares then even, the last" }
        if (($shares[1].Classes -join ',') -ne 'Checks.Middle+Nested,Checks.Small') { "the second share took $($shares[1].Classes -join ', ') rather than the next two classes" }
        if ($shares[0].Count -ne 6 -or $shares[1].Count -ne 5) { "the shares counted $($shares[0].Count) and $($shares[1].Count) checks rather than 6 and 5, without Android's row or an early run" }
        if ($sharesEarly[1].Count -ne 6) { 'an early run asked for was not counted' }
        if (($sharesAndroid[0].Classes -join ',') -ne 'Checks.Middle+Nested' -or $sharesAndroid[0].Count -ne 1 -or $sharesAndroid[1].Count -ne 0) { "the Android checks split as $($sharesAndroid[0].Classes -join ', ') rather than their one class alone" }
        if ((($sharesAgain | ForEach-Object { $_.Classes -join ',' }) -join ';') -ne (($shares | ForEach-Object { $_.Classes -join ',' }) -join ';')) { 'the listing in another order split another way' }
        if (@($shares | Where-Object { $_.Classes -match 'ExampleHostTests' }).Count -gt 0) { "the examples' checks went to a share" }
    )
    $checkShares = [pscustomobject]@{ Name = $sharesName; Passed = $wrong.Count -eq 0; Problems = $wrong; Output = '' }
}
catch {
    $checkShares = [pscustomobject]@{ Name = $sharesName; Passed = $false; Problems = @("the check could not be made: $($_.Exception.Message)"); Output = '' }
}

# What the check loop builds is worked out from the files changed, so it runs for real here against the repository's own
# projects: a check's file alone, a component's, a document, the automation's file, a build properties file, a project
# file and no comparison.
$loopBuildName = "the loop builds the checks' project alone for a check's change, what a component reaches, nothing for a document, the automation's file or the list of each package's files, and everything for a file outside the projects, the analyzers the root build files reference or no comparison"

try {
    $module = Get-Module Forma.Build
    $plans = & $module {
        param($Root)

        $context = Initialize-BuildContext -RepositoryRoot $Root
        $graph = Get-ProjectGraph -Context $context
        $plan = { param($Paths) Get-CheckLoopBuild -Context $context -Graph $graph -ChangedPath $Paths }

        @{
            Check     = & $plan @('tests/e2e/Forma.Blazor.Browser.Tests/Components/MenusTests.cs')
            Component = & $plan @('src/Blazor/Forma.Blazor/Components/Menus/FormaDropDownMenu.razor.cs')
            Document  = & $plan @('docs/proposals/verification-design.md', 'scripts/build/loop.ps1')
            Automation = & $plan @('dev-workflows.json')
            PackageFiles = & $plan @('eng/package-files.txt')
            Props     = & $plan @('Directory.Build.props')
            Analyzer  = & $plan @('eng/Forma.Analyzers/KeptMembersGenerator.cs')
            Project   = & $plan @('tests/e2e/Forma.Blazor.Browser.Tests/Forma.Blazor.Browser.Tests.csproj')
            Unknown   = & $plan $null
        }
    } $repositoryRoot

    $wrong = @(
        if (-not $plans.Check.IsChecksAlone -or ($plans.Check.Roots -join ',') -ne 'checks' -or $plans.Check.Restores) { "a check's change built $($plans.Check.Roots -join ', ') rather than the checks' project alone, unrestored" }
        if (($plans.Component.Roots | Sort-Object) -join ',' -ne 'components,host' -or $plans.Component.IsChecksAlone) { "a component's change built $($plans.Component.Roots -join ', ') rather than the components host and the host" }
        if ($plans.Document.Roots.Count -ne 0) { "a document's change built $($plans.Document.Roots -join ', ')" }
        if ($plans.Automation.Roots.Count -ne 0) { "the automation's file built $($plans.Automation.Roots -join ', ')" }
        if ($plans.PackageFiles.Roots.Count -ne 0) { "the list of each package's files, which only the examples' pack reads, built $($plans.PackageFiles.Roots -join ', ')" }
        if ($plans.Props.Roots.Count -ne 3 -or -not $plans.Props.Restores) { 'a build properties file did not build and restore everything' }
        if ($plans.Analyzer.Roots.Count -ne 3) { "the analyzers every trimmable library builds with built $($plans.Analyzer.Roots -join ', ') rather than everything" }
        if (-not $plans.Project.Restores -or $plans.Project.IsChecksAlone) { "a project file's change built the checks' project alone without restoring" }
        if ($plans.Unknown.Roots.Count -ne 3 -or -not $plans.Unknown.Restores) { 'a loop with nothing to compare with did not build and restore everything' }
    )
    $loopBuild = [pscustomobject]@{ Name = $loopBuildName; Passed = $wrong.Count -eq 0; Problems = $wrong; Output = '' }
}
catch {
    $loopBuild = [pscustomobject]@{ Name = $loopBuildName; Passed = $false; Problems = @("the check could not be made: $($_.Exception.Message)"); Output = '' }
}

# A build skips a file older than what it built, so the loop dates a changed file anew where it's older than its last
# build, which runs for real here on files made for the purpose: one put back with an earlier time, one written since,
# a folder and a file gone, and the same files where the state doesn't say when it was built.
$loopTimeName = "the loop gives a changed file dated before its last build the current time, every changed file where that build's time isn't known, and leaves a newer file, a folder and a deleted file as they are"
$loopTimeFolder = Join-Path $temporaryFolder "forma-loop-time-$([guid]::NewGuid().ToString('N'))"

try {
    $null = New-Item -ItemType Directory -Path (Join-Path $loopTimeFolder 'folder') -Force
    $builtAt = [DateTime]::UtcNow.AddMinutes(-10)
    $older = Join-Path $loopTimeFolder 'older.cs'
    $newer = Join-Path $loopTimeFolder 'newer.cs'
    Set-Content -LiteralPath $older -Value 'put back'
    Set-Content -LiteralPath $newer -Value 'written since'
    (Get-Item -LiteralPath $older).LastWriteTimeUtc = $builtAt.AddHours(-1)
    (Get-Item -LiteralPath $newer).LastWriteTimeUtc = $builtAt.AddMinutes(5)
    $context = [pscustomobject]@{ RepositoryRoot = $loopTimeFolder }
    $paths = @('older.cs', 'newer.cs', 'folder', 'gone.cs')
    $module = Get-Module Forma.Build
    $update = { param($Context, $Paths, $BuiltAt) Update-ChangedFileTime -Context $Context -ChangedPath $Paths -BuiltAt $BuiltAt }
    $started = [DateTime]::UtcNow
    $dated = @(& $module $update $context $paths $builtAt.Ticks)
    $olderTime = (Get-Item -LiteralPath $older).LastWriteTimeUtc
    $newerTime = (Get-Item -LiteralPath $newer).LastWriteTimeUtc
    $datedUnknown = @(& $module $update $context $paths $null)
    $datedNone = @(& $module $update $context $null $builtAt.Ticks)
    $wrong = @(
        if (($dated -join ',') -ne 'older.cs') { "the files dated anew were $($dated -join ', ') rather than the one put back with an earlier time" }
        if ($olderTime -lt $started) { "the file put back with an earlier time kept $olderTime" }
        if ($newerTime -ne $builtAt.AddMinutes(5)) { "the file written since the build was dated $newerTime" }
        if (($datedUnknown -join ',') -ne 'older.cs,newer.cs') { "with the build's time unknown, the files dated anew were $($datedUnknown -join ', ') rather than both files" }
        if ($datedNone.Count -ne 0) { "with no file changed, $($datedNone -join ', ') was dated anew" }
    )
    $loopTime = [pscustomobject]@{ Name = $loopTimeName; Passed = $wrong.Count -eq 0; Problems = $wrong; Output = '' }
}
catch {
    $loopTime = [pscustomobject]@{ Name = $loopTimeName; Passed = $false; Problems = @("the check could not be made: $($_.Exception.Message)"); Output = '' }
}
finally {
    Remove-Item -LiteralPath $loopTimeFolder -Recurse -Force -ErrorAction SilentlyContinue
}

# What each browser check opens is read off the checks' own sources, so it runs for real here against them: a culture
# check opening the host the culture checks start, a component's check opening the components host and the pages it names
# by literal paths, a check naming its pages through a theory's data, and a download check reading the hosts' publishes;
# and the loop serves a component's theory in every row but a web view's, and a fact of its class opening the components
# host alone, but no check of a web view's or reading a publish; and a theory has a web view's row by the sets its member
# data names, its own class's before a shared one of the same name, any of several.
$mapName = "each browser check opens the hosts its members reach and the pages its literals name, read off the checks' sources, the loop serves each method by what it opens, and a theory has a web view's row where a set of its rows does"

try {
    $module = Get-Module Forma.Build
    $map = @{}

    foreach ($check in @(& $module { param($Root) Get-BrowserCheckMap -Context (Initialize-BuildContext -RepositoryRoot $Root) } $repositoryRoot)) {
        $map[$check.Name] = $check
    }

    $overflow = $map['MenusTests+OverflowMenu']
    $isServed = { param($Check, $Runtime = '') & $module { param($Read, $Row) Test-LoopServedCheck -Check $Read -Runtime $Row } $Check $Runtime }
    $theory = @($overflow.Checks.Values | Where-Object IsOverRuntimes | Select-Object -First 1)
    $staticFact = $map['MenusTests+ShareMenu'].Checks['Should_copy_its_link_from_its_sheet_on_a_static_page']
    $webViewChecks = @($map['WebViewProbeTests'].Checks.Values)
    $publishReaders = @($map.Values | ForEach-Object { $_.Checks.Values } | Where-Object { $_.Hosts.Contains('published') })
    $engineTheory = $map['ButtonsTests+Button'].Checks['Should_draw_the_mini_size_s_edge_in_forced_colors']
    $ownSetTheory = $map['NavigationBoundaryTests'].Checks['Should_navigate_back_and_forward_through_the_router']
    $twoSetTheory = $map['InputsTests+Suggestions'].Checks['Should_scroll_its_list_under_a_finger_s_drag_and_accept_nothing']
    $wrong = @(
        if (-not $map['CultureTests'] -or -not $map['CultureTests'].Hosts.Contains('host') -or $map['CultureTests'].Hosts.Contains('components')) { "the culture checks opened $(@($map['CultureTests'].Hosts) -join ', ') rather than the host the culture checks start" }
        if (-not $overflow -or -not $overflow.Hosts.Contains('components') -or $overflow.Hosts.Contains('host') -or -not $overflow.Pages.Contains('overflow-menu') -or $overflow.AnyPage) { "the overflow menu's checks opened $(@($overflow.Hosts) -join ', ') and $(@($overflow.Pages) -join ', ') rather than the components host and its page" }
        if (-not $map['DownloadTests'] -or -not $map['DownloadTests'].Hosts.Contains('published')) { "the download checks didn't read the hosts' publishes" }
        if (@($map.Values | Where-Object { $_.AnyPage }).Count -gt 3) { "$(@($map.Values | Where-Object { $_.AnyPage }).Count) checks may open any page, where the ones reading every page alone should" }
        if ($theory.Count -eq 0 -or -not (& $isServed $theory[0] 'server') -or (& $isServed $theory[0] 'webview')) { "the overflow menu's theory wasn't the loop's in a server's row alone of a server's and a web view's" }
        if (-not $staticFact -or -not (& $isServed $staticFact)) { "the share menu's static page fact, opening $(if ($staticFact) { @($staticFact.Hosts) -join ', ' }), wasn't the loop's" }
        if ($webViewChecks.Count -eq 0 -or @($webViewChecks | Where-Object { & $isServed $_ }).Count -gt 0) { "a web view's checks were the loop's: $(@($webViewChecks | Where-Object { & $isServed $_ } | ForEach-Object Name) -join ', ')" }
        if ($publishReaders.Count -eq 0 -or @($publishReaders | Where-Object { & $isServed $_ }).Count -gt 0) { "checks reading a publish were the loop's: $(@($publishReaders | Where-Object { & $isServed $_ } | ForEach-Object Name) -join ', ')" }
        if ($theory.Count -eq 0 -or -not $theory[0].HasWebViewRow) { "the overflow menu's theory over every runtime had no web view's row" }
        if (-not $engineTheory -or $engineTheory.HasWebViewRow) { "the button's theory over the engines' runtimes $(if ($engineTheory) { 'had a web view''s row' } else { 'was missing' })" }
        if (-not $ownSetTheory -or $ownSetTheory.HasWebViewRow) { "the navigation boundary's theory over its own runtimes $(if ($ownSetTheory) { 'had a web view''s row' } else { 'was missing' })" }
        if (-not $twoSetTheory -or -not $twoSetTheory.HasWebViewRow) { "the suggestions' theory over the touch and hybrid runtimes $(if ($twoSetTheory) { 'had no web view''s row' } else { 'was missing' })" }
    )
    $checkMap = [pscustomobject]@{ Name = $mapName; Passed = $wrong.Count -eq 0; Problems = $wrong; Output = '' }
}
catch {
    $checkMap = [pscustomobject]@{ Name = $mapName; Passed = $false; Problems = @("the check could not be made: $($_.Exception.Message)"); Output = '' }
}

# The checks a change reaches are worked out from the repository's own checks, pages and components, so it runs for real here:
# a check's file, a check page, a component, a document, a document a check reads, the automation's file, the build's own
# scripts, a build properties file, a file every project's build reads, and the root properties changed in their version
# alone beside the package file list; and whether the check loop runs the checks, at the limit of facts and theories, past
# it and for every check.
$affectedName = "a change reaches its own checks, the checks opening a page it changed or one using a component it changed, the checks reading a document it changed and none for another document, the automation's file or the build's own scripts, every check for a build file, a file every project's build reads and a project the root build files reference, and the example hosts' checks alone for a version-only change and the package file list, and the check loop runs its checks up to the limit of facts and theories, never where it reaches every check"

try {
    $module = Get-Module Forma.Build
    $reached = & $module {
        param($Root)

        $context = Initialize-BuildContext -RepositoryRoot $Root
        $names = { param($Paths) @(Get-AffectedCheck -Context $context -ChangedPath $Paths) }
        $withFacts = {
            param($Count)
            $facts = @{}
            foreach ($index in 1..$Count) { $facts["Fact$index"] = $null }
            [pscustomobject]@{ Checks = $facts; Everything = $false }
        }
        $props = & $names @('Directory.Build.props')

        @{
            AtLimit   = Test-AffectedCheckFitsLoop -Check @(& $withFacts $script:AffectedCheckLoopLimit)
            PastLimit = Test-AffectedCheckFitsLoop -Check @((& $withFacts $script:AffectedCheckLoopLimit), (& $withFacts 1))
            PropsFitLoop = Test-AffectedCheckFitsLoop -Check $props
            Own       = @(Get-BrowserCheckMap -Context $context | Where-Object { [System.IO.Path]::GetFileName($_.File) -eq 'MenusTests.cs' })
            Check     = & $names @('tests/e2e/Forma.Blazor.Browser.Tests/Components/MenusTests.cs')
            Page      = & $names @('tests/e2e/Components/Forma.Blazor.Browser.Components.Checks/Menus/OverflowMenuCheck.razor')
            Component = & $names @('src/Blazor/Forma.Blazor/Components/Menus/FormaOverflowMenu.razor.cs')
            Document  = & $names @('docs/proposals/verification-design.md')
            ExamplesReadme = & $names @('examples/README.md')
            ReadDocument = & $names @('docs/component-catalog.md')
            Automation = & $names @('dev-workflows.json')
            Build     = & $names @('scripts/build/Forma.Build.psm1', 'build.ps1')
            Props     = $props
            Packages  = @(Get-AffectedCheck -Context $context -ChangedPath @('Directory.Build.props', 'eng/package-files.txt') -VersionOnlyPath @('Directory.Build.props'))
            Shared    = & $names @('src/Framework/Forma.Framework.Localization/build/LocaleBuildTasks.cs')
            Analyzer  = & $names @('eng/Forma.Analyzers/KeptMembersGenerator.cs')
        }
    } $repositoryRoot

    $wrong = @(
        if ($reached.Own.Count -lt 2 -or (($reached.Check.Name | Sort-Object) -join ',') -ne (($reached.Own.Name | Sort-Object) -join ',')) { "a check's file reached $($reached.Check.Name -join ', ') rather than its own checks, $($reached.Own.Name -join ', ')" }
        if ($reached.Page.Name -notcontains 'MenusTests+OverflowMenu' -or $reached.Page.Name -contains 'MenusTests+DropDownMenu') { "a check page reached $($reached.Page.Name -join ', ') rather than the checks opening it" }
        if ($reached.Component.Name -notcontains 'MenusTests+OverflowMenu' -or $reached.Component.Name -contains 'MenusTests+ShareMenu') { "a component reached $($reached.Component.Name -join ', ') rather than the checks of the pages using it" }
        if (@($reached.Document).Count -ne 0) { "a document reached $(@($reached.Document).Name -join ', ')" }
        if (@($reached.ExamplesReadme).Count -ne 0) { "the examples' README reached $(@($reached.ExamplesReadme).Name -join ', ')" }
        if ((@($reached.ReadDocument).Name -join ', ') -ne 'RenderModeInventoryTests') { "the component catalog reached $(@($reached.ReadDocument).Name -join ', ') rather than the inventory reading it" }
        if (@($reached.Automation).Count -ne 0) { "the automation's file reached $(@($reached.Automation).Name -join ', ')" }
        if (@($reached.Build).Count -ne 0) { "the build's own scripts reached $(@($reached.Build).Name -join ', ')" }
        if (@($reached.Props).Count -eq 0 -or -not @($reached.Props)[0].Everything) { 'a build properties file did not reach every check' }
        if (@($reached.Analyzer).Count -eq 0 -or -not @($reached.Analyzer)[0].Everything) { "the analyzers every trimmable library builds with reached $(@($reached.Analyzer).Count) checks rather than every check" }
        if (@($reached.Shared).Count -eq 0 -or -not @($reached.Shared)[0].Everything) { "the build tasks' code the localization targets read reached $(@($reached.Shared).Count) checks rather than every check" }
        if (@($reached.Packages | Where-Object Everything).Count -gt 0 -or @($reached.Packages).Name -notcontains 'ExampleHostTests' -or @($reached.Packages | Where-Object { $_.Reasons[0] -notmatch '^Directory\.Build\.props changed the version alone' }).Count -gt 0) { "a version-only change beside the package file list reached $(@($reached.Packages).Count) checks, $(@($reached.Packages.Name | Select-Object -First 5) -join ', '), rather than the example hosts' alone: $(@($reached.Packages | Select-Object -First 1 | ForEach-Object Reasons) -join '; ')" }
        if (-not $reached.AtLimit) { "the loop didn't run checks holding as many facts and theories as the limit" }
        if ($reached.PastLimit) { 'the loop ran checks holding one fact past the limit, across two classes' }
        if ($reached.PropsFitLoop) { 'the loop ran the checks of a change reaching every check' }
    )
    $affected = [pscustomobject]@{ Name = $affectedName; Passed = $wrong.Count -eq 0; Problems = $wrong; Output = '' }
}
catch {
    $affected = [pscustomobject]@{ Name = $affectedName; Passed = $false; Problems = @("the check could not be made: $($_.Exception.Message)"); Output = '' }
}

# The check map's Reached check selects from the repository's own projects and checks, so it runs for real here, from
# the commit checked out, which a clone of one commit holds too: a document, the build's own scripts, a script test, a
# component, a check in the web view collection, the root build properties file changed beyond its version, and every
# item; its select command prints the selection as the map's JSON, and its run refuses an item it doesn't have and
# takes a selection of one item, a component's, and one of each named item.
$reachedName = "the check map's Reached check selects nothing for a document, the tooling alone for the build's own scripts, the shuffled script tests alone for a script test, a component's format, locales, browser checks and the Linux runs of all but its web view checks, a web view check with no Linux run, and every item for the root build properties file, its select command prints that as the map's JSON, and its run refuses an item it doesn't have and takes a selection of one item, a component's, and one of each named item"

try {
    $module = Get-Module Forma.Build
    $reached = & $module {
        param($Root)

        $context = Initialize-BuildContext -RepositoryRoot $Root
        $names = { param($Paths) @(Get-ReachedSelection -Context $context -ChangedPath $Paths -Base HEAD | ForEach-Object Name) }

        @{
            Document  = & $names @('docs/proposals/verification-design.md')
            Build     = & $names @('scripts/build/Forma.Build.psm1')
            Script    = & $names @('tests/scripts/core/Determinism.test.js')
            Component = & $names @('src/Blazor/Forma.Blazor/Components/Menus/FormaOverflowMenu.razor.cs')
            WebView   = & $names @('tests/e2e/Forma.Blazor.Browser.Tests/WebViewExampleTests.cs')
            Props     = & $names @('Directory.Build.props')
            Every     = @(Get-ReachedSelection -Context $context -Everything | ForEach-Object Name)
            Refusal   = try { Invoke-ReachedSelection -Context $context -Selection @('format', 'nothing') -WhatIf; 'nothing was refused' } catch { $_.Exception.Message }
        }
    } $repositoryRoot
    $printed = @(pwsh -NoProfile -File (Join-Path $PSScriptRoot 'select.ps1') -Path 'scripts/build/Forma.Build.psm1') -join "`n"

    # Each run, in a process of its own, as the check map's script.
    $oneOfEach = @('tests/Forma.Blazor.Integration.Tests', 'packages/formaui-net.Framework.Css', 'browser/Forma.Blazor.Browser.Tests.WebViewExampleTests', 'linux/browser/Forma.Blazor.Browser.Tests.WebViewExampleTests')
    $failedRuns = @(
        foreach ($selection in @(@('tooling'), @($reached.Component), $oneOfEach)) {
            $items = (@($selection) | ForEach-Object { "'$_'" }) -join ','
            $output = @(pwsh -NoProfile -Command "& '$(Join-Path $PSScriptRoot 'reached.ps1')' -Selection $items -WhatIf" 2>&1)
            if ($LASTEXITCODE -ne 0) { "a run of $(@($selection).Count) items from $(@($selection)[0]) failed: $(@($output | Select-Object -Last 2) -join ' ')" }
        })

    $wrong = @(
        if (@($reached.Document).Count -ne 0) { "a document selected $(@($reached.Document) -join ', ')" }
        if ((@($reached.Build) -join ',') -cne 'tooling') { "the build's own scripts selected $(@($reached.Build) -join ', ') rather than tooling alone" }
        if ((@($reached.Script) -join ',') -cne 'shuffle') { "a script test selected $(@($reached.Script) -join ', ') rather than shuffle alone" }
        foreach ($item in 'format', 'locales', 'linux/fast') { if (@($reached.Component) -cnotcontains $item) { "a component selected no $item" } }
        $browser = @($reached.Component | Where-Object { $_ -clike 'browser/*' })
        if ($browser.Count -eq 0) { 'a component selected no browser check' }
        foreach ($item in $browser) {
            $hasLinux = @($reached.Component) -ccontains "linux/$item"
            if ($item -clike 'browser/Forma.Blazor.Browser.Tests.WebView*') { if ($hasLinux) { "a component selected the web view check $item with linux/$item" } }
            elseif (-not $hasLinux) { "a component selected $item and not linux/$item" }
        }
        if ($browser -cnotcontains 'browser/Forma.Blazor.Browser.Tests.WebViewExampleTests') { 'a component selected no web view check' }
        if (@($reached.WebView) -cnotcontains 'browser/Forma.Blazor.Browser.Tests.WebViewExampleTests' -or @($reached.WebView | Where-Object { $_ -clike 'linux/browser*' }).Count -gt 0) { "a web view check selected $(@($reached.WebView) -join ', ') rather than its browser check without a Linux run" }
        if (@($reached.Component) -ccontains 'tooling' -or @($reached.Component) -ccontains 'shuffle') { "a component selected the tooling or the shuffled script tests: $(@($reached.Component) -join ', ')" }
        foreach ($item in 'format', 'locales', 'tooling', 'shuffle', 'browser', 'linux/fast', 'linux/browser') { if (@($reached.Every) -cnotcontains $item) { "every item held no $item" } }
        if (@($reached.Every | Where-Object { $_ -clike 'tests/*' }).Count -eq 0 -or @($reached.Every | Where-Object { $_ -clike 'packages/*' }).Count -eq 0) { 'every item held no test project or no package' }
        if ((@($reached.Props) -join ',') -cne (@($reached.Every) -join ',')) { "the root build properties file selected $(@($reached.Props).Count) items rather than every one of the $(@($reached.Every).Count)" }
        if ($printed -cne '{"selection":["tooling"],"whole":false,"count":1}') { "the select command printed $printed for the build's own scripts" }
        if ($reached.Refusal -notmatch 'has no item nothing') { "an item the check doesn't have wasn't refused by name: $($reached.Refusal)" }
        $failedRuns
    )
    $reachedSelection = [pscustomobject]@{ Name = $reachedName; Passed = $wrong.Count -eq 0; Problems = $wrong; Output = '' }
}
catch {
    $reachedSelection = [pscustomobject]@{ Name = $reachedName; Passed = $false; Problems = @("the check could not be made: $($_.Exception.Message)"); Output = '' }
}

# The test projects a change reaches are worked out from the repository's own projects and the code of the tests reading
# its files, so it runs for real here: a component the sink inventory reads as source, a test's own file, a file a test
# names by its path's segments, the README and an example's file the example test reads, a document and the build's own
# scripts, a build properties file and the root properties changed in their version alone.
$affectedTestsName = "a change reaches the test projects built from what it changed and those whose tests read it as source, none for a document or the build's own scripts, every test project for a build properties file and a project the root build files reference, and none but those whose code names it for a version-only change"

try {
    $module = Get-Module Forma.Build
    $reached = & $module {
        param($Root)

        $context = Initialize-BuildContext -RepositoryRoot $Root
        $names = { param($Paths) @(Get-AffectedTestProject -Context $context -ChangedPath $Paths) }

        @{
            Component   = & $names @('src/Blazor/Forma.Blazor/Components/Inputs/FormaTextBox.razor')
            Own         = & $names @('tests/unit/Framework/Forma.Framework.Currencies.Tests/CurrencyTests.cs')
            Segments    = & $names @('tests/scripts/culture/culture-routes.json')
            Readme      = & $names @('README.md')
            Example     = & $names @('examples/BlazorWebApp/Program.cs')
            Document    = & $names @('docs/proposals/verification-design.md')
            Build       = & $names @('scripts/build/Forma.Build.psm1', 'build.ps1')
            Props       = & $names @('Directory.Build.props')
            Analyzer    = & $names @('eng/Forma.Analyzers/KeptMembersGenerator.cs')
            VersionOnly = @(Get-AffectedTestProject -Context $context -ChangedPath @('Directory.Build.props') -VersionOnlyPath @('Directory.Build.props'))
            Every       = @(Get-FastTestProject -Context $context).Count
        }
    } $repositoryRoot

    $inventory = @($reached.Component | Where-Object Name -eq 'Forma.Framework.Sanitization.Tests')
    $wrong = @(
        if ($inventory.Count -ne 1 -or $inventory[0].Reasons[0] -notmatch '^SinkInventoryTests\.cs reads the files under src') { "a component the sink inventory reads reached the sanitization tests with $(@($inventory | ForEach-Object Reasons) -join '; ') rather than the inventory's reading it" }
        if (@($reached.Component).Name -notcontains 'Forma.Blazor.BUnit.Tests' -or @($reached.Component).Name -contains 'Forma.Framework.Currencies.Tests') { "a component reached $(@($reached.Component).Name -join ', ') rather than the test projects built from it" }
        if ((@($reached.Own).Name -join ', ') -ne 'Forma.Framework.Currencies.Tests') { "a test's own file reached $(@($reached.Own).Name -join ', ') rather than its own project" }
        if ((@($reached.Segments).Name -join ', ') -ne 'Forma.Framework.Culture.Router.Tests') { "a file a test names by its path's segments reached $(@($reached.Segments).Name -join ', ') rather than that test's project" }
        if ((@($reached.Readme).Name -join ', ') -ne 'Forma.Examples.Tests') { "the README reached $(@($reached.Readme).Name -join ', ') rather than the example test reading it" }
        if (@($reached.Example).Name -notcontains 'Forma.Examples.Tests') { "an example's file reached $(@($reached.Example).Name -join ', '), without the example test reading it" }
        if (@($reached.Document).Count -ne 0) { "a document reached $(@($reached.Document).Name -join ', ')" }
        if (@($reached.Build).Count -ne 0) { "the build's own scripts reached $(@($reached.Build).Name -join ', ')" }
        if (@($reached.Props).Count -lt $reached.Every -or @($reached.Props | Where-Object { -not $_.Everything }).Count -gt 0) { "a build properties file reached $(@($reached.Props).Count) test projects rather than every one" }
        if (@($reached.Analyzer).Count -lt $reached.Every -or @($reached.Analyzer | Where-Object { -not $_.Everything }).Count -gt 0) { "the analyzers every trimmable library builds with reached $(@($reached.Analyzer).Count) test projects rather than every one" }
        if (@($reached.VersionOnly | Where-Object { @($_.Reasons | Where-Object { $_ -notmatch ' reads Directory\.Build\.props, which changed$' }).Count -gt 0 }).Count -ne 0) { "a version-only change reached $(@($reached.VersionOnly).Name -join ', ') beside the tests whose code names the file" }
    )
    $affectedTests = [pscustomobject]@{ Name = $affectedTestsName; Passed = $wrong.Count -eq 0; Problems = $wrong; Output = '' }
}
catch {
    $affectedTests = [pscustomobject]@{ Name = $affectedTestsName; Passed = $false; Problems = @("the check could not be made: $($_.Exception.Message)"); Output = '' }
}

# affected.ps1 -Run runs its stages in turn, each once the one before passes, so the stages are run for real here on
# what the change set is made to reach, with what each stage runs counted in its place: two test projects whose run
# passes and then fails, beside a package, and every test project, which runs none.
$affectedRunName = "affected.ps1 -Run runs the test projects the change set reaches first, checks the packages only once they pass, and runs none where the change reaches every test project"
$moduleManifest = Join-Path (Split-Path -Parent (Get-Module Forma.Build).Path) 'Forma.Build.psd1'

try {
    $runs = & (Get-Module Forma.Build) {
        param($Root)

        $context = Initialize-BuildContext -RepositoryRoot $Root
        $script:CaseCalls = [System.Collections.Generic.List[string]]::new()
        $reached = { param($Name, $Everything) [pscustomobject]@{ Name = $Name; Project = "$Name.csproj"; Reasons = @('a reason'); Everything = $Everything } }
        Set-Item -Path function:script:Get-ChangeSetPath -Value { param($Context, $Base) 'src/Thing/Thing.cs' }
        Set-Item -Path function:script:Get-VersionOnlyChangePath -Value { param($Context, $Base, $ChangedPath) }
        Set-Item -Path function:script:Get-AffectedCheck -Value { param($Context, $ChangedPath, $VersionOnlyPath) }
        Set-Item -Path function:script:Get-ChangedPackage -Value { param($Context, $Base) $script:CasePackages }
        Set-Item -Path function:script:Get-AffectedTestProject -Value { param($Context, $ChangedPath, $VersionOnlyPath) $script:CaseTests }
        Set-Item -Path function:script:Test-Solution -Value { param($Context, $Project) $script:CaseCalls.Add("test $($Project -join ',')"); [pscustomobject]@{ Name = 'test'; Passed = $script:CaseTestPasses } }
        Set-Item -Path function:script:Invoke-PackageFileCheck -Value { param($Context, $Package) $script:CaseCalls.Add("packages $($Package.PackageId -join ',')"); [pscustomobject]@{ Name = 'packages'; Passed = $true } }
        $run = {
            param($Tests, $Passes)
            $script:CaseCalls.Clear()
            $script:CaseTests = $Tests
            $script:CaseTestPasses = $Passes
            $script:CasePackages = @([pscustomobject]@{ PackageId = 'formaui-net.Thing'; Project = 'Thing.csproj'; Reason = 'a reason' })
            $said = @(Invoke-AffectedCheck -Context $context -Run 6>&1 | ForEach-Object { "$_" }) -join "`n"
            [pscustomobject]@{ Calls = @($script:CaseCalls); Said = $said }
        }

        @{
            Passing    = & $run @((& $reached 'One.Tests' $false), (& $reached 'Two.Tests' $false)) $true
            Failing    = & $run @((& $reached 'One.Tests' $false)) $false
            Everything = & $run @((& $reached 'One.Tests' $true), (& $reached 'Two.Tests' $true)) $true
        }
    } $repositoryRoot

    $wrong = @(
        if (($runs.Passing.Calls -join '; ') -ne 'test One.Tests,Two.Tests; packages formaui-net.Thing') { "the stages of a change reaching two test projects ran '$($runs.Passing.Calls -join '; ')' rather than the two, then the package" }
        if ($runs.Passing.Said -notmatch 'test\.ps1 DotNet -Project One\.Tests, Two\.Tests') { "the change reaching two test projects didn't give test.ps1's command for them: $($runs.Passing.Said)" }
        if (($runs.Failing.Calls -join '; ') -ne 'test One.Tests') { "the stages after a test run that failed ran '$($runs.Failing.Calls -join '; ')' rather than none" }
        if (($runs.Everything.Calls -join '; ') -ne 'packages formaui-net.Thing') { "the stages of a change reaching every test project ran '$($runs.Everything.Calls -join '; ')' rather than the package alone" }
        if ($runs.Everything.Said -notmatch 'every test project, since a reason') { "the change reaching every test project didn't say so: $($runs.Everything.Said)" }
    )
    $affectedRun = [pscustomobject]@{ Name = $affectedRunName; Passed = $wrong.Count -eq 0; Problems = $wrong; Output = '' }
}
catch {
    $affectedRun = [pscustomobject]@{ Name = $affectedRunName; Passed = $false; Problems = @("the check could not be made: $($_.Exception.Message)"); Output = '' }
}
finally {
    # The functions the case stood in for come back with the module.
    Import-Module $moduleManifest -Force
}
# A test reading the repository is reached through the paths its code names, so a project whose code names the
# RepositoryFolder type, by a call of RepositoryFolder.Find or a using static of it, and names no path beyond the support
# project's, as a root built by interpolation leaves it, would never be reached by what it reads; the build's own cases
# fail for it. A project naming the type through a using static or an alias is read too, which runs for real here on a
# tree made for the purpose.
$readersName = "each project whose code names the RepositoryFolder type names a path it reads beyond the support project's, and one naming it through a using static or an alias reads the paths it names"
$readersTree = Join-Path $temporaryFolder "forma-readers-$([guid]::NewGuid().ToString('N'))"

try {
    $readers = & (Get-Module Forma.Build) {
        param($Root)

        $context = Initialize-BuildContext -RepositoryRoot $Root
        $folders = Get-ProjectFolder -Graph (Get-ProjectGraph -Context $context)
        $read = Get-TestReadPath -Context $context -ProjectFolder $folders
        $declarers = @(git -C $Root ls-files -- 'tests/*.cs' | Where-Object { [System.IO.File]::ReadAllText((Join-Path $Root $_)).Contains('static class RepositoryFolder') })
        $support = if ($declarers.Count -eq 1) { (Get-PathOwner -ProjectFolder $folders -Path $declarers[0]).Project }
        $supportPaths = @(if ($support -and $read.ContainsKey($support)) { $read[$support].Keys })

        [pscustomobject]@{
            Declarers = $declarers
            Count     = $read.Count
            Unnamed   = @(foreach ($project in $read.Keys) {
                    if ($project -ne $support -and @($read[$project].Keys | Where-Object { $supportPaths -notcontains $_ }).Count -eq 0) {
                        [System.IO.Path]::GetFileNameWithoutExtension($project)
                    }
                })
        }
    } $repositoryRoot

    # Each form of naming the type, by the project that names it so.
    $forms = [ordered]@{ Static = 'a using static'; Alias = 'an alias' }
    $null = New-Item -ItemType Directory -Path (Join-Path $readersTree 'src' 'Thing') -Force

    foreach ($project in $forms.Keys) {
        $null = New-Item -ItemType Directory -Path (Join-Path $readersTree 'tests' "$project.Tests") -Force
    }

    Set-Content -LiteralPath (Join-Path $readersTree 'tests' 'Static.Tests' 'Reader.cs') -Value 'using static Forma.Tests.Shared.RepositoryFolder; public static class Reader { public static string Read() => System.IO.Path.Combine(Find(), "src", "Thing"); }'
    Set-Content -LiteralPath (Join-Path $readersTree 'tests' 'Alias.Tests' 'Reader.cs') -Value 'using Repository = Forma.Tests.Shared.RepositoryFolder; public static class Reader { public static string Read() => System.IO.Path.Combine(Repository.Find(), "src", "Thing"); }'
    git -C $readersTree init --quiet

    $planted = & (Get-Module Forma.Build) {
        param($Root, $Projects)

        $folders = @($Projects | ForEach-Object { [pscustomobject]@{ Project = "tests/$_.Tests/$_.Tests.csproj"; Folder = "tests/$_.Tests/" } })
        Get-TestReadPath -Context ([pscustomobject]@{ RepositoryRoot = $Root }) -ProjectFolder $folders
    } $readersTree @($forms.Keys)

    $unread = @(foreach ($project in $forms.Keys) {
            $key = "tests/$project.Tests/$project.Tests.csproj"

            if (-not ($planted.ContainsKey($key) -and $planted[$key].Contains('src/Thing'))) { $forms[$project] }
        })

    $wrong = @(
        if ($readers.Declarers.Count -ne 1) { "RepositoryFolder was declared in $($readers.Declarers.Count) files rather than one: $($readers.Declarers -join ', ')" }
        if ($readers.Count -lt 2) { "$($readers.Count) projects were read as finding the repository's folder" }
        if ($readers.Unnamed.Count -gt 0) { "no change reaches $($readers.Unnamed -join ', ') through what it reads, since its code finds the repository's folder and names no path beyond the support project's: name each path in a string literal, or in the literals Path.Combine is given" }
        if ($unread.Count -gt 0) { "a project naming RepositoryFolder through $($unread -join ' or ') wasn't read as reading the path it names" }
    )
    $readerPaths = [pscustomobject]@{ Name = $readersName; Passed = $wrong.Count -eq 0; Problems = $wrong; Output = '' }
}
catch {
    $readerPaths = [pscustomobject]@{ Name = $readersName; Passed = $false; Problems = @("the check could not be made: $($_.Exception.Message)"); Output = '' }
}
finally {
    Remove-Item -LiteralPath $readersTree -Recurse -Force -ErrorAction SilentlyContinue
}
# The composer's editor wrapper and the anchored popover's each declare a nested AttachOptions, so a change to either's
# script, run for real here, tells the one its wrapper declares from the other's.
$sameNameName = "a type a file declares is told apart from another file's of the same name: a script's change reaches the checks using its own wrapper's nested type, never another wrapper's"

try {
    $module = Get-Module Forma.Build
    $reached = & $module {
        param($Root)

        $context = Initialize-BuildContext -RepositoryRoot $Root
        $names = { param($Paths) @(Get-AffectedCheck -Context $context -ChangedPath $Paths) }

        @{
            Editor  = & $names @('src/Blazor/Forma.Blazor.Composer/wwwroot/scripts/RichTextEditor.js')
            Popover = & $names @('src/Framework/Forma.Framework.Browser.Interop/wwwroot/scripts/behaviors/AnchoredPopover.js')
        }
    } $repositoryRoot

    $wrong = @(
        if ($reached.Editor.Name -notcontains 'ComposerTests+Composer' -or $reached.Editor.Name -contains 'MenusTests+OverflowMenu') { "the editor's script reached $(@($reached.Editor).Count) checks, $(@($reached.Editor.Name | Select-Object -First 5) -join ', '), rather than the composer's alone: $(@($reached.Editor | Where-Object Name -EQ 'MenusTests+OverflowMenu' | ForEach-Object Reasons | Select-Object -First 1))" }
        if ($reached.Popover.Name -notcontains 'MenusTests+OverflowMenu') { "the anchored popover's script reached $(@($reached.Popover.Name) -join ', ') rather than the overflow menu's checks" }
    )
    $sameName = [pscustomobject]@{ Name = $sameNameName; Passed = $wrong.Count -eq 0; Problems = $wrong; Output = '' }
}
catch {
    $sameName = [pscustomobject]@{ Name = $sameNameName; Passed = $false; Problems = @("the check could not be made: $($_.Exception.Message)"); Output = '' }
}

# RichTextEditorPlugin implements IComposerEditorPlugin and names FormaRichTextEditor by its type, whose wrapper names the
# editor's script, so a change to the script, run for real here, reaches the code naming IComposerEditorPlugin through
# RichTextEditorPlugin, and the reason says so.
$implementerName = "a reason that follows an interface a type implements names the type implementing it"

try {
    $module = Get-Module Forma.Build
    $reasons = & $module {
        param($Root)

        $context = Initialize-BuildContext -RepositoryRoot $Root
        @(Get-AffectedCheck -Context $context -ChangedPath @('src/Blazor/Forma.Blazor.Composer/wwwroot/scripts/RichTextEditor.js') | ForEach-Object Reasons)
    } $repositoryRoot

    $wrong = @(
        if (@($reasons | Where-Object { $_.Contains('IComposerEditorPlugin; RichTextEditorPlugin, which implements IComposerEditorPlugin, names FormaRichTextEditor', [System.StringComparison]::Ordinal) }).Count -eq 0) { "no reason named RichTextEditorPlugin as what implements IComposerEditorPlugin and names FormaRichTextEditor: $(@($reasons | Where-Object { $_.Contains('IComposerEditorPlugin', [System.StringComparison]::Ordinal) } | Select-Object -First 1))" }
        if (@($reasons | Where-Object { $_.Contains('IComposerEditorPlugin, which names FormaRichTextEditor', [System.StringComparison]::Ordinal) }).Count -gt 0) { 'a reason said IComposerEditorPlugin names FormaRichTextEditor, leaving out the type implementing it' }
    )
    $implementer = [pscustomobject]@{ Name = $implementerName; Passed = $wrong.Count -eq 0; Problems = $wrong; Output = '' }
}
catch {
    $implementer = [pscustomobject]@{ Name = $implementerName; Passed = $false; Problems = @("the check could not be made: $($_.Exception.Message)"); Output = '' }
}

# The Showcase's suggestions plugin implements both a composer plugin's interface and ISuggestionProvider, and no check
# host is built from the Showcase, so a change to the editor's script, run for real here, never reaches the data grid
# through FormaTextBox's ISuggestionProvider.
$hostImplementerName = "a type reaches the code naming an interface it implements only where a check host or an example is built from its project"

try {
    $module = Get-Module Forma.Build
    $reached = & $module {
        param($Root)

        $context = Initialize-BuildContext -RepositoryRoot $Root
        @(Get-AffectedCheck -Context $context -ChangedPath @('src/Blazor/Forma.Blazor.Composer/wwwroot/scripts/RichTextEditor.js'))
    } $repositoryRoot

    $wrong = @(
        if ($reached.Name -notcontains 'ComposerTests+Composer') { "the editor's script reached $(@($reached.Name) -join ', ') rather than the composer's checks" }
        if ($reached.Name -contains 'DataViewTests+DataGrid') { "the editor's script reached the data grid's checks: $(@($reached | Where-Object Name -EQ 'DataViewTests+DataGrid' | ForEach-Object Reasons | Select-Object -First 1))" }
    )
    $hostImplementer = [pscustomobject]@{ Name = $hostImplementerName; Passed = $wrong.Count -eq 0; Problems = $wrong; Output = '' }
}
catch {
    $hostImplementer = [pscustomobject]@{ Name = $hostImplementerName; Passed = $false; Problems = @("the check could not be made: $($_.Exception.Message)"); Output = '' }
}

# The editor's script is an entry, RichTextEditor.js, with its modules in RichTextEditor/ beside it, and the preview's
# script imports some of them too, so the imports read for real here hold both; a change to one of the modules reaches
# what the entry reaches, saying so, rather than every host built from the composer; and an import across projects
# resolves by the address each project's scripts are served at.
$moduleName = "a script reaches what each script importing it reaches, and a module in a folder named for the script beside it nothing more of its own"

try {
    $module = Get-Module Forma.Build
    $found = & $module {
        param($Root)

        $context = Initialize-BuildContext -RepositoryRoot $Root

        @{
            Importers = Get-ScriptImporter -Context $context -Graph (Get-ProjectGraph -Context $context)
            Reached   = @(Get-AffectedCheck -Context $context -ChangedPath @('src/Blazor/Forma.Blazor.Composer/wwwroot/scripts/RichTextEditor/Canvas.js'))
        }
    } $repositoryRoot

    $scripts = 'src/Blazor/Forma.Blazor.Composer/wwwroot/scripts/'
    $canvasImporters = @(if ($found.Importers.ContainsKey("${scripts}RichTextEditor/Canvas.js")) { $found.Importers["${scripts}RichTextEditor/Canvas.js"] })
    $schedulerImporters = @(if ($found.Importers.ContainsKey('src/Framework/Forma.Framework.JavaScript.Interop/wwwroot/scripts/FrameScheduler.js')) { $found.Importers['src/Framework/Forma.Framework.JavaScript.Interop/wwwroot/scripts/FrameScheduler.js'] })
    $composer = @($found.Reached | Where-Object Name -EQ 'ComposerTests+Composer' | ForEach-Object Reasons)
    $wrong = @(
        if ($canvasImporters -notcontains "${scripts}RichTextEditor.js" -or $canvasImporters -notcontains "${scripts}RichTextPreview.js") { "the canvas module was imported by $($canvasImporters -join ', ') rather than by the editor's and the preview's scripts" }
        if ($schedulerImporters -notcontains "${scripts}BlockAlignment.js") { "the frame scheduler was imported by $($schedulerImporters -join ', ') rather than by the block alignment's script among others" }
        if (@($composer | Where-Object { $_.Contains('RichTextEditor/Canvas.js, which RichTextEditor.js imports', [System.StringComparison]::Ordinal) }).Count -eq 0) { "the editor's module didn't reach the composer's checks as what the editor's script imports: $(@($composer | Select-Object -First 1))" }
        if (@($found.Reached | ForEach-Object Name) -contains 'MenusTests+OverflowMenu') { "the editor's module reached the overflow menu's checks: $(@($found.Reached | Where-Object Name -EQ 'MenusTests+OverflowMenu' | ForEach-Object Reasons | Select-Object -First 1))" }
    )
    $scriptModule = [pscustomobject]@{ Name = $moduleName; Passed = $wrong.Count -eq 0; Problems = $wrong; Output = '' }
}
catch {
    $scriptModule = [pscustomobject]@{ Name = $moduleName; Passed = $false; Problems = @("the check could not be made: $($_.Exception.Message)"); Output = '' }
}

# The editor's wrapper, RichTextEditor, names its script, and its file declares AttachOptions beside it, so a change to
# the script, run for real here, says the wrapper names it and never that AttachOptions changed.
$scriptNamerName = "a script's reasons name the type naming it, and the other types of that type's file as sharing it"

try {
    $module = Get-Module Forma.Build
    $reasons = & $module {
        param($Root)

        $context = Initialize-BuildContext -RepositoryRoot $Root
        @(Get-AffectedCheck -Context $context -ChangedPath @('src/Blazor/Forma.Blazor.Composer/wwwroot/scripts/RichTextEditor.js') | ForEach-Object Reasons)
    } $repositoryRoot

    $wrong = @(
        if (@($reasons | Where-Object { $_.Contains('RichTextEditor names RichTextEditor.js; src/Blazor/Forma.Blazor.Composer/wwwroot/scripts/RichTextEditor.js changed', [System.StringComparison]::Ordinal) }).Count -eq 0) { "no reason said the editor's wrapper names its script: $(@($reasons | Select-Object -First 1))" }
        if (@($reasons | Where-Object { $_.Contains('AttachOptions changed', [System.StringComparison]::Ordinal) }).Count -gt 0) { "a reason said AttachOptions changed: $(@($reasons | Where-Object { $_.Contains('AttachOptions changed', [System.StringComparison]::Ordinal) } | Select-Object -First 1))" }
    )
    $scriptNamer = [pscustomobject]@{ Name = $scriptNamerName; Passed = $wrong.Count -eq 0; Problems = $wrong; Output = '' }
}
catch {
    $scriptNamer = [pscustomobject]@{ Name = $scriptNamerName; Passed = $false; Problems = @("the check could not be made: $($_.Exception.Message)"); Output = '' }
}

# PluginRegistry nests a private Entry, and the check box's check page holds the word "Entry" alone of what a change to
# PluginRegistry reaches, so that change, run for real here, reaches the composer's checks and never the check box's.
$privateName = "a check page or a host never matches a private nested type by its name, which it can't name"

try {
    $module = Get-Module Forma.Build
    $reached = & $module {
        param($Root)

        $context = Initialize-BuildContext -RepositoryRoot $Root
        @(Get-AffectedCheck -Context $context -ChangedPath @('src/Framework/Forma.Framework.Plugins/PluginRegistry.cs'))
    } $repositoryRoot

    $wrong = @(
        if ($reached.Name -notcontains 'ComposerTests+Composer') { "the plugin registry reached $(@($reached.Name) -join ', ') rather than the composer's checks" }
        if ($reached.Name -contains 'InputsTests+CheckBox') { "the plugin registry reached the check box's checks: $(@($reached | Where-Object Name -EQ 'InputsTests+CheckBox' | ForEach-Object Reasons | Select-Object -First 1))" }
    )
    $privateType = [pscustomobject]@{ Name = $privateName; Passed = $wrong.Count -eq 0; Problems = $wrong; Output = '' }
}
catch {
    $privateType = [pscustomobject]@{ Name = $privateName; Passed = $false; Problems = @("the check could not be made: $($_.Exception.Message)"); Output = '' }
}

# A file names types past its directives: a sample file shows which names stay, and the input inspector's script, run for
# real here, reaches FormaInputInspector, which names the script's wrapper only through a using alias.
$namingTextName = "a file names types past its directives and comments: a using alias stands for its target with its type arguments, whatever comment follows it, and a using statement names what it names"

try {
    $module = Get-Module Forma.Build
    $named = & $module {
        param($Root)

        $sample = "using System.Text;`r`nglobal using static Forma.Statics;`r`n@using Forma.Razors`r`nusing Inspector = Framework.Input.Interop.InputInspector;`r`nusing Probe = Forma.Probes.ProbeTarget; // the probe`r`nusing Shown = Forma.Shows.ShownTarget; /* the shown */`r`nusing Map = System.Collections.Generic.Dictionary<string, Forma.Mapped>;`r`nnamespace Forma.Spaces;`r`n/// <see cref=""Commented""/>`r`npublic class Holder`r`n{`r`n    void Run()`r`n    {`r`n        using var reader = new Disposed();`r`n        using (Scoped.Begin()) { }`r`n    }`r`n}`r`n"
        $context = Initialize-BuildContext -RepositoryRoot $Root

        @{
            Names     = @([regex]::Matches((ConvertTo-TypeNamingText -Text $sample), '(?<![.\w])[A-Z]\w*') | ForEach-Object Value)
            Inspector = @(Get-AffectedCheck -Context $context -ChangedPath @('src/Framework/Forma.Framework.Input.Interop/wwwroot/scripts/InputInspector.js'))
        }
    } $repositoryRoot

    $wrong = @(
        if ((@($named.Names) -join ',') -ne 'InputInspector,ProbeTarget,ShownTarget,Dictionary,Mapped,Holder,Run,Disposed,Scoped') { "the sample named $(@($named.Names) -join ', ') rather than InputInspector, ProbeTarget, ShownTarget, Dictionary, Mapped, Holder, Run, Disposed and Scoped" }
        if (@($named.Inspector | ForEach-Object Name) -notcontains 'DebuggingTests+InputInspector') { "the input inspector's script reached $(@($named.Inspector | ForEach-Object Name) -join ', ') rather than the input inspector's checks" }
    )
    $namingText = [pscustomobject]@{ Name = $namingTextName; Passed = $wrong.Count -eq 0; Problems = $wrong; Output = '' }
}
catch {
    $namingText = [pscustomobject]@{ Name = $namingTextName; Passed = $false; Problems = @("the check could not be made: $($_.Exception.Message)"); Output = '' }
}

# PluginRegistry nests its private Entry before the code naming PluginActivator, so a change to PluginActivator, run for
# real here, reaches the composer's checks through PluginRegistry, the type whose braces hold that code.
$containerName = "a name inside a type's braces reaches that type, whatever types are nested before it"

try {
    $module = Get-Module Forma.Build
    $reached = & $module {
        param($Root)

        $context = Initialize-BuildContext -RepositoryRoot $Root
        @(Get-AffectedCheck -Context $context -ChangedPath @('src/Framework/Forma.Framework.Plugins/PluginActivator.cs'))
    } $repositoryRoot

    $wrong = @(
        if (@($reached | ForEach-Object Name) -notcontains 'ComposerTests+Composer') { "the plugin activator reached $(@($reached).Count) checks, $(@($reached | ForEach-Object Name | Select-Object -First 5) -join ', '), rather than the composer's" }
    )
    $container = [pscustomobject]@{ Name = $containerName; Passed = $wrong.Count -eq 0; Problems = $wrong; Output = '' }
}
catch {
    $container = [pscustomobject]@{ Name = $containerName; Passed = $false; Problems = @("the check could not be made: $($_.Exception.Message)"); Output = '' }
}

# An interface extending another of its name, as IStringLocale<T> extends IStringLocale, names that other one in its base
# list: in a sample of the two files, the generic one implements the other and is among the types naming it.
$ownBaseName = "a name in a type's own base list stands for the other types of its name, never for that type"

try {
    $module = Get-Module Forma.Build
    $typeGraph = & $module {
        $sample = @{ 'src/Sample/IThing.cs' = "public interface IThing`n{`n}`n"; 'src/Sample/IThing`1.cs' = "public interface IThing<out T> : IThing;`n" }
        Get-TypeGraph -Path @($sample.Keys | Sort-Object) -NamingText $sample
    }

    $generic = 'IThing@src/Sample/IThing`1'
    $plain = 'IThing@src/Sample/IThing'
    $wrong = @(
        if (-not $typeGraph.Implements.ContainsKey($generic) -or (@($typeGraph.Implements[$generic]) -join ',') -ne $plain) { "IThing<T> implemented $(@($typeGraph.Implements[$generic]) -join ', ') rather than IThing alone" }
        if (-not $typeGraph.Users.ContainsKey($plain) -or -not $typeGraph.Users[$plain].Contains($generic)) { "IThing was named by $(@($typeGraph.Users[$plain]) -join ', ') rather than by IThing<T>" }
    )
    $ownBase = [pscustomobject]@{ Name = $ownBaseName; Passed = $wrong.Count -eq 0; Problems = $wrong; Output = '' }
}
catch {
    $ownBase = [pscustomobject]@{ Name = $ownBaseName; Passed = $false; Problems = @("the check could not be made: $($_.Exception.Message)"); Output = '' }
}

# A partial type's parts join wherever in its project they stand: in a sample of a type split over Foo.cs and
# FooExtras.cs, both files declare one Foo, which the code in FooExtras.cs makes a user of Bar.
$partialPartsName = "a partial type's parts in one project are one type, whatever files declare them"

try {
    $module = Get-Module Forma.Build
    $typeGraph = & $module {
        $sample = @{ 'src/Sample/Foo.cs' = "public partial class Foo`n{`n}`n"; 'src/Sample/FooExtras.cs' = "public partial class Foo`n{`n    Bar bar;`n}`n"; 'src/Sample/Bar.cs' = "public class Bar`n{`n}`n" }
        Get-TypeGraph -Path @($sample.Keys | Sort-Object) -NamingText $sample -ProjectFolder @('src/Sample/')
    }

    $wrong = @(
        if ((@($typeGraph.Declares['src/Sample/Foo.cs']) -join ',') -ne 'Foo@src/Sample/' -or (@($typeGraph.Declares['src/Sample/FooExtras.cs']) -join ',') -ne 'Foo@src/Sample/') { "Foo.cs declared $(@($typeGraph.Declares['src/Sample/Foo.cs']) -join ', ') and FooExtras.cs $(@($typeGraph.Declares['src/Sample/FooExtras.cs']) -join ', ') rather than one Foo" }
        if (-not $typeGraph.Users.ContainsKey('Bar@src/Sample/Bar') -or -not $typeGraph.Users['Bar@src/Sample/Bar'].Contains('Foo@src/Sample/')) { "Bar was named by $(@($typeGraph.Users['Bar@src/Sample/Bar']) -join ', ') rather than by Foo" }
    )
    $partialParts = [pscustomobject]@{ Name = $partialPartsName; Passed = $wrong.Count -eq 0; Problems = $wrong; Output = '' }
}
catch {
    $partialParts = [pscustomobject]@{ Name = $partialPartsName; Passed = $false; Problems = @("the check could not be made: $($_.Exception.Message)"); Output = '' }
}

# The browser checks are built from the themes' testing library, which no host is built from, and ThemesTests.cs names
# its ColorVision, so a change to ColorVision.cs, run for real here, reaches the themes' checks, as their file names a
# type the change reached; ColorVision, reached first, gives the reason, as the types reached keep their order.
$checksOnlyName = "a type of a product project the checks alone are built from reaches the checks whose files name it, the first reached giving the reason"

try {
    $module = Get-Module Forma.Build
    $reached = & $module {
        param($Root)

        $context = Initialize-BuildContext -RepositoryRoot $Root
        @(Get-AffectedCheck -Context $context -ChangedPath @('src/Framework/Forma.Framework.Themes.Testing/ColorVision.cs'))
    } $repositoryRoot

    $contrast = @($reached | Where-Object Name -EQ 'ThemesTests+Contrast' | ForEach-Object Reasons)
    $wrong = @(
        if (@($contrast | Select-Object -First 1) -ne 'ThemesTests.cs names ColorVision; ColorVision changed, src/Framework/Forma.Framework.Themes.Testing/ColorVision.cs') { "the color vision type reached $(@($reached).Count) checks, $(@($reached | ForEach-Object Name | Select-Object -First 5) -join ', '), the themes' contrast checks first for $(@($contrast | Select-Object -First 1)), rather than the contrast checks as their file names ColorVision" }
    )
    $checksOnly = [pscustomobject]@{ Name = $checksOnlyName; Passed = $wrong.Count -eq 0; Problems = $wrong; Output = '' }
}
catch {
    $checksOnly = [pscustomobject]@{ Name = $checksOnlyName; Passed = $false; Problems = @("the check could not be made: $($_.Exception.Message)"); Output = '' }
}

# A module nothing imports by name may be loaded another way, as a worker or by an address the code works out, so a
# change to one, run for real here on a module no script of the editor's folder imports, reaches every host built from
# the composer.
$orphanModuleName = "a module in a folder named for the script beside it that nothing imports reaches every host built from its project"

try {
    $module = Get-Module Forma.Build
    $reached = & $module {
        param($Root)

        $context = Initialize-BuildContext -RepositoryRoot $Root
        @(Get-AffectedCheck -Context $context -ChangedPath @('src/Blazor/Forma.Blazor.Composer/wwwroot/scripts/RichTextEditor/WorkerProbe.js'))
    } $repositoryRoot

    $wrong = @(
        if (@($reached | ForEach-Object Reasons | Where-Object { $_ -eq 'src/Blazor/Forma.Blazor.Composer/wwwroot/scripts/RichTextEditor/WorkerProbe.js, in Forma.Blazor.Composer, which the components host is built from, changed' }).Count -eq 0) { "the module nothing imports reached $(@($reached).Count) checks, $(@($reached | ForEach-Object Name | Select-Object -First 5) -join ', '), rather than the checks of every host built from the composer" }
    )
    $orphanModule = [pscustomobject]@{ Name = $orphanModuleName; Passed = $wrong.Count -eq 0; Problems = $wrong; Output = '' }
}
catch {
    $orphanModule = [pscustomobject]@{ Name = $orphanModuleName; Passed = $false; Problems = @("the check could not be made: $($_.Exception.Message)"); Output = '' }
}

# An interpolated string nesting quotes in a hole leaves a brace the mask can't follow, so in a sample whose Outer holds
# one, the code Container holds after Outer still names Bar for Container.
$unbalancedName = "where a file's braces don't balance, a name stays inside every type declared before it"

try {
    $module = Get-Module Forma.Build
    $typeGraph = & $module {
        $top = @'
public class Top
{
    public class Container
    {
        public class Outer
        {
            string Text => $"{(flag ? "a" : $"b \"{y}\"")}, ok";
        }

        Bar bar;
    }
}
'@
        $sample = @{ 'src/Sample/Top.cs' = $top; 'src/Sample/Bar.cs' = "public class Bar`n{`n}`n" }
        Get-TypeGraph -Path @($sample.Keys | Sort-Object) -NamingText $sample
    }

    $wrong = @(
        if (-not $typeGraph.Users.ContainsKey('Bar@src/Sample/Bar') -or -not $typeGraph.Users['Bar@src/Sample/Bar'].Contains('Container@src/Sample/Top')) { "Bar was named by $(@($typeGraph.Users['Bar@src/Sample/Bar']) -join ', ') rather than by Container among others" }
    )
    $unbalanced = [pscustomobject]@{ Name = $unbalancedName; Passed = $wrong.Count -eq 0; Problems = $wrong; Output = '' }
}
catch {
    $unbalanced = [pscustomobject]@{ Name = $unbalancedName; Passed = $false; Problems = @("the check could not be made: $($_.Exception.Message)"); Output = '' }
}

# A component's markup declares no span of its own, so in a sample whose @code block nests a record naming Bar, the
# component names Bar beside the record.
$markupNestedName = "a name in a type nested in a component's markup counts for the component too"

try {
    $module = Get-Module Forma.Build
    $typeGraph = & $module {
        $sample = @{ 'src/Sample/FormaThing.razor' = "<div></div>`n`n@code {`n    private sealed record Row(Bar Value);`n}`n"; 'src/Sample/Bar.cs' = "public class Bar`n{`n}`n" }
        Get-TypeGraph -Path @($sample.Keys | Sort-Object) -NamingText $sample
    }

    $wrong = @(
        if (-not $typeGraph.Users.ContainsKey('Bar@src/Sample/Bar') -or -not $typeGraph.Users['Bar@src/Sample/Bar'].Contains('FormaThing@src/Sample/FormaThing')) { "Bar was named by $(@($typeGraph.Users['Bar@src/Sample/Bar']) -join ', ') rather than by FormaThing among others" }
    )
    $markupNested = [pscustomobject]@{ Name = $markupNestedName; Passed = $wrong.Count -eq 0; Problems = $wrong; Output = '' }
}
catch {
    $markupNested = [pscustomobject]@{ Name = $markupNestedName; Passed = $false; Problems = @("the check could not be made: $($_.Exception.Message)"); Output = '' }
}

# Two processes order a hashtable's keys apart, so the same change worked out in two of them, run for real here on a
# change that reaches more than a hundred checks, gives each check the same first reason in both.
$stableReasonsName = "a change set's reasons are the same in every run"

try {
    $manifest = Join-Path (Get-Module Forma.Build).ModuleBase 'Forma.Build.psd1'
    $runs = @(foreach ($run in 1..2) {
            , @(pwsh -NoProfile -Command {
                    param($Manifest, $Root)

                    Import-Module $Manifest -Force
                    & (Get-Module Forma.Build) {
                        param($Root)

                        $context = Initialize-BuildContext -RepositoryRoot $Root
                        @(Get-AffectedCheck -Context $context -ChangedPath @('src/Blazor/Forma.Blazor/Components/Buttons/FormaButton.razor.cs') | ForEach-Object { "$($_.Name): $($_.Reasons[0])" })
                    } $Root
                } -args $manifest, $repositoryRoot)
        })

    $differing = @(for ($index = 0; $index -lt [System.Math]::Max($runs[0].Count, $runs[1].Count); $index++) { if ($runs[0][$index] -ne $runs[1][$index]) { $runs[0][$index] } })
    $wrong = @(
        if ($runs[0].Count -lt 100) { "the button's change reached $($runs[0].Count) checks rather than more than a hundred" }
        if ($differing.Count -gt 0) { "$($differing.Count) checks' first reasons differed between two runs, such as $($differing[0])" }
    )
    $stableReasons = [pscustomobject]@{ Name = $stableReasonsName; Passed = $wrong.Count -eq 0; Problems = $wrong; Output = '' }
}
catch {
    $stableReasons = [pscustomobject]@{ Name = $stableReasonsName; Passed = $false; Problems = @("the check could not be made: $($_.Exception.Message)"); Output = '' }
}

# What a change set changes in the packages is read from git, so it runs for real against a repository made for the
# purpose: the root version advanced, a test folder's too, and another folder's beside another property; in the
# solution's projects, a script added, C# added, code under a build folder added, a project file changed, a script
# deleted, one renamed and one with a name past ASCII added; a script added to a project outside the solution and a
# stylesheet to one that doesn't pack; and a package's files changed in the list.
$changeFolder = Join-Path $temporaryFolder "forma-changes-$([guid]::NewGuid().ToString('N'))"
$changeName = 'a change set changes the root build properties file in its version alone where every line it changes sets the version, and a package of the solution''s where it changes its project''s file, or adds, removes or renames a file of its project other than compiled code, however the name is spelled, or changes its files in the list'

try {
    $null = New-Item -ItemType Directory -Path $changeFolder -Force
    git -C $changeFolder init -q
    git -C $changeFolder config core.autocrlf false
    $writeFile = {
        param($Name, [string[]] $Lines)

        $full = Join-Path $changeFolder $Name
        $null = New-Item -ItemType Directory -Path (Split-Path -Parent $full) -Force
        [System.IO.File]::WriteAllText($full, (($Lines -join "`n") + "`n"))
    }
    $properties = { param($Suffix, $Nullable) @('<Project>', '    <PropertyGroup>', '        <VersionPrefix>1.0.0</VersionPrefix>', "        <VersionSuffix>$Suffix</VersionSuffix>", "        <Nullable>$Nullable</Nullable>", '    </PropertyGroup>', '</Project>') }

    $projectNames = 'A', 'B', 'C', 'E', 'F', 'G', 'H', 'I', 'Outside', 'Site'

    & $writeFile 'Directory.Build.props' (& $properties 'rc.1' 'enable')
    & $writeFile 'tests/Directory.Build.props' (& $properties 'rc.1' 'enable')
    & $writeFile 'src/Version/Directory.Build.props' (& $properties 'rc.1' 'enable')
    & $writeFile 'Forma.slnx' (@('<Solution>') + @($projectNames | Where-Object { $_ -ne 'Outside' } | ForEach-Object { "    <Project Path=`"src\Forma.$_\Forma.$_.csproj`" />" }) + @('</Solution>'))

    foreach ($name in $projectNames | Where-Object { $_ -ne 'Site' }) {
        & $writeFile "src/Forma.$name/Forma.$name.csproj" @('<Project Sdk="Microsoft.NET.Sdk" />')
    }

    & $writeFile 'src/Forma.Site/Forma.Site.csproj' @('<Project Sdk="Microsoft.NET.Sdk">', '    <PropertyGroup>', '        <IsPackable>false</IsPackable>', '    </PropertyGroup>', '</Project>')
    & $writeFile 'src/Forma.A/wwwroot/a.js' @('a')
    & $writeFile 'src/Forma.G/wwwroot/g.js' @('g')
    & $writeFile 'src/Forma.H/wwwroot/h.js' @('h')
    & $writeFile 'eng/package-files.txt' @('# The list.', '', 'formaui-net.A', '    staticwebassets/a.js', '', 'formaui-net.B', '    lib/net11.0/Forma.B.dll', '', 'formaui-net.C', '    lib/net11.0/Forma.C.dll')
    git -C $changeFolder add -A
    git -C $changeFolder -c user.name=check -c user.email=check@localhost commit -q -m 'the base'
    $base = "$(git -C $changeFolder rev-parse HEAD)".Trim()

    & $writeFile 'Directory.Build.props' (& $properties 'rc.2' 'enable')
    & $writeFile 'tests/Directory.Build.props' (& $properties 'rc.2' 'enable')
    & $writeFile 'src/Version/Directory.Build.props' (& $properties 'rc.2' 'disable')
    & $writeFile 'src/Forma.A/wwwroot/b.js' @('b')
    & $writeFile 'src/Forma.B/Added.cs' @('class Added { }')
    & $writeFile 'src/Forma.E/build/Tasks.cs' @('class Tasks { }')
    & $writeFile 'src/Forma.F/Forma.F.csproj' @('<Project Sdk="Microsoft.NET.Sdk">', '    <ItemGroup>', '        <None Include="notes.txt" Pack="true" PackagePath="\" />', '    </ItemGroup>', '</Project>')
    Remove-Item -LiteralPath (Join-Path $changeFolder 'src/Forma.G/wwwroot/g.js')
    git -C $changeFolder mv 'src/Forma.H/wwwroot/h.js' 'src/Forma.H/wwwroot/moved.js'
    & $writeFile "src/Forma.I/wwwroot/caf$([char]0x00E9).svg" @('<svg />')
    & $writeFile 'src/Forma.Outside/wwwroot/outside.js' @('outside')
    & $writeFile 'src/Forma.Site/wwwroot/site.css' @('a { }')
    & $writeFile 'eng/package-files.txt' @('# The list, its comment changed.', '', 'formaui-net.A', '    staticwebassets/a.js', '', 'formaui-net.B', '    lib/net11.0/Forma.B.dll', '', 'formaui-net.C', '    lib/net11.0/Forma.C.dll', '    lib/net11.0/Forma.C.xml')

    $read = & (Get-Module Forma.Build) {
        param($Root, $Base)

        $context = [pscustomobject]@{ RepositoryRoot = $Root; Solution = Join-Path $Root 'Forma.slnx' }
        $paths = @(Get-ChangeSetPath -Context $context -Base $Base)

        @{
            VersionOnly = @(Get-VersionOnlyChangePath -Context $context -Base $Base -ChangedPath $paths)
            Packages    = @(Get-ChangedPackage -Context $context -Base $Base)
        }
    } $changeFolder $base

    $packageIds = @($read.Packages | ForEach-Object PackageId | Sort-Object)
    $expectedIds = @('A', 'C', 'E', 'F', 'G', 'H', 'I' | ForEach-Object { "formaui-net.$_" })
    $wrong = @(
        if (($read.VersionOnly -join ', ') -ne 'Directory.Build.props') { "the files changed in their version alone were '$($read.VersionOnly -join ', ')' rather than 'Directory.Build.props'" }
        if (($packageIds -join ', ') -ne ($expectedIds -join ', ')) { "the packages whose files can change were '$($packageIds -join ', ')' rather than '$($expectedIds -join ', ')'" }
        if (@($read.Packages | Where-Object { $_.PackageId -eq 'formaui-net.A' -and $_.Reason -match 'src/Forma\.A/wwwroot/b\.js' }).Count -ne 1) { "formaui-net.A was chosen for '$(@($read.Packages | Where-Object PackageId -EQ 'formaui-net.A' | ForEach-Object Reason) -join '')' rather than its added script" }
        if (@($read.Packages | Where-Object { $_.PackageId -eq 'formaui-net.C' -and [System.IO.Path]::GetFileName($_.Project) -eq 'Forma.C.csproj' }).Count -ne 1) { 'formaui-net.C was not given its project' }
    )
    $changeReach = [pscustomobject]@{ Name = $changeName; Passed = $wrong.Count -eq 0; Problems = $wrong; Output = '' }
}
catch {
    $changeReach = [pscustomobject]@{ Name = $changeName; Passed = $false; Problems = @("the check could not be made: $($_.Exception.Message)"); Output = '' }
}
finally {
    Remove-Item -LiteralPath $changeFolder -Recurse -Force -ErrorAction SilentlyContinue
}

# The files every project's build reads are read off the repository's own, where the root build files import the
# localization targets, which read their build tasks' code and the locale packs' template beside them, and reference the
# analyzers every trimmable library builds with.
$sharedBuildName = 'the files every project''s build reads are the root build files'' imports and what each reads beside it, by their paths in the repository, and the folders of the projects they reference'

try {
    $sharedPaths = @(& (Get-Module Forma.Build) { param($Root) Get-SharedBuildPath -RepositoryRoot $Root } $repositoryRoot)
    $localization = 'src/Framework/Forma.Framework.Localization/build'
    $expectedShared = @('eng/Forma.Analyzers/', "$localization/Forma.Framework.Localization.targets", "$localization/LocaleBuildTasks.cs", "$localization/LocalePack.targets")
    $wrong = @(
        if (($sharedPaths -join ', ') -ne ($expectedShared -join ', ')) { "the files every project's build reads were read as '$($sharedPaths -join ', ')' rather than '$($expectedShared -join ', ')'" }
    )
    $sharedBuild = [pscustomobject]@{ Name = $sharedBuildName; Passed = $wrong.Count -eq 0; Problems = $wrong; Output = '' }
}
catch {
    $sharedBuild = [pscustomobject]@{ Name = $sharedBuildName; Passed = $false; Problems = @("the check could not be made: $($_.Exception.Message)"); Output = '' }
}

# The Linux tier copies the working tree as it stands, so its listing runs for real against a repository made for the
# purpose: a file committed, one changed, one new, one deleted from the tree, and the build's output, which git ignores.
$treeFolder = Join-Path $temporaryFolder "forma-tree-$([guid]::NewGuid().ToString('N'))"
$treeName = 'the Linux tier copies what git tracks or would track as the tree stands, past what it ignores and what was deleted'

try {
    $null = New-Item -ItemType Directory -Path (Join-Path $treeFolder 'src') -Force
    git -C $treeFolder init -q
    Set-Content -LiteralPath (Join-Path $treeFolder '.gitignore') -Value 'bin/'

    foreach ($name in 'src/kept.cs', 'src/changed.cs', 'src/deleted.cs') {
        Set-Content -LiteralPath (Join-Path $treeFolder $name) -Value $name
    }

    git -C $treeFolder add -A
    git -C $treeFolder -c user.name=check -c user.email=check@localhost commit -q -m 'the tree'
    Add-Content -LiteralPath (Join-Path $treeFolder 'src' 'changed.cs') -Value 'changed'
    Remove-Item -LiteralPath (Join-Path $treeFolder 'src' 'deleted.cs')
    Set-Content -LiteralPath (Join-Path $treeFolder 'src' 'new.cs') -Value 'new'
    $null = New-Item -ItemType Directory -Path (Join-Path $treeFolder 'bin') -Force
    Set-Content -LiteralPath (Join-Path $treeFolder 'bin' 'out.dll') -Value 'built'

    $archive = Join-Path $temporaryFolder "forma-tree-$([guid]::NewGuid().ToString('N')).tar"
    $listed = @(& (Get-Module Forma.Build) { param($Root, $Archive) Get-WorkingTreeFile -Root $Root; Write-WorkingTreeArchive -Root $Root -Path $Archive } $treeFolder $archive | Sort-Object)
    $archived = @{}
    $stream = [System.IO.File]::OpenRead($archive)
    $reader = [System.Formats.Tar.TarReader]::new($stream)

    try {
        while ($entry = $reader.GetNextEntry()) {
            $archived[$entry.Name] = if ($entry.DataStream) { [System.IO.StreamReader]::new($entry.DataStream).ReadToEnd() } else { '' }
        }
    }
    finally {
        $reader.Dispose()
        $stream.Dispose()
        Remove-Item -LiteralPath $archive -Force -ErrorAction SilentlyContinue
    }

    $expected = @('.gitignore', 'src/changed.cs', 'src/kept.cs', 'src/new.cs')
    $archivedNames = @($archived.Keys | Sort-Object)
    $wrong = @(
        if (($listed -join ', ') -ne ($expected -join ', ')) { "the tree was listed as '$($listed -join ', ')' rather than '$($expected -join ', ')'" }
        if (($archivedNames -join ', ') -ne ($expected -join ', ')) { "the archive held '$($archivedNames -join ', ')' rather than '$($expected -join ', ')'" }
        if (-not $archived.ContainsKey('src/changed.cs') -or $archived['src/changed.cs'] -notmatch 'changed\s*$') { 'the archive held the changed file as it was committed rather than as the tree holds it' }
    )
    $tree = [pscustomobject]@{ Name = $treeName; Passed = $wrong.Count -eq 0; Problems = $wrong; Output = '' }
}
catch {
    $tree = [pscustomobject]@{ Name = $treeName; Passed = $false; Problems = @("the check could not be made: $($_.Exception.Message)"); Output = '' }
}
finally {
    Remove-Item -LiteralPath $treeFolder -Recurse -Force -ErrorAction SilentlyContinue
}

# The run in the Linux tier's container writes a feed of its own, which the run on the host copies into its own feed as
# it goes, so the copy runs for real against a feed made for the purpose: the container's start and end are left out,
# each event is copied once, and a line is copied only once it is complete.
$relayFolder = Join-Path $temporaryFolder "forma-relay-$([guid]::NewGuid().ToString('N'))"
$relayName = "the Linux tier copies the container's events into its run's feed once each, whole lines alone, without the container's start and end"

try {
    $containerFeeds = Join-Path $relayFolder 'container'
    $null = New-Item -ItemType Directory -Path $containerFeeds -Force
    $containerFeed = Join-Path $containerFeeds '20261205-000000-7.ndjson'
    [System.IO.File]::WriteAllText($containerFeed, (@(
                '{"type":"run","state":"started","command":"browser.ps1","pid":7}'
                '{"type":"step","state":"started","name":"browser"}'
                '{"type":"check","state":"passed","class":"TransferTests+Forms","method":"Should_save","runtime":"webassembly"}'
                '{"type":"phase","name":"half'
            ) -join "`n"))

    $relay = & (Get-Module Forma.Build) {
        param($Container, $Own, $Feed)

        $script:ProgressFolder = $Own
        $script:ProgressPath = $null

        try {
            $offset = @{}
            Copy-ProgressEvent -Folder $Container -Offset $offset
            $first = @(Get-ChildItem -LiteralPath $Own -Filter '*.ndjson' -File | ForEach-Object { Get-Content -LiteralPath $_.FullName | ConvertFrom-Json })
            [System.IO.File]::AppendAllText($Feed, " done`"}`n" + '{"type":"run","state":"passed"}' + "`n")
            Copy-ProgressEvent -Folder $Container -Offset $offset
            Copy-ProgressEvent -Folder $Container -Offset $offset
            $second = @(Get-ChildItem -LiteralPath $Own -Filter '*.ndjson' -File | ForEach-Object { Get-Content -LiteralPath $_.FullName | ConvertFrom-Json })
        }
        finally {
            $script:ProgressFolder = $null
            $script:ProgressPath = $null
        }

        [pscustomobject]@{ First = $first; Second = $second }
    } $containerFeeds (Join-Path $relayFolder 'own') $containerFeed

    $firstTypes = @($relay.First | ForEach-Object { $_.type }) -join ','
    $secondTypes = @($relay.Second | ForEach-Object { $_.type }) -join ','
    $phase = @($relay.Second | Where-Object { $_.type -eq 'phase' }) | Select-Object -First 1
    $wrong = @(
        if ($firstTypes -ne 'run,step,check') { "the first copy left the feed holding '$firstTypes' rather than this run's start, the step and the check" }
        if ($secondTypes -ne 'run,step,check,phase') { "the copies left the feed holding '$secondTypes' rather than this run's start, the step, the check and the phase" }
        if (@($relay.Second | Where-Object { $_.type -eq 'run' -and $_.PSObject.Properties['pid'] -and $_.pid -eq 7 }).Count -gt 0) { "the container's start was copied" }
        if (-not $phase -or $phase.name -ne 'half done') { 'the line completed after the first copy was not copied whole' }
    )
    $relayCheck = [pscustomobject]@{ Name = $relayName; Passed = $wrong.Count -eq 0; Problems = $wrong; Output = '' }
}
catch {
    $relayCheck = [pscustomobject]@{ Name = $relayName; Passed = $false; Problems = @("the check could not be made: $($_.Exception.Message)"); Output = '' }
}
finally {
    Remove-Item -LiteralPath $relayFolder -Recurse -Force -ErrorAction SilentlyContinue
}

# The Linux tier builds on the output its last run left, in a copy of the tree it syncs each run, so the sync and the
# build after it run for real against a project made for the purpose: built once, then synced from the tree with a file
# deleted and one changed, and built again on the output the first build left, which must hold neither the deleted
# file's type nor the old content of the changed one, while the build output beside the copy stays.
$syncFolder = Join-Path $temporaryFolder "forma-sync-$([guid]::NewGuid().ToString('N'))"
$syncName = "the Linux tier syncs the tree into the copy it builds, so a file deleted from the tree is gone from the next build and a changed one rebuilt, its output kept"

try {
    $syncSource = Join-Path $syncFolder 'tree'
    $syncCopy = Join-Path $syncFolder 'copy'
    $syncManifest = Join-Path $syncFolder 'files'
    $null = New-Item -ItemType Directory -Path $syncSource -Force

    # The project stands apart from the repository's build properties, packages and analyzer severities, which it would
    # otherwise take. Its .editorconfig is hidden, as Linux takes a name starting with a dot for, and Windows its attribute.
    Set-Content -LiteralPath (Join-Path $syncSource '.editorconfig') -Value 'root = true'

    if ($IsWindows) {
        $editorConfig = Get-Item -LiteralPath (Join-Path $syncSource '.editorconfig') -Force
        $editorConfig.Attributes = $editorConfig.Attributes -bor [System.IO.FileAttributes]::Hidden
    }
    Set-Content -LiteralPath (Join-Path $syncSource 'Directory.Build.props') -Value '<Project />'
    Set-Content -LiteralPath (Join-Path $syncSource 'Directory.Build.targets') -Value '<Project />'
    Set-Content -LiteralPath (Join-Path $syncSource 'Directory.Packages.props') -Value '<Project />'
    Set-Content -LiteralPath (Join-Path $syncSource 'Probe.csproj') -Value '<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net11.0</TargetFramework></PropertyGroup></Project>'
    Set-Content -LiteralPath (Join-Path $syncSource 'Kept.cs') -Value 'public class Kept { }'
    Set-Content -LiteralPath (Join-Path $syncSource 'Removed.cs') -Value 'public class Removed { }'

    $syncModule = Get-Module Forma.Build
    $built = Join-Path $syncCopy 'bin' 'Debug' 'net11.0' 'Probe.dll'
    & $syncModule { param($From, $To, $List) Sync-WorkingTreeCopy -Source $From -Destination $To -Manifest $List } $syncSource $syncCopy $syncManifest
    $firstBuild = dotnet build (Join-Path $syncCopy 'Probe.csproj') --nologo -v:q --disable-build-servers 2>&1 | Out-String
    $firstTypes = [System.Text.Encoding]::ASCII.GetString([System.IO.File]::ReadAllBytes($built))
    Set-Content -LiteralPath (Join-Path $syncCopy 'bin' 'left.txt') -Value 'output the build left'

    Remove-Item -LiteralPath (Join-Path $syncSource 'Removed.cs')
    Set-Content -LiteralPath (Join-Path $syncSource 'Kept.cs') -Value 'public class Kept { } public class Changed { }'
    & $syncModule { param($From, $To, $List) Sync-WorkingTreeCopy -Source $From -Destination $To -Manifest $List } $syncSource $syncCopy $syncManifest
    $secondBuild = dotnet build (Join-Path $syncCopy 'Probe.csproj') --nologo -v:q --disable-build-servers 2>&1 | Out-String
    $secondTypes = [System.Text.Encoding]::ASCII.GetString([System.IO.File]::ReadAllBytes($built))

    $wrong = @(
        if ($firstTypes -notmatch 'Removed' -or $firstTypes -notmatch 'Kept') { "the first build didn't hold both types: $firstBuild" }
        if (Test-Path -LiteralPath (Join-Path $syncCopy 'Removed.cs')) { 'the file deleted from the tree was left in the copy' }
        if ($secondTypes -match 'Removed') { "the build after the sync still held the deleted file's type" }
        if ($secondTypes -notmatch 'Changed') { "the build after the sync didn't take the changed file's content: $secondBuild" }
        if (-not (Test-Path -LiteralPath (Join-Path $syncCopy 'bin' 'left.txt'))) { 'the build output beside the copy was removed' }
    )
    $sync = [pscustomobject]@{ Name = $syncName; Passed = $wrong.Count -eq 0; Problems = $wrong; Output = $secondBuild }
}
catch {
    $sync = [pscustomobject]@{ Name = $syncName; Passed = $false; Problems = @("the check could not be made: $($_.Exception.Message)"); Output = '' }
}
finally {
    Remove-Item -LiteralPath $syncFolder -Recurse -Force -ErrorAction SilentlyContinue
}

# The Linux tier's step runs for real against a docker command of the test's own, first on the path, which records what
# it is asked and answers the run in the container with the code the test gives it. The heavy run command it takes from
# the Dev-Workflows tooling is the test's own too, and records its start and its end in the same log, so the check reads
# nothing of the machine's checkout. The step is seen to take the run's code as its own, a failing one and a passing one,
# to run the container's life as one heavy run, and to remove the container either way.
$dockerFolder = Join-Path $temporaryFolder "forma-docker-$([guid]::NewGuid().ToString('N'))"
$linuxStepName = "the Linux tier's step takes the code of the run in the container, and removes the container whatever it was, in one heavy run"
$savedPath = $env:PATH
$savedLog = $env:FORMA_TEST_DOCKER_LOG
$savedCode = $env:FORMA_TEST_DOCKER_CODE

try {
    $tools = Join-Path $dockerFolder 'tools'
    $linuxTree = Join-Path $dockerFolder 'tree'
    $null = New-Item -ItemType Directory -Path $tools, $linuxTree -Force
    Set-Content -LiteralPath (Join-Path $linuxTree 'Forma.slnx') -Value '<Solution />'

    # The tree ignores what the repository ignores of a run's own, its temporary folders and its artifacts.
    Set-Content -LiteralPath (Join-Path $linuxTree '.gitignore') -Value '.sandbox/', 'artifacts/'
    Copy-Item -LiteralPath (Join-Path $repositoryRoot 'Directory.Packages.props'), (Join-Path $repositoryRoot 'global.json') -Destination $linuxTree
    $null = New-Item -ItemType Directory -Path (Join-Path $linuxTree '.github' 'workflows') -Force
    Copy-Item -LiteralPath (Join-Path $repositoryRoot '.github' 'workflows' 'fast.yml') -Destination (Join-Path $linuxTree '.github' 'workflows')
    $null = New-Item -ItemType Directory -Path (Join-Path $linuxTree '.claude') -Force
    Copy-Item -LiteralPath (Join-Path $repositoryRoot '.claude' 'dev-workflows.json') -Destination (Join-Path $linuxTree '.claude')
    git -C $linuxTree init -q
    git -C $linuxTree add -A
    git -C $linuxTree -c user.name=check -c user.email=check@localhost commit -q -m 'the tree'
    Set-Content -LiteralPath (Join-Path $tools 'docker.ps1') -Value @'
Add-Content -LiteralPath $env:FORMA_TEST_DOCKER_LOG -Value ($args -join ' ')
if ($args[0] -eq 'exec' -and $args -contains '-File') { 'the run in the container'; exit [int]$env:FORMA_TEST_DOCKER_CODE }
if ($args[0] -eq 'run') { 'the container' }
exit 0
'@
    $env:PATH = $tools + [System.IO.Path]::PathSeparator + $env:PATH

    # The case acts on Docker, so it stops unless the fake answers in place of the real one.
    $dockerCommand = Get-Command docker

    if ($dockerCommand.CommandType -ne 'ExternalScript' -or [System.IO.Path]::GetFullPath($dockerCommand.Source) -ne [System.IO.Path]::GetFullPath((Join-Path $tools 'docker.ps1'))) {
        throw "docker resolves to the $($dockerCommand.CommandType) $($dockerCommand.Source), not the fake, so the case stops before it acts on Docker"
    }

    $outcomes = foreach ($runCode in 3, 0) {
        $env:FORMA_TEST_DOCKER_LOG = Join-Path $dockerFolder "docker-$runCode.log"
        $env:FORMA_TEST_DOCKER_CODE = "$runCode"

        $step = & (Get-Module Forma.Build) {
            param($Root)

            # The step looks the tooling's import up from where it's called, so it finds this one in place of the module's.
            function Import-DevWorkflowsModule {
                [pscustomobject]@{
                    ExportedCommands = @{
                        'Invoke-HeavyRun' = {
                            param([Parameter(Mandatory, Position = 0)] [scriptblock] $Command)
                            Add-Content -LiteralPath $env:FORMA_TEST_DOCKER_LOG -Value 'heavy run starts'

                            try { & $Command }
                            finally { Add-Content -LiteralPath $env:FORMA_TEST_DOCKER_LOG -Value 'heavy run ends' }
                        }
                    }
                }
            }

            $context = Initialize-BuildContext -RepositoryRoot $Root
            Test-LinuxCheck -Context $context -Fast 6> $null
        } $linuxTree

        $calls = @(Get-Content -LiteralPath $env:FORMA_TEST_DOCKER_LOG)
        [pscustomobject]@{ Code = $runCode; Passed = $step.Passed; Calls = $calls }
    }

    $wrong = @(foreach ($outcome in $outcomes) {
            if ($outcome.Passed -ne ($outcome.Code -eq 0)) { "the step $(if ($outcome.Passed) { 'passed' } else { 'failed' }) where the run in the container ended with $($outcome.Code)" }
            if (-not ($outcome.Calls | Where-Object { $_ -match '^exec --workdir /work/src forma-linux-\S+ pwsh -NoProfile -File \./build\.ps1 Fast$' })) { "the run in the container ending with $($outcome.Code) was not build.ps1 Fast in /work/src" }
            if (-not ($outcome.Calls | Where-Object { $_ -match '^rm --force forma-linux-' })) { "the container was not removed after a run ending with $($outcome.Code)" }
            if (($outcome.Calls | Select-Object -First 1) -ne 'heavy run starts' -or ($outcome.Calls | Select-Object -Last 1) -ne 'heavy run ends') { "the container's life was not one heavy run after a run ending with $($outcome.Code)" }
        })
    $linuxStep = [pscustomobject]@{ Name = $linuxStepName; Passed = $wrong.Count -eq 0; Problems = $wrong; Output = '' }
}
catch {
    $linuxStep = [pscustomobject]@{ Name = $linuxStepName; Passed = $false; Problems = @("the check could not be made: $($_.Exception.Message)"); Output = '' }
}
finally {
    $env:PATH = $savedPath
    $env:FORMA_TEST_DOCKER_LOG = $savedLog
    $env:FORMA_TEST_DOCKER_CODE = $savedCode
    Remove-Item -LiteralPath $dockerFolder -Recurse -Force -ErrorAction SilentlyContinue
}

# The Linux tier removes, as a run starts, what no run uses, telling a build volume by the working tree it is named for
# and a .NET volume by its tag, so the choice is made here from the names and the trees' packages alone: the
# repository's own tree, a worktree git lists, in the form git writes its path, on a tag of its own, and one it no longer
# lists, beside another tag and a volume not the tier's. A list that leaves the running tree out, as a junction to it
# would, keeps its build volume, and a listed tree whose tag can't be read keeps every .NET volume.
$linuxCleanupName = 'the Linux tier takes the build volumes of working trees git no longer lists, and the .NET volumes and images of tags no listed working tree names, alone'
$cleanupFolder = Join-Path $temporaryFolder "forma-linux-cleanup-$([guid]::NewGuid().ToString('N'))"

try {
    $listedTree = Join-Path $cleanupFolder 'listed-tree'
    $null = New-Item -ItemType Directory -Path $listedTree -Force
    Set-Content -LiteralPath (Join-Path $listedTree 'Directory.Packages.props') -Value '<Project><ItemGroup><PackageVersion Include="Microsoft.Playwright" Version="0.2.0" /></ItemGroup></Project>'

    $cleanup = & (Get-Module Forma.Build) {
        param($Root, $Listed, $Gone)

        $tier = Get-LinuxTier -Context (Initialize-BuildContext -RepositoryRoot $Root)
        $volumes = @(
            (Get-LinuxBuildVolumeName -Place $Root), (Get-LinuxBuildVolumeName -Place $Listed), (Get-LinuxBuildVolumeName -Place $Gone)
            $tier.DotNetVolume, 'forma-linux-dotnet-v0.1.0-noble', 'forma-linux-dotnet-v0.2.0-noble', $tier.NuGetVolume, 'another-project-data'
        )

        [pscustomobject]@{
            Expected  = @((Get-LinuxBuildVolumeName -Place $Gone), 'forma-linux-dotnet-v0.1.0-noble')
            Image     = "$($tier.Image.Substring(0, $tier.Image.LastIndexOf(':'))):v0.1.0-noble"
            OwnVolume = $tier.BuildVolume
            Stale     = Get-StaleLinuxTierResource -Tier $tier -Place @($Root, $Listed.Replace('\', '/')) -Volume $volumes
            Unlisted  = Get-StaleLinuxTierResource -Tier $tier -Place @($Listed) -Volume $volumes
            Unread    = Get-StaleLinuxTierResource -Tier $tier -Place @($Root, $Gone) -Volume $volumes
        }
    } $repositoryRoot $listedTree (Join-Path $cleanupFolder 'gone-tree')

    $wrong = @(
        if ((@($cleanup.Stale.Volumes) -join ', ') -cne ($cleanup.Expected -join ', ')) { "the volumes no run uses were '$(@($cleanup.Stale.Volumes) -join ', ')', where '$($cleanup.Expected -join ', ')' was expected" }
        if ((@($cleanup.Stale.Images) -join ', ') -cne $cleanup.Image) { "the images no run uses were '$(@($cleanup.Stale.Images) -join ', ')', where '$($cleanup.Image)' was expected" }
        if (@($cleanup.Stale.Unread).Count -ne 0) { "a listed tree's tag couldn't be read: $(@($cleanup.Stale.Unread) -join '; ')" }
        if ($cleanup.OwnVolume -cin @($cleanup.Unlisted.Volumes)) { "the running tree's build volume was taken where git's list left the tree out" }
        if (@($cleanup.Unread.Volumes | Where-Object { $_ -clike 'forma-linux-dotnet-*' }).Count -ne 0 -or @($cleanup.Unread.Images).Count -ne 0) { "a .NET volume or an image was taken where a listed tree's tag couldn't be read" }
        if (@($cleanup.Unread.Unread).Count -ne 1 -or @($cleanup.Unread.Unread)[0] -notlike '*gone-tree*') { "the tree whose tag couldn't be read was not named: '$(@($cleanup.Unread.Unread) -join '; ')'" }
    )
    $linuxCleanup = [pscustomobject]@{ Name = $linuxCleanupName; Passed = $wrong.Count -eq 0; Problems = $wrong; Output = '' }
}
catch {
    $linuxCleanup = [pscustomobject]@{ Name = $linuxCleanupName; Passed = $false; Problems = @("the check could not be made: $($_.Exception.Message)"); Output = '' }
}
finally {
    Remove-Item -LiteralPath $cleanupFolder -Recurse -Force -ErrorAction SilentlyContinue
}

# The Linux tier's removal asks git for the working trees and Docker for its volumes, so it runs here against a
# repository of its own and a Docker that answers from the environment and writes each call down: a volume Docker
# refuses to remove stays with a warning, an image Docker doesn't hold is passed over, and a git that can't list the
# working trees stops the run before anything is removed.
$linuxRemovalName = 'the Linux tier warns of a volume Docker keeps, passes over an image Docker lacks, and removes nothing where git lists no working tree'
$removalFolder = Join-Path $temporaryFolder "forma-linux-removal-$([guid]::NewGuid().ToString('N'))"
$savedPath = $env:PATH
$savedLog = $env:FORMA_TEST_DOCKER_LOG
$savedVolumes = $env:FORMA_TEST_DOCKER_VOLUMES
$savedRefused = $env:FORMA_TEST_DOCKER_REFUSED
$savedGitDirectory = $env:GIT_DIR

try {
    $tools = Join-Path $removalFolder 'tools'
    $removalTree = Join-Path $removalFolder 'tree'
    $null = New-Item -ItemType Directory -Path $tools, $removalTree -Force
    Set-Content -LiteralPath (Join-Path $removalTree 'Directory.Packages.props') -Value '<Project><ItemGroup><PackageVersion Include="Microsoft.Playwright" Version="0.3.0" /></ItemGroup></Project>'
    git -C $removalTree init -q
    Set-Content -LiteralPath (Join-Path $tools 'docker.ps1') -Value @'
Add-Content -LiteralPath $env:FORMA_TEST_DOCKER_LOG -Value ($args -join ' ')
if ($args[0] -eq 'volume' -and $args[1] -eq 'ls') { $env:FORMA_TEST_DOCKER_VOLUMES -split ';'; exit 0 }
if ($args[0] -eq 'volume' -and $args[1] -eq 'rm' -and $args[2] -eq $env:FORMA_TEST_DOCKER_REFUSED) { 'the volume is in use'; exit 1 }
exit 0
'@
    $env:PATH = $tools + [System.IO.Path]::PathSeparator + $env:PATH

    # The case acts on Docker, so it stops unless the fake answers in place of the real one.
    $dockerCommand = Get-Command docker

    if ($dockerCommand.CommandType -ne 'ExternalScript' -or [System.IO.Path]::GetFullPath($dockerCommand.Source) -ne [System.IO.Path]::GetFullPath((Join-Path $tools 'docker.ps1'))) {
        throw "docker resolves to the $($dockerCommand.CommandType) $($dockerCommand.Source), not the fake, so the case stops before it acts on Docker"
    }

    $env:FORMA_TEST_DOCKER_LOG = Join-Path $removalFolder 'docker.log'

    $removal = & (Get-Module Forma.Build) {
        param($Root, $Tree, $Folder)

        $tier = Get-LinuxTier -Context (Initialize-BuildContext -RepositoryRoot $Root)
        $goneVolume = Get-LinuxBuildVolumeName -Place (Join-Path $Folder 'gone-tree')
        $env:FORMA_TEST_DOCKER_VOLUMES = @($goneVolume, 'forma-linux-dotnet-v0.1.0-noble', 'forma-linux-dotnet-v0.3.0-noble') -join ';'
        $env:FORMA_TEST_DOCKER_REFUSED = $goneVolume
        $null = Remove-StaleLinuxTierResource -Tier $tier -RepositoryRoot $Tree -WarningVariable warnings -WarningAction SilentlyContinue 6> $null
        $calls = @(Get-Content -LiteralPath $env:FORMA_TEST_DOCKER_LOG)

        Remove-Item -LiteralPath $env:FORMA_TEST_DOCKER_LOG
        $env:GIT_DIR = Join-Path $Folder 'no-repository'
        $refusal = try { Remove-StaleLinuxTierResource -Tier $tier -RepositoryRoot $Tree 2> $null 6> $null; $null } catch { $_.Exception.Message }

        [pscustomobject]@{
            GoneVolume  = $goneVolume
            Image       = "$($tier.Image.Substring(0, $tier.Image.LastIndexOf(':'))):v0.1.0-noble"
            Calls       = $calls
            Warnings    = @($warnings | ForEach-Object { "$_" })
            Refusal     = $refusal
            Unlisted    = Test-Path -LiteralPath $env:FORMA_TEST_DOCKER_LOG
        }
    } $repositoryRoot $removalTree $removalFolder

    $wrong = @(
        if ($removal.Calls -notcontains "volume rm $($removal.GoneVolume)" -or $removal.Calls -notcontains 'volume rm forma-linux-dotnet-v0.1.0-noble') { "the volumes no run uses were not both removed: $($removal.Calls -join '; ')" }
        if ($removal.Calls -contains 'volume rm forma-linux-dotnet-v0.3.0-noble') { "the .NET volume of the listed tree's tag was removed" }
        if ($removal.Calls -notcontains "image ls --quiet $($removal.Image)" -or ($removal.Calls | Where-Object { $_ -like 'image rm *' })) { "the image Docker doesn't hold was not passed over: $($removal.Calls -join '; ')" }
        if (@($removal.Warnings | Where-Object { $_ -like "Docker kept the volume $($removal.GoneVolume)*the volume is in use*" }).Count -ne 1) { "the volume Docker kept was not warned of: '$($removal.Warnings -join '; ')'" }
        if ($removal.Refusal -notlike "git couldn't list the working trees of *") { "a git that couldn't list the working trees didn't stop the removal: '$($removal.Refusal)'" }
        if ($removal.Unlisted) { "Docker was asked for its volumes after git couldn't list the working trees" }
    )
    $linuxRemoval = [pscustomobject]@{ Name = $linuxRemovalName; Passed = $wrong.Count -eq 0; Problems = $wrong; Output = '' }
}
catch {
    $linuxRemoval = [pscustomobject]@{ Name = $linuxRemovalName; Passed = $false; Problems = @("the check could not be made: $($_.Exception.Message)"); Output = '' }
}
finally {
    $env:PATH = $savedPath
    $env:FORMA_TEST_DOCKER_LOG = $savedLog
    $env:FORMA_TEST_DOCKER_VOLUMES = $savedVolumes
    $env:FORMA_TEST_DOCKER_REFUSED = $savedRefused
    $env:GIT_DIR = $savedGitDirectory
    Remove-Item -LiteralPath $removalFolder -Recurse -Force -ErrorAction SilentlyContinue
}

# The Linux tier runs its script in the container through pwsh -File, which reads its words as the command line does, so
# each run it makes is run here the same way, described rather than made, and seen to bind to its script's parameters.
$linuxRunsName = "every run the Linux tier makes in its container binds to its script's parameters as pwsh -File reads its words"

try {
    $linuxRuns = & (Get-Module Forma.Build) {
        [pscustomobject]@{ Words = @(Get-LinuxCheckRun -Browser -Filter 'FullyQualifiedName~TransferTests' -Times 2) }
        [pscustomobject]@{ Words = @(Get-LinuxCheckRun -Browser -Early) }
        [pscustomobject]@{ Words = @(Get-LinuxCheckRun -Project 'Sanitization' -Filter 'Name~Html') }
        [pscustomobject]@{ Words = @(Get-LinuxCheckRun -Fast) }
    }

    Push-Location -LiteralPath $repositoryRoot

    try {
        $wrong = @(foreach ($linuxRun in $linuxRuns) {
                $described = pwsh -NoProfile -File @($linuxRun.Words) -WhatIf 2>&1 | Out-String
                if ($LASTEXITCODE -ne 0) { "$($linuxRun.Words -join ' ') -WhatIf ended with $LASTEXITCODE`: $($described.Trim())" }
            })
    }
    finally {
        Pop-Location
    }

    $linuxRunWords = [pscustomobject]@{ Name = $linuxRunsName; Passed = $wrong.Count -eq 0; Problems = $wrong; Output = '' }
}
catch {
    $linuxRunWords = [pscustomobject]@{ Name = $linuxRunsName; Passed = $false; Problems = @("the check could not be made: $($_.Exception.Message)"); Output = '' }
}

# The file of each package's baseline is written from a pack job's decisions made for the purpose, and for a pack outside
# a release from the latest release at or below the product version, against stand-ins for Dev-Workflows'
# Get-ReleaseVersion, Read-ReleaseManifest and Read-BaselineManifest that answer the releases and the baseline's manifest.
# A package whose previous version is a release candidate or a stable release is compared with it. A release's pack
# compares none it carries forward or that isn't NuGet's, and a pack outside a release compares a carried-forward package
# with the version that last published it. Every file declares that the packages it compares with nothing have no
# baseline, also where no release manifest gives any a previous version. A baseline that is a release candidate or a
# stable release whose GitHub release holds no release manifest is refused, with no file written.
$baselineFolder = Join-Path $temporaryFolder "forma-baselines-$([guid]::NewGuid().ToString('N'))"
$baselineName = "the file of each package's baseline compares it with its previous release candidate or stable version, declares the rest have none, and refuses such a baseline without its release manifest"

try {
    $null = New-Item -ItemType Directory -Path $baselineFolder
    $withManifest = Join-Path $baselineFolder 'with-manifest.json'
    $withoutManifest = Join-Path $baselineFolder 'without-manifest.json'
    $baselinePackages = @(
        [ordered]@{ ecosystem = 'NuGet'; id = 'formaui-net.Candidate'; version = '1.0.0-rc.2'; reason = 'changed'; published = $true; fingerprint = 'sha256:1' }
        [ordered]@{ ecosystem = 'NuGet'; id = 'formaui-net.Stable'; version = '1.0.0-rc.2'; reason = 'changed'; published = $true; fingerprint = 'sha256:2' }
        [ordered]@{ ecosystem = 'NuGet'; id = 'formaui-net.Preview'; version = '1.0.0-rc.2'; reason = 'changed'; published = $true; fingerprint = 'sha256:3' }
        [ordered]@{ ecosystem = 'NuGet'; id = 'formaui-net.Carried'; version = '1.0.0-rc.1'; reason = 'unchanged'; published = $false; fingerprint = 'sha256:4' }
        [ordered]@{ ecosystem = 'NuGet'; id = 'formaui-net.New'; version = '1.0.0-rc.2'; reason = 'new'; published = $true; fingerprint = 'sha256:5' }
        [ordered]@{ ecosystem = 'npm'; id = 'forma-script'; version = '1.0.0-rc.2'; reason = 'changed'; published = $true; fingerprint = 'sha256:6' }
    )
    [System.IO.File]::WriteAllText($withManifest, ([ordered]@{ version = '1.0.0-rc.2'; baseline = '1.0.0-rc.1'; baselineManifest = 'sha256:manifest'; algorithm = 1; packages = $baselinePackages } | ConvertTo-Json -Depth 5))
    [System.IO.File]::WriteAllText($withoutManifest, ([ordered]@{ version = '1.0.0-rc.1'; baseline = '1.0.0-preview.32'; baselineManifest = ''; algorithm = 1; packages = $baselinePackages } | ConvertTo-Json -Depth 5))
    $candidateWithoutManifest = Join-Path $baselineFolder 'candidate-without-manifest.json'
    [System.IO.File]::WriteAllText($candidateWithoutManifest, ([ordered]@{ version = '1.0.0-rc.3'; baseline = '1.0.0-rc.2'; baselineManifest = ''; algorithm = 1; packages = $baselinePackages } | ConvertTo-Json -Depth 5))
    $paths = [ordered]@{}

    foreach ($name in 'Release', 'ReleaseWithoutManifest', 'Latest', 'Released', 'NoRelease') {
        $paths[$name] = Join-Path $baselineFolder $name 'baselines.props'
    }

    $refusedPaths = [ordered]@{}

    foreach ($name in 'ReleaseCandidateWithoutManifest', 'ReleasedCandidateWithoutManifest', 'LatestCandidateWithoutManifest') {
        $refusedPaths[$name] = Join-Path $baselineFolder $name 'baselines.props'
    }

    $outcome = & (Get-Module Forma.Build) {
        param($WithManifest, $WithoutManifest, $CandidateWithoutManifest, $Paths, $RefusedPaths)

        $standInManifest = [pscustomobject]@{ packages = [pscustomobject]@{ 'formaui-net.Candidate' = '1.0.0-rc.1'; 'formaui-net.Stable' = '1.0.0'; 'formaui-net.Preview' = '1.0.0-preview.32'; 'formaui-net.Carried' = '1.0.0-rc.1'; 'forma-script' = '1.0.0-rc.1' } }

        # The file looks the tooling's commands up from where it's called, so it finds these in place of Dev-Workflows'.
        # The repository's releases are 1.0.0-rc.1, with its release manifest, and 1.0.0-rc.3, whose GitHub release holds none.
        function Get-ReleaseVersion {
            param([string] $Repository)

            if ($Repository -cne 'FormaUI/Forma') { throw "the releases of $Repository were read" }
            '1.0.0-rc.1'
            '1.0.0-rc.3'
        }

        function Read-ReleaseManifest {
            param([string] $Repository, [string] $Version, [string] $Directory)

            if ($Repository -cne 'FormaUI/Forma') { throw "the release manifest of $Repository was read" }
            if ($Version -ceq '1.0.0-rc.1') { $standInManifest }
            elseif ($Version -cne '1.0.0-rc.3') { throw "the release manifest of $Version was read" }
        }

        # The latest release below 1.0.0-rc.2 is 1.0.0-rc.1, and below 1.0.0-rc.4 is 1.0.0-rc.3, and none is below
        # 1.0.0-preview.1.
        function Read-BaselineManifest {
            param([string] $Repository, [string] $Version, [string] $Directory)

            if ($Repository -cne 'FormaUI/Forma') { throw "the latest release of $Repository was read" }
            if ($Version -ceq '1.0.0-rc.2') { [pscustomobject]@{ Version = '1.0.0-rc.1'; Manifest = $standInManifest; Digest = 'sha256:manifest' } }
            elseif ($Version -ceq '1.0.0-rc.4') { [pscustomobject]@{ Version = '1.0.0-rc.3'; Manifest = $null; Digest = $null } }
            elseif ($Version -ceq '1.0.0-preview.1') { [pscustomobject]@{ Version = $null; Manifest = $null; Digest = $null } }
            else { throw "the latest release below $Version was read" }
        }

        # A refused file is given as the refusal's message.
        function Get-Refusal {
            param([scriptblock] $Write)

            try {
                $null = & $Write
                'nothing was refused'
            }
            catch {
                $_.Exception.Message
            }
        }

        [ordered]@{
            Release                          = @(Write-PackageBaselineFile -Decisions $WithManifest -Repository 'FormaUI/Forma' -Path $Paths.Release)
            ReleaseWithoutManifest           = @(Write-PackageBaselineFile -Decisions $WithoutManifest -Repository 'FormaUI/Forma' -Path $Paths.ReleaseWithoutManifest)
            Latest                           = @(Write-PackageBaselineFile -Version '1.0.0-rc.2' -Repository 'FormaUI/Forma' -Path $Paths.Latest)
            Released                         = @(Write-PackageBaselineFile -Version '1.0.0-rc.1' -Repository 'FormaUI/Forma' -Path $Paths.Released)
            NoRelease                        = @(Write-PackageBaselineFile -Version '1.0.0-preview.1' -Repository 'FormaUI/Forma' -Path $Paths.NoRelease)
            ReleaseCandidateWithoutManifest  = Get-Refusal { Write-PackageBaselineFile -Decisions $CandidateWithoutManifest -Repository 'FormaUI/Forma' -Path $RefusedPaths.ReleaseCandidateWithoutManifest }
            ReleasedCandidateWithoutManifest = Get-Refusal { Write-PackageBaselineFile -Version '1.0.0-rc.3' -Repository 'FormaUI/Forma' -Path $RefusedPaths.ReleasedCandidateWithoutManifest }
            LatestCandidateWithoutManifest   = Get-Refusal { Write-PackageBaselineFile -Version '1.0.0-rc.4' -Repository 'FormaUI/Forma' -Path $RefusedPaths.LatestCandidateWithoutManifest }
        }
    } $withManifest $withoutManifest $candidateWithoutManifest $paths $refusedPaths

    # Each file's comparisons, by package, and whether its last group declares that every package it compares with
    # nothing has no baseline.
    $read = @{}

    foreach ($name in $paths.Keys) {
        [xml] $file = if (Test-Path -LiteralPath $paths[$name]) { Get-Content -LiteralPath $paths[$name] -Raw } else { '<Project />' }
        $groups = @($file.Project.PropertyGroup)
        $compared = @{}

        foreach ($group in $groups | Where-Object { $_.Condition -clike "'`$(PackageId)' == *" }) {
            $compared[[regex]::Match($group.Condition, "== '([^']+)'").Groups[1].Value] = $group.PackageValidationBaselineVersion
        }

        $last = if ($groups.Count -gt 0) { $groups[-1] } else { $null }
        $read[$name] = [pscustomobject]@{
            Compared = $compared
            Declares = $null -ne $last -and $last.Condition -ceq "'`$(PackageValidationBaselineVersion)' == ''" -and $last.PackageHasNoBaseline -ceq 'true'
        }
    }

    $wrong = @(
        foreach ($name in $paths.Keys) {
            if ("$($outcome[$name])" -cne "-p:FormaPackageBaselines=$($paths[$name])") { "the $name file was given as '$($outcome[$name])'" }
            if (-not $read[$name].Declares) { "the $name file doesn't declare that the packages it compares with nothing have no baseline" }
        }

        foreach ($name in 'Release', 'Latest', 'Released') {
            if ($read[$name].Compared['formaui-net.Candidate'] -cne '1.0.0-rc.1') { "the $name file compared the package at a release candidate with '$($read[$name].Compared['formaui-net.Candidate'])'" }
            if ($read[$name].Compared['formaui-net.Stable'] -cne '1.0.0') { "the $name file compared the package at a stable release with '$($read[$name].Compared['formaui-net.Stable'])'" }
            foreach ($id in 'formaui-net.Preview', 'formaui-net.New') {
                if ($read[$name].Compared.ContainsKey($id)) { "the $name file compared $id with $($read[$name].Compared[$id])" }
            }
        }

        foreach ($id in 'formaui-net.Carried', 'forma-script') {
            if ($read.Release.Compared.ContainsKey($id)) { "the Release file compared $id with $($read.Release.Compared[$id])" }
        }

        foreach ($name in 'Latest', 'Released') {
            if ($read[$name].Compared['formaui-net.Carried'] -cne '1.0.0-rc.1') { "the $name file compared the carried-forward package with '$($read[$name].Compared['formaui-net.Carried'])'" }
        }

        foreach ($name in 'ReleaseWithoutManifest', 'NoRelease') {
            if ($read[$name].Compared.Count -ne 0) { "the $name file compared $($read[$name].Compared.Keys -join ', ')" }
        }

        # A tagged product version is refused for its own release, which may still be publishing.
        foreach ($name in $refusedPaths.Keys) {
            $refusal = if ($name -ceq 'ReleasedCandidateWithoutManifest') { 'is tagged, but its GitHub release holds no release manifest: the release is still publishing' } else { 'is a release candidate or a stable release, whose GitHub release holds no release manifest' }
            if ("$($outcome[$name])" -notmatch $refusal) { "the $name file was refused with '$($outcome[$name])'" }
            if (Test-Path -LiteralPath $refusedPaths[$name]) { "the $name file was written" }
        }
    )
    $packageBaselines = [pscustomobject]@{ Name = $baselineName; Passed = $wrong.Count -eq 0; Problems = $wrong; Output = '' }
}
catch {
    $packageBaselines = [pscustomobject]@{ Name = $baselineName; Passed = $false; Problems = @("the check could not be made: $($_.Exception.Message)"); Output = '' }
}
finally {
    Remove-Item -LiteralPath $baselineFolder -Recurse -Force -ErrorAction SilentlyContinue
}

# The package set's consumer is written into an empty folder alone, and from a release manifest that can be read, so a
# folder an earlier run left, or a manifest that isn't one, fails before anything restores.
$setFolder = Join-Path $temporaryFolder "forma-package-set-$([guid]::NewGuid().ToString('N'))"
$setName = "the package set's consumer refuses a folder that isn't empty and a release manifest that can't be read, before it restores"

try {
    $leftOver = Join-Path $setFolder 'left-over'
    $null = New-Item -ItemType Directory -Force -Path $leftOver
    [System.IO.File]::WriteAllText((Join-Path $leftOver 'PackageSet.csproj'), '<Project />')
    $broken = Join-Path $setFolder 'broken.json'
    [System.IO.File]::WriteAllText($broken, 'not json')
    $refusals = foreach ($attempt in @(@{ Manifest = $broken; Path = $leftOver; Expect = "isn't empty" }, @{ Manifest = $broken; Path = (Join-Path $setFolder 'fresh'); Expect = "can't be read" })) {
        try {
            $null = Test-PackageSet -RepositoryRoot $repositoryRoot -Manifest $attempt.Manifest -Packages $setFolder -Path $attempt.Path
            "the consumer in $($attempt.Path) was written, where it should have been refused with '$($attempt.Expect)'"
        }
        catch {
            if ($_.Exception.Message -notmatch [regex]::Escape($attempt.Expect)) { "the refusal said '$($_.Exception.Message)', where it should say '$($attempt.Expect)'" }
        }
    }
    $wrong = @($refusals) + @(if (Test-Path -LiteralPath (Join-Path $setFolder 'fresh' 'PackageSet.csproj')) { 'a consumer was written from a manifest that could not be read' })
    $packageSet = [pscustomobject]@{ Name = $setName; Passed = $wrong.Count -eq 0; Problems = $wrong; Output = '' }
}
catch {
    $packageSet = [pscustomobject]@{ Name = $setName; Passed = $false; Problems = @("the check could not be made: $($_.Exception.Message)"); Output = '' }
}
finally {
    Remove-Item -LiteralPath $setFolder -Recurse -Force -ErrorAction SilentlyContinue
}

# The tooling is imported out of the Dev-Workflows release the repository follows as its one module, whose commands a
# caller runs, whatever else the release's manifest loads beside it.
$toolingName = "the tooling's import answers the Dev-Workflows module alone, whose commands a caller runs"

try {
    $imported = @(Import-DevWorkflowsModule -RepositoryRoot $repositoryRoot)
    $wrong = @(
        if ($imported.Count -ne 1) { "the import answered $($imported.Count) modules, $($imported.Name -join ', '), where it should answer one" }
        elseif ($imported[0].Name -ne 'Dev-Workflows') { "the import answered $($imported[0].Name), where it should answer Dev-Workflows" }
        elseif (-not $imported[0].ExportedCommands['Invoke-HeavyRun']) { 'the module it answered exports no Invoke-HeavyRun' }
    )
    $toolingImport = [pscustomobject]@{ Name = $toolingName; Passed = $wrong.Count -eq 0; Problems = $wrong; Output = '' }
}
catch {
    $toolingImport = [pscustomobject]@{ Name = $toolingName; Passed = $false; Problems = @("the check could not be made: $($_.Exception.Message)"); Output = '' }
}

# The emulator's lifetime is held against stand-ins for the SDK's adb and emulator, which record what they are asked: an
# emulator a run boots is stopped through adb once the run ends, passed or failed, and one the run found running is left
# running; the run's own output passes through.
$emulatorFolder = Join-Path $temporaryFolder "forma-emulator-$([guid]::NewGuid().ToString('N'))"
$emulatorName = 'an emulator a run boots is stopped once the run passes or fails, and one it found running is left running'

try {
    $null = New-Item -ItemType Directory -Path $emulatorFolder
    $calls = Join-Path $emulatorFolder 'calls.log'
    $booted = Join-Path $emulatorFolder 'booted'

    if ($IsWindows) {
        $adb = Join-Path $emulatorFolder 'adb.cmd'
        $emulator = Join-Path $emulatorFolder 'emulator.cmd'
        [System.IO.File]::WriteAllLines($adb, @(
                '@echo off'
                '>> "%~dp0calls.log" echo adb %*'
                'if "%3 %4 %5"=="shell getprop sys.boot_completed" ('
                '    if exist "%~dp0booted" echo 1'
                '    exit /b 0'
                ')'
                'if "%3 %4"=="emu kill" del "%~dp0booted" 2>nul'
                'exit /b 0'
            ))
        [System.IO.File]::WriteAllLines($emulator, @(
                '@echo off'
                '>> "%~dp0calls.log" echo emulator %*'
                'type nul > "%~dp0booted"'
            ))
    }
    else {
        $adb = Join-Path $emulatorFolder 'adb'
        $emulator = Join-Path $emulatorFolder 'emulator'
        [System.IO.File]::WriteAllLines($adb, @(
                '#!/bin/sh'
                'here=$(dirname "$0")'
                'echo "adb $*" >> "$here/calls.log"'
                'if [ "$3 $4 $5" = "shell getprop sys.boot_completed" ]; then'
                '    [ -f "$here/booted" ] && echo 1'
                '    exit 0'
                'fi'
                'if [ "$3 $4" = "emu kill" ]; then rm -f "$here/booted"; fi'
                'exit 0'
            ))
        [System.IO.File]::WriteAllLines($emulator, @(
                '#!/bin/sh'
                'here=$(dirname "$0")'
                'echo "emulator $*" >> "$here/calls.log"'
                'touch "$here/booted"'
            ))
        & chmod +x $adb $emulator
    }

    $environment = [pscustomobject]@{ Sdk = $emulatorFolder; Adb = $adb; Emulator = $emulator; AvdHome = $emulatorFolder; Root = $emulatorFolder; Name = 'forma'; Port = 5599; Serial = 'emulator-5599' }
    $module = Get-Module Forma.Build
    $onEmulator = { param($Environment, $Run) Invoke-OnAndroidEmulator -Environment $Environment -Run $Run }
    $readCalls = { if (Test-Path -LiteralPath $calls) { [System.IO.File]::ReadAllText($calls) } else { '' } }
    $wrong = [System.Collections.Generic.List[string]]::new()

    # A run that boots the emulator and passes.
    Remove-Item -LiteralPath $calls, $booted -ErrorAction Ignore
    $output = & $module $onEmulator $environment { 'the run ran' } 6>$null

    if ($output -ne 'the run ran') { $wrong.Add("a passing run's output read '$output'") }
    if ((& $readCalls) -notmatch 'emulator -avd forma -port 5599') { $wrong.Add('a run found no emulator running and booted none') }
    if ((& $readCalls) -notmatch 'adb -s emulator-5599 emu kill') { $wrong.Add('an emulator a passing run booted was left running') }

    # A run that boots the emulator and fails.
    Remove-Item -LiteralPath $calls, $booted -ErrorAction Ignore
    $failure = $null

    try {
        & $module $onEmulator $environment { throw 'the run failed' } 6>$null
    }
    catch {
        $failure = $_.Exception.Message
    }

    if ($failure -ne 'the run failed') { $wrong.Add("a failing run's failure read '$failure'") }
    if ((& $readCalls) -notmatch 'adb -s emulator-5599 emu kill') { $wrong.Add('an emulator a failing run booted was left running') }

    # A run that finds the emulator running.
    Remove-Item -LiteralPath $calls -ErrorAction Ignore
    [System.IO.File]::WriteAllText($booted, '')
    $null = & $module $onEmulator $environment { 'the run ran' } 6>$null

    if ((& $readCalls) -match 'emulator -avd') { $wrong.Add('a run booted an emulator over one running') }
    if ((& $readCalls) -match 'emu kill') { $wrong.Add('an emulator a run found running was stopped') }

    $emulatorLifetime = [pscustomobject]@{ Name = $emulatorName; Passed = $wrong.Count -eq 0; Problems = @($wrong); Output = '' }
}
catch {
    $emulatorLifetime = [pscustomobject]@{ Name = $emulatorName; Passed = $false; Problems = @("the check could not be made: $($_.Exception.Message)"); Output = '' }
}
finally {
    Remove-Item -LiteralPath $emulatorFolder -Recurse -Force -ErrorAction SilentlyContinue
}

# The checks run for real, beside the described cases above.
$realRuns = @($guard, $cleaning, $record, $solutionBuild, $progress, $feed, $stepOutput, $shipped, $shuffle, $packageFiles, $examplePackages, $examplePaths, $checkRates, $checkReports, $checkOutcome, $exampleOpeners, $checkShares, $loopBuild, $loopTime, $checkMap, $affected, $reachedSelection, $affectedTests, $readerPaths, $affectedRun, $changeReach, $sharedBuild, $sameName, $implementer, $hostImplementer, $scriptModule, $scriptNamer, $privateType, $namingText, $container, $ownBase, $partialParts, $checksOnly, $orphanModule, $unbalanced, $markupNested, $stableReasons, $tree, $relayCheck, $linuxStep, $linuxCleanup, $linuxRemoval, $linuxRunWords, $packageBaselines, $packageSet, $toolingImport, $sync, $emulatorLifetime)

foreach ($check in $realRuns) {
    $mark = if ($check.Passed) { 'ok  ' } else { 'FAIL' }
    Write-Host ("  {0} {1}" -f $mark, $check.Name)

    foreach ($problem in $check.Problems) {
        Write-Host ("        {0}" -f $problem)
    }
}

$all = @($results) + $realRuns
$failed = @($all | Where-Object { -not $_.Passed })

if ($ReportPath) {
    Write-CheckReport -Path $ReportPath -Tool 'build.tests.ps1' -Outcome @($all | ForEach-Object {
            [pscustomobject]@{ Name = $_.Name; Status = if ($_.Passed) { 'passed' } else { 'failed' }; Message = $_.Problems -join "`n" }
        })
}

Write-Host ''

if ($failed.Count -gt 0) {
    Write-Host ("{0} of {1} checks failed." -f $failed.Count, $all.Count)
    exit 1
}

Write-Host ("All {0} checks passed." -f $all.Count)
exit 0
