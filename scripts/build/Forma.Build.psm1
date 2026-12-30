#!/usr/bin/env pwsh
#Requires -Version 7

<#
.SYNOPSIS
What the Forma build does.

.DESCRIPTION
Every action the build is made of, used by build.ps1 and by the wrapper scripts beside it, so the gate and
a single action cannot disagree about what a build is.

What the build needs to know about the repository is discovered once by Initialize-BuildContext and passed
to every function as a -Context object, so no function depends on a hidden module-scope variable or works
a path out for itself.

Every action supports -WhatIf and names what it would do, which is what lets build.tests.ps1 assert what
each one does without doing it. The strings it matches on are the step headings and the ShouldProcess
descriptions, so changing one of those means changing that file too.

A step is given its command as a closure, which carries the values around it but not this module’s own
functions. Whatever a step needs from the module is therefore worked out before the step runs and passed
in as a value; a step’s body calls only cmdlets and the tools on the path.
#>

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

# A step reads its own exit code, so a failing command must not also throw before it can be recorded,
# and a run repeated to catch a flake must reach the run after the one that failed. This is set here
# rather than where the build is entered because a module looks a preference up in its own scope: the
# commands run here, so the setting has to be here.
$PSNativeCommandUseErrorActionPreference = $false

# The folder the progress feeds of the repository the last context was made for are kept in, and the feed this run
# writes to, started by the run's first event; neither stands before a context is made.
$script:ProgressFolder = $null
$script:ProgressPath = $null

# ── Build context ─────────────────────────────────────────────────────────────

<#
.SYNOPSIS
Finds everything the build needs to know about the repository and returns it as one object.

.DESCRIPTION
Every build action takes this object rather than working paths out for itself, so a path is derived once
and a folder that moves is corrected in one place. It is discovered rather than declared: the solution is
whatever .slnx sits at the root, so renaming it breaks nothing here.

.PARAMETER RepositoryRoot
The repository's root. Defaults to the folder above this module.

.PARAMETER RecordProgress
Records the run's steps, its test projects as they finish and each browser check in a progress feed under the
repository's artifacts, which scripts/Watch-Build.ps1 shows as the run goes.

.OUTPUTS
An object carrying the repository's root, its solution, where its scripts and their tests live, and where a run's
temporary folders go.
#>
function Initialize-BuildContext {
    [CmdletBinding()]
    [OutputType([psobject])]
    param(
        [string] $RepositoryRoot,
        [switch] $RecordProgress
    )

    if (-not $RepositoryRoot) {
        $RepositoryRoot = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
    }

    $solution = Get-ChildItem -LiteralPath $RepositoryRoot -Filter '*.slnx' -File | Select-Object -First 1
    if (-not $solution) {
        throw "No .slnx solution found at $RepositoryRoot."
    }

    # The one version every package ships at, as the root properties file declares it, a prefix and a suffix.
    $properties = Join-Path $RepositoryRoot 'Directory.Build.props'
    $version = $null

    if (Test-Path -LiteralPath $properties) {
        [xml] $declaredProperties = Get-Content -LiteralPath $properties -Raw
        $prefix = $declaredProperties.SelectSingleNode('//PropertyGroup/VersionPrefix')
        $suffix = $declaredProperties.SelectSingleNode('//PropertyGroup/VersionSuffix')
        $version = if ($prefix -and $suffix -and $suffix.InnerText) { "$($prefix.InnerText)-$($suffix.InnerText)" } elseif ($prefix) { $prefix.InnerText }
    }

    $context = [pscustomobject]@{
        RepositoryRoot = $RepositoryRoot
        Solution       = $solution.FullName
        Scripts        = Join-Path $RepositoryRoot 'scripts'
        TaskPrograms   = Join-Path $RepositoryRoot 'scripts'
        ScriptTests    = Join-Path $RepositoryRoot 'tests' 'scripts'
        BrowserHost    = Join-Path $RepositoryRoot 'tests' 'e2e' 'Clients' 'Forma.Blazor.Browser.Host' 'Forma.Blazor.Browser.Host.csproj'
        BrowserFull    = Join-Path $RepositoryRoot 'tests' 'e2e' 'Clients' 'Forma.Blazor.Browser.Full' 'Forma.Blazor.Browser.Full.csproj'
        BrowserComponents = Join-Path $RepositoryRoot 'tests' 'e2e' 'Components' 'Forma.Blazor.Browser.Components' 'Forma.Blazor.Browser.Components.csproj'
        BrowserWebView = Join-Path $RepositoryRoot 'tests' 'e2e' 'Components' 'Forma.Blazor.Browser.WebView' 'Forma.Blazor.Browser.WebView.csproj'
        BrowserAndroid = Join-Path $RepositoryRoot 'tests' 'e2e' 'Components' 'Forma.Blazor.Browser.Android' 'Forma.Blazor.Browser.Android.csproj'
        AndroidDeclaration = Join-Path $RepositoryRoot '.config' 'android.json'
        AndroidEnvironment = Join-Path $RepositoryRoot '.sandbox' 'android'
        BrowserChecks  = Join-Path $RepositoryRoot 'tests' 'e2e' 'Forma.Blazor.Browser.Tests' 'Forma.Blazor.Browser.Tests.csproj'
        AndroidChecks  = Join-Path $RepositoryRoot 'tests' 'smoke' 'Forma.Examples.Maui.Smoke.Tests' 'Forma.Examples.Maui.Smoke.Tests.csproj'
        ExampleChecks  = Join-Path $RepositoryRoot 'tests' 'smoke' 'Forma.Examples.Smoke.Tests' 'Forma.Examples.Smoke.Tests.csproj'
        FormatChecks   = Join-Path $RepositoryRoot 'tests' 'integration' 'Framework' 'Forma.LocaleFileFormats.Integration.Tests' 'Forma.LocaleFileFormats.Integration.Tests.csproj'
        BrowserExamples = Join-Path $RepositoryRoot 'examples'
        ThemesMaui     = Join-Path $RepositoryRoot 'src' 'Framework' 'Forma.Framework.Themes.Blazor.WebView.Maui' 'Forma.Framework.Themes.Blazor.WebView.Maui.csproj'
        BrowserOutput  = Join-Path $RepositoryRoot 'artifacts' 'browser'
        LoopOutput     = Join-Path $RepositoryRoot 'artifacts' 'loop'
        GateResults    = Join-Path $RepositoryRoot 'artifacts' 'gate'
        FastSelection  = Join-Path $RepositoryRoot 'artifacts' 'fast' 'Forma.Fast.slnf'
        TestSelection  = Join-Path $RepositoryRoot 'artifacts' 'test' 'Forma.Test.slnf'
        SolutionBuild  = Join-Path $RepositoryRoot 'artifacts' 'build' 'solution-build.json'
        Timings        = Join-Path $RepositoryRoot 'artifacts' 'build' 'timings.json'
        TemporaryFolder = Join-Path $RepositoryRoot '.sandbox' 'tmp'
        Progress       = Join-Path $RepositoryRoot 'artifacts' 'progress'
        Version        = $version
    }

    # A run that records its progress reports to a feed of its own in the progress folder of the repository the context
    # was made for.
    if ($RecordProgress) {
        $script:ProgressFolder = $context.Progress
        $script:ProgressPath = $null
    }

    $context
}

# ── Progress ──────────────────────────────────────────────────────────────────

<#
.SYNOPSIS
Records an event in the run's progress feed, as a line of JSON a watcher reads as the run goes.

.DESCRIPTION
The feed is a convenience kept as build output, read by Watch-Build.ps1, so an event that can't be written is left
unwritten rather than failing the build. The run's first event starts its feed, and an event finding its feed removed,
as a clean removes the artifacts, starts it again; none is written unless the context was made to record progress.

.PARAMETER ProgressEvent
The event: its type and what it says.
#>
function Write-BuildProgress {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)] [hashtable] $ProgressEvent
    )

    if (-not $script:ProgressFolder) {
        return
    }

    try {
        if (-not $script:ProgressPath -or -not [System.IO.File]::Exists($script:ProgressPath)) {
            Start-BuildProgress
        }

        $ProgressEvent['time'] = [datetime]::UtcNow.ToString('o')
        [System.IO.File]::AppendAllText($script:ProgressPath, ($ProgressEvent | ConvertTo-Json -Compress -Depth 4) + "`n")
    }
    catch {
        Write-Verbose ("The progress feed could not be written: {0}" -f $_.Exception.Message)
    }
}

<#
.SYNOPSIS
Starts the run's progress feed, a file of its own in the progress folder, with an event naming the run.

.DESCRIPTION
The run is named by the script it was entered through, with its arguments, and by the commit it runs on. The folder
keeps the feeds of the twenty runs started last, so a new feed removes the ones older than those.
#>
function Start-BuildProgress {
    [CmdletBinding()]
    param()

    $null = New-Item -ItemType Directory -Path $script:ProgressFolder -Force
    $path = Join-Path $script:ProgressFolder ("{0:yyyyMMdd-HHmmss}-{1}.ndjson" -f [datetime]::UtcNow, $PID)

    Get-ChildItem -LiteralPath $script:ProgressFolder -Filter '*.ndjson' -File |
        Sort-Object -Property Name -Descending |
        Select-Object -Skip 19 |
        Remove-Item -Force -ErrorAction SilentlyContinue

    # The script a person or the gate typed is the outermost one on the stack; a module function is never it.
    $entry = Get-PSCallStack | Where-Object { $_.ScriptName -and [System.IO.Path]::GetExtension($_.ScriptName) -eq '.ps1' } | Select-Object -Last 1
    $command = if ($entry) {
        $arguments = @(foreach ($parameter in $entry.InvocationInfo.BoundParameters.GetEnumerator()) {
                if ($parameter.Value -is [System.Management.Automation.SwitchParameter]) {
                    if ($parameter.Value.IsPresent) { "-$($parameter.Key)" }
                }
                else {
                    "-$($parameter.Key) $(@($parameter.Value) -join ',')"
                }
            })

        (@([System.IO.Path]::GetFileName($entry.ScriptName)) + $arguments) -join ' '
    }

    $root = Split-Path -Parent (Split-Path -Parent $script:ProgressFolder)
    $commit = "$(git -C $root log -1 --format='%h %s' 2>$null)".Trim()

    $script:ProgressPath = $path
    $run = @{ type = 'run'; state = 'started'; command = $command; commit = $commit; root = $root; pid = $PID; time = [datetime]::UtcNow.ToString('o') }
    [System.IO.File]::AppendAllText($path, ($run | ConvertTo-Json -Compress) + "`n")
}

<#
.SYNOPSIS
Says what a step is doing as one of its phases starts, on the console and in the progress feed.

.PARAMETER Name
What the phase does, in words.
#>
function Write-BuildPhase {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)] [string] $Name
    )

    Write-Host "   $Name"
    Write-BuildProgress -ProgressEvent @{ type = 'phase'; name = $Name }
}

<#
.SYNOPSIS
Reads what an xUnit runner reports as JSON, showing each check as it finishes and recording it in the progress feed.

.DESCRIPTION
A line that isn't one of the runner's messages, what a host the checks start writes among them, is shown as it is; a
message the runner wrapped in color codes is read as the message. A line the checks' process writes opening with
forma-timing says what it spent time on beside the checks, a browser's launch or a host's start, and how long it took,
and is recorded in the feed as a timing.
A check is shown in a line as it finishes, a failed one with its messages and stack trace, and the run with its
totals. A check is named by its class, without the namespace, its method and the runtime its Runtime trait names.

.PARAMETER Line
A line the runner wrote.

.PARAMETER Suite
The suite the checks belong to, as the feed names it.
#>
function ConvertFrom-XunitReport {
    [CmdletBinding()]
    param(
        [Parameter(ValueFromPipeline)] [AllowEmptyString()] [string] $Line,
        [Parameter(Mandatory)] [string] $Suite
    )

    begin {
        # The runner names a test case and a test once, as each starts, and by id alone after that.
        $cases = @{}
        $tests = @{}
        # The runner counts a theory as one test case before it runs, though each of its rows runs as a check of its own, so the
        # run's progress is the share of its test cases finished.
        $total = 0
        $casesFinished = 0
        $read = 'discovery-complete', 'test-case-starting', 'test-case-finished', 'test-starting', 'test-passed', 'test-failed', 'test-skipped', 'test-assembly-finished'
    }

    process {
        # A runner writing to a console that takes color wraps each line in color codes, which a CI log keeps.
        $text = $Line -replace '\x1b\[[0-9;]*m', ''

        # What the checks' process spent its time on beside the checks, a launch or a host's start, is a line of its own.
        if ($text.StartsWith('forma-timing ', [System.StringComparison]::Ordinal)) {
            $timing = $text.Substring('forma-timing '.Length) | ConvertFrom-Json -AsHashtable
            Write-Host ("   {0}, {1:N1} s" -f $timing['name'], $timing['seconds'])
            Write-BuildProgress -ProgressEvent @{ type = 'timing'; suite = $Suite; name = $timing['name']; seconds = $timing['seconds'] }
            return
        }

        $type = if ($text -match '^\{"\$type":"([a-z-]+)"') { $Matches[1] } else { $null }

        if (-not $type) {
            Write-Host $Line
            return
        }

        if ($type -notin $read) {
            return
        }

        $message = $text | ConvertFrom-Json -AsHashtable

        if ($type -eq 'test-case-starting') {
            $traits = $message['Traits']
            $cases[$message['TestCaseUniqueID']] = @{
                class   = ([string]$message['TestClassName']).Split('.')[-1]
                method  = $message['TestMethodName']
                runtime = if ($traits -and $traits.ContainsKey('Runtime')) { @($traits['Runtime'])[0] } else { $null }
            }

            return
        }

        if ($type -eq 'test-starting') {
            $case = $cases[$message['TestCaseUniqueID']]
            $tests[$message['TestUniqueID']] = if ($case) { $case } else { @{ class = $null; method = $message['TestDisplayName']; runtime = $null } }
        }

        if ($type -eq 'test-case-finished') {
            $casesFinished++
            Write-BuildProgress -ProgressEvent @{ type = 'cases'; suite = $Suite; finished = $casesFinished; total = $total }
            return
        }

        $id = $message['TestUniqueID']
        $check = if ($id) { $tests[$id] } else { $null }
        $name = if ($check) { "{0}{1}{2}" -f $(if ($check.class) { "$($check.class)." }), $check.method, $(if ($check.runtime) { " [$($check.runtime)]" }) } else { $null }
        $checkEvent = if ($check) { @{ type = 'check'; suite = $Suite; id = $id; class = $check.class; method = $check.method; runtime = $check.runtime } } else { $null }

        switch ($type) {
            'discovery-complete' {
                $total = [int]$message['TestCasesToRun']
                Write-Host ("   {0} test cases to run" -f $total)
                Write-BuildProgress -ProgressEvent @{ type = 'suite'; state = 'started'; suite = $Suite; total = $total }
            }
            'test-starting' {
                $checkEvent['state'] = 'started'
                Write-BuildProgress -ProgressEvent $checkEvent
            }
            'test-passed' {
                Write-Host ("   [{0,3:N0}%] passed   {1}  ({2:N1} s)" -f (100 * $casesFinished / [Math]::Max($total, 1)), $name, $message['ExecutionTime'])
                $checkEvent['state'] = 'passed'
                $checkEvent['seconds'] = $message['ExecutionTime']
                Write-BuildProgress -ProgressEvent $checkEvent
            }
            'test-failed' {
                $types = @($message['ExceptionTypes'])
                $texts = @($message['Messages'])
                $text = @(for ($index = 0; $index -lt $texts.Count; $index++) {
                        if ($index -lt $types.Count -and $types[$index]) { "$($types[$index]) : $($texts[$index])" } else { "$($texts[$index])" }
                    }) -join [Environment]::NewLine

                Write-Host ("   [{0,3:N0}%] FAILED   {1}  ({2:N1} s)" -f (100 * $casesFinished / [Math]::Max($total, 1)), $name, $message['ExecutionTime'])

                foreach ($detail in @(($text -split '\r?\n') + ((@($message['StackTraces']) -join [Environment]::NewLine) -split '\r?\n') | Where-Object { $_ })) {
                    Write-Host "            $detail"
                }

                $checkEvent['state'] = 'failed'
                $checkEvent['seconds'] = $message['ExecutionTime']
                $checkEvent['message'] = $text
                Write-BuildProgress -ProgressEvent $checkEvent
            }
            'test-skipped' {
                Write-Host ("   [{0,3:N0}%] skipped  {1}: {2}" -f (100 * $casesFinished / [Math]::Max($total, 1)), $name, $message['Reason'])
                $checkEvent['state'] = 'skipped'
                $checkEvent['message'] = $message['Reason']
                Write-BuildProgress -ProgressEvent $checkEvent
            }
            'test-assembly-finished' {
                Write-Host ("   {0} checks: {1} failed, {2} skipped, in {3:N0} s" -f $message['TestsTotal'], $message['TestsFailed'], $message['TestsSkipped'], $message['ExecutionTime'])
                Write-BuildProgress -ProgressEvent @{ type = 'suite'; state = 'finished'; suite = $Suite; total = $message['TestsTotal']; failed = $message['TestsFailed']; skipped = $message['TestsSkipped']; seconds = $message['ExecutionTime'] }
            }
        }
    }
}

# ── Timings ───────────────────────────────────────────────────────────────────

<#
.SYNOPSIS
Reads how long a step took the last time it passed.

.DESCRIPTION
A step is known by its name, what it acted on and what it did, so the whole suite and one project, or one
run and twenty, are timed apart. The timings are a convenience kept as build output, so a file that is
missing or cannot be read is a step with no timing rather than a failure.

.PARAMETER Path
The file the timings are kept in.

.PARAMETER Name
The step's name.

.PARAMETER Target
What the step acts on.

.PARAMETER Description
What the step does.

.OUTPUTS
The time the step took, or nothing where it has no timing.
#>
function Get-StepTiming {
    [CmdletBinding()]
    [OutputType([timespan])]
    param(
        [Parameter(Mandatory)] [string] $Path,
        [Parameter(Mandatory)] [string] $Name,
        [Parameter(Mandatory)] [string] $Target,
        [Parameter(Mandatory)] [string] $Description
    )

    if (-not (Test-Path -LiteralPath $Path -PathType Leaf)) {
        return
    }

    try {
        $timings = Get-Content -LiteralPath $Path -Raw | ConvertFrom-Json -AsHashtable
    }
    catch {
        return
    }

    $key = "$Name|$Target|$Description"

    if ($timings -is [hashtable] -and $timings.ContainsKey($key)) {
        [timespan]::FromSeconds([double]$timings[$key])
    }
}

<#
.SYNOPSIS
Records how long a step took, for the next run to show beside its heading.

.PARAMETER Path
The file the timings are kept in.

.PARAMETER Name
The step's name.

.PARAMETER Target
What the step acts on.

.PARAMETER Description
What the step does.

.PARAMETER Elapsed
The time the step took.
#>
function Set-StepTiming {
    [CmdletBinding(SupportsShouldProcess)]
    param(
        [Parameter(Mandatory)] [string] $Path,
        [Parameter(Mandatory)] [string] $Name,
        [Parameter(Mandatory)] [string] $Target,
        [Parameter(Mandatory)] [string] $Description,
        [Parameter(Mandatory)] [timespan] $ElapsedTime
    )

    $timings = $null

    if (Test-Path -LiteralPath $Path -PathType Leaf) {
        try {
            $timings = Get-Content -LiteralPath $Path -Raw | ConvertFrom-Json -AsHashtable
        }
        catch {
            $timings = $null
        }
    }

    if ($timings -isnot [hashtable]) {
        $timings = @{}
    }

    $timings["$Name|$Target|$Description"] = [math]::Round($ElapsedTime.TotalSeconds, 1)

    if ($PSCmdlet.ShouldProcess($Path, 'record the step''s time')) {
        New-Item -ItemType Directory -Path (Split-Path -Parent $Path) -Force | Out-Null
        $timings | ConvertTo-Json | Set-Content -LiteralPath $Path -NoNewline
    }
}

# ── Steps and reporting ───────────────────────────────────────────────────────

<#
.SYNOPSIS
Runs one step of the build and records how it went.

.DESCRIPTION
A step records its outcome rather than throwing, so one failure does not hide the ones behind it and the
run can still report on every step it attempted. Under -WhatIf the command is described rather than run,
and the step is recorded as having passed, since nothing was asked of it.

.PARAMETER Name
The step's name, as the summary prints it.

.PARAMETER Target
What the command acts on, for the description -WhatIf prints.

.PARAMETER Description
What the command does, for the description -WhatIf prints.

.PARAMETER Command
The command to run.

.PARAMETER Timings
The file the steps' timings are kept in. The heading gives the time the step took the last time it passed,
and a step that passes records its own.

.OUTPUTS
An object carrying Name, Passed and Elapsed.
#>
function Invoke-BuildStep {
    [CmdletBinding(SupportsShouldProcess)]
    [OutputType([psobject])]
    param(
        [Parameter(Mandatory)] [string] $Name,
        [Parameter(Mandatory)] [string] $Target,
        [Parameter(Mandatory)] [string] $Description,
        [Parameter(Mandatory)] [scriptblock] $Command,
        [string] $Timings
    )

    $lastTiming = if ($Timings) { Get-StepTiming -Path $Timings -Name $Name -Target $Target -Description $Description }
    $heading = if ($lastTiming) { "-- $Name, {0:N0} s last time " -f $lastTiming.TotalSeconds } else { "-- $Name " }

    Write-Host ''
    Write-Host $heading.PadRight(78, '-')

    $startedAt = [datetime]::UtcNow
    $hasFailed = $false
    $hasRun = $false

    if ($PSCmdlet.ShouldProcess($Target, $Description)) {
        $hasRun = $true
        Write-BuildProgress -ProgressEvent @{ type = 'step'; state = 'started'; name = $Name; expected = $(if ($lastTiming) { [math]::Round($lastTiming.TotalSeconds) } else { $null }) }

        try {
            # Only a native command writes an exit code, so clearing it first keeps a step that runs none
            # from being judged by the one before it.
            $global:LASTEXITCODE = 0

            # The command's own output is written to the host as lines, off this function's pipeline, which
            # would otherwise be read as its return value, and on the information stream a log teeing the run
            # records, which Out-Host writes past.
            & $Command | Out-String -Stream | ForEach-Object { Write-Host $_ }

            $hasFailed = $LASTEXITCODE -ne 0
        }
        catch {
            # A command that cannot start throws instead of returning a code, and naming the step that
            # died is worth more than the exception that ends the run.
            Write-Host $_.Exception.Message
            $hasFailed = $true
        }
    }

    $elapsedTime = [datetime]::UtcNow - $startedAt

    if ($hasRun) {
        Write-BuildProgress -ProgressEvent @{ type = 'step'; state = $(if ($hasFailed) { 'failed' } else { 'passed' }); name = $Name; seconds = [math]::Round($elapsedTime.TotalSeconds, 1) }
    }

    # A failed step usually stops early, so only a passing one says how long the step takes.
    if ($hasRun -and -not $hasFailed -and $Timings) {
        try {
            Set-StepTiming -Path $Timings -Name $Name -Target $Target -Description $Description -ElapsedTime $elapsedTime -WhatIf:$false
        }
        catch {
            Write-Host ("   the step's time could not be recorded: {0}" -f $_.Exception.Message)
        }
    }

    [pscustomobject]@{
        Name    = $Name
        Passed  = -not $hasFailed
        Elapsed = $elapsedTime
    }
}

<#
.SYNOPSIS
Prints what every step did and says whether the run as a whole passed.

.DESCRIPTION
The summary is the part a person reads, so it names every step and its time rather than reporting only
the failure. A run with no steps at all is a failure: it was asked for work and did none, which is the
one outcome a summary must not dress up as success. A platform check the machine couldn't run is named
with the reason, apart from the steps that ran, so a run that passed here never reads as one that ran
everything.

.PARAMETER Result
The step results to report, in the order they ran.

.OUTPUTS
The exit code the run should end with.
#>
function Write-BuildSummary {
    [CmdletBinding()]
    [OutputType([int])]
    param(
        [Parameter(Mandatory)] [AllowEmptyCollection()] [psobject[]] $Result
    )

    Write-Host ''
    Write-Host ''.PadRight(78, '-')

    $completedSteps = @($Result | Where-Object { -not $_.PSObject.Properties['NotRun'] })
    $notRunChecks = @($Result | Where-Object { $_.PSObject.Properties['NotRun'] })

    foreach ($step in $completedSteps) {
        $outcome = if ($step.Passed) { 'passed' } else { 'FAILED' }
        Write-Host ("{0,-10} {1,-7} {2,7:N1}s" -f $step.Name, $outcome, $step.Elapsed.TotalSeconds)
    }

    foreach ($check in $notRunChecks) {
        Write-Host ("{0,-10} not run  {1}" -f $check.Name, $check.NotRun)
    }

    Write-Host ''

    if ($script:ProgressPath) {
        Write-BuildProgress -ProgressEvent @{ type = 'run'; state = $(if ($completedSteps.Count -gt 0 -and -not ($completedSteps | Where-Object { -not $_.Passed })) { 'passed' } else { 'failed' }) }
    }

    if ($completedSteps.Count -eq 0) {
        Write-Host 'Nothing ran, which is not the same as nothing being wrong.'
        return 1
    }

    $failedSteps = @($completedSteps | Where-Object { -not $_.Passed })
    $unrunNote = if ($notRunChecks.Count -eq 0) { '' } elseif ($notRunChecks.Count -eq 1) { '; 1 platform check could not run here' } else { "; $($notRunChecks.Count) platform checks could not run here" }

    if ($failedSteps.Count -gt 0) {
        Write-Host ("The build failed: {0} of {1} steps did not pass{2}." -f $failedSteps.Count, $completedSteps.Count, $unrunNote)
        return 1
    }

    $plural = if ($completedSteps.Count -eq 1) { 'step' } else { 'steps' }
    Write-Host ("The build passed: {0} {1}{2}." -f $completedSteps.Count, $plural, $unrunNote)

    return 0
}

# ── Discovery ─────────────────────────────────────────────────────────────────

<#
.SYNOPSIS
Finds the test project a name refers to.

.DESCRIPTION
Takes what a person would type rather than what the file system holds, so a project is named once and not
spelled out twice with a path around it. A name that matches nothing, or more than one thing, fails here
with what it did match, rather than being handed to the runner to refuse less helpfully.

.PARAMETER Context
The build context.

.PARAMETER Name
The project's name, or enough of it to be unambiguous.

.OUTPUTS
The full path of the matching project file.
#>
function Resolve-TestProject {
    [CmdletBinding()]
    [OutputType([string])]
    param(
        [Parameter(Mandatory)] [psobject] $Context,
        [Parameter(Mandatory)] [string] $Name
    )

    # A test project is one dotnet test runs, which its reference to the test SDK marks, as the test step counts them.
    $projects = @('tests', 'eng' |
            ForEach-Object { Get-ChildItem -LiteralPath (Join-Path $Context.RepositoryRoot $_) -Filter '*.csproj' -File -Recurse -Depth 3 } |
            Where-Object { Select-String -LiteralPath $_.FullName -Pattern 'Microsoft.NET.Test.Sdk' -SimpleMatch -Quiet })

    $exactMatches = @($projects | Where-Object { $_.BaseName -eq $Name })
    if ($exactMatches.Count -eq 1) {
        return $exactMatches[0].FullName
    }

    $partialMatches = @($projects | Where-Object { $_.BaseName -like "*$Name*" })

    if ($partialMatches.Count -eq 1) {
        return $partialMatches[0].FullName
    }

    if ($partialMatches.Count -eq 0) {
        throw "No test project matches '$Name'. The projects are: $((($projects | Sort-Object BaseName).BaseName) -join ', ')"
    }

    throw "'$Name' matches $($partialMatches.Count) test projects: $((($partialMatches | Sort-Object BaseName).BaseName) -join ', ')"
}

<#
.SYNOPSIS
Counts the test projects a test run reaches.

.DESCRIPTION
A project file is one project. In a solution, a test project is one that references the test SDK, which the
support projects beside the tests do not.

.PARAMETER Target
The solution or the project file the run is given.

.OUTPUTS
The number of test projects.
#>
function Get-TestProjectCount {
    [CmdletBinding()]
    [OutputType([int])]
    param(
        [Parameter(Mandatory)] [string] $Target
    )

    if ([System.IO.Path]::GetExtension($Target) -ne '.slnx') {
        return 1
    }

    $folder = Split-Path -Parent $Target
    $separator = [System.IO.Path]::DirectorySeparatorChar
    $paths = @(([xml](Get-Content -LiteralPath $Target -Raw)).SelectNodes('//Project') | ForEach-Object { $_.GetAttribute('Path') })

    @($paths |
        ForEach-Object { Join-Path $folder ($_ -replace '[\\/]', $separator) } |
        Where-Object { (Test-Path -LiteralPath $_ -PathType Leaf) -and (Select-String -LiteralPath $_ -Pattern 'Microsoft.NET.Test.Sdk' -SimpleMatch -Quiet) }).Count
}

<#
.SYNOPSIS
Finds the suites the fast gate runs.

.DESCRIPTION
Every unit and bUnit suite: the test projects under the unit and bUnit folders, and the analyzers' beside the
analyzers. A test project is one dotnet test runs, which its reference to the test SDK marks.

.PARAMETER Context
The build context.

.OUTPUTS
One project file per suite.
#>
function Get-FastTestProject {
    [CmdletBinding()]
    [OutputType([System.IO.FileInfo])]
    param(
        [Parameter(Mandatory)] [psobject] $Context
    )

    @((Join-Path $Context.RepositoryRoot 'tests' 'unit'), (Join-Path $Context.RepositoryRoot 'tests' 'bunit'), (Join-Path $Context.RepositoryRoot 'eng')) |
        Where-Object { Test-Path -LiteralPath $_ } |
        ForEach-Object { Get-ChildItem -LiteralPath $_ -Filter '*.csproj' -File -Recurse -Depth 3 } |
        Where-Object { Select-String -LiteralPath $_.FullName -Pattern 'Microsoft.NET.Test.Sdk' -SimpleMatch -Quiet } |
        Sort-Object FullName
}

<#
.SYNOPSIS
Finds the task programs written in C#.

.DESCRIPTION
An entry point is the one marked by a shebang; a file included into another is compiled with whatever
includes it, so it is not built or cleaned on its own. The build and the clean both ask here rather than
each deciding for itself what counts as a program.

.PARAMETER Context
The build context.

.OUTPUTS
One file per entry point.
#>
function Get-TaskProgram {
    [CmdletBinding()]
    [OutputType([System.IO.FileInfo])]
    param(
        [Parameter(Mandatory)] [psobject] $Context
    )

    @(Get-ChildItem -LiteralPath $Context.TaskPrograms -Filter '*.cs' -File -Recurse |
        Where-Object { (Get-Content -LiteralPath $_.FullName -TotalCount 1) -like '#!*' })
}

<#
.SYNOPSIS
Finds the folders the SDK leaves behind for programs run from a single file.

.DESCRIPTION
A program run from a .cs file is built into a folder of its own under the SDK’s own place in the system
temp directory, named for the file and for a hash of its contents, so every edit and every rename leaves
the folder before it behind and nothing ever removes them. They belong to whatever was run on this
machine, not to this repository.

A folder is returned only when everything in it is something the SDK itself put there: the bin and obj
folders, and the three files a build writes beside them. That is a check on what a folder holds rather
than on what it is called, so a folder holding anything else at all is left alone instead of being
guessed at, and nothing outside the SDK’s own root is looked at to begin with. No source is ever in
reach: a program is built from the .cs file where it lives, and what is written here is only its output.

.OUTPUTS
One folder per set of artifacts that is safe to delete.
#>
function Get-RunFileArtifact {
    [CmdletBinding()]
    [OutputType([System.IO.DirectoryInfo])]
    param()

    $root = Join-Path ([System.IO.Path]::GetTempPath()) 'dotnet' 'runfile'

    if (-not (Test-Path -LiteralPath $root -PathType Container)) {
        return @()
    }

    $folders = 'bin', 'obj'
    $files = 'build-start.cache', 'build-success.cache', 'csc.rsp'

    @(Get-ChildItem -LiteralPath $root -Directory -ErrorAction SilentlyContinue |
        Where-Object {
            $heldItems = @(Get-ChildItem -LiteralPath $_.FullName -Force -ErrorAction SilentlyContinue)
            $unknownItems = @($heldItems | Where-Object { $_.Name -notin $(if ($_.PSIsContainer) { $folders } else { $files }) })
            $unknownItems.Count -eq 0
        })
}

# ── Actions ───────────────────────────────────────────────────────────────────

# The configuration the solution's build, its test runs and the record of its build name, whatever the environment sets.
$script:SolutionConfiguration = 'Debug'

<#
.SYNOPSIS
Reads the record of the solution's last build that passed, as Build-Solution writes it.

.PARAMETER Context
The build context.

.OUTPUTS
The record, by its keys head, files, sdk and builtAt, and building where a build started since and didn't pass, or nothing where there is none or it can't be read.
#>
function Read-SolutionBuildRecord {
    [CmdletBinding()]
    [OutputType([hashtable])]
    param([Parameter(Mandatory)] [psobject] $Context)

    if (-not (Test-Path -LiteralPath $Context.SolutionBuild -PathType Leaf)) {
        return
    }

    try {
        Get-Content -LiteralPath $Context.SolutionBuild -Raw | ConvertFrom-Json -AsHashtable
    }
    catch {
        return
    }
}

<#
.SYNOPSIS
Tells whether the build on disk is the solution's build of what the working tree holds now.

.DESCRIPTION
It is where the solution's last build that passed recorded what it was built from, as Build-Solution records it, and
it was built from the files the working tree holds now, as Get-ChangedPath compares them, with the SDK that resolves
from the repository now; and where every project of the solution has an assembly in its obj folder for the Debug
configuration, the one the build and the test runs name, none of them written since that build ended, so no build has
written over it since.

.PARAMETER Context
The build context.

.PARAMETER Current
What the working tree holds now, as Get-WorkingTreeState reads it.

.PARAMETER Sdk
The version of the SDK that resolves from the repository now.

.OUTPUTS
Whether the build on disk is the solution's build of what the working tree holds now.
#>
function Test-SolutionBuildRecord {
    [CmdletBinding()]
    [OutputType([bool])]
    param(
        [Parameter(Mandatory)] [psobject] $Context,
        [Parameter(Mandatory)] [psobject] $Current,
        [Parameter(Mandatory)] [string] $Sdk
    )

    $record = Read-SolutionBuildRecord -Context $Context

    if (-not $record -or $record['building'] -or $record['sdk'] -ne $Sdk -or -not $record['head'] -or $null -eq $record['builtAt']) {
        return $false
    }

    $changed = Get-ChangedPath -Context $Context -Previous ([pscustomobject]@{ Head = $record['head']; Files = $record['files'] ?? @{} }) -Current $Current

    if ($null -eq $changed -or @($changed).Count -gt 0) {
        return $false
    }

    foreach ($project in @(Get-SolutionAssembly -Context $Context -Configuration $script:SolutionConfiguration)) {
        if ($project.Assemblies.Count -eq 0 -or @($project.Assemblies | Where-Object { $_.LastWriteTimeUtc.Ticks -gt $record['builtAt'] }).Count -gt 0) {
            return $false
        }
    }

    $true
}

<#
.SYNOPSIS
Lists each project of the solution with the assemblies its obj folder holds for a configuration.

.DESCRIPTION
A project's assemblies are the .dll files in each target framework's folder under its obj folder for the configuration,
where a build writes the project's intermediate assembly.

.PARAMETER Context
The build context.

.PARAMETER Configuration
The configuration whose assemblies are listed.

.OUTPUTS
Each project, by its folder and its assemblies.
#>
function Get-SolutionAssembly {
    [CmdletBinding()]
    [OutputType([psobject])]
    param(
        [Parameter(Mandatory)] [psobject] $Context,
        [Parameter(Mandatory)] [string] $Configuration
    )

    $solutionFolder = Split-Path -Parent $Context.Solution
    $separator = [System.IO.Path]::DirectorySeparatorChar

    foreach ($project in ([xml](Get-Content -LiteralPath $Context.Solution -Raw)).SelectNodes('//Project')) {
        $folder = Split-Path -Parent (Join-Path $solutionFolder ($project.GetAttribute('Path') -replace '[\\/]', $separator))
        $assemblies = @(Get-ChildItem -LiteralPath (Join-Path $folder 'obj' $Configuration) -Directory -ErrorAction SilentlyContinue | ForEach-Object { Get-ChildItem -LiteralPath $_.FullName -Filter '*.dll' -File })
        [pscustomobject]@{ Folder = $folder; Assemblies = $assemblies }
    }
}

<#
.SYNOPSIS
Tells when the build on disk of a configuration was made: the later of when a recorded build ended and the newest
assembly the solution's projects hold for that configuration.

.DESCRIPTION
A build that writes no record, as one that fails, a test run's or an editor's, writes assemblies after the recorded build
ended, and a file dated between the two is older than what it was built into. Where the recorded build's time isn't
known, the build on disk's isn't either.

.PARAMETER Context
The build context.

.PARAMETER Configuration
The configuration whose build is on disk.

.PARAMETER BuiltAt
When the recorded build ended, in UTC ticks.

.OUTPUTS
When the build on disk was made, in UTC ticks.
#>
function Get-BuildOnDiskTime {
    [CmdletBinding()]
    [OutputType([long])]
    param(
        [Parameter(Mandatory)] [psobject] $Context,
        [Parameter(Mandatory)] [string] $Configuration,
        [AllowNull()] [Nullable[long]] $BuiltAt
    )

    if ($null -eq $BuiltAt) {
        return
    }

    $time = [long] $BuiltAt

    foreach ($project in @(Get-SolutionAssembly -Context $Context -Configuration $Configuration)) {
        foreach ($assembly in $project.Assemblies) {
            $time = [Math]::Max($time, $assembly.LastWriteTimeUtc.Ticks)
        }
    }

    $time
}

<#
.SYNOPSIS
Builds the solution, where the build on disk isn't already its build of what the working tree holds.

.DESCRIPTION
Warnings are errors across the solution, so a diagnostic firing and the build breaking are one event.

A build that passes records what it was built from: the working tree, as Get-WorkingTreeState reads it as the build
starts, the SDK that resolved and when the build ended. A build where that record holds, as Test-SolutionBuildRecord
decides, builds nothing and passes, since the build on disk is the one it would make. A build marks the record as it
starts, so one that fails leaves a record that doesn't hold, still naming the last build that passed and when it ended.
A clean removes the record with the artifacts.

A build compiles an input only where it's newer than the outputs it was built into, so each file changed since the
recorded build that passed and dated before the build on disk, as a copy keeping its source's time leaves it, is given
the current time first, as Update-ChangedFileTime gives it. The build on disk is the later of that build and the newest
assembly a build wrote since, as one that failed or a test run's, as Get-BuildOnDiskTime tells it.

The build is the Debug configuration's, whatever the environment sets, since that's the one its record vouches for.

.PARAMETER Context
The build context.

.OUTPUTS
The step's result.
#>
function Build-Solution {
    [CmdletBinding(SupportsShouldProcess)]
    [OutputType([psobject])]
    param(
        [Parameter(Mandatory)] [psobject] $Context
    )

    $solution = $Context.Solution
    $recordPath = $Context.SolutionBuild
    $configuration = $script:SolutionConfiguration
    $getWorkingTreeState = ${function:Get-WorkingTreeState}
    $testSolutionBuildRecord = ${function:Test-SolutionBuildRecord}
    $readSolutionBuildRecord = ${function:Read-SolutionBuildRecord}
    $getChangedPath = ${function:Get-ChangedPath}
    $updateChangedFileTime = ${function:Update-ChangedFileTime}
    $getBuildOnDiskTime = ${function:Get-BuildOnDiskTime}

    Invoke-BuildStep -Name 'build' -Target $solution -Description 'dotnet build, unless the build on disk is the solution''s build of what the working tree holds, which passed' -Timings $Context.Timings -WhatIf:$WhatIfPreference -Command {
        $current = & $getWorkingTreeState -Context $Context
        $sdk = "$(dotnet --version)".Trim()

        if (& $testSolutionBuildRecord -Context $Context -Current $current -Sdk $sdk) {
            Write-Host '   the build on disk is the solution''s build of what the working tree holds, which passed, so nothing builds'
            return
        }

        $record = & $readSolutionBuildRecord -Context $Context

        if ($record -and $record['head'] -and $null -ne $record['builtAt']) {
            $changed = & $getChangedPath -Context $Context -Previous ([pscustomobject]@{ Head = $record['head']; Files = $record['files'] ?? @{} }) -Current $current
            $dated = @(if (@($changed).Count -gt 0) { & $updateChangedFileTime -Context $Context -ChangedPath $changed -BuiltAt (& $getBuildOnDiskTime -Context $Context -Configuration $configuration -BuiltAt $record['builtAt']) })

            if ($dated.Count -gt 0) {
                Write-Host "   the current time is given to what changed since the recorded build and is dated before the build on disk: $($dated -join ', ')"
                $current = & $getWorkingTreeState -Context $Context
            }
        }

        # The record keeps the last passing build's state and time through a build that fails, for the next one to date
        # against, and is marked so it doesn't hold until a build passes.
        if ($record) {
            $record['building'] = $true
            $record | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath $recordPath
        }

        dotnet build $solution -c $configuration --nologo -v:q

        if ($LASTEXITCODE -eq 0) {
            $null = New-Item -ItemType Directory -Path (Split-Path -Parent $recordPath) -Force
            [ordered]@{ head = $current.Head; files = $current.Files; sdk = $sdk; builtAt = [DateTime]::UtcNow.Ticks } | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath $recordPath
        }
    }.GetNewClosure()
}

<#
.SYNOPSIS
Runs the tests, all of them or a narrower selection.

.DESCRIPTION
The console logger prints each failed test's message and stack inline. Without it a run reports counts
alone, and finding out why something failed takes a second, narrower run.

Repeating a run is for hunting a test that fails sometimes: every iteration runs whatever the ones before
it did, so an intermittent failure surfaces as a rate rather than as a single result that happened to go
either way.

A run that would build first runs on the build already on disk instead where that build is the solution's build of
what the working tree holds, which passed, as Test-SolutionBuildRecord decides, since a build would make the same. A run
is the Debug configuration's, the build's, whatever the environment sets.

.PARAMETER Context
The build context.

.PARAMETER Project
The test projects to run instead of the whole solution, each named rather than spelled out as a path; several run
through a solution filter written over the solution.

.PARAMETER Fast
Runs the fast gate's selection, the unit and bUnit suites, through a solution filter written over the solution.

.PARAMETER Filter
An expression narrowing which tests run, as dotnet test takes it. A filter that runs no test fails the step.

.PARAMETER NoBuild
Runs against the output already on disk rather than building first. For a run that follows a build.

.PARAMETER Times
Repeats the run, continuing past a failure so that a flake shows as a rate.

.PARAMETER LoadWith
Test projects run over and over from the output on disk while the runs last, so a test that fails only on a
busy machine fails here. A project that isn't built is refused before any
run.

.PARAMETER ReportPath
The CTRF report each test's outcome in every run is written to, as Write-CheckReport writes one.

.OUTPUTS
The step's result.
#>
function Test-Solution {
    [CmdletBinding(SupportsShouldProcess)]
    [OutputType([psobject])]
    param(
        [Parameter(Mandatory)] [psobject] $Context,
        [string[]] $Project,
        [switch] $Fast,
        [string] $Filter,
        [switch] $NoBuild,
        [ValidateRange(1, 10000)] [int] $Times = 1,
        [string[]] $LoadWith,
        [string] $ReportPath
    )

    # A build writes the output the loading projects are running from, so the build has to come first.
    if ($LoadWith -and -not $NoBuild) {
        throw '-LoadWith runs its projects from the output already on disk, which a build would be writing to, so it takes -NoBuild after a build.'
    }

    if ($Project -and $Fast) {
        throw '-Project names the test projects and -Fast the fast selection, so a run takes one or the other.'
    }

    # A list a command line hands over as one argument names its projects between commas.
    $projects = @(@(foreach ($name in @($Project | Where-Object { $_ } | ForEach-Object { $_.Split(',', [System.StringSplitOptions]::RemoveEmptyEntries -bor [System.StringSplitOptions]::TrimEntries) })) { Resolve-TestProject -Context $Context -Name $name }) | Sort-Object -Unique)
    $target = if ($projects.Count -eq 1) { $projects[0] } elseif ($projects.Count -gt 1) { $Context.TestSelection } elseif ($Fast) { $Context.FastSelection } else { $Context.Solution }
    $load = @(foreach ($name in $LoadWith) { Resolve-TestProject -Context $Context -Name $name })
    $writeTestProgress = ${function:Write-TestProgress}
    $countExecutedTests = ${function:Get-TestExecutionCount}
    $confirmTestLoad = ${function:Confirm-TestLoad}
    $startTestLoad = ${function:Start-TestLoad}
    $stopTestLoad = ${function:Stop-TestLoad}
    $readTrxOutcome = ${function:Read-TrxOutcome}
    $getWorkingTreeState = ${function:Get-WorkingTreeState}
    $testSolutionBuildRecord = ${function:Test-SolutionBuildRecord}
    $writeCheckReport = ${function:Write-CheckReport}
    $temporaryFolder = $Context.TemporaryFolder
    $isSelection = $Fast -or $projects.Count -gt 1
    $selectedProjects = @(if ($Fast) { Get-FastTestProject -Context $Context | ForEach-Object FullName } else { $projects })
    $projectCount = if ($isSelection) { $selectedProjects.Count } else { Get-TestProjectCount -Target $target }

    # A solution filter names its solution from where the filter sits, and its projects from where the solution
    # sits, each with forward slashes, which the SDK reads on every platform.
    $selection = if ($isSelection) {
        $solutionFolder = Split-Path -Parent $Context.Solution
        [ordered]@{
            solution = [ordered]@{
                path     = [System.IO.Path]::GetRelativePath((Split-Path -Parent $target), $Context.Solution) -replace '\\', '/'
                projects = @($selectedProjects | ForEach-Object { [System.IO.Path]::GetRelativePath($solutionFolder, $_) -replace '\\', '/' })
            }
        } | ConvertTo-Json -Depth 3
    }

    # The testing platform runs a solution or one project, and prints each failed test with its message and stack as it
    # fails; its live progress is left off, since the results files stand for it here.
    $targetOption = if ([System.IO.Path]::GetExtension($target) -in '.sln', '.slnx', '.slnf') { '--solution' } else { '--project' }
    $arguments = @($targetOption, $target, '-c', $script:SolutionConfiguration, '--nologo', '-v:q', '--no-progress', '--no-ansi')

    if ($NoBuild) {
        $arguments += '--no-build'
    }

    # A project the filter matches no test in ends its run with the testing platform's code for zero tests, which passes.
    if ($Filter) {
        $arguments += @('--filter', $Filter, '--ignore-exit-code', '8')
    }

    $runs = $Times
    $description = if ($runs -gt 1) { "dotnet test, $runs times" } else { 'dotnet test' }

    if ($Fast) {
        $description += ', the unit and bUnit suites'
    }
    elseif ($projects.Count -gt 1) {
        $description += ", the projects $(($projects | ForEach-Object { [System.IO.Path]::GetFileNameWithoutExtension($_) }) -join ', ')"
    }

    if ($NoBuild) {
        $description += ', on the build already on disk'
    }

    if ($Filter) {
        $description += ", filtered by $Filter"
    }

    if ($load.Count -gt 0) {
        $description += ", under load from $(($load | ForEach-Object { [System.IO.Path]::GetFileNameWithoutExtension($_) }) -join ', ')"
    }

    $lastTime = Get-StepTiming -Path $Context.Timings -Name 'test' -Target $target -Description $description
    $runEstimate = if ($lastTime) { [timespan]::FromTicks([long]($lastTime.Ticks / $runs)) } else { $null }

    Invoke-BuildStep -Name 'test' -Target $target -Description $description -Timings $Context.Timings -WhatIf:$WhatIfPreference -Command {
        & $confirmTestLoad -Project $load
        $runArguments = @($arguments)

        if (-not $NoBuild -and (& $testSolutionBuildRecord -Context $Context -Current (& $getWorkingTreeState -Context $Context) -Sdk "$(dotnet --version)".Trim())) {
            $runArguments += '--no-build'
            Write-Host '   the build on disk is the solution''s build of what the working tree holds, which passed, so the tests run on it'
        }

        if ($selection) {
            if ($projectCount -eq 0) {
                throw 'No unit or bUnit suite was found to run.'
            }

            $null = New-Item -ItemType Directory -Path (Split-Path -Parent $target) -Force
            Set-Content -LiteralPath $target -Value $selection -Encoding utf8NoBOM
        }

        $failures = [System.Collections.Generic.List[int]]::new()
        $outcomes = [System.Collections.Generic.List[psobject]]::new()
        $stopLoad = [System.Threading.CancellationTokenSource]::new()
        $loaders = @()
        $loadFailed = $false

        try {
            $loaders =@(& $startTestLoad -Project $load -TemporaryFolder $temporaryFolder -Token $stopLoad.Token)

            for ($run = 1; $run -le $runs; $run++) {
                if ($runs -gt 1) {
                    Write-Host ''
                    Write-Host ("   run {0} of {1}" -f $run, $runs)
                }

                # Each run writes each project's results to a folder of its own, which the progress is read from.
                $resultsDirectory = Join-Path $temporaryFolder "forma-test-$([guid]::NewGuid().ToString('N'))"
                $null = New-Item -ItemType Directory -Path $resultsDirectory

                try {
                    dotnet test @runArguments --results-directory $resultsDirectory --results-directory-layout per-module --report-xunit-trx 2>&1 |
                        ForEach-Object { "$_" } |
                        & $writeTestProgress -ProjectCount $projectCount -ResultsDirectory $resultsDirectory -Estimate $runEstimate

                    if ($LASTEXITCODE -ne 0) {
                        $failures.Add($run)
                    }
                    elseif ($Filter -and (& $countExecutedTests -ResultsDirectory $resultsDirectory) -eq 0) {
                        # A filter that matches nothing anywhere passes for want of a failure, and would report a clean rate.
                        throw "The filter $Filter runs no test in $([System.IO.Path]::GetFileName($target))."
                    }
                }
                finally {
                    if ($ReportPath) {
                        $outcomes.AddRange([psobject[]]@(& $readTrxOutcome -ResultsDirectory $resultsDirectory))
                    }

                    Remove-Item -LiteralPath $resultsDirectory -Recurse -Force -ErrorAction SilentlyContinue
                }
            }
        }
        finally {
            $loadFailed =-not (& $stopTestLoad -Loader $loaders -Source $stopLoad)
            $stopLoad.Dispose()

            if ($ReportPath) {
                & $writeCheckReport -Path $ReportPath -Tool 'dotnet test' -Outcome $outcomes
            }
        }

        if ($runs -gt 1) {
            Write-Host ''
            Write-Host ("{0} of {1} runs failed{2}" -f $failures.Count, $runs,
                $(if ($failures.Count -gt 0) { ": $($failures -join ', ')" } else { '' }))
        }

        # The loop swallows each run's code so that a later run still happens, so the step's own outcome
        # is set here rather than left to whichever run happened to be last.
        $global:LASTEXITCODE = if ($failures.Count -gt 0 -or $loadFailed) { 1 } else { 0 }
    }.GetNewClosure()
}

<#
.SYNOPSIS
Counts the tests a run executed, across the TRX file each of its projects wrote.

.DESCRIPTION
A file still being written, which doesn't read as a whole document yet, counts nothing.

.PARAMETER ResultsDirectory
The folder the run wrote each project's TRX file to.

.OUTPUTS
The number of tests the run executed.
#>
function Get-TestExecutionCount {
    [CmdletBinding()]
    [OutputType([int])]
    param(
        [Parameter(Mandatory)] [string] $ResultsDirectory
    )

    $count = 0

    foreach ($file in Get-ChildItem -LiteralPath $ResultsDirectory -Filter '*.trx' -File -Recurse -ErrorAction SilentlyContinue) {
        try {
            $run = [xml][System.IO.File]::ReadAllText($file.FullName)
        }
        catch {
            continue
        }

        $counters = if ($run) { $run.SelectSingleNode("//*[local-name()='Counters']") } else { $null }

        if ($counters) {
            $count += [int]$counters.GetAttribute('executed')
        }
    }

    $count
}

<#
.SYNOPSIS
Shows a test run's progress as each test project finishes, and its totals once it ends.

.DESCRIPTION
Each test project writes its results to a TRX file in the run's results folder as it finishes, and each
file becomes a line saying how many projects have finished, that project's counts and time, the time the
run has taken, and the time left against the estimate. The projects run side by side and their runners
write to one stream, so a runner's own summary can arrive split and mixed with another's; it is left out,
as are the runner's announcements of what it is about to run and of where it wrote its results, and every
other line, a failed test's message and stack or a build error, is passed through as it arrives.

A project that wrote no results, because its test host crashed or its build failed, is counted as
unfinished in the totals, so a run that reports fewer projects than it was given never reads as complete.

.PARAMETER Line
A line the runner printed.

.PARAMETER ProjectCount
The number of test projects the run reaches.

.PARAMETER ResultsDirectory
The folder the run writes each project's TRX file to.

.PARAMETER Estimate
How long the run is expected to take.
#>
function Write-TestProgress {
    [CmdletBinding()]
    param(
        [Parameter(ValueFromPipeline)] [AllowEmptyString()] [string] $Line,
        [Parameter(Mandatory)] [int] $ProjectCount,
        [Parameter(Mandatory)] [string] $ResultsDirectory,
        [AllowNull()] [Nullable[timespan]] $Estimate
    )

    begin {
        $startedAt = [datetime]::UtcNow
        $finishedCount = 0
        $passedCount = 0
        $failedCount = 0
        $skippedCount = 0
        $failedTests = [System.Collections.Generic.List[string]]::new()
        $reportedFiles = [System.Collections.Generic.HashSet[string]]::new([System.StringComparer]::OrdinalIgnoreCase)
        $width = "$ProjectCount".Length

        Write-BuildProgress -ProgressEvent @{ type = 'projects'; total = $ProjectCount; expected = $(if ($Estimate) { [math]::Round($Estimate.TotalSeconds) } else { $null }) }

        Write-Host ("   running {0} test {1}{2}" -f $ProjectCount, $(if ($ProjectCount -eq 1) { 'project' } else { 'projects' }),
            $(if ($Estimate) { ", about {0:m\:ss} last time" -f $Estimate } else { '' }))

        # Shows each project whose results file appeared since the last look, in the order the files were written.
        $showFinished = {
            $files = @(Get-ChildItem -LiteralPath $ResultsDirectory -Filter '*.trx' -File -Recurse -ErrorAction SilentlyContinue |
                    Sort-Object LastWriteTimeUtc, Name)

            foreach ($file in $files) {
                if ($reportedFiles.Contains($file.FullName)) {
                    continue
                }

                # A file still being written doesn't read as XML yet, or reads as an empty document where it was created
                # and not yet written, and is shown once it is whole, which its counters and times mark.
                try {
                    $run = [xml][System.IO.File]::ReadAllText($file.FullName)
                }
                catch {
                    continue
                }

                # Read by local name, since an element a run has nothing for, as one without tests has no results, is absent.
                $element = { param($Name) $run.SelectSingleNode("//*[local-name()='$Name']") }
                $counters = & $element 'Counters'
                $times = & $element 'Times'

                if (-not $counters -or -not $times) {
                    continue
                }

                $null = $reportedFiles.Add($file.FullName)
                $summary = & $element 'ResultSummary'
                $failedTestCount = [int]$counters.GetAttribute('failed') + [int]$counters.GetAttribute('error')
                $total = [int]$counters.GetAttribute('total')
                $finishedCount++
                $failedCount += $failedTestCount
                $passedCount += [int]$counters.GetAttribute('passed')
                $skippedCount += [int]$counters.GetAttribute('notExecuted')

                foreach ($result in $run.SelectNodes("//*[local-name()='UnitTestResult'][@outcome='Failed']")) {
                    $failedTests.Add($result.GetAttribute('testName'))
                }

                # Each project writes its results under a folder named for it, holding one for its target.
                $name = $file.Directory.Parent.Name
                # The run's start includes the test host starting; its creation is when the tests began, as the runner times them.
                $timeTaken = [datetimeoffset]$times.GetAttribute('finish') - [datetimeoffset]$times.GetAttribute('creation')
                $duration = if ($timeTaken.TotalSeconds -lt 1) { '{0} ms' -f [int]$timeTaken.TotalMilliseconds } else { '{0} s' -f [int][math]::Round($timeTaken.TotalSeconds) }

                $elapsedTime = [datetime]::UtcNow - $startedAt
                $remainingText = if (-not $Estimate) {
                    ''
                }
                elseif ($Estimate -gt $elapsedTime) {
                    ", about {0:m\:ss} left" -f ($Estimate - $elapsedTime)
                }
                else {
                    ', past last time'
                }

                $outcome = if ($failedTestCount -gt 0 -or $summary.GetAttribute('outcome') -in 'Failed', 'Error', 'Aborted', 'Timeout') { 'FAILED' } else { 'passed' }
                $counts = if ($failedTestCount -gt 0) { "{0} of {1} failed" -f $failedTestCount, $total } else { "{0} tests" -f $total }

                Write-BuildProgress -ProgressEvent @{ type = 'project'; name = $name; state = $(if ($outcome -eq 'FAILED') { 'failed' } else { 'passed' }); tests = $total; failed = $failedTestCount; seconds = [math]::Round($timeTaken.TotalSeconds, 1) }
                Write-Host ("   [{0}/{1}] {2} {3}, {4} in {5}  ({6:m\:ss} so far{7})" -f "$finishedCount".PadLeft($width), $ProjectCount, $outcome,
                    $name, $counts, $duration, $elapsedTime, $remainingText)
            }
        }
    }

    process {
        $isAnnouncement = $Line -match '^Running tests from ' -or $Line -match '^\s*In process file artifacts produced:' -or $Line -match '^\s+-\s+\S.*\.trx$' -or -not $Line.Trim()

        # A runner's summary, whole or in pieces mixed with another's, gives way to its results file.
        $isSummary = $Line -match '\.dll \([^)]*\) (passed|failed) \[' -or $Line -match '^Test run summary: ' -or $Line -match '^\s+(total|failed|succeeded|skipped|duration): '

        if (-not $isAnnouncement -and -not $isSummary) {
            Write-Host $Line
        }

        . $showFinished
    }

    end {
        . $showFinished

        $elapsedTime = [datetime]::UtcNow - $startedAt
        $unfinishedCount = $ProjectCount - $finishedCount

        Write-Host ''
        Write-Host ("   {0} passed, {1} failed, {2} skipped, across {3} of {4} projects in {5:m\:ss}" -f
            $passedCount, $failedCount, $skippedCount, $finishedCount, $ProjectCount, $elapsedTime)

        if ($unfinishedCount -gt 0) {
            Write-Host ("   {0} {1} gave no result" -f $unfinishedCount, $(if ($unfinishedCount -eq 1) { 'project' } else { 'projects' }))
        }

        if ($failedTests.Count -gt 0) {
            Write-Host '   failed:'

            foreach ($test in $failedTests) {
                Write-Host ("     {0}" -f $test)
            }
        }
    }
}

<#
.SYNOPSIS
Loads the machine with test projects run over and over until the token is canceled.

.DESCRIPTION
Each project runs on a thread of its own from the output already on disk, its output discarded.

.PARAMETER Project
The test projects that load the machine.

.PARAMETER TemporaryFolder
The folder each project's run makes a folder of its own in for the output it discards.

.PARAMETER Token
Canceled once the load is to end.

.OUTPUTS
A loader for each project, for Stop-TestLoad.
#>
function Start-TestLoad {
    [CmdletBinding()]
    [OutputType([psobject])]
    param(
        [AllowEmptyCollection()] [string[]] $Project = @(),
        [Parameter(Mandatory)] [string] $TemporaryFolder,
        [Parameter(Mandatory)] [System.Threading.CancellationToken] $Token
    )

    foreach ($path in $Project) {
        Write-Host ("   loading the machine with {0}" -f [System.IO.Path]::GetFileNameWithoutExtension($path))

        $job = Start-ThreadJob -ArgumentList $path, $TemporaryFolder, $Token, $script:SolutionConfiguration -ScriptBlock {
            param($project, $temporaryFolder, $token, $configuration)

            $folder = Join-Path $temporaryFolder "forma-load-$([guid]::NewGuid().ToString('N'))"
            $null = New-Item -ItemType Directory -Path $folder
            $output = Join-Path $folder 'output.txt'
            $errors = Join-Path $folder 'errors.txt'
            $executedTestCount = 0
            $failedTestCount = 0

            try {
                while (-not $token.IsCancellationRequested) {
                    $process = Start-Process -FilePath 'dotnet' -ArgumentList 'test', '--project', $project, '-c', $configuration, '--no-build', '--nologo', '-v:q', '--no-progress', '--no-ansi' -NoNewWindow -Wait -PassThru -RedirectStandardOutput $output -RedirectStandardError $errors
                    $executedTestCount++

                    if ($process.ExitCode -ne 0) {
                        $failedTestCount++
                    }
                }
            }
            finally {
                Remove-Item -LiteralPath $folder -Recurse -Force -ErrorAction SilentlyContinue
            }

            [pscustomobject]@{ Ran = $executedTestCount; Failed = $failedTestCount }
        }

        [pscustomobject]@{ Name = [System.IO.Path]::GetFileNameWithoutExtension($path); Job = $job }
    }
}

<#
.SYNOPSIS
Refuses a load whose test projects aren't built.

.DESCRIPTION
A load runs each project from its build on disk, so a project that isn't built would fail every run at once and
leave the machine without the load asked for, while the runs it loads would report as loaded.

.PARAMETER Project
The test projects that load the machine.
#>
function Confirm-TestLoad {
    [CmdletBinding()]
    param(
        [AllowEmptyCollection()] [string[]] $Project = @()
    )

    foreach ($path in $Project) {
        $assembly = "$(dotnet msbuild $path -getProperty:TargetPath -nologo)".Trim()

        if ($LASTEXITCODE -ne 0 -or -not (Test-Path -LiteralPath $assembly)) {
            throw "$([System.IO.Path]::GetFileNameWithoutExtension($path)) isn't built, and a load runs each project from its build on disk: build it first, as ./scripts/build/compile.ps1 does."
        }
    }
}

<#
.SYNOPSIS
Ends the load Start-TestLoad began and says what each project did.

.DESCRIPTION
Each project finishes the run it is in rather than being cut off, which would leave its test host running. A project
that could not run leaves the runs without the load they were asked to have, which the result says.

.PARAMETER Loader
The loaders Start-TestLoad returned.

.PARAMETER Source
The source of the token the load was started with.

.OUTPUTS
Whether every project loaded the machine.
#>
function Stop-TestLoad {
    [CmdletBinding()]
    [OutputType([bool])]
    param(
        [AllowEmptyCollection()] [object[]] $Loader = @(),
        [Parameter(Mandatory)] [System.Threading.CancellationTokenSource] $Source
    )

    if ($Loader.Count -eq 0) {
        return $true
    }

    Write-Host ''
    Write-Host '   waiting for the load to finish the runs it is in'
    $Source.Cancel()
    $isLoaded = $true

    foreach ($each in $Loader) {
        $loadErrors = $null
        $report = $each.Job | Wait-Job | Receive-Job -ErrorVariable loadErrors -ErrorAction SilentlyContinue
        Remove-Job -Job $each.Job -Force

        if ($loadErrors -or -not $report) {
            $isLoaded = $false
            Write-Host ("   {0} could not load the machine: {1}" -f $each.Name, (@($loadErrors) | Select-Object -First 1))
        }
        else {
            Write-Host ("   {0} ran {1} {2} beside the runs, {3} of them failing" -f $each.Name, $report.Ran,
                $(if ($report.Ran -eq 1) { 'time' } else { 'times' }), $report.Failed)
        }
    }

    $isLoaded
}

<#
.SYNOPSIS
Checks that every C# file's whitespace, line endings, final newline and charset are as .editorconfig asks.

.DESCRIPTION
The build holds the code to the rest of .editorconfig: it enforces the code style, and the formatting rule among
it, as warnings it fails on, so the code a build passes is laid out as the rules ask. What no compiler reports is
the text around it, the line endings, the final newline and the charset, which this check reads from the source
text without compiling anything. It reaches every C# file the repository tracks, the task programs and the one
the glyph pack includes from scripts/cs among them, and leaves out what git ignores, which holds no source of the
repository's; generated code is the formatter's to skip. The gate runs it after the build it relies on.

.PARAMETER Context
The build context.

.OUTPUTS
The step's result.
#>
function Test-SolutionFormat {
    [CmdletBinding(SupportsShouldProcess)]
    [OutputType([psobject])]
    param(
        [Parameter(Mandatory)] [psobject] $Context
    )

    $root = $Context.RepositoryRoot

    Invoke-BuildStep -Name 'format' -Target $root -Description 'dotnet format whitespace --folder --verify-no-changes, past what git ignores' -Timings $Context.Timings -WhatIf:$WhatIfPreference -Command {
        # The folders git ignores, but the build's own, whose generated code the formatter skips, and which are too
        # many to name on one command line.
        $ignoredPaths = @(git -C $root ls-files --others --ignored --exclude-standard --directory |
                Where-Object { $_ -notmatch '(^|/)(bin|obj)/$' } |
                ForEach-Object { $_.TrimEnd('/') })
        $exclude = @(if ($ignoredPaths.Count -gt 0) { '--exclude'; $ignoredPaths })

        Push-Location -LiteralPath $root
        try {
            dotnet format whitespace . --folder --verify-no-changes @exclude
        }
        finally {
            Pop-Location
        }
    }.GetNewClosure()
}

<#
.SYNOPSIS
Lints the locale files and the lookups that key them.

.DESCRIPTION
The linter is pinned in the tool manifest and restored before it runs, so a machine without it fetches
the pinned version rather than skipping the step, and one that cannot fetch it fails on the pin. It runs
from the repository root, where the manifest and the linting configuration both sit, at warning severity,
so a lookup worth changing fails the gate as one the runtime gets wrong does.

.PARAMETER Context
The build context.

.OUTPUTS
The step's result.
#>
function Test-SolutionLocale {
    [CmdletBinding(SupportsShouldProcess)]
    [OutputType([psobject])]
    param(
        [Parameter(Mandatory)] [psobject] $Context
    )

    $root = $Context.RepositoryRoot
    $solution = $Context.Solution

    Invoke-BuildStep -Name 'locales' -Target $solution -Description 'dotnet tool restore, dotnet locali' -Timings $Context.Timings -WhatIf:$WhatIfPreference -Command {
        Push-Location -LiteralPath $root
        try {
            dotnet tool restore --verbosity quiet

            if ($LASTEXITCODE -eq 0) {
                dotnet locali --path $solution --severity warning
            }
        }
        finally {
            Pop-Location
        }
    }.GetNewClosure()
}

<#
.SYNOPSIS
Checks that every script keeps the contract a script here is written to, then runs the build's own cases.

.DESCRIPTION
The scripts broke once and stayed broken because nothing ran them. Test-TaskScript.ps1 reads every one of them for the
shape a script here keeps and exercises the ones that can be run without a side effect, so a script added and covered
by nothing fails rather than accumulating quietly. build.tests.ps1 then runs the build's own cases, whatever the
contract found.

.PARAMETER Context
The build context.

.PARAMETER ReportPath
The file the build's cases write their report to.

.OUTPUTS
The step's result.
#>
function Test-BuildTooling {
    [CmdletBinding(SupportsShouldProcess)]
    [OutputType([psobject])]
    param(
        [Parameter(Mandatory)] [psobject] $Context,
        [string] $ReportPath
    )

    $contract = Join-Path $Context.Scripts 'Test-TaskScript.ps1'
    $cases = Join-Path $Context.Scripts 'build' 'build.tests.ps1'
    $casesArguments = @(if ($ReportPath) { '-ReportPath', $ReportPath })

    Invoke-BuildStep -Name 'tooling' -Target $contract -Description "check every script keeps its contract, then run the build's own cases" -Timings $Context.Timings -WhatIf:$WhatIfPreference -Command {
        pwsh -NoProfile -File $contract
        $exitCode = $LASTEXITCODE
        pwsh -NoProfile -File $cases @casesArguments

        if ($exitCode -ne 0) {
            $global:LASTEXITCODE = $exitCode
        }
    }.GetNewClosure()
}

<#
.SYNOPSIS
Builds the task programs written in C#, and runs those that test the others.

.DESCRIPTION
They are file-based programs outside the solution, so the solution build never reaches them. Nothing did,
and they broke unnoticed: central package management refused the versions their headers declare, and the
pinned compiler added rules they had never been held to.

An entry point is the one marked by a shebang; a file included into another is compiled with whatever
includes it. Finding no entry point at all fails the step, and so does finding no test program among them,
since a check that checked nothing and reported success would be the same silence the step exists to break,
and these programs have moved folder before.
Once every entry point has built, each test program, named for what it tests with Tests after it, runs, and
a failing test fails the step.

.PARAMETER Context
The build context.

.OUTPUTS
The step's result.
#>
function Build-TaskProgram {
    [CmdletBinding(SupportsShouldProcess)]
    [OutputType([psobject])]
    param(
        [Parameter(Mandatory)] [psobject] $Context
    )

    $folder = $Context.TaskPrograms

    # Found here rather than inside the step: a step's command is a closure, which carries values but not
    # this module's own functions, so anything it needs from the module has to be a value by the time it
    # runs. Listing a folder makes nothing happen, so doing it under -WhatIf costs nothing.
    $programs = Get-TaskProgram -Context $Context

    Invoke-BuildStep -Name 'tasks' -Target $folder -Description 'dotnet build, each entry point, then dotnet run, each test program' -Timings $Context.Timings -WhatIf:$WhatIfPreference -Command {
        if ($programs.Count -eq 0) {
            throw "No task program was found to build: nothing under $folder opens with a shebang."
        }

        $testPrograms = @($programs | Where-Object { $_.BaseName -like '*Tests' })

        if ($testPrograms.Count -eq 0) {
            throw "No task test program was found to run: no entry point under $folder is named for what it tests with Tests after it."
        }

        foreach ($program in $programs) {
            dotnet build $program.FullName --nologo -v:q

            if ($LASTEXITCODE -ne 0) {
                return
            }
        }

        foreach ($program in $testPrograms) {
            dotnet run $program.FullName

            if ($LASTEXITCODE -ne 0) {
                return
            }
        }
    }.GetNewClosure()
}

<#
.SYNOPSIS
The seed a shuffled run of the commit checked takes: its first eight hexadecimal digits, as a number.

.DESCRIPTION
The same commit runs its tests in the same order on every run, and each new commit tries another. A tree outside a
repository, such as an export, has no commit, and its shuffled run takes a seed the runner picks and reports.

.PARAMETER Context
The build context.

.OUTPUTS
The seed, or nothing where the tree has no commit.
#>
function Get-CommitSeed {
    [CmdletBinding()]
    [OutputType([long])]
    param(
        [Parameter(Mandatory)] [psobject] $Context
    )

    $commit = try {
        "$(git -C $Context.RepositoryRoot rev-parse HEAD 2>$null)".Trim()
    }
    catch {
        ''
    }

    if ($commit -notmatch '^[0-9a-f]{8}') {
        return $null
    }

    [Convert]::ToInt64($commit.Substring(0, 8), 16)
}

<#
.SYNOPSIS
Runs the browser script tests.

.DESCRIPTION
A fresh clone carries no modules, and the runner reports their absence as a failure rather than as
something it can resolve, so they are restored first where they are missing.

A shuffled run takes each file's tests in an order of its seed's, so a test that passes only after the one
written before it fails there. The runner reports the seed it ran on, which replays the order.

.PARAMETER Context
The build context.

.PARAMETER Shuffle
Runs the tests of each file in a shuffled order, on the seed -Seed names or on one the runner picks.

.PARAMETER Seed
The seed a shuffled run orders each file's tests by.

.PARAMETER ReportPath
The CTRF report each test's outcome is written to, as Write-CheckReport writes one.

.OUTPUTS
The steps' results, which include the restore where one was needed.
#>
function Test-BrowserScript {
    [CmdletBinding(SupportsShouldProcess)]
    [OutputType([psobject])]
    param(
        [Parameter(Mandatory)] [psobject] $Context,
        [switch] $Shuffle,
        [Nullable[long]] $Seed,
        [string] $ReportPath
    )

    if ($null -ne $Seed -and -not $Shuffle) {
        throw '-Seed orders a shuffled run, so it takes -Shuffle.'
    }

    $scriptTests = $Context.ScriptTests

    if (-not (Test-Path (Join-Path $scriptTests 'node_modules'))) {
        Invoke-BuildStep -Name 'restore' -Target $scriptTests -Description 'npm ci' -Timings $Context.Timings -WhatIf:$WhatIfPreference -Command {
            npm ci --prefix $scriptTests
        }.GetNewClosure()
    }

    $order = @(
        if ($Shuffle) { '--sequence.shuffle.tests' }
        if ($null -ne $Seed) { "--sequence.seed=$Seed" }
    )
    $description = if (-not $Shuffle) {
        'npm test'
    }
    elseif ($null -ne $Seed) {
        "npm test, each file's tests shuffled on seed $Seed"
    }
    else {
        "npm test, each file's tests shuffled on a seed the runner picks and reports"
    }

    $name = if ($Shuffle) { 'shuffle' } else { 'scripts' }

    # Vitest writes its JSON report beside its own output, read into the CTRF report once it ends.
    $vitestReport = if ($ReportPath) { Join-Path $Context.TemporaryFolder "forma-vitest-$([guid]::NewGuid().ToString('N')).json" }
    $reporting = @(if ($vitestReport) { '--reporter=default', '--reporter=json', "--outputFile.json=$vitestReport" })
    $readVitestOutcome = ${function:Read-VitestOutcome}
    $writeCheckReport = ${function:Write-CheckReport}

    Invoke-BuildStep -Name $name -Target $scriptTests -Description $description -Timings $Context.Timings -WhatIf:$WhatIfPreference -Command {
        if ($null -ne $Seed) {
            Write-Host "./scripts/build/test.ps1 Scripts -Shuffle -Seed $Seed runs the tests in this order again."
        }

        npm test --prefix $scriptTests -- @order @reporting
        $exitCode = $LASTEXITCODE

        if ($vitestReport -and (Test-Path -LiteralPath $vitestReport)) {
            try {
                & $writeCheckReport -Path $ReportPath -Tool 'vitest' -Outcome @(& $readVitestOutcome -Path $vitestReport -Root $scriptTests)
            }
            finally {
                Remove-Item -LiteralPath $vitestReport -Force -ErrorAction SilentlyContinue
            }
        }

        $global:LASTEXITCODE = $exitCode
    }.GetNewClosure()
}

# The header of the list of the files each package holds, which the comparison also writes above what it found.
$packageFilesHeader = @(
    "# The files each of Forma's packages holds, beyond its manifest and the parts every package carries. The gate's"
    '# browser step compares every package it packs with this list and fails on a file missing or unlisted, so a package'
    '# gains or loses a file only by a change to this list. The step writes what it found to'
    '# artifacts/browser/package-files.txt, in this form. {fingerprint} stands for the fingerprint a stylesheet bundle''s'
    '# or a script initializer''s name carries, which follows its content.'
)

<#
.SYNOPSIS
Reads the list of the files each package holds, in the form eng/package-files.txt keeps it.

.PARAMETER Text
The list's text.

.OUTPUTS
A dictionary from each package's id, in the list's order, to the files the list names for it.
#>
function Read-PackageFileList {
    [CmdletBinding()]
    [OutputType([System.Collections.Specialized.OrderedDictionary])]
    param([AllowEmptyString()] [string] $Text = '')

    $listedFiles = [ordered]@{}
    $currentId = $null

    foreach ($line in $Text -split '\r?\n') {
        if (-not $line.Trim() -or $line.StartsWith('#')) {
            continue
        }

        if ($line -match '^\s') {
            if ($currentId) {
                $listedFiles[$currentId].Add($line.Trim())
            }
        }
        else {
            $currentId = $line.Trim()
            $listedFiles[$currentId] = [System.Collections.Generic.List[string]]::new()
        }
    }

    $listedFiles
}

<#
.SYNOPSIS
Compares the files each package in a folder holds with the list the repository keeps of them.

.DESCRIPTION
Reads every package in the folder, writes the files each holds, beyond its manifest and the parts every package
carries, to the found list in the kept list's own form, and returns one line for each difference: a package the
list doesn't name or the pack didn't make, and a file a package lacks or holds unlisted. With -PackageId, it compares
the packages it names alone.

.PARAMETER PackageId
The packages to compare, by their ids; every package by default.
#>
function Test-PackageFile {
    [CmdletBinding()]
    [OutputType([string])]
    param(
        [Parameter(Mandatory)] [string] $Directory,
        [Parameter(Mandatory)] [string] $ListPath,
        [Parameter(Mandatory)] [string] $FoundPath,
        [string[]] $PackageId
    )

    $packedFiles = [ordered]@{}

    foreach ($package in Get-ChildItem -LiteralPath $Directory -Filter '*.nupkg' -File | Sort-Object Name) {
        $archive = [System.IO.Compression.ZipFile]::OpenRead($package.FullName)

        try {
            $manifest = $archive.Entries | Where-Object { $_.FullName -notmatch '/' -and $_.Name -like '*.nuspec' } | Select-Object -First 1
            $reader = [System.IO.StreamReader]::new($manifest.Open())

            try {
                $id = ([xml]$reader.ReadToEnd()).package.metadata.id
            }
            finally {
                $reader.Dispose()
            }

            $packedFiles[$id] = @($archive.Entries |
                    Where-Object { $_.FullName -notmatch '^(_rels/|package/|\[Content_Types\]\.xml$)' -and $_.FullName -ne $manifest.FullName -and $_.Name } |
                    ForEach-Object { $_.FullName -replace '\.[0-9a-z]{10}\.(bundle\.scp\.css|lib\.module\.js)$', '.{fingerprint}.$1' } |
                    Sort-Object)
        }
        finally {
            $archive.Dispose()
        }
    }

    $lines = [System.Collections.Generic.List[string]]::new([string[]] $packageFilesHeader)

    foreach ($id in $packedFiles.Keys) {
        $lines.Add('')
        $lines.Add($id)

        foreach ($file in $packedFiles[$id]) {
            $lines.Add("    $file")
        }
    }

    $null = New-Item -ItemType Directory -Path (Split-Path -Parent $FoundPath) -Force
    [System.IO.File]::WriteAllText($FoundPath, (($lines -join "`n") + "`n"))

    $listedFiles = Read-PackageFileList -Text $(if (Test-Path -LiteralPath $ListPath) { [System.IO.File]::ReadAllText($ListPath) } else { '' })
    $comparedIds = [System.Collections.Generic.HashSet[string]]::new([string[]]@($PackageId | Where-Object { $_ }), [System.StringComparer]::OrdinalIgnoreCase)
    $compared = { param($Candidate) $comparedIds.Count -eq 0 -or $comparedIds.Contains($Candidate) }

    foreach ($id in @($packedFiles.Keys | Where-Object { & $compared $_ })) {
        if (-not $listedFiles.Contains($id)) {
            "$id isn't in the list"
            continue
        }

        foreach ($file in $listedFiles[$id] | Where-Object { $packedFiles[$id] -cnotcontains $_ }) {
            "$id lacks $file"
        }

        foreach ($file in $packedFiles[$id] | Where-Object { $listedFiles[$id] -cnotcontains $_ }) {
            "$id holds $file, which the list doesn't name"
        }
    }

    foreach ($id in $listedFiles.Keys | Where-Object { -not $packedFiles.Contains($_) -and (& $compared $_) }) {
        "$id is in the list, and the pack made no such package"
    }
}

<#
.SYNOPSIS
Reads the packages folder the example hosts restore into.

.DESCRIPTION
The example hosts' build properties name a packages folder of their own, read as MSBuild evaluates them.

.PARAMETER Examples
The examples' folder.

.OUTPUTS
The packages folder.
#>
function Get-ExamplePackageFolder {
    [CmdletBinding()]
    [OutputType([string])]
    param([Parameter(Mandatory)] [string] $Examples)

    $properties = Join-Path $Examples 'Directory.Build.props'
    $folder = @(dotnet msbuild $properties -getProperty:RestorePackagesPath -nologo) | Select-Object -Last 1

    if ($LASTEXITCODE -ne 0 -or [string]::IsNullOrWhiteSpace($folder)) {
        throw "The examples' build properties, $properties, name no packages folder to restore into: $folder"
    }

    $folder.Trim()
}

<#
.SYNOPSIS
Removes a version of Forma's packages from the packages folder the example hosts restore into.

.DESCRIPTION
A package of the version found in the examples' packages folder is removed, so the examples restore the packages
just packed rather than an earlier run's of the same version.
#>
function Clear-ExamplePackage {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)] [string] $Examples,
        [Parameter(Mandatory)] [string] $Version
    )

    Get-ChildItem -LiteralPath (Get-ExamplePackageFolder -Examples $Examples) -Directory -Filter 'formaui-net.*' -ErrorAction SilentlyContinue |
        ForEach-Object { Join-Path $_.FullName $Version } |
        Where-Object { Test-Path -LiteralPath $_ } |
        ForEach-Object { Remove-Item -LiteralPath $_ -Recurse -Force }
}

<#
.SYNOPSIS
Fails where a file the example hosts restored lies at a path longer than MSBuild reads on this machine.

.DESCRIPTION
Where long paths aren't enabled, Windows takes a path of 259 characters at most and MSBuild finds no file at a longer
one, so it skips a package's build file there as missing and the example builds without what that package adds, which
an Android build shows only once its application fails to start. A checkout deep enough for that fails here, naming
the longest path, before any example runs. Elsewhere, and where long paths are enabled, every path is read.

.PARAMETER Examples
The examples' folder.
#>
function Assert-ExamplePackagePath {
    [CmdletBinding()]
    param([Parameter(Mandatory)] [string] $Examples)

    if (-not $IsWindows -or (Get-ItemPropertyValue -LiteralPath 'HKLM:\SYSTEM\CurrentControlSet\Control\FileSystem' -Name 'LongPathsEnabled' -ErrorAction Ignore) -eq 1) {
        return
    }

    $folder = [System.IO.Path]::GetFullPath((Get-ExamplePackageFolder -Examples $Examples))
    $longest = ''

    if (Test-Path -LiteralPath $folder) {
        foreach ($file in [System.IO.Directory]::EnumerateFiles($folder, '*', [System.IO.SearchOption]::AllDirectories)) {
            if ($file.Length -gt $longest.Length) {
                $longest = $file
            }
        }
    }

    if ($longest.Length -gt 259) {
        throw "$longest is $($longest.Length) characters long, past the 259 Windows takes where long paths aren't enabled, and MSBuild finds no file there, so the examples build without what a package's file there adds; the examples' packages folder, $folder, lies $($longest.Length - 259) $(if ($longest.Length - 259 -eq 1) { 'character' } else { 'characters' }) too deep, so the checkout must be that much shallower, or long paths enabled."
    }
}

<#
.SYNOPSIS
Writes checks' outcomes as a CTRF report, the form the browser checks write theirs in.

.DESCRIPTION
The nightly report reads each job's CTRF reports through Get-CheckRate and names every check that failed, so a step
that writes its outcomes here is read check by check rather than as a job that failed outside its checks.

.PARAMETER Path
The report's file, its folder made where it doesn't exist.

.PARAMETER Tool
What ran the checks.

.PARAMETER Outcome
Each check's outcome: its Name, its Status, passed, failed or skipped, and its Message where it failed.
#>
function Write-CheckReport {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)] [string] $Path,
        [Parameter(Mandatory)] [string] $Tool,
        [AllowEmptyCollection()] [psobject[]] $Outcome = @()
    )

    $tests = @(foreach ($check in $Outcome) {
            $test = [ordered]@{ name = [string]$check.Name; status = [string]$check.Status; duration = 0 }

            if ($check.Status -eq 'failed') {
                $test.message = if ($check.Message) { [string]$check.Message } else { 'no message' }
            }

            $test
        })
    $count = { param($Status) @($tests | Where-Object { $_.status -eq $Status }).Count }
    $report = [ordered]@{
        results = [ordered]@{
            tool    = [ordered]@{ name = $Tool }
            summary = [ordered]@{ tests = $tests.Count; passed = & $count 'passed'; failed = & $count 'failed'; pending = 0; skipped = & $count 'skipped'; other = 0; start = 0; stop = 0 }
            tests   = $tests
        }
    }

    $null = New-Item -ItemType Directory -Path (Split-Path -Parent $Path) -Force
    Set-Content -LiteralPath $Path -Value ($report | ConvertTo-Json -Depth 8) -Encoding utf8NoBOM
}

# Each test's outcome in the TRX files the testing platform wrote under the folder: its name, passed, failed or skipped,
# and its failure's message; a test the platform didn't run is skipped, and one that errored, timed out or was aborted
# failed. A file that doesn't parse, as one a crashed test host left half written, is a failed check named by its file.
function Read-TrxOutcome {
    [CmdletBinding()]
    [OutputType([psobject])]
    param([Parameter(Mandatory)] [string] $ResultsDirectory)

    foreach ($file in Get-ChildItem -LiteralPath $ResultsDirectory -Filter '*.trx' -File -Recurse -ErrorAction SilentlyContinue) {
        try {
            $run = [xml][System.IO.File]::ReadAllText($file.FullName)
        }
        catch {
            [pscustomobject]@{ Name = $file.Name; Status = 'failed'; Message = "The results file doesn't parse: $($_.Exception.Message)" }
            continue
        }

        foreach ($result in $run.SelectNodes("//*[local-name()='UnitTestResult']")) {
            $outcome = $result.GetAttribute('outcome')
            $status = switch ($outcome) { 'Passed' { 'passed' } { $_ -in 'NotExecuted', 'Inconclusive' } { 'skipped' } default { 'failed' } }
            $message = $result.SelectSingleNode(".//*[local-name()='ErrorInfo']/*[local-name()='Message']")
            [pscustomobject]@{ Name = $result.GetAttribute('testName'); Status = $status; Message = if ($message) { $message.InnerText } else { $outcome } }
        }
    }
}

# Each test's outcome in the JSON report Vitest wrote: its file and full name, passed, failed or skipped, and its first
# failure; a file that failed where none of its tests did, as one that doesn't load or whose hook throws, is a failed
# check of its own.
function Read-VitestOutcome {
    [CmdletBinding()]
    [OutputType([psobject])]
    param(
        [Parameter(Mandatory)] [string] $Path,
        [Parameter(Mandatory)] [string] $Root
    )

    $report = Get-Content -LiteralPath $Path -Raw | ConvertFrom-Json -Depth 64

    foreach ($file in @($report.testResults)) {
        $fileName = [System.IO.Path]::GetRelativePath($Root, $file.name) -replace '\\', '/'
        $tests = @($file.assertionResults)

        if ($file.status -eq 'failed' -and @($tests | Where-Object { $_.status -eq 'failed' }).Count -eq 0) {
            [pscustomobject]@{ Name = $fileName; Status = 'failed'; Message = $file.message }
        }

        foreach ($test in $tests) {
            $status = switch ($test.status) { 'passed' { 'passed' } 'failed' { 'failed' } default { 'skipped' } }
            [pscustomobject]@{ Name = "$fileName > $($test.fullName)"; Status = $status; Message = @($test.failureMessages) | Select-Object -First 1 }
        }
    }
}

<#
.SYNOPSIS
Reads the checks' results files and gives each check's executions and failures across them.

.DESCRIPTION
Each file is the CTRF report a run of checks wrote. A check is named by its full name, a theory's row among it, so each
row is a check of its own. A run that skipped a check didn't execute it, so it counts in neither number, and a check an
Android device adb couldn't reach interrupted didn't run either, so it counts as interrupted rather than failed. A check
that failed keeps the first line of its first failure's message.

.PARAMETER Path
The results files.

.OUTPUTS
Each check's name, the runtime it names where it names one, how many runs executed it, how many of them it failed in,
how many its device interrupted, and its first failure's message.
#>
function Get-CheckRate {
    [CmdletBinding()]
    [OutputType([psobject])]
    param([AllowEmptyCollection()] [string[]] $Path = @())

    $checks = [ordered]@{}

    foreach ($file in $Path) {
        $report = Get-Content -LiteralPath $file -Raw | ConvertFrom-Json -Depth 64

        foreach ($test in @($report.results.tests)) {
            $name = [string]$test.name

            if (-not $checks.Contains($name)) {
                $labels = $test.PSObject.Properties['labels']
                $runtime = if ($labels -and $labels.Value -and $labels.Value.PSObject.Properties['Runtime']) { [string]$labels.Value.Runtime } else { $null }
                $checks[$name] = [pscustomobject]@{ Name = $name; Runtime = $runtime; Executed = 0; Failed = 0; Interrupted = 0; Error = $null }
            }

            $check = $checks[$name]

            if ($test.status -eq 'passed') {
                $check.Executed++
            }
            elseif ($test.status -eq 'failed') {
                $message = $test.PSObject.Properties['message']
                $text = if ($message -and $message.Value) { "$($message.Value)" } else { '' }

                if ($text.Contains('AndroidDeviceUnreachableException', [System.StringComparison]::Ordinal)) {
                    $check.Interrupted++
                    continue
                }

                $check.Executed++
                $check.Failed++

                if (-not $check.Error) {
                    $check.Error = if ($text) { (@($text -split '\r?\n' | Where-Object { $_.Trim() }) | Select-Object -First 1).Trim() } else { 'no message' }
                }
            }
        }
    }

    $checks.Values
}

<#
.SYNOPSIS
Reads the results every run of the browser check wrote, together.

.DESCRIPTION
A check that failed in some runs and passed in others reads as the share of the runs that ran it, and a check this
machine skips counts in none. The runs are read in the order they ran, so a check that failed in several keeps the
error of the first. Each results file a run was expected to write and didn't is named. A step in
which no check ran, none was interrupted and no result is missing is refused, since every check it holds is then
one this machine skips.

.PARAMETER Path
The folder holding each run's results, in a folder of its own named run-1, run-2 and on.

.PARAMETER RunCount
The number of runs made.

.PARAMETER ExpectedResult
The names of the results files each run writes.

.PARAMETER Filter
The filter the checks ran under, which the refusal names.

.OUTPUTS
The results missing, the checks that failed, most failures first, the checks an unreachable Android device
interrupted, and the number of executions that ran.
#>
function Get-BrowserCheckOutcome {
    [CmdletBinding()]
    [OutputType([psobject])]
    param(
        [Parameter(Mandatory)] [string] $Path,
        [Parameter(Mandatory)] [ValidateRange(1, 10000)] [int] $RunCount,
        [Parameter(Mandatory)] [string[]] $ExpectedResult,
        [string] $Filter
    )

    $missingResults = @(for ($run = 1; $run -le $RunCount; $run++) {
            foreach ($name in $ExpectedResult) {
                if (-not (Test-Path -LiteralPath (Join-Path $Path "run-$run" $name))) { "run $run wrote no $name" }
            }
        })
    # The runs are read in the order they ran, since a check failing in several keeps the first one's error.
    $resultPaths = @(for ($run = 1; $run -le $RunCount; $run++) {
            $runFolder = Join-Path $Path "run-$run"

            if (Test-Path -LiteralPath $runFolder) {
                Get-ChildItem -LiteralPath $runFolder -Recurse -Filter '*.json' | Sort-Object -Property FullName | ForEach-Object { $_.FullName }
            }
        })
    $rates = @(Get-CheckRate -Path $resultPaths)
    $failingChecks =@($rates | Where-Object { $_.Failed -gt 0 } | Sort-Object -Property @{ Expression = 'Failed'; Descending = $true }, 'Name')
    $interruptedChecks = @($rates | Where-Object { $_.Interrupted -gt 0 } | Sort-Object -Property 'Name')
    $executionCount = 0

    foreach ($rate in $rates) {
        $executionCount += $rate.Executed
    }

    if ($executionCount -eq 0 -and $missingResults.Count -eq 0 -and $interruptedChecks.Count -eq 0) {
        throw "No check ran: every check $(if ($Filter) { "the filter $Filter selects" } else { 'the step holds' }) is one this machine skips."
    }

    [pscustomobject]@{
        MissingResults    = $missingResults
        FailingChecks     = $failingChecks
        InterruptedChecks = $interruptedChecks
        ExecutionCount    = $executionCount
    }
}

<#
.SYNOPSIS
Lists how a step's checks went across its runs, once every run has finished.

.DESCRIPTION
Each result a run didn't write is named, then each check that failed, with how many of the runs that ran it failed it
and its first error, then each check an unreachable Android device interrupted; where none failed or was interrupted,
the step says every check passed, in how many executions across how many runs.

.PARAMETER Outcome
The checks' outcome, as Get-BrowserCheckOutcome reads it.

.PARAMETER RunCount
The number of runs made.
#>
function Write-CheckOutcome {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)] [psobject] $Outcome,
        [Parameter(Mandatory)] [int] $RunCount
    )

    Write-Host ''

    foreach ($problem in $Outcome.MissingResults) {
        Write-Host ("   {0}" -f $problem)
    }

    if ($Outcome.FailingChecks.Count -gt 0) {
        Write-Host '   failed, in how many of the runs that ran it:'

        foreach ($check in $Outcome.FailingChecks) {
            Write-Host ("   {0,3} of {1,-3} {2}" -f $check.Failed, $check.Executed, $check.Name)
            Write-Host ("            {0}" -f $check.Error)
        }
    }

    if ($Outcome.InterruptedChecks.Count -gt 0) {
        Write-Host '   not run, the Android device unreachable, in how many runs:'

        foreach ($check in $Outcome.InterruptedChecks) {
            Write-Host ("   {0,3}        {1}" -f $check.Interrupted, $check.Name)
        }
    }

    if ($Outcome.FailingChecks.Count -eq 0 -and $Outcome.InterruptedChecks.Count -eq 0 -and $Outcome.ExecutionCount -gt 0) {
        Write-Host ("   every check passed in every run that ran it, {0} {1} across {2} {3}" -f $Outcome.ExecutionCount,
            $(if ($Outcome.ExecutionCount -eq 1) { 'execution' } else { 'executions' }), $RunCount, $(if ($RunCount -eq 1) { 'run' } else { 'runs' }))
    }
}

<#
.SYNOPSIS
Finds the classes of the browser checks that open an example host, which reads the examples' publish.

.DESCRIPTION
The checks find the examples' publish where FORMA_BROWSER_EXAMPLES names it, so what reads it is read off the checks'
sources rather than listed. In each source that names the variable, the members that read it are the one naming it and
each naming such a member in turn, its doc comments left aside. A class opens an example where its source names a
public one of those members after a dot, as a check names its browser host's, or names a class that does, so a check
reaching the examples through a helper of its own opens them too.

.PARAMETER Checks
The browser checks' project.

.OUTPUTS
The names of the classes that open an example, each as its source declares it.
#>
function Get-ExampleCheckClass {
    [CmdletBinding()]
    [OutputType([string])]
    param(
        [Parameter(Mandatory)] [string] $Checks
    )

    $sources = @(Get-ChildItem -LiteralPath (Split-Path -Parent $Checks) -Filter '*.cs' -File -Recurse |
            Where-Object { $_.FullName -notmatch '[\\/](bin|obj)[\\/]' } |
            ForEach-Object { [pscustomobject]@{ Path = $_.FullName; Text = [regex]::Replace([System.IO.File]::ReadAllText($_.FullName), '(?m)^\s*//.*$', '') } })
    $readerSources = @($sources | Where-Object { $_.Text.Contains('FORMA_BROWSER_EXAMPLES') })
    $readers = @()

    foreach ($source in $readerSources) {
        # A member runs from its declaration, one indent in, to the next member's.
        $declarations = [regex]::Matches($source.Text, '(?m)^    (?<access>public|private|internal|protected)\b[^\r\n]*?\b(?<name>\w+)\s*(?:<[^>\r\n]*>)?\s*(?:\(|\{|=|$)')
        $members = @(for ($index = 0; $index -lt $declarations.Count; $index++) {
                $start = $declarations[$index].Index
                $end = if ($index + 1 -lt $declarations.Count) { $declarations[$index + 1].Index } else { $source.Text.Length }
                [pscustomobject]@{ Name = $declarations[$index].Groups['name'].Value; IsPublic = $declarations[$index].Groups['access'].Value -eq 'public'; Text = $source.Text.Substring($start, $end - $start) }
            })
        $reading = @($members | Where-Object { $_.Text.Contains('FORMA_BROWSER_EXAMPLES') } | ForEach-Object Name)

        do {
            $found = $reading.Count
            $named = "\b($($reading -join '|'))\b"
            $reading = @($members | Where-Object { $_.Name -in $reading -or $_.Text -match $named } | ForEach-Object Name | Select-Object -Unique)
        } while ($reading.Count -gt $found)

        $readers += @($members | Where-Object { $_.IsPublic -and $_.Name -in $reading } | ForEach-Object Name)
    }

    if ($readers.Count -eq 0) {
        return
    }

    $others = @($sources | Where-Object { $_.Path -notin $readerSources.Path })
    $named = "\.($($readers -join '|'))\b"
    $classes = @()

    do {
        $found = $classes.Count
        $classes = @($others | Where-Object { $_.Text -match $named } |
                ForEach-Object { [regex]::Matches($_.Text, '\b(?:class|record|struct)\s+(?<name>\w+)') | ForEach-Object { $_.Groups['name'].Value } } |
                Select-Object -Unique)
        $named = "\.($($readers -join '|'))\b|\b($($classes -join '|'))\b"
    } while ($classes.Count -gt $found)

    $classes
}

<#
.SYNOPSIS
Tells whether a check among those selected opens an example host, which reads the examples' publish.

.DESCRIPTION
A check opens an example where its class is one Get-ExampleCheckClass finds.

.PARAMETER Checks
The browser checks' project.

.PARAMETER SelectedChecks
The checks selected, each named as the checks' listing names it: its namespace, its class, a nested class after a
plus, and its method.

.OUTPUTS
Whether a check among them belongs to a class that opens an example.
#>
function Test-ExampleCheck {
    [CmdletBinding()]
    [OutputType([bool])]
    param(
        [Parameter(Mandatory)] [string] $Checks,
        [AllowEmptyCollection()] [string[]] $SelectedChecks = @()
    )

    $classes = @(Get-ExampleCheckClass -Checks $Checks)

    return $classes.Count -gt 0 -and [bool]($SelectedChecks -match "[.+]($($classes -join '|'))[.+]")
}

<#
.SYNOPSIS
Splits the browser checks a listing names into shares, by class.

.DESCRIPTION
Each class's checks stay in one share, so a share starts the hosts and pages a class reads once. The classes holding the
most checks go first, each to the share holding the fewest checks so far, the first such where several do, and classes
holding as many are taken in their names' order, so one listing splits the same way on every machine. The checks of
the classes that open an example, which run beside the examples, and Android's, which run on its emulator, go to no
share, and an early run counts only where the run asks for the early runs, since it skips otherwise.

.PARAMETER Check
The checks, as the runner lists them, a theory's rows with their arguments.

.PARAMETER ExampleClass
The classes that open an example, as Get-ExampleCheckClass names them.

.PARAMETER Count
The number of shares.

.PARAMETER Early
Counts the early runs.

.PARAMETER Android
Counts the Android checks alone, for the shares of a run on the Android environment's emulator.

.OUTPUTS
Each share, in order: the classes it takes, by full name, and how many checks they hold.
#>
function Get-CheckShare {
    [CmdletBinding()]
    [OutputType([psobject])]
    param(
        [AllowEmptyCollection()] [string[]] $Check = @(),
        [AllowEmptyCollection()] [string[]] $ExampleClass = @(),
        [Parameter(Mandatory)] [ValidateRange(1, 1000)] [int] $Count,
        [switch] $Early,
        [switch] $Android
    )

    $classes = @{}
    $opensExample = if ($ExampleClass.Count -gt 0) { "[.+]($(($ExampleClass | ForEach-Object { [regex]::Escape($_) }) -join '|'))$" } else { $null }

    foreach ($line in $Check) {
        $name = "$line".Trim()

        $isAndroidCheck = $name -match 'runtime: "android"'

        if (-not $name -or $name -match '^xUnit\.net ' -or $isAndroidCheck -ne $Android.IsPresent -or (-not $Early -and $name -match 'runtime: "\w+-early"')) {
            continue
        }

        $method = $name.Split('(', 2)[0]
        $class = $method.Substring(0, [Math]::Max(0, $method.LastIndexOf('.')))

        if ($class -and -not ($opensExample -and $class -match $opensExample)) {
            $classes[$class] = 1 + $(if ($classes.ContainsKey($class)) { $classes[$class] } else { 0 })
        }
    }

    # Ordered by ordinal names, so the order is the same whatever culture the machine runs in.
    $ordered = [System.Collections.Generic.List[object]]::new()

    foreach ($entry in $classes.GetEnumerator()) {
        $ordered.Add([pscustomobject]@{ Name = $entry.Key; Count = $entry.Value })
    }

    $ordered.Sort([System.Comparison[object]] { param($first, $second) if ($first.Count -ne $second.Count) { $second.Count.CompareTo($first.Count) } else { [string]::CompareOrdinal($first.Name, $second.Name) } })
    $shares = @(for ($index = 0; $index -lt $Count; $index++) { [pscustomobject]@{ Classes = [System.Collections.Generic.List[string]]::new(); Count = 0 } })

    foreach ($class in $ordered) {
        $fewest = $shares[0]

        foreach ($share in $shares) {
            if ($share.Count -lt $fewest.Count) {
                $fewest = $share
            }
        }

        $fewest.Count += $class.Count
        $fewest.Classes.Add($class.Name)
    }

    $shares
}

<#
.SYNOPSIS
Publishes the browser check's host, its full client, the components host, the WebView check host and the example hosts, lints the examples' locales, runs the examples' smoke checks and the locale file format checks, and drives them.

.DESCRIPTION
The components are checked in each runtime a Web App renders them in, a published client's download is held to
its budgets, and what the publish trims is recorded, so a reference, a compile feature or a trim warning that
breaks the browser fails here rather than in a host. Both clients are published in Release, the one configuration
the budgets were measured in, into folders emptied first, since a publish names its files by their content and
an earlier publish's files would be counted beside the new ones. The example hosts are built from the solution's
packages rather than its projects, as a host outside the repository builds: the solution is packed at the version
the root properties file declares, the examples restore into a packages folder of their own, which their build
properties name, and that version is cleared from it first, so a package an earlier run restored never stands
in for the one just packed. Each example resolves its dependencies again as it publishes, since a package packed again
at the same version can depend on a package it didn't, which a restore that finds its packages in place leaves out. Once every example has published, and so restored, an unfiltered run on Windows lints
the examples' solution under the linting configuration the examples' folder keeps, as the locale step lints the
solution. Elsewhere the Blazor Hybrid examples don't publish, so the lint is left out, and the gate names it among
the checks the machine couldn't run. The examples' smoke checks run first, each starting
an example afresh and turning a page of the library's pagination, then the locale file format checks, which build a
developer's own format of locale files and the applications its package reaches from the same packages, and the browser
check after them, each run reporting. The WebView check host and the Blazor Hybrid example hosts are published on Windows alone, the one platform WebView2 runs on, and their checks report themselves skipped
elsewhere; the MAUI example needs the maui-windows workload, which a Windows machine installs once. -Android also
builds the Android check host with the JDK of the Android environment .config/android.json declares, which
scripts/Install-Android.ps1 installs, and the maui-android workload, and checks every component in its web view on
that environment's emulator alone, booted where it isn't running, after the rest of the browser check and in a run of
their own. The browser is headless unless -Visible asks for a
browser window to watch, which also brings the WebView check host's native windows into sight.

A filtered run builds what the checks it selects read and runs only the projects they stand in: the example hosts,
packed and published as above, where it selects a smoke check, a locale file format check or a check that opens an
example, the WebView check host where it selects a check in the web view, and the check hosts into the folders the last run
left, so only what changed is published again, unless it selects a download check, which counts a client's
files. An unfiltered run, which the gate makes, builds and runs all of it, into emptied folders.

Each run writes its results to a folder of its own under the browser output's results folder, which the step
empties first. The step finishes every run it was asked for and then lists each check that failed, with how many
of the runs that ran it failed it and its first error, so a check that fails sometimes shows as a rate. It fails if
any check failed, if a run wrote no results, if the examples' lint reported a diagnostic, or if the checks it
selects are none this machine runs.

.PARAMETER Context
The build context.

.PARAMETER Android
Also checks every component in the Android check host's web view, on the Android environment's emulator.

.PARAMETER Visible
Opens a visible browser window rather than a headless one.

.PARAMETER Early
Also runs the component checks' early runs, server-early and webassembly-early, which hold back the Forma scripts a
component imports as it attaches while the check acts.

.PARAMETER Filter
Narrows the examples' smoke checks, the locale file format checks and the browser checks, as dotnet test takes a
filter, Runtime=server among its terms narrowing them to one runtime. A filter that selects no check is refused before anything is published, and a
filtered run builds what the checks it selects read.

.PARAMETER Times
Repeats the checks on the hosts published once, continuing past a failure.

.PARAMETER LoadWith
Test projects run over and over while the checks run, from the output already on disk, so a check that fails only
on a busy machine fails here too. A project that isn't built is refused before anything is built for the checks.

.PARAMETER Publish
Builds the checks and publishes the hosts an unfiltered run publishes, into emptied folders, archives them with what a
share reads beside them, the checks' build and the islands client's build and trimmed assemblies, in the browser
output's shared-build.tar, and runs nothing: the build the shares of a run split across machines run on.

.PARAMETER Shard
Runs one share of the browser checks, as share/shares, on the checks' build and the hosts' publishes already on disk,
as a -Publish run leaves them, unpacking its archive first where it is handed over, building and publishing nothing.
The checks, those a filter selects where one is given, are split by class, the classes holding the most checks first,
each to the share holding the fewest so far, so the shares of one list are the same on every machine and together run
every check but the ones opening an example, which -Examples runs. With -Android, a share builds as a filtered run
does, its check host untrimmed, and runs its share of the Android checks alone on the Android environment's emulator.

.PARAMETER Examples
Packs the solution, publishes the example hosts from its packages, lints their locales where the Blazor Hybrid
examples publish, and runs the examples' smoke checks, the locale file format checks and the checks of the example
hosts, and does no more.

.PARAMETER PackageProperties
The MSBuild arguments the examples' pack of the solution takes, where the run packs it: those Dev-Workflows' release pass
gives to pack each package at the version its release decided, or the one naming the file of each package's baseline
the Linux tier's host writes.

.PARAMETER PackageVersions
The package-versions.json Dev-Workflows' comparison pass wrote, listing each package's version in the release. A
package it lists at another version than the one the repository declares is carried forward: its rebuild is removed
once the packages' files are checked, and the example hosts restore it as it was published. The example hosts restore
each of Forma's packages at the version it lists. Only -Examples takes it.

.OUTPUTS
The step's result.
#>
function Test-BrowserCheck {
    [CmdletBinding(SupportsShouldProcess)]
    [OutputType([psobject])]
    param(
        [Parameter(Mandatory)] [psobject] $Context,
        [switch] $Android,
        [switch] $Visible,
        [switch] $Early,
        [string] $Filter,
        [ValidateRange(1, 10000)] [int] $Times = 1,
        [string[]] $LoadWith,
        [switch] $Publish,
        [ValidatePattern('^([1-9]\d*/[1-9]\d*)?$')] [string] $Shard,
        [switch] $Examples,
        [string[]] $PackageProperties,
        [string] $PackageVersions
    )

    $shareIndex, $shareCount = if ($Shard) { @($Shard.Split('/') | ForEach-Object { [int]$_ }) } else { 0, 0 }

    if ($Shard -and $shareIndex -gt $shareCount) {
        throw "-Shard names share $shareIndex of $shareCount, which doesn't exist."
    }

    if (@($Publish, [bool]$Shard, $Examples | Where-Object { $_ }).Count -gt 1) {
        throw '-Publish, -Shard and -Examples each name a part of the run of its own; give one.'
    }

    if (($Publish -or $Examples) -and $Android) {
        throw '-Android runs the components on the Android environment''s emulator in a run of its own, which neither -Publish nor -Examples takes.'
    }

    if ($Publish -and ($Filter -or $Times -ne 1 -or $LoadWith -or $Visible -or $Early)) {
        throw '-Publish builds and publishes, and runs no check for a filter, a repeat, a load, a window or an early run to apply to.'
    }

    if ($Examples -and $Filter) {
        throw '-Examples runs the examples'' checks, every one of them, which a filter has nothing to narrow.'
    }

    if (-not $Examples -and $PackageVersions) {
        throw '-PackageVersions gives the examples'' pack its release''s versions, which only -Examples packs.'
    }

    # Each package's version in the release, by id, read before anything is built, so a file that can't be read fails first.
    $listedVersions = [ordered]@{}

    if ($PackageVersions) {
        try {
            foreach ($package in (Get-Content -LiteralPath $PackageVersions -Raw -ErrorAction Stop | ConvertFrom-Json -ErrorAction Stop).packages.PSObject.Properties) {
                $listedVersions[$package.Name] = "$($package.Value)"
            }
        }
        catch {
            throw "The release's package versions in $PackageVersions can't be read: $($_.Exception.Message)"
        }

        if ($listedVersions.Count -eq 0) {
            throw "The release's package versions in $PackageVersions list no package."
        }
    }

    $hostProject = $Context.BrowserHost
    $fullProject = $Context.BrowserFull
    $checks = $Context.BrowserChecks
    $exampleChecks = $Context.ExampleChecks
    $formatChecks = $Context.FormatChecks
    $hostOutput = Join-Path $Context.BrowserOutput 'host'
    $fullOutput = Join-Path $Context.BrowserOutput 'full'
    $componentsProject = $Context.BrowserComponents
    $componentsOutput = Join-Path $Context.BrowserOutput 'components'
    $webViewProject = $Context.BrowserWebView
    $webViewOutput = Join-Path $Context.BrowserOutput 'webview'
    $isWebViewPublished = $IsWindows
    $androidProject = $Context.BrowserAndroid
    $isAndroid = $Android.IsPresent
    $androidEnvironment = if ($isAndroid) { Get-AndroidEnvironment -Context $Context } else { $null }
    $invokeOnAndroidEmulator = ${function:Invoke-OnAndroidEmulator}
    $examplesFolder = $Context.BrowserExamples
    $exampleSolution = Join-Path $examplesFolder 'Forma.Examples.slnx'
    $themesMaui = $Context.ThemesMaui
    $lintsExamples = $isWebViewPublished -and ($Examples -or -not ($Filter -or $Publish -or $Shard))
    $isPublishOnly = $Publish.IsPresent
    $shareArchive = Join-Path $Context.BrowserOutput 'shared-build.tar'
    $isExamplesPart = $Examples.IsPresent
    $getCheckShare = ${function:Get-CheckShare}
    $examplesFilter = $null
    $root = $Context.RepositoryRoot
    $packagesOutput = Join-Path $Context.BrowserOutput 'packages'
    $examplesOutput = Join-Path $Context.BrowserOutput 'examples'
    $packageFiles = Join-Path $Context.RepositoryRoot 'eng' 'package-files.txt'
    $foundPackageFiles = Join-Path $Context.BrowserOutput 'package-files.txt'
    $testPackageFile = ${function:Test-PackageFile}
    $clearExamplePackage = ${function:Clear-ExamplePackage}
    $writeLatestPackageBaselineFile = ${function:Write-LatestPackageBaselineFile}
    $version = $Context.Version
    $packageProperties = @($PackageProperties | Where-Object { $_ })
    $examplePackageVersions = Join-Path $Context.BrowserOutput 'package-versions.props'
    $solution = $Context.Solution
    $isVisible = $Visible.IsPresent
    $isEarly = $Early.IsPresent
    $resultsOutput = Join-Path $Context.BrowserOutput 'results'
    $load = @(foreach ($name in $LoadWith) { Resolve-TestProject -Context $Context -Name $name })
    $confirmTestLoad = ${function:Confirm-TestLoad}
    $startTestLoad = ${function:Start-TestLoad}
    $stopTestLoad = ${function:Stop-TestLoad}
    $temporaryFolder = $Context.TemporaryFolder
    $getBrowserCheckOutcome = ${function:Get-BrowserCheckOutcome}
    $writeCheckOutcome = ${function:Write-CheckOutcome}
    $assertExamplePackagePath = ${function:Assert-ExamplePackagePath}
    $testExampleCheck = ${function:Test-ExampleCheck}
    $getExampleCheckClass = ${function:Get-ExampleCheckClass}
    $writeBuildPhase = ${function:Write-BuildPhase}
    $convertXunitReport = ${function:ConvertFrom-XunitReport}
    $setUbuntuArchiveSource = ${function:Set-UbuntuArchiveSource}
    $runs = $Times

    if ($Shard -and $isAndroid) {
        $description = "dotnet build the browser checks and the hosts they start, once, through a solution filter, dotnet build the Android check host untrimmed, with no ReadyToRun images, as a plain package, then run share $shareIndex of $shareCount of the Android checks, whole classes of them split by how many each holds, on the Android environment's emulator, $($androidEnvironment.Serial)"
    }
    elseif ($Shard) {
        $description = "run share $shareIndex of $shareCount of the browser checks, whole classes of checks split by how many each holds, the examples' left to -Examples, on the build and the published hosts already on disk, building and publishing nothing, and drive them in a browser, the components in Playwright's WebKit as well"
    }
    else {
        $description = 'dotnet build the browser checks, the examples'' smoke checks, the locale file format checks and the hosts they start, once, through a solution filter, then '

        if ($isExamplesPart) {
            $description += 'dotnet pack the solution'
        }
        else {
            $description += if ($Filter) { 'start the host and the components host from that build, dotnet publish the full client where a check selected serves it as files, and every host where a download check counts their files' } else { 'dotnet publish the host and the components host from that build, and the full client' }

            if ($isWebViewPublished) {
                $description += ', and the WebView check host'
            }
        }

        if ($isAndroid) {
            $description += if ($Filter) { ', dotnet build the Android check host untrimmed, with no ReadyToRun images, as a plain package' } else { ', dotnet build the Android check host' }
        }

        if ($isPublishOnly) {
            $description += ', into emptied folders, archive them with the checks'' build in artifacts/browser/shared-build.tar for the shares, and run nothing'
        }
        else {
            $description += if ($isExamplesPart) { ', check each package''s files against eng/package-files.txt and publish the example hosts from it' } else { ', dotnet pack the solution, check each package''s files against eng/package-files.txt and publish the example hosts from it' }

            if ($isWebViewPublished) {
                $description += ', the Blazor Hybrid ones among them'
            }

            if ($lintsExamples) {
                $description += ', and dotnet locali over the examples'' solution'
            }

            $description += if ($isExamplesPart) { ', then run the examples'' smoke checks, the locale file format checks and the checks of the example hosts' } else { ', then run the examples'' smoke checks and the locale file format checks and drive them in a browser, the components in Playwright''s WebKit as well' }
        }
    }

    if ($isEarly) {
        $description += ", with the component checks' early runs"
    }

    if ($isVisible) {
        $description += ', in a visible browser window'
    }

    if ($isAndroid) {
        $description += ", and then the components on the Android environment's emulator, $($androidEnvironment.Serial), in a run of their own"
    }

    if ($runs -gt 1) {
        $description += ", $runs times"
    }

    if ($Filter) {
        $description += ", filtered by $Filter"
    }

    if ($load.Count -gt 0) {
        $description += ", under load from $(($load | ForEach-Object { [System.IO.Path]::GetFileNameWithoutExtension($_) }) -join ', ')"
    }

    Invoke-BuildStep -Name 'browser' -Target $checks -Description $description -Timings $Context.Timings -WhatIf:$WhatIfPreference -Command {
        & $confirmTestLoad -Project $load

        if ($isAndroid) {
            if (-not (dotnet workload list | Select-String -Pattern '^\s*maui-android\s' -Quiet)) {
                throw 'The Android check host needs the maui-android workload: dotnet workload install maui-android'
            }

            if (-not $androidEnvironment.IsReady) {
                throw "-Android checks the components on the Android environment's emulator, and $($androidEnvironment.Reason)"
            }
        }

        # The checks, the smoke checks and the hosts they start are built once, through a solution filter of the run's own,
        # so the listing, the publishes and the runs read that one build rather than each building again; a share runs on
        # the build on disk.
        if (-not $shareCount -or $isAndroid) {
            $buildFilter = Join-Path $temporaryFolder 'browser.slnf'
            $null = New-Item -ItemType Directory -Path $temporaryFolder -Force
            $builtProjects = @($checks, $exampleChecks, $formatChecks, $hostProject, $componentsProject | ForEach-Object { [System.IO.Path]::GetRelativePath((Split-Path -Parent $solution), $_) })
            [ordered]@{ solution = [ordered]@{ path = $solution; projects = $builtProjects } } | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath $buildFilter
            & $writeBuildPhase -Name 'building the checks and the hosts they start'
            dotnet build $buildFilter -c Release --nologo -v:q

            if ($LASTEXITCODE -ne 0) {
                return
            }
        }

        # The checks a filter selects are listed before anything is published, so a filter that selects none is refused
        # at once rather than after minutes of publishing, and a filtered run builds what the checks it selects read.
        $runsSmokeChecks = -not ($isPublishOnly -or $shareCount)
        $runsFormatChecks = $runsSmokeChecks
        $runsChecks = $true
        $needsExamples = -not ($isPublishOnly -or $shareCount)
        $needsWebView = $isWebViewPublished -and -not ($isExamplesPart -or $shareCount)
        $clearsOutputs = -not $shareCount
        $checksAssembly = $null
        $shareFilter = $null
        $androidShareFilter = $null
        $runChecks = $null

        if ($shareCount -and $isAndroid) {
            # An Android share takes its classes of the Android checks alone, on the build just made, and runs no other check.
            & $writeBuildPhase -Name 'listing the Android checks to share'
            $androidFilter = if ($Filter) { "($Filter)&Runtime=android" } else { 'Runtime=android' }
            $listedChecks = @(dotnet run --project $checks -c Release --no-build -- -list tests -preEnumerateTheories -filterVSTest $androidFilter 2>&1 | ForEach-Object { "$_" })

            if ($LASTEXITCODE -ne 0) {
                $listedChecks | Write-Host
                return
            }

            $shares = @(& $getCheckShare -Check $listedChecks -Android -Count $shareCount)
            $mine = $shares[$shareIndex - 1]
            Write-Host ("   Android share {0} of {1}: {2} checks in {3} classes, of {4}" -f $shareIndex, $shareCount, $mine.Count, $mine.Classes.Count, ($shares | Measure-Object -Property Count -Sum).Sum)

            if ($mine.Classes.Count -eq 0) {
                Write-Host ("   Android share {0} of {1} holds no check: the classes the checks make went to the shares before it" -f $shareIndex, $shareCount)
                $global:LASTEXITCODE = 0
                return
            }

            $androidShareFilter = "($(($mine.Classes | ForEach-Object { "FullyQualifiedName~$_." }) -join '|'))&$androidFilter"
            $runsChecks = $false
            $needsWebView = $false
            $clearsOutputs = $false
        }
        elseif ($shareCount) {
            # A share may run on a build another machine made and kept, its project's restore never made here, so the checks
            # are read and run from their assembly rather than through their project; the archive a -Publish run makes is
            # unpacked first where it's handed over.
            if (Test-Path -LiteralPath $shareArchive) {
                & $writeBuildPhase -Name 'unpacking the build for the share'
                tar -xf $shareArchive -C $root

                if ($LASTEXITCODE -ne 0) {
                    return
                }

                Remove-Item -LiteralPath $shareArchive -Force
            }

            $checksAssembly = (Get-ChildItem -LiteralPath (Join-Path (Split-Path -Parent $checks) 'bin' 'Release') -Recurse -Filter 'Forma.Blazor.Browser.Tests.dll' -ErrorAction SilentlyContinue | Select-Object -First 1).FullName

            if (-not $checksAssembly) {
                throw 'No build of the browser checks is on disk; browser.ps1 -Publish makes it.'
            }

            foreach ($folder in @($hostOutput, $componentsOutput, $fullOutput) + @(if ($isWebViewPublished) { $webViewOutput })) {
                if (-not (Test-Path -LiteralPath $folder)) {
                    throw "$folder holds no publish; browser.ps1 -Publish makes it."
                }
            }

            & $writeBuildPhase -Name 'listing the checks to share'
            $listArguments = @('-list', 'tests', '-preEnumerateTheories') + @(if ($Filter) { '-filterVSTest', $Filter })
            $listedChecks = @(dotnet $checksAssembly @listArguments 2>&1 | ForEach-Object { "$_" })

            if ($LASTEXITCODE -ne 0) {
                $listedChecks | Write-Host
                return
            }

            $shares = @(& $getCheckShare -Check $listedChecks -ExampleClass @(& $getExampleCheckClass -Checks $checks) -Count $shareCount -Early:$isEarly)
            $sharedCount = ($shares | Measure-Object -Property Count -Sum).Sum

            if ($sharedCount -eq 0) {
                throw "$(if ($Filter) { "The filter $Filter selects" } else { 'The browser checks hold' }) no check to share."
            }

            $mine = $shares[$shareIndex - 1]
            Write-Host ("   share {0} of {1}: {2} checks in {3} classes, of {4}" -f $shareIndex, $shareCount, $mine.Count, $mine.Classes.Count, $sharedCount)

            # A filter selecting fewer classes than there are shares leaves the last shares none, which the shares before
            # them run.
            if ($mine.Classes.Count -eq 0) {
                Write-Host ("   share {0} of {1} holds no check: the {2} classes the checks make went to the shares before it" -f $shareIndex, $shareCount, @($shares | ForEach-Object { $_.Classes }).Count)
                $global:LASTEXITCODE = 0
                return
            }

            $runChecks = @($listedChecks | Where-Object { $check = "$_".Trim(); @($mine.Classes | Where-Object { $check.StartsWith("$_.", [System.StringComparison]::Ordinal) }).Count -gt 0 })
            $classTerms = ($mine.Classes | ForEach-Object { "FullyQualifiedName~$_." }) -join '|'
            $shareFilter = "$(if ($Filter) { "($Filter)&" })($classTerms)&Runtime!=android"
        }
        elseif ($isExamplesPart) {
            # The examples' part runs the checks of every class that opens an example, the ones the shares leave out.
            & $writeBuildPhase -Name 'listing the checks that open an example'
            $listedChecks = @(dotnet run --project $checks -c Release --no-build -- -list tests -preEnumerateTheories 2>&1 | ForEach-Object { "$_" })

            if ($LASTEXITCODE -ne 0) {
                $listedChecks | Write-Host
                return
            }

            $exampleClasses = @(& $getExampleCheckClass -Checks $checks)
            $opensExample = "[.+]($(($exampleClasses | ForEach-Object { [regex]::Escape($_) }) -join '|'))$"
            $classNames = @(foreach ($line in $listedChecks) {
                    $method = "$line".Trim().Split('(', 2)[0]
                    $class = $method.Substring(0, [Math]::Max(0, $method.LastIndexOf('.')))

                    if ($exampleClasses.Count -gt 0 -and $class -match $opensExample) { $class }
                }) | Sort-Object -Unique

            if ($classNames.Count -eq 0) {
                throw 'No browser check opens an example, which the examples'' part runs.'
            }

            $examplesFilter = ($classNames | ForEach-Object { "FullyQualifiedName~$_." }) -join '|'
            Write-Host ("   the checks of {0}" -f (($classNames | ForEach-Object { $_.Split('.')[-1] }) -join ', '))
        }

        if ($Filter -and -not $shareCount) {
            $selectedChecks = @{}
            & $writeBuildPhase -Name 'listing the checks the filter selects'

            foreach ($project in @($exampleChecks, $formatChecks, $checks)) {
                $listedChecks = @(dotnet run --project $project -c Release --no-build -- -list tests -preEnumerateTheories -filterVSTest $Filter 2>&1 | ForEach-Object { "$_" })

                if ($LASTEXITCODE -ne 0) {
                    $listedChecks | Write-Host
                    return
                }

                $selectedChecks[$project] = @($listedChecks | Where-Object { $_.Trim() -and $_ -notmatch '^xUnit\.net ' })
            }

            $selectedSmokeChecks = $selectedChecks[$exampleChecks]
            $selectedFormatChecks = $selectedChecks[$formatChecks]
            $selectedChecks = $selectedChecks[$checks]
            $runChecks = $selectedChecks

            if ($selectedSmokeChecks.Count + $selectedFormatChecks.Count + $selectedChecks.Count -eq 0) {
                throw "The filter $Filter selects no check among the examples' smoke checks, the locale file format checks and the browser checks."
            }

            # The example hosts serve the smoke checks and every check that opens an example, and the packages packed for
            # them the locale file format checks; the WebView check host serves the checks in the web view, and the
            # download checks count a client's files, which only an emptied folder holds alone; every other publish goes
            # into the folder the last one left, which publishes only what changed.
            # The Android checks run in a run of their own, so the component checks run where a check besides them is selected.
            $runsSmokeChecks = $selectedSmokeChecks.Count -gt 0
            $runsFormatChecks = $selectedFormatChecks.Count -gt 0
            $runsChecks = @($selectedChecks | Where-Object { -not ($isAndroid -and $_ -match 'runtime: "android"') }).Count -gt 0
            $needsExamples = $runsSmokeChecks -or $runsFormatChecks -or (& $testExampleCheck -Checks $checks -SelectedChecks $selectedChecks)
            $needsWebView = $isWebViewPublished -and [bool]($selectedChecks -match 'runtime: "webview"|\.WebView(?!Example)\w*Tests\b')
            $clearsOutputs = [bool]($selectedChecks -match '\.DownloadTests\b')
        }

        # A filtered run starts the host and the components host from the build, which serves every library's static files
        # through the endpoints it records, and publishes the full client alone, which the culture checks serve as files;
        # a download check counts a published client's files, so it publishes every host, and the gate publishes them all.
        # A share runs on the publishes on disk, and the examples' part on the example hosts alone.
        $isStartedFromBuild = $Filter -and -not $clearsOutputs -and -not $shareCount
        $needsFullClient = -not ($shareCount -or $isExamplesPart) -and (-not $isStartedFromBuild -or [bool]($selectedChecks -match '\.WebAssemblyCultureTests\b'))

        # Asked before anything is published, since the step publishes for minutes before it reaches the MAUI example host.
        if ($needsExamples -and $isWebViewPublished -and -not (dotnet workload list | Select-String -Pattern '^\s*maui-windows\s' -Quiet)) {
            throw 'The MAUI example host needs the maui-windows workload: dotnet workload install maui-windows'
        }

        $publishes = @(if ($runsChecks -and -not ($shareCount -or $isExamplesPart)) {
                if (-not $isStartedFromBuild) {
                    @{ Project = $hostProject; Output = $hostOutput; IsBuilt = $true }
                    @{ Project = $componentsProject; Output = $componentsOutput; IsBuilt = $true }
                }

                if ($needsFullClient) {
                    @{ Project = $fullProject; Output = $fullOutput; IsBuilt = $false }
                }

                if ($needsWebView) {
                    @{ Project = $webViewProject; Output = $webViewOutput; IsBuilt = $false }
                }
            })

        # A host its build left unbuilt is built first, so every host then publishes from its build, side by side: a publish
        # from a build writes only its own project's output, and trimming a client takes a core of its own for minutes.
        $unbuilt = @($publishes | Where-Object { -not $_.IsBuilt })

        if ($unbuilt.Count -gt 0) {
            $publishFilter = Join-Path $temporaryFolder 'browser-publish.slnf'
            [ordered]@{ solution = [ordered]@{ path = $solution; projects = @($unbuilt | ForEach-Object { [System.IO.Path]::GetRelativePath((Split-Path -Parent $solution), $_.Project) }) } } | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath $publishFilter
            & $writeBuildPhase -Name ("building {0}" -f (($unbuilt | ForEach-Object { [System.IO.Path]::GetFileNameWithoutExtension($_.Project) }) -join ', '))
            dotnet build $publishFilter -c Release --nologo -v:q

            if ($LASTEXITCODE -ne 0) {
                return
            }
        }

        foreach ($publication in $publishes) {
            if ($clearsOutputs -and (Test-Path -LiteralPath $publication.Output)) {
                Remove-Item -LiteralPath $publication.Output -Recurse -Force
            }
        }

        # A host's publish compresses the publish assets of every library it references into the library's own folder, so
        # publishes side by side would compress a library they share at once, one writing a file another reads; the
        # libraries' publish assets are prepared once first, as each publish would, and the publishes find them up to date.
        # A WebAssembly client is published by the host that references it, so only its libraries are prepared.
        if ($publishes.Count -gt 1) {
            & $writeBuildPhase -Name 'preparing the publish assets of the libraries the hosts reference'
            $assetsTargets = Join-Path $temporaryFolder 'browser-publish-assets.targets'
            Set-Content -LiteralPath $assetsTargets -Value @'
<Project>
  <Target Name="PrepareReferencedPublishAssets" DependsOnTargets="ResolveReferencedProjectsStaticWebAssetsConfiguration">
    <ItemGroup>
      <_PublishAssetsClient Include="@(StaticWebAssetProjectConfiguration)" Condition="$([System.String]::Copy('%(StaticWebAssetProjectConfiguration.AdditionalPublishProperties)').Contains('_PublishingBlazorWasmProject=true'))" />
      <_PublishAssetsLibrary Include="@(StaticWebAssetProjectConfiguration)" Exclude="@(_PublishAssetsClient)" Condition="'%(StaticWebAssetProjectConfiguration.GetPublishAssetsTargets)' != ''" />
    </ItemGroup>
    <MSBuild Condition="'@(_PublishAssetsLibrary)' != ''" Projects="@(_PublishAssetsLibrary)" Targets="%(_PublishAssetsLibrary.GetPublishAssetsTargets)" Properties="%(_PublishAssetsLibrary.AdditionalPublishProperties)" RemoveProperties="%(_PublishAssetsLibrary.AdditionalPublishPropertiesToRemove);$(_GlobalPropertiesToRemoveFromProjectReferences)" BuildInParallel="true" />
    <MSBuild Condition="'@(_PublishAssetsClient)' != ''" Projects="@(_PublishAssetsClient)" Targets="PrepareReferencedPublishAssets" RemoveProperties="$(_GlobalPropertiesToRemoveFromProjectReferences)" BuildInParallel="true" />
  </Target>
</Project>
'@
            $assetsFilter = Join-Path $temporaryFolder 'browser-publish-assets.slnf'
            [ordered]@{ solution = [ordered]@{ path = $solution; projects = @($publishes | ForEach-Object { [System.IO.Path]::GetRelativePath((Split-Path -Parent $solution), $_.Project) }) } } | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath $assetsFilter
            dotnet msbuild $assetsFilter -t:PrepareReferencedPublishAssets -p:Configuration=Release "-p:CustomAfterMicrosoftCommonTargets=$assetsTargets" -nologo -v:q

            if ($LASTEXITCODE -ne 0) {
                return
            }
        }

        if ($publishes.Count -gt 0) {
            & $writeBuildPhase -Name ("publishing {0} side by side" -f (($publishes | ForEach-Object { [System.IO.Path]::GetFileNameWithoutExtension($_.Project) }) -join ', '))
            $published = @($publishes | ForEach-Object -ThrottleLimit $publishes.Count -Parallel {
                    $output = @(dotnet publish $_.Project -c Release -o $_.Output --no-build --nologo -v:q 2>&1 | ForEach-Object { "$_" })
                    [pscustomobject]@{ Project = $_.Project; Output = $output; ExitCode = $LASTEXITCODE }
                })

            foreach ($publication in $published) {
                $publication.Output | Where-Object { $_.Trim() } | ForEach-Object { Write-Host $_ }
            }

            $failedPublishes = @($published | Where-Object { $_.ExitCode -ne 0 })

            if ($failedPublishes.Count -gt 0) {
                Write-Host ("   {0} didn't publish" -f (($failedPublishes | ForEach-Object { [System.IO.Path]::GetFileNameWithoutExtension($_.Project) }) -join ', '))
                $global:LASTEXITCODE = 1
                return
            }
        }

        if ($runsChecks -and $isStartedFromBuild) {
            & $writeBuildPhase -Name "finding the hosts' build"
            $hostOutput = "$(dotnet msbuild $hostProject -getProperty:TargetDir -p:Configuration=Release)".Trim()
            $componentsOutput = "$(dotnet msbuild $componentsProject -getProperty:TargetDir -p:Configuration=Release)".Trim()
        }

        # What a share reads, kept in one archive a run split across machines hands each share: the hosts' publishes, the
        # checks' build, and the islands client's build and what its trimming kept, which a download check compares.
        if ($isPublishOnly) {
            & $writeBuildPhase -Name 'archiving the build for the shares'
            $clientFolder = Join-Path $root 'tests' 'e2e' 'Clients' 'Forma.Blazor.Browser.Host.Client'
            $archived = @(
                @($hostOutput, $componentsOutput, $fullOutput) + @(if ($isWebViewPublished) { $webViewOutput })
                Join-Path (Split-Path -Parent $checks) 'bin' 'Release'
                Join-Path $clientFolder 'bin' 'Release'
                Get-ChildItem -LiteralPath (Join-Path $clientFolder 'obj' 'Release') -Directory -ErrorAction SilentlyContinue | ForEach-Object { Join-Path $_.FullName 'linked' } | Where-Object { Test-Path -LiteralPath $_ }
            ) | ForEach-Object { [System.IO.Path]::GetRelativePath($root, $_) -replace '\\', '/' }
            tar -cf $shareArchive -C $root @archived

            if ($LASTEXITCODE -eq 0) {
                Write-Host ("   published every host the checks start from a publish, ran nothing, and archived the build in {0}, {1:N0} MB" -f $shareArchive, ((Get-Item -LiteralPath $shareArchive).Length / 1MB))
            }

            return
        }

        $androidBuild = $null

        if ($isAndroid) {
            # A filtered run, or a share of the Android checks, builds the check host without trimming, ReadyToRun images,
            # compressed assemblies or an app bundle, which take most of its build and change nothing a component check reads;
            # the gate builds it as it ships.
            $quickAndroid = @(if ($Filter -or $shareCount) { '-p:PublishTrimmed=false', '-p:PublishReadyToRun=false', '-p:AndroidEnableAssemblyCompression=false', '-p:AndroidPackageFormat=apk' })
            & $writeBuildPhase -Name 'building the Android check host'
            dotnet build $androidProject -c Release --nologo -v:q "-p:JavaSdkDirectory=$($androidEnvironment.JavaHome)" "-p:AndroidSdkDirectory=$($androidEnvironment.Sdk)" @quickAndroid

            if ($LASTEXITCODE -ne 0) {
                return
            }

            $androidBuild = (Get-ChildItem -LiteralPath (Join-Path (Split-Path -Parent $androidProject) 'bin' 'Release') -Recurse -Filter '*-Signed.apk' | Sort-Object LastWriteTime | Select-Object -Last 1).FullName
        }

        $isExampleLintFailed = $false

        if ($needsExamples) {
            # An earlier run's file of each package's version goes with its packages, so the locale file format checks read
            # this run's alone.
            foreach ($path in @($packagesOutput, $examplesOutput, $examplePackageVersions)) {
                if (Test-Path -LiteralPath $path) {
                    Remove-Item -LiteralPath $path -Recurse -Force
                }
            }

            # Every pack validates each package against its baseline: a release's through the file its pass wrote, and
            # every other pack against the latest release's.
            $baselineArguments = @($packageProperties | Where-Object { $_ -clike '-p:FormaPackageBaselines=*' })

            if ($baselineArguments.Count -eq 0) {
                $baselineArguments = @(& $writeLatestPackageBaselineFile -Context $Context)
                $packageProperties += $baselineArguments
            }

            # The packages are packed at the version a release would carry, so the examples are built from the packages a
            # release publishes.
            & $writeBuildPhase -Name 'packing the packages the examples are built from'
            dotnet pack $solution -c Release -o $packagesOutput --nologo -v:q @packageProperties

            if ($LASTEXITCODE -ne 0) {
                return
            }

            $differences = @(& $testPackageFile -Directory $packagesOutput -ListPath $packageFiles -FoundPath $foundPackageFiles)

            if ($differences.Count -gt 0) {
                throw "The packages' files differ from eng/package-files.txt, and what the pack made is in $($foundPackageFiles):`n   $($differences -join "`n   ")"
            }

            # A package the release carries forward was rebuilt with its published id and version and other bytes, so its
            # rebuild is removed before anything restores from the folder, and the example hosts restore it as published.
            $versionArguments = @()

            if ($listedVersions.Count -gt 0) {
                foreach ($id in @($listedVersions.Keys | Where-Object { $listedVersions[$_] -cne $version })) {
                    $rebuild = Join-Path $packagesOutput "$id.$($listedVersions[$id]).nupkg"

                    if (-not (Test-Path -LiteralPath $rebuild -PathType Leaf)) {
                        throw "$id is carried forward at $($listedVersions[$id]), and the pack made no $rebuild to remove."
                    }

                    Remove-Item -LiteralPath $rebuild -Force
                    Remove-Item -LiteralPath ([System.IO.Path]::ChangeExtension($rebuild, '.snupkg')) -Force -ErrorAction Ignore
                    Write-Host "   $id is carried forward at $($listedVersions[$id]), so its rebuild is removed"
                }

                $versionLines = @(foreach ($id in $listedVersions.Keys) {
                        "        <PackageVersion Update=`"$([System.Security.SecurityElement]::Escape($id))`" Version=`"$([System.Security.SecurityElement]::Escape($listedVersions[$id]))`" />"
                    })
                [System.IO.File]::WriteAllText($examplePackageVersions, ((@('<Project>', '    <ItemGroup>') + $versionLines + @('    </ItemGroup>', '</Project>')) -join "`n") + "`n")
                $versionArguments = @("-p:FormaPackageVersions=$examplePackageVersions")
            }

            # The MAUI example on Windows takes the theme's MAUI part, which stands outside the solution and targets each platform, packed
            # for the platform it builds on here.
            if ($isWebViewPublished) {
                dotnet pack $themesMaui -c Release -o $packagesOutput -p:FormaMauiPlatforms=windows --nologo -v:q @baselineArguments

                if ($LASTEXITCODE -ne 0) {
                    return
                }
            }

            & $clearExamplePackage -Examples $examplesFolder -Version $version

            $exampleNames = @('Coordinated', 'Independent')

            if ($isWebViewPublished) {
                $exampleNames += @('Wpf', 'WinForms', 'Maui')
            }

            foreach ($example in $exampleNames) {
                & $writeBuildPhase -Name ("publishing the {0} example" -f $example)
                dotnet publish (Join-Path $examplesFolder "Forma.Examples.$example") -c Release -o (Join-Path $examplesOutput $example) "-p:FormaVersion=$version" @versionArguments --force --nologo -v:q

                if ($LASTEXITCODE -ne 0) {
                    return
                }
            }

            & $assertExamplePackagePath -Examples $examplesFolder

            # Every example has restored from the packages just packed, so their solution is linted here, by the linter
            # the tool manifest at the repository's root pins; a failure fails the step once the checks have run.
            if ($lintsExamples) {
                & $writeBuildPhase -Name "linting the examples' locales"
                Push-Location -LiteralPath $root
                try {
                    dotnet tool restore --verbosity quiet

                    if ($LASTEXITCODE -eq 0) {
                        dotnet locali --path $exampleSolution --severity warning
                    }

                    $isExampleLintFailed = $LASTEXITCODE -ne 0
                }
                finally {
                    Pop-Location
                }
            }
        }

        $previousEnvironment = @{ Host = $env:FORMA_BROWSER_HOST; Full = $env:FORMA_BROWSER_FULL; Components = $env:FORMA_BROWSER_COMPONENTS; WebView = $env:FORMA_BROWSER_WEBVIEW; Android = $env:FORMA_BROWSER_ANDROID_CHECKS; Examples = $env:FORMA_BROWSER_EXAMPLES; Visible = $env:FORMA_BROWSER_VISIBLE; Early = $env:FORMA_BROWSER_EARLY; AndroidHome = $env:ANDROID_HOME; AndroidSerial = $env:ANDROID_SERIAL }

        if (Test-Path -LiteralPath $resultsOutput) {
            Remove-Item -LiteralPath $resultsOutput -Recurse -Force
        }

        # A filter narrows each run, and the Android checks' trait is folded into it, since the runner takes a filter or
        # traits, not both.
        $smokeArguments = if ($Filter) { @('-preEnumerateTheories', '-filterVSTest', $Filter) } else { @() }
        $checkArguments = if ($Filter) { @('-preEnumerateTheories', '-filterVSTest', $Filter) } else { @() }
        $androidArguments = @()

        if ($isAndroid) {
            $checkArguments = if ($Filter) { @('-preEnumerateTheories', '-filterVSTest', "($Filter)&(Runtime!=android)") } else { @('-preEnumerateTheories', '-trait-', 'Runtime=android') }
            $androidArguments = if ($Filter) { @('-preEnumerateTheories', '-filterVSTest', "($Filter)&(Runtime=android)") } else { @('-preEnumerateTheories', '-trait', 'Runtime=android') }
        }

        # A share runs its classes, an Android share its classes' Android checks, and the examples' part the checks of the
        # example hosts beside every smoke check.
        if ($androidShareFilter) {
            $androidArguments = @('-preEnumerateTheories', '-filterVSTest', $androidShareFilter)
        }

        if ($shareFilter) {
            $checkArguments = @('-preEnumerateTheories', '-filterVSTest', $shareFilter)
        }
        elseif ($isExamplesPart) {
            $checkArguments = @('-preEnumerateTheories', '-filterVSTest', $examplesFilter)
        }

        $checksCommand = @(if ($checksAssembly) { $checksAssembly } else { 'run', '--project', $checks, '-c', 'Release', '--no-build', '--' })

        # The components are checked in WebKit too, Playwright's own build of it, which a machine installs once, and in Firefox,
        # Playwright's own build too, where a check run opens it; a Linux CI machine takes the libraries each needs with it. A
        # run whose checks are all early runs, which run in Chromium alone, installs none.
        if ($runsChecks -and ($null -eq $runChecks -or @($runChecks | Where-Object { $_ -notmatch 'runtime: "\w+-early"' }).Count -gt 0)) {
            $installer = Get-ChildItem -LiteralPath (Join-Path (Split-Path -Parent $checks) 'bin' 'Release') -Recurse -Filter 'playwright.ps1' | Select-Object -First 1
            $withDependencies = @(if ($IsLinux -and $env:CI) { '--with-deps' })
            $engines = @('webkit') + @(if ($null -eq $runChecks -or @($runChecks | Where-Object { $_ -match 'engine: "firefox"' }).Count -gt 0) { 'firefox' })
            & $writeBuildPhase -Name "installing $(if ($engines -contains 'firefox') { 'WebKit and Firefox' } else { 'WebKit' })"

            if ($withDependencies) {
                & $setUbuntuArchiveSource
            }

            pwsh -NoProfile -File $installer.FullName install @withDependencies @engines

            if ($LASTEXITCODE -ne 0) {
                return
            }
        }

        $failedRuns = [System.Collections.Generic.List[int]]::new()

        # The Android checks reach the environment's emulator alone, through the adb of its SDK, whatever else is attached;
        # the run boots it where it isn't running and stops it once the checks end, and leaves running one it found running.
        if ($isAndroid) {
            & $writeBuildPhase -Name 'starting the Android emulator'
        }

        $loadFailed = & $invokeOnAndroidEmulator -Environment $(if ($isAndroid) { $androidEnvironment } else { $null }) -Run {
            $stopLoad = [System.Threading.CancellationTokenSource]::new()
            $loaders = @()
            $loadFailed = $false

            try {
                $env:FORMA_BROWSER_HOST = $hostOutput
                $env:FORMA_BROWSER_FULL = $fullOutput
                $env:FORMA_BROWSER_COMPONENTS = $componentsOutput
                $env:FORMA_BROWSER_WEBVIEW = if ($isWebViewPublished) { $webViewOutput } else { $null }
                $env:FORMA_BROWSER_EXAMPLES = $examplesOutput
                $env:FORMA_BROWSER_VISIBLE = if ($isVisible) { '1' } else { $null }
                $env:FORMA_BROWSER_EARLY = if ($isEarly) { '1' } else { $null }

                if ($isAndroid) {
                    $env:ANDROID_HOME = $androidEnvironment.Sdk
                    $env:ANDROID_SERIAL = $androidEnvironment.Serial
                }

                $loaders = @(& $startTestLoad -Project $load -TemporaryFolder $temporaryFolder -Token $stopLoad.Token)

                for ($run = 1; $run -le $runs; $run++) {
                    if ($runs -gt 1) {
                        Write-Host ''
                        & $writeBuildPhase -Name ("run {0} of {1}" -f $run, $runs)
                    }

                    $runResults = Join-Path $resultsOutput "run-$run"
                    $null = New-Item -ItemType Directory -Path $runResults -Force
                    $build = @('--no-build')
                    $env:FORMA_BROWSER_ANDROID_CHECKS = $null
                    $isFailed = $false

                    # The examples' smoke checks run first, since a host that doesn't start fails every check after it; every
                    # run reports, and any one failing fails the step.
                    if ($runsSmokeChecks) {
                        & $writeBuildPhase -Name "the examples' smoke checks"
                        dotnet run --project $exampleChecks -c Release @build -- @smokeArguments -reporter json -noColor -result-ctrf (Join-Path $runResults 'examples.json') | & $convertXunitReport -Suite 'examples'
                        $isFailed = $LASTEXITCODE -ne 0
                    }

                    # The locale file format checks build a developer's own format, and the applications its package reaches,
                    # from the packages packed for the examples.
                    if ($runsFormatChecks) {
                        & $writeBuildPhase -Name 'the locale file format checks'
                        dotnet run --project $formatChecks -c Release @build -- @smokeArguments -reporter json -noColor -result-ctrf (Join-Path $runResults 'formats.json') | & $convertXunitReport -Suite 'formats'
                        $isFailed = $isFailed -or $LASTEXITCODE -ne 0
                    }

                    if ($runsChecks) {
                        & $writeBuildPhase -Name 'the component checks'
                        dotnet @checksCommand @checkArguments -reporter json -noColor -result-ctrf (Join-Path $runResults 'checks.json') | & $convertXunitReport -Suite 'checks'
                        $isFailed = $isFailed -or $LASTEXITCODE -ne 0
                    }

                    # The Android checks run after the rest, in a run of their own, since an emulator sharing the machine
                    # with the other checks falls behind the waits of its own.
                    if ($isAndroid) {
                        $env:FORMA_BROWSER_ANDROID_CHECKS = $androidBuild
                        & $writeBuildPhase -Name 'the Android checks'
                        dotnet run --project $checks -c Release --no-build -- @androidArguments -reporter json -noColor -result-ctrf (Join-Path $runResults 'android.json') | & $convertXunitReport -Suite 'android'
                        $isFailed = $isFailed -or $LASTEXITCODE -ne 0
                    }

                    if ($isFailed) {
                        $failedRuns.Add($run)
                    }
                }
            }
            finally {
                $env:FORMA_BROWSER_HOST = $previousEnvironment.Host
                $env:FORMA_BROWSER_FULL = $previousEnvironment.Full
                $env:FORMA_BROWSER_COMPONENTS = $previousEnvironment.Components
                $env:FORMA_BROWSER_WEBVIEW = $previousEnvironment.WebView
                $env:FORMA_BROWSER_ANDROID_CHECKS = $previousEnvironment.Android
                $env:FORMA_BROWSER_EXAMPLES = $previousEnvironment.Examples
                $env:FORMA_BROWSER_VISIBLE = $previousEnvironment.Visible
                $env:FORMA_BROWSER_EARLY = $previousEnvironment.Early
                $env:ANDROID_HOME = $previousEnvironment.AndroidHome
                $env:ANDROID_SERIAL = $previousEnvironment.AndroidSerial
                $loadFailed = -not (& $stopTestLoad -Loader $loaders -Source $stopLoad)
                $stopLoad.Dispose()
            }

            $loadFailed
        }

        $expectedResults = @(if ($runsSmokeChecks) { 'examples.json' }) + @(if ($runsFormatChecks) { 'formats.json' }) + @(if ($runsChecks) { 'checks.json' }) + @(if ($isAndroid) { 'android.json' })
        & $writeBuildPhase -Name "reading the checks' results"
        $outcome =& $getBrowserCheckOutcome -Path $resultsOutput -RunCount $runs -ExpectedResult $expectedResults -Filter $Filter
        & $writeCheckOutcome -Outcome $outcome -RunCount $runs

        if ($isExampleLintFailed) {
            Write-Host "   the examples' locale lint failed, as it reported above"
        }

        # Each run's code is kept so that every run happens, so the step's own outcome is set here rather than left to
        # whichever run happened to be last.
        $global:LASTEXITCODE = if ($failedRuns.Count -gt 0 -or $outcome.FailingChecks.Count -gt 0 -or $outcome.MissingResults.Count -gt 0 -or $loadFailed -or $isExampleLintFailed) { 1 } else { 0 }
    }.GetNewClosure()
}

<#
.SYNOPSIS
Makes Ubuntu's archive apt's only source, so the libraries a browser needs install from it alone.
#>
function Set-UbuntuArchiveSource {
    [CmdletBinding()]
    param()

    # Some of GitHub's Ubuntu runners leave ubuntu.sources empty, so apt reads only the packages Microsoft publishes, and
    # apt's update fails when any source it reads fails, so a source the libraries don't come from is set aside.
    bash -c @'
set -euo pipefail
sources=/etc/apt/sources.list.d/ubuntu.sources
if ! grep -qs -E 'archive\.ubuntu\.com|apt-mirrors\.txt' "$sources" /etc/apt/sources.list; then
    . /etc/os-release
    printf 'Types: deb\nURIs: http://azure.archive.ubuntu.com/ubuntu/\nSuites: %s %s-updates %s-backports %s-security\nComponents: main restricted universe multiverse\nSigned-By: /usr/share/keyrings/ubuntu-archive-keyring.gpg\n' \
        "$VERSION_CODENAME" "$VERSION_CODENAME" "$VERSION_CODENAME" "$VERSION_CODENAME" | sudo tee "$sources" > /dev/null
    echo "   apt's sources named no Ubuntu archive, so $sources now names azure.archive.ubuntu.com's $VERSION_CODENAME"
fi
aside=/etc/apt/sources-set-aside
for source in /etc/apt/sources.list.d/*; do
    if [ ! -e "$source" ] || [ "$source" = "$sources" ]; then
        continue
    fi
    sudo mkdir -p "$aside"
    sudo mv "$source" "$aside/"
    echo "   apt reads Ubuntu's archive alone, so $(basename "$source") is set aside in $aside"
done
'@

    if ($LASTEXITCODE -ne 0) {
        throw "Ubuntu's archive couldn't be made apt's only source, so the libraries WebKit needs can't be installed."
    }
}

# ── Change and reach ──────────────────────────────────────────────────────────

<#
.SYNOPSIS
Reads the repository's projects, each with its folder and the projects it references.

.DESCRIPTION
The projects are the ones Git knows of, tracked or not yet added, under src, tests and eng, so build output and ignored
folders are never read. A reference whose path a property names is left out, since it can't be read without evaluating
the project.

.PARAMETER Context
The build context.

.OUTPUTS
A dictionary from each project's full path to its folder, relative to the repository's root with forward slashes, and
the full paths of the projects it references.
#>
function Get-ProjectGraph {
    [CmdletBinding()]
    [OutputType([hashtable])]
    param([Parameter(Mandatory)] [psobject] $Context)

    $root = $Context.RepositoryRoot
    $graph = @{}
    $projects = @(git -C $root ls-files --cached --others --exclude-standard -- 'src/*.csproj' 'tests/*.csproj' 'eng/*.csproj')

    foreach ($relativePath in $projects) {
        $path = [System.IO.Path]::GetFullPath((Join-Path $root $relativePath))

        if (-not (Test-Path -LiteralPath $path -PathType Leaf)) {
            continue
        }

        $folder = Split-Path -Parent $path
        $references = @(foreach ($match in [regex]::Matches((Get-Content -LiteralPath $path -Raw), '<ProjectReference\s+Include="(?<path>[^"$]+)"')) {
                [System.IO.Path]::GetFullPath((Join-Path $folder ($match.Groups['path'].Value -replace '\\', '/')))
            })

        $graph[$path] = [pscustomobject]@{
            Folder     = ([System.IO.Path]::GetRelativePath($root, $folder) -replace '\\', '/') + '/'
            References = $references
        }
    }

    $graph
}

<#
.SYNOPSIS
Lists the repository's projects by their folders, the longest folder first, so the first whose folder holds a path is
the project nearest to it, as Get-PathOwner finds it.

.PARAMETER Graph
The repository's projects, as Get-ProjectGraph reads them.

.OUTPUTS
Each project's full path and its folder, relative to the repository's root with forward slashes and ending in one.
#>
function Get-ProjectFolder {
    [CmdletBinding()]
    [OutputType([psobject])]
    param([Parameter(Mandatory)] [hashtable] $Graph)

    @($Graph.GetEnumerator() | ForEach-Object { [pscustomobject]@{ Project = $_.Key; Folder = $_.Value.Folder } } | Sort-Object { $_.Folder.Length } -Descending)
}

<#
.SYNOPSIS
Finds the project a path belongs to: the nearest one whose folder holds it.

.PARAMETER ProjectFolder
The projects, longest folder first, as Get-ProjectFolder lists them, or any items with a Folder in that order.

.PARAMETER Path
The path, relative to the repository's root with forward slashes.

.OUTPUTS
The item of the project the path belongs to, or nothing where it lies outside every project.
#>
function Get-PathOwner {
    [CmdletBinding()]
    [OutputType([psobject])]
    param(
        [AllowEmptyCollection()] [object[]] $ProjectFolder = @(),
        [Parameter(Mandatory)] [string] $Path
    )

    foreach ($candidate in $ProjectFolder) {
        if ($Path.StartsWith($candidate.Folder, [System.StringComparison]::OrdinalIgnoreCase)) {
            return $candidate
        }
    }
}

# The files outside every project that the solution's build never reads: the documents, the workflows, the agents' and
# the editor's settings, the script tests, the task scripts, the build's own scripts, the examples, the sandbox, the
# licenses and the list of each package's files.
$script:UnbuiltPath = '^(docs|\.github|\.sandbox|\.claude|\.vscode|tests/scripts|scripts|examples)/|\.md$|^(LICENSE|NOTICE|\.gitignore|\.gitattributes|[^/]+\.code-workspace|dev-workflows\.json|build\.ps1|eng/package-files\.txt)$'

# Those the example hosts' checks read: the examples but for their documents, and the list of each package's files,
# which the examples' pack checks each package against.
$script:ExampleInputPath = '^examples/(?!.*\.md$)|^eng/package-files\.txt$'

<#
.SYNOPSIS
Lists the projects a set of projects is built from: each of them and every project it references, directly or through another.

.PARAMETER Graph
The repository's projects, as Get-ProjectGraph reads them.

.PARAMETER Project
The projects' full paths.

.OUTPUTS
The full paths of the projects, the ones given among them.
#>
function Get-ProjectClosure {
    [CmdletBinding()]
    [OutputType([string])]
    param(
        [Parameter(Mandatory)] [hashtable] $Graph,
        [Parameter(Mandatory)] [string[]] $Project
    )

    $reached = [System.Collections.Generic.HashSet[string]]::new([System.StringComparer]::OrdinalIgnoreCase)
    $pending = [System.Collections.Generic.Queue[string]]::new()

    foreach ($path in $Project) {
        $pending.Enqueue($path)
    }

    while ($pending.Count -gt 0) {
        $path = $pending.Dequeue()

        if ($reached.Add($path) -and $Graph.ContainsKey($path)) {
            foreach ($reference in $Graph[$path].References) {
                $pending.Enqueue($reference)
            }
        }
    }

    $reached
}

<#
.SYNOPSIS
Reads what the working tree holds now: the commit checked out, and each file that differs from it with its time and size.

.PARAMETER Context
The build context.

.OUTPUTS
The commit and a dictionary from each changed or new file's path, relative to the repository's root with forward
slashes, to its last write time and size, or to deleted where it is gone.
#>
function Get-WorkingTreeState {
    [CmdletBinding()]
    [OutputType([psobject])]
    param([Parameter(Mandatory)] [psobject] $Context)

    $root = $Context.RepositoryRoot
    $head = "$(git -C $root rev-parse HEAD)".Trim()
    $files = @{}
    $entries = "$(git -C $root status --porcelain=v1 -z --untracked-files=all)".Split([char]0, [System.StringSplitOptions]::RemoveEmptyEntries)

    for ($index = 0; $index -lt $entries.Count; $index++) {
        $entry = $entries[$index]
        $paths = @($entry.Substring(3))

        # A rename or a copy names the path it came from after the one it went to.
        if ($entry[0] -in 'R', 'C') {
            $index++
            $paths += $entries[$index]
        }

        foreach ($path in $paths) {
            $item = Get-Item -LiteralPath (Join-Path $root $path) -Force -ErrorAction SilentlyContinue
            $files[$path] = if ($item -is [System.IO.FileInfo]) { "$($item.LastWriteTimeUtc.Ticks):$($item.Length)" } elseif ($item) { 'folder' } else { 'deleted' }
        }
    }

    [pscustomobject]@{ Head = $head; Files = $files }
}

<#
.SYNOPSIS
Gives each changed file dated before the build on disk the current time.

.DESCRIPTION
A build compiles an input only where it's newer than the outputs it was built into, so a file put back with an earlier
time, as a copy keeping its source's time leaves it, would stay uncompiled while it reads as changed.
Where the time of the build on disk isn't known, every changed file is given the current time.

.PARAMETER Context
The build context.

.PARAMETER ChangedPath
The changed files, relative to the repository's root with forward slashes, as Get-ChangedPath lists them.

.PARAMETER BuiltAt
When the build on disk was made, in UTC ticks, as Get-BuildOnDiskTime tells it.

.OUTPUTS
The paths of the files given the current time.
#>
function Update-ChangedFileTime {
    [CmdletBinding(SupportsShouldProcess)]
    [OutputType([string[]])]
    param(
        [Parameter(Mandatory)] [psobject] $Context,
        [AllowNull()] [string[]] $ChangedPath,
        [AllowNull()] [Nullable[long]] $BuiltAt
    )

    $now = [DateTime]::UtcNow

    foreach ($path in $ChangedPath) {
        $item = Get-Item -LiteralPath (Join-Path $Context.RepositoryRoot $path) -Force -ErrorAction SilentlyContinue

        if ($item -is [System.IO.FileInfo] -and ($null -eq $BuiltAt -or $item.LastWriteTimeUtc.Ticks -lt $BuiltAt) -and $PSCmdlet.ShouldProcess($path, 'give the current time')) {
            $item.LastWriteTimeUtc = $now
            $path
        }
    }
}

<#
.SYNOPSIS
Lists the files that changed between two states of the working tree.

.DESCRIPTION
A file changed where the commits between the two states changed it, or where it differs from the commit in either state
and its time or size isn't what it was. Where the earlier state is unknown, or its commit can't be compared with the
later one, nothing is returned, which a caller reads as everything having changed.

.PARAMETER Context
The build context.

.PARAMETER Previous
The earlier state, as Get-WorkingTreeState reads it.

.PARAMETER Current
The later state.

.OUTPUTS
The changed files' paths, relative to the repository's root with forward slashes.
#>
function Get-ChangedPath {
    [CmdletBinding()]
    [OutputType([string[]])]
    param(
        [Parameter(Mandatory)] [psobject] $Context,
        [psobject] $Previous,
        [Parameter(Mandatory)] [psobject] $Current
    )

    if (-not $Previous -or -not $Previous.Head) {
        return $null
    }

    $changed = [System.Collections.Generic.HashSet[string]]::new([System.StringComparer]::Ordinal)

    if ($Previous.Head -ne $Current.Head) {
        $committed = @(git -C $Context.RepositoryRoot diff --name-only $Previous.Head $Current.Head 2>$null)

        if ($LASTEXITCODE -ne 0) {
            return $null
        }

        foreach ($path in $committed) {
            $null = $changed.Add($path)
        }
    }

    foreach ($path in $Current.Files.Keys) {
        if (-not $Previous.Files.ContainsKey($path) -or $Previous.Files[$path] -ne $Current.Files[$path]) {
            $null = $changed.Add($path)
        }
    }

    foreach ($path in $Previous.Files.Keys) {
        if (-not $Current.Files.ContainsKey($path)) {
            $null = $changed.Add($path)
        }
    }

    , [string[]]@($changed)
}

# ── The check loop ────────────────────────────────────────────────────────────

# The projects whose build the check loop keeps: the browser checks, the components host and the host the culture checks
# start, by the name each goes by in its state.
$script:LoopRoots = [ordered]@{ checks = 'BrowserChecks'; components = 'BrowserComponents'; host = 'BrowserHost' }

<#
.SYNOPSIS
Works out what the check loop builds for a set of changed files: the projects it keeps a build of that the files reach,
and whether they need restoring first.

.DESCRIPTION
A file inside a project reaches each kept project built from that project, directly or through another. A file outside
every project reaches none where nothing is built from it, as $script:UnbuiltPath lists them: the documents, the
workflows, the script tests, the task scripts, the build's own scripts, the examples, the list of each package's files
and the sandbox. Any other file outside a project, a build properties
file or the SDK's pin among them, reaches every kept project and asks for a restore, as a project file or a properties
or targets file inside a project does. A file every project's build reads, as Get-SharedBuildPath lists them, the
analyzers every trimmable library builds with among them, reaches every kept project too. Where the changed files
aren't known, every kept project is built and restored.

.PARAMETER Context
The build context.

.PARAMETER Graph
The repository's projects, as Get-ProjectGraph reads them.

.PARAMETER ChangedPath
The changed files, relative to the repository's root with forward slashes; none where they aren't known.

.OUTPUTS
The kept projects to build, by name, whether to restore, whether the browser checks' own project is the one project
changed, and why each kept project is built.
#>
function Get-CheckLoopBuild {
    [CmdletBinding()]
    [OutputType([psobject])]
    param(
        [Parameter(Mandatory)] [psobject] $Context,
        [Parameter(Mandatory)] [hashtable] $Graph,
        [AllowNull()] [string[]] $ChangedPath
    )

    $closures = [ordered]@{}

    foreach ($name in $script:LoopRoots.Keys) {
        $closures[$name] = @(Get-ProjectClosure -Graph $Graph -Project $Context.($script:LoopRoots[$name]))
    }

    if ($null -eq $ChangedPath) {
        return [pscustomobject]@{ Roots = @($closures.Keys); Restores = $true; IsChecksAlone = $false; Reasons = @('the loop has no build to compare with') }
    }

    $folders = Get-ProjectFolder -Graph $Graph
    $reached = [System.Collections.Generic.List[string]]::new()
    $changedProjects = [System.Collections.Generic.HashSet[string]]::new([System.StringComparer]::OrdinalIgnoreCase)
    $reasons = [System.Collections.Generic.List[string]]::new()
    $restores = $false

    $sharedBuildPaths = @(Get-SharedBuildPath -RepositoryRoot $Context.RepositoryRoot)

    foreach ($path in $ChangedPath) {
        if (Test-SharedBuildPath -SharedBuildPath $sharedBuildPaths -Path $path) {
            if ($path -match '\.(csproj|props|targets)$') {
                $restores = $true
            }

            $reasons.Add("$path, which every project's build reads, reaches every build")

            foreach ($name in $closures.Keys) {
                if (-not $reached.Contains($name)) { $reached.Add($name) }
            }

            continue
        }

        $owner = Get-PathOwner -ProjectFolder $folders -Path $path

        if (-not $owner) {
            if ($path -match $script:UnbuiltPath) {
                continue
            }

            $restores = $true
            $reasons.Add("$path, outside every project, reaches every build")

            foreach ($name in $closures.Keys) {
                if (-not $reached.Contains($name)) { $reached.Add($name) }
            }

            continue
        }

        $null = $changedProjects.Add($owner.Project)

        if ($path -match '\.(csproj|props|targets)$') {
            $restores = $true
        }

        foreach ($name in $closures.Keys) {
            if ($closures[$name] -contains $owner.Project -and -not $reached.Contains($name)) {
                $reached.Add($name)
                $reasons.Add("$name, built from $([System.IO.Path]::GetFileNameWithoutExtension($owner.Project)), which $path changed")
            }
        }
    }

    [pscustomobject]@{
        Roots         = @($reached)
        Restores      = $restores
        IsChecksAlone = -not $restores -and $changedProjects.Count -eq 1 -and $changedProjects.Contains($Context.BrowserChecks) -and $reached.Count -eq 1
        Reasons       = @($reasons)
    }
}

<#
.SYNOPSIS
Reads the check loop's state: the working tree its last build was made from and when that build ended, where each kept
project built to, the kept projects a change since reached that no run has needed built yet, and the components host it
keeps.

.PARAMETER Path
The state's file.

.OUTPUTS
The state, or nothing where the loop has none.
#>
function Read-CheckLoopState {
    [CmdletBinding()]
    [OutputType([psobject])]
    param([Parameter(Mandatory)] [string] $Path)

    if (-not (Test-Path -LiteralPath $Path -PathType Leaf)) {
        return
    }

    try {
        $state = Get-Content -LiteralPath $Path -Raw | ConvertFrom-Json -AsHashtable
    }
    catch {
        return
    }

    [pscustomobject]@{
        Built   = if ($state['built']) { [pscustomobject]@{ Head = $state['built']['head']; Files = $state['built']['files'] ?? @{} } } else { $null }
        BuiltAt = $state['builtAt']
        Targets = $state['targets'] ?? @{}
        Pending = @($state['pending'] ?? @())
        Host    = $state['host']
    }
}

<#
.SYNOPSIS
Writes the check loop's state.

.PARAMETER Path
The state's file.

.PARAMETER State
The state, as Read-CheckLoopState reads it.
#>
function Write-CheckLoopState {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)] [string] $Path,
        [Parameter(Mandatory)] [psobject] $State
    )

    $null = New-Item -ItemType Directory -Path (Split-Path -Parent $Path) -Force
    $built = if ($State.Built) { [ordered]@{ head = $State.Built.Head; files = $State.Built.Files } } else { $null }
    [ordered]@{ built = $built; builtAt = $State.BuiltAt; targets = $State.Targets; pending = @($State.Pending); host = $State.Host } | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath $Path
}

<#
.SYNOPSIS
Finds the components host the check loop keeps running, where it still runs and answers.

.PARAMETER KeptHost
The host as the loop's state records it: its process, when that process started and its address.

.OUTPUTS
The host's process, or nothing where the process is gone, is another that took its id, or doesn't answer.
#>
function Get-KeptHost {
    [CmdletBinding()]
    [OutputType([System.Diagnostics.Process])]
    param([AllowNull()] [hashtable] $KeptHost)

    if (-not $KeptHost) {
        return
    }

    $process = Get-Process -Id $KeptHost['pid'] -ErrorAction SilentlyContinue

    # A process id the system gave another process since is told apart by its start.
    if (-not $process -or $process.StartTime.ToUniversalTime().Ticks -ne [long]$KeptHost['started']) {
        return
    }

    try {
        $response = Invoke-WebRequest -Uri ("{0}_check/ready" -f $KeptHost['address']) -TimeoutSec 30 -SkipHttpErrorCheck
    }
    catch {
        return
    }

    if ($response.StatusCode -eq 200) {
        $process
    }
}

<#
.SYNOPSIS
Stops the components host the check loop keeps, where it still runs.

.PARAMETER KeptHost
The host as the loop's state records it.

.OUTPUTS
Whether a host was stopped.
#>
function Stop-KeptHost {
    [CmdletBinding(SupportsShouldProcess)]
    [OutputType([bool])]
    param([AllowNull()] [hashtable] $KeptHost)

    if (-not $KeptHost) {
        return $false
    }

    $process = Get-Process -Id $KeptHost['pid'] -ErrorAction SilentlyContinue

    # Only the process the loop started is stopped, never another that took its id since.
    if (-not $process -or $process.StartTime.ToUniversalTime().Ticks -ne [long]$KeptHost['started']) {
        return $false
    }

    if ($PSCmdlet.ShouldProcess("the components host at $($KeptHost['address'])", 'stop')) {
        # On Windows the process recorded is the shell the host runs under, so the host is waited for as well, until it has
        # let go of every file it held.
        $tree = @($process) + @(if ($IsWindows) {
                Get-CimInstance -ClassName Win32_Process -Filter "ParentProcessId=$($process.Id)" | ForEach-Object { Get-Process -Id $_.ProcessId -ErrorAction SilentlyContinue }
            })
        $process.Kill($true)

        foreach ($member in $tree) {
            $member.WaitForExit()
        }
    }

    $true
}

<#
.SYNOPSIS
Starts the components host from a copy of its build, and returns it once it answers.

.DESCRIPTION
The host runs from a copy of its build output, so a build while it runs writes over nothing it holds open. It listens
on a port the system chooses, which it writes, and stops itself once it has answered nothing for half an hour, so a
host the loop never stopped doesn't outlive its use. A host that exits or doesn't answer within a minute is stopped,
and what it wrote is thrown with the failure.

.PARAMETER Target
The folder the components host built to.

.PARAMETER HostsFolder
The folder the hosts run from, each start's copy in a folder of its own within it; a copy no host holds any more is
removed as the next starts.

.OUTPUTS
The host as the loop's state records it: its process, when that process started and its address.
#>
function Start-KeptHost {
    [CmdletBinding()]
    [OutputType([hashtable])]
    param(
        [Parameter(Mandatory)] [string] $Target,
        [Parameter(Mandatory)] [string] $HostsFolder
    )

    foreach ($earlier in @(Get-ChildItem -LiteralPath $HostsFolder -Directory -ErrorAction SilentlyContinue)) {
        Remove-Item -LiteralPath $earlier.FullName -Recurse -Force -ErrorAction SilentlyContinue
    }

    $folder = Join-Path $HostsFolder ([datetime]::UtcNow.ToString('yyyyMMdd-HHmmss-fff', [cultureinfo]::InvariantCulture))
    $null = New-Item -ItemType Directory -Path $folder -Force
    Copy-Item -Path (Join-Path $Target '*') -Destination $folder -Recurse
    $log = Join-Path $folder 'host.log'
    $variables = @{ ASPNETCORE_URLS = 'http://127.0.0.1:0'; ASPNETCORE_ENVIRONMENT = 'Production'; FORMA_BROWSER_IDLE_TIMEOUT = '00:30:00' }
    $previousVariables = @{}

    foreach ($name in $variables.Keys) {
        $previousVariables[$name] = [Environment]::GetEnvironmentVariable($name)
        [Environment]::SetEnvironmentVariable($name, $variables[$name])
    }

    # A process Windows starts with redirected output inherits every handle its parent can pass on, the output a caller of
    # the loop reads among them, which would then never end; the shell starts the host in a window of its own instead,
    # handing it no handle of the loop's, and writes what the host writes to the log.
    try {
        $process = if ($IsWindows) {
            Start-Process -FilePath $env:ComSpec -ArgumentList '/d', '/c', 'dotnet Forma.Blazor.Browser.Components.dll > host.log 2> host.errors.log' -WorkingDirectory $folder -WindowStyle Hidden -PassThru
        }
        else {
            Start-Process -FilePath 'dotnet' -ArgumentList 'Forma.Blazor.Browser.Components.dll' -WorkingDirectory $folder -RedirectStandardOutput $log -RedirectStandardError (Join-Path $folder 'host.errors.log') -PassThru
        }
    }
    finally {
        foreach ($name in $previousVariables.Keys) {
            [Environment]::SetEnvironmentVariable($name, $previousVariables[$name])
        }
    }
    $address = $null
    $answers = $false

    # Whatever ends the start before the host answers stops the host, so no host the loop hasn't recorded runs on.
    try {
        $deadline = [datetime]::UtcNow.AddMinutes(1)

        # The host writes the address it listens on, then that it has started, and then answers at its ready address.
        while (-not $address -and -not $process.HasExited -and [datetime]::UtcNow -lt $deadline) {
            $written = "$(Get-Content -LiteralPath $log -Raw -ErrorAction SilentlyContinue)"
            $listening = [regex]::Match($written, 'Now listening on: (?<address>http://\S+)')

            if ($listening.Success -and $written.Contains('Application started.', [System.StringComparison]::Ordinal)) {
                $address = "$($listening.Groups['address'].Value.TrimEnd('/'))/"
            }
            else {
                Start-Sleep -Milliseconds 100
            }
        }

        while ($address -and -not $answers -and -not $process.HasExited -and [datetime]::UtcNow -lt $deadline) {
            try {
                $answers = (Invoke-WebRequest -Uri "${address}_check/ready" -TimeoutSec 10 -SkipHttpErrorCheck).StatusCode -eq 200
            }
            catch {
                Start-Sleep -Milliseconds 100
            }
        }
    }
    finally {
        if (-not $answers -and -not $process.HasExited) {
            $process.Kill($true)
            $process.WaitForExit()
        }
    }

    if (-not $answers) {
        throw "The components host didn't start answering within a minute. It wrote:`n$(Get-Content -LiteralPath $log -Raw -ErrorAction SilentlyContinue)"
    }

    @{ pid = $process.Id; started = $process.StartTime.ToUniversalTime().Ticks; address = $address }
}

<#
.SYNOPSIS
Reruns the browser checks a filter selects against a components host kept running between runs, building and starting
again only what changed since the last run.

.DESCRIPTION
The loop keeps a build of the browser checks, of the components host and of the host the culture checks start, and
the components host itself, running between runs; each run builds what changed since the loop's last build and runs
the checks against what it keeps, so a run after a change to a check builds that check's project alone and a run after
no change builds nothing.

What changed is read from Git: the commits since the last build and every file that differs from its commit and isn't
as it was then. A file reaches each kept project built from the project it belongs to, and a file outside every project
that a build reads reaches all of them, as Get-CheckLoopBuild sets out. A change to the browser checks' own project
alone builds that project without its references and without restoring; any other change builds the kept projects it
reaches, together, through a solution filter, and restores where a project, properties or targets file changed. The
first run, or a run whose last build can't be compared with the working tree, builds all three.

The components host runs from a copy of its build, on a port the system chooses, and is started again where its build
changed, its process is gone or it doesn't answer; it stops itself once it has answered nothing for half an hour. The
checks start everything else as in any run: the browsers, a host the culture checks start, from the loop's build.
-Stop stops the host now.

The checks run as the browser step runs them, their results under the loop's results folder, one folder for each run.
A filter selecting a check the loop doesn't serve, one reading a published host, the examples or a web view, is
refused before any check runs, naming browser.ps1, which serves them; so is a filter that selects no check. One run of
the loop holds the repository's loop at a time.

.PARAMETER Context
The build context.

.PARAMETER Filter
The checks to run, as dotnet test takes a filter.

.PARAMETER Early
Also runs the component checks' early runs.

.PARAMETER Visible
Opens a visible browser window rather than a headless one.

.PARAMETER Times
Repeats the checks, continuing past a failure.

.PARAMETER Stop
Stops the components host the loop keeps, and does no more.

.OUTPUTS
The step's result.
#>
function Invoke-CheckLoop {
    [CmdletBinding(SupportsShouldProcess)]
    [OutputType([psobject])]
    param(
        [Parameter(Mandatory)] [psobject] $Context,
        [string] $Filter,
        [switch] $Early,
        [switch] $Visible,
        [ValidateRange(1, 10000)] [int] $Times = 1,
        [switch] $Stop
    )

    $loopOutput = $Context.LoopOutput
    $statePath = Join-Path $loopOutput 'state.json'
    $readState = ${function:Read-CheckLoopState}
    $writeState = ${function:Write-CheckLoopState}
    $stopKeptHost = ${function:Stop-KeptHost}

    if ($Stop) {
        if ($Filter -or $Early -or $Visible -or $Times -ne 1) {
            throw '-Stop stops the components host the loop keeps, and has nothing to say about a run.'
        }

        return Invoke-BuildStep -Name 'loop' -Target $statePath -Description 'stop the components host the check loop keeps' -WhatIf:$WhatIfPreference -Command {
            $state = & $readState -Path $statePath
            $stopped = $state -and (& $stopKeptHost -KeptHost $state.Host)
            Write-Host $(if ($stopped) { "   stopped the components host at $($state.Host['address'])" } else { '   the loop keeps no components host running' })

            if ($state) {
                $state.Host = $null
                & $writeState -Path $statePath -State $state
            }
        }.GetNewClosure()
    }

    if (-not $Filter) {
        throw 'The loop reruns the checks a filter selects; browser.ps1 runs them all.'
    }

    $root = $Context.RepositoryRoot
    $checks = $Context.BrowserChecks
    $hostsFolder = Join-Path $loopOutput 'hosts'
    $resultsOutput = Join-Path $loopOutput 'results'
    $temporaryFolder = $Context.TemporaryFolder
    $isEarly = $Early.IsPresent
    $isVisible = $Visible.IsPresent
    $runs = $Times
    $projects = [ordered]@{}

    foreach ($name in $script:LoopRoots.Keys) {
        $projects[$name] = $Context.($script:LoopRoots[$name])
    }

    $getProjectGraph = ${function:Get-ProjectGraph}
    $getWorkingTreeState = ${function:Get-WorkingTreeState}
    $getChangedPath = ${function:Get-ChangedPath}
    $updateChangedFileTime = ${function:Update-ChangedFileTime}
    $getBuildOnDiskTime = ${function:Get-BuildOnDiskTime}
    $getCheckLoopBuild = ${function:Get-CheckLoopBuild}
    $getBrowserCheckMap = ${function:Get-BrowserCheckMap}
    $testLoopServedCheck = ${function:Test-LoopServedCheck}
    $getKeptHost = ${function:Get-KeptHost}
    $startKeptHost = ${function:Start-KeptHost}
    $writeBuildPhase = ${function:Write-BuildPhase}
    $convertXunitReport = ${function:ConvertFrom-XunitReport}
    $getBrowserCheckOutcome = ${function:Get-BrowserCheckOutcome}
    $writeCheckOutcome = ${function:Write-CheckOutcome}

    # Each run, from its build to its checks' end, is a heavy run of the tooling of the Dev-Workflows release the
    # repository follows, which starts once the machine has room. The host kept between runs is part of none.
    $importDevWorkflowsModule = ${function:Import-DevWorkflowsModule}

    $description = "dotnet build what the browser checks, the components host and the host the culture checks start are built from that changed since the loop's last build, start the components host from a copy of that build where its build changed or it isn't answering and keep it running between runs, then run the checks filtered by $Filter against it, as a heavy run that starts once the machine has room"

    if ($isEarly) {
        $description += ", with the component checks' early runs"
    }

    if ($isVisible) {
        $description += ', in a visible browser window'
    }

    if ($runs -gt 1) {
        $description += ", $runs times"
    }

    Invoke-BuildStep -Name 'loop' -Target $checks -Description $description -WhatIf:$WhatIfPreference -Command {
        $null = New-Item -ItemType Directory -Path $loopOutput -Force

        # One run holds the loop at a time, since two would build and start the same host over each other.
        try {
            $lock = [System.IO.File]::Open((Join-Path $loopOutput 'loop.lock'), 'OpenOrCreate', 'ReadWrite', 'None')
        }
        catch [System.IO.IOException] {
            throw "Another run of the loop holds $loopOutput; let it finish."
        }

        try {
            $devWorkflowsModule = & $importDevWorkflowsModule -RepositoryRoot $root
        }
        catch {
            $lock.Dispose()
            throw
        }

        try {
            & $devWorkflowsModule.ExportedCommands['Invoke-HeavyRun'] {
                & $writeBuildPhase -Name 'reading what changed since the last build'
                $state = & $readState -Path $statePath

                if (-not $state) {
                    $state = [pscustomobject]@{ Built = $null; BuiltAt = $null; Targets = @{}; Pending = @(); Host = $null }
                }

                $graph = & $getProjectGraph -Context $Context
                $current = & $getWorkingTreeState -Context $Context
                $changed = & $getChangedPath -Context $Context -Previous $state.Built -Current $current

                # A changed file dated before the build on disk, the loop's last or a later Release build's, is given the current
                # time, so the build compiles it, and the tree is read again to record that time.
                if (@($changed).Count -gt 0 -and @(& $updateChangedFileTime -Context $Context -ChangedPath $changed -BuiltAt (& $getBuildOnDiskTime -Context $Context -Configuration 'Release' -BuiltAt $state.BuiltAt)).Count -gt 0) {
                    $current = & $getWorkingTreeState -Context $Context
                }

                $plan = & $getCheckLoopBuild -Context $Context -Graph $graph -ChangedPath $changed

                # What a change since reached waits to be built until a run needs it, and a kept project is built once at least.
                $pending = [System.Collections.Generic.List[string]]::new()

                foreach ($name in @($plan.Roots) + @($state.Pending) + @($projects.Keys | Where-Object { -not $state.Targets[$_] })) {
                    if (-not $pending.Contains($name)) { $pending.Add($name) }
                }

                foreach ($reason in $plan.Reasons) {
                    Write-Host "   $reason"
                }

                $restore = @(if (-not $plan.Restores) { '--no-restore' })
                $buildFilter = Join-Path $temporaryFolder 'loop.slnf'
                $solution = Join-Path $root 'Forma.slnx'
                $build = {
                    param([string[]] $Names, [switch] $Alone)

                    if ($Alone) {
                        # The checks' project alone builds in one process, which reads its references' outputs without starting
                        # a build process for each, as a build of several projects does.
                        & $writeBuildPhase -Name "building the browser checks' project alone"
                        dotnet build $projects['checks'] -c Release --nologo -v:q -m:1 @restore -p:BuildProjectReferences=false | Out-Host
                    }
                    else {
                        & $writeBuildPhase -Name "building $($Names -join ', ')"
                        $null = New-Item -ItemType Directory -Path $temporaryFolder -Force
                        [ordered]@{ solution = [ordered]@{ path = $solution; projects = @($Names | ForEach-Object { [System.IO.Path]::GetRelativePath($root, $projects[$_]) }) } } | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath $buildFilter
                        # What a change reaches builds in one process too, unless the build restores, as a first build does, which
                        # compiles every project. One process compiles the localization's build tasks once, where each process of a
                        # parallel build compiles them again and evaluates the projects again, so the projects a change leaves up to
                        # date take longer to confirm in parallel than one process takes to build what the change reached.
                        $processes = @(if (-not $plan.Restores) { '-m:1' })
                        dotnet build $buildFilter -c Release --nologo -v:q @processes @restore | Out-Host
                    }

                    # The build's lines go to the host, so what the block answers is whether it built, and a failed build stops the loop.
                    if ($LASTEXITCODE -ne 0) {
                        return $false
                    }

                    foreach ($name in $Names) {
                        if (-not $state.Targets[$name] -or $plan.Restores) {
                            $state.Targets[$name] = "$(dotnet msbuild $projects[$name] -getProperty:TargetDir -p:Configuration=Release)".Trim()
                        }

                        $null = $pending.Remove($name)
                    }

                    $true
                }

                # The checks are built first, so the checks a filter selects are listed off their build.
                if ($pending.Count -eq 0) {
                    Write-Host '   nothing the checks or their hosts are built from changed since the last build'
                }

                if ($pending.Contains('checks') -and -not (& $build -Names @('checks') -Alone:([bool]($plan.IsChecksAlone -and $state.Targets['checks'])))) {
                    return
                }

                $checksAssembly = Join-Path $state.Targets['checks'] 'Forma.Blazor.Browser.Tests.dll'

                # The checks the filter selects are listed first, so one the loop doesn't serve is refused before any host builds.
                & $writeBuildPhase -Name 'listing the checks the filter selects'
                $listed = @(dotnet $checksAssembly -list tests -preEnumerateTheories -filterVSTest $Filter 2>&1 | ForEach-Object { "$_" })

                if ($LASTEXITCODE -ne 0) {
                    $listed | Write-Host
                    return
                }

                $selected = @($listed | Where-Object { $_.Trim() -and $_ -notmatch '^xUnit\.net ' } | ForEach-Object { $_.Trim() })

                if ($selected.Count -eq 0) {
                    throw "The filter $Filter selects no browser check."
                }

                # What each method selected opens is read off the checks' sources, and Test-LoopServedCheck tells whether the loop
                # serves it in the row selected; a method the sources don't give is told by its row alone.
                $map = @{}

                foreach ($check in @(& $getBrowserCheckMap -Context $Context)) {
                    $map[$check.FullName] = $check
                }

                $selectedClasses = @{}
                $unserved = [System.Collections.Generic.List[string]]::new()

                foreach ($name in $selected) {
                    $method = $name.Split('(', 2)[0]
                    $className = $method.Substring(0, [Math]::Max(0, $method.LastIndexOf('.')))
                    $methodName = $method.Substring($method.LastIndexOf('.') + 1)
                    $runtime = if ($name -match 'runtime: "(?<runtime>[^"]*)"') { $Matches['runtime'] } else { '' }
                    $check = $map[$className]
                    $selectedClasses[$className] = $check
                    $read = if ($check -and $check.Checks.ContainsKey($methodName)) { $check.Checks[$methodName] }
                    $isServed = if ($read) { & $testLoopServedCheck -Check $read -Runtime $runtime } else { $runtime -notin 'webview', 'android' }

                    if (-not $isServed) {
                        $unserved.Add($name)
                    }
                }

                if ($unserved.Count -gt 0) {
                    throw "The loop doesn't serve $($unserved.Count) of the checks the filter selects, which read a published host, the examples or a web view; browser.ps1 runs them:`n   $(($unserved | Select-Object -First 10) -join "`n   ")"
                }

                # The hosts are built where a check selected opens them, every one where a class selected isn't read.
                $needed = @(foreach ($name in 'components', 'host') {
                        if (@($selectedClasses.Values | Where-Object { -not $_ -or $_.Hosts.Contains($name) }).Count -gt 0) { $name }
                    })
                $hostsBuilt = @($pending | Where-Object { $_ -in $needed })

                if ($hostsBuilt.Count -gt 0 -and -not (& $build -Names $hostsBuilt)) {
                    return
                }

                foreach ($name in @($pending | Where-Object { $_ -ne 'checks' })) {
                    Write-Host "   $name waits to be built until a check this loop runs opens it"
                }

                $state.Built = $current
                $state.BuiltAt = [DateTime]::UtcNow.Ticks
                $state.Pending = @($pending)
                & $writeState -Path $statePath -State $state

                # The components host is started again where its build changed, and wherever it no longer runs or answers; it is
                # started where a check selected opens it.
                if ($needed -contains 'components') {
                    $keptProcess = if ($hostsBuilt -notcontains 'components') { & $getKeptHost -KeptHost $state.Host }

                    if (-not $keptProcess) {
                        $null = & $stopKeptHost -KeptHost $state.Host
                        & $writeBuildPhase -Name 'starting the components host'
                        $state.Host = & $startKeptHost -Target $state.Targets['components'] -HostsFolder $hostsFolder
                        & $writeState -Path $statePath -State $state
                    }

                    Write-Host "   the components host answers at $($state.Host['address'])"
                }
                # WebKit, Playwright's own build of it, is installed once for the driver the checks carry.
                $browsers = Get-Content -LiteralPath (Join-Path $state.Targets['checks'] '.playwright' 'package' 'browsers.json') -Raw | ConvertFrom-Json
                $webKitRevision = @($browsers.browsers | Where-Object { $_.name -eq 'webkit' })[0].revision
                $browserCache = if ($env:PLAYWRIGHT_BROWSERS_PATH) { $env:PLAYWRIGHT_BROWSERS_PATH } elseif ($IsWindows) { Join-Path $env:LOCALAPPDATA 'ms-playwright' } elseif ($IsMacOS) { Join-Path $HOME 'Library' 'Caches' 'ms-playwright' } else { Join-Path $HOME '.cache' 'ms-playwright' }

                if (-not (Test-Path -LiteralPath (Join-Path $browserCache "webkit-$webKitRevision"))) {
                    & $writeBuildPhase -Name 'installing WebKit'
                    pwsh -NoProfile -File (Join-Path $state.Targets['checks'] 'playwright.ps1') install webkit

                    if ($LASTEXITCODE -ne 0) {
                        return
                    }
                }

                # Firefox, Playwright's own build of it, is installed once too, where a check selected opens it.
                $firefoxRevision = @($browsers.browsers | Where-Object { $_.name -eq 'firefox' })[0].revision

                if (@($selected | Where-Object { $_ -match 'engine: "firefox"' }).Count -gt 0 -and -not (Test-Path -LiteralPath (Join-Path $browserCache "firefox-$firefoxRevision"))) {
                    & $writeBuildPhase -Name 'installing Firefox'
                    pwsh -NoProfile -File (Join-Path $state.Targets['checks'] 'playwright.ps1') install firefox

                    if ($LASTEXITCODE -ne 0) {
                        return
                    }
                }

                if (Test-Path -LiteralPath $resultsOutput) {
                    Remove-Item -LiteralPath $resultsOutput -Recurse -Force
                }

                $variables = @{
                    FORMA_BROWSER_HOST                = $state.Targets['host']
                    FORMA_BROWSER_COMPONENTS          = $state.Targets['components']
                    FORMA_BROWSER_COMPONENTS_ADDRESS  = if ($state.Host) { $state.Host['address'] } else { $null }
                    FORMA_BROWSER_EARLY               = if ($isEarly) { '1' } else { $null }
                    FORMA_BROWSER_VISIBLE             = if ($isVisible) { '1' } else { $null }
                }
                $previousVariables = @{}

                foreach ($name in $variables.Keys) {
                    $previousVariables[$name] = [Environment]::GetEnvironmentVariable($name)
                    [Environment]::SetEnvironmentVariable($name, $variables[$name])
                }

                $failedRuns = 0

                try {
                    for ($run = 1; $run -le $runs; $run++) {
                        $runResults = Join-Path $resultsOutput "run-$run"
                        $null = New-Item -ItemType Directory -Path $runResults -Force
                        & $writeBuildPhase -Name $(if ($runs -gt 1) { "the component checks, run $run of $runs" } else { 'the component checks' })
                        dotnet $checksAssembly -preEnumerateTheories -filterVSTest $Filter -reporter json -noColor -result-ctrf (Join-Path $runResults 'checks.json') | & $convertXunitReport -Suite 'checks'

                        if ($LASTEXITCODE -ne 0) {
                            $failedRuns++
                        }
                    }
                }
                finally {
                    foreach ($name in $previousVariables.Keys) {
                        [Environment]::SetEnvironmentVariable($name, $previousVariables[$name])
                    }
                }

                $outcome = & $getBrowserCheckOutcome -Path $resultsOutput -RunCount $runs -ExpectedResult @('checks.json') -Filter $Filter
                & $writeCheckOutcome -Outcome $outcome -RunCount $runs
                $global:LASTEXITCODE = if ($failedRuns -gt 0 -or $outcome.FailingChecks.Count -gt 0 -or $outcome.MissingResults.Count -gt 0) { 1 } else { 0 }
            }
        }
        finally {
            $lock.Dispose()
        }
    }.GetNewClosure()
}

# ── Affected checks ───────────────────────────────────────────────────────────

<#
.SYNOPSIS
Lists the files a change set changed: its commits since it left a base, and what the working tree holds beside them.

.PARAMETER Context
The build context.

.PARAMETER Base
The commit or branch the change set left, dev by default; the change set is what HEAD and the working tree hold since
their common ancestor with it.

.OUTPUTS
The changed files' paths, relative to the repository's root with forward slashes.
#>
function Get-ChangeSetPath {
    [CmdletBinding()]
    [OutputType([string])]
    param(
        [Parameter(Mandatory)] [psobject] $Context,
        [Parameter(Mandatory)] [string] $Base
    )

    $root = $Context.RepositoryRoot
    $ancestor = Get-ChangeSetAncestor -Context $Context -Base $Base
    @(git -C $root -c core.quotePath=false diff --name-only $ancestor) + @(git -C $root -c core.quotePath=false ls-files --others --exclude-standard) | Where-Object { $_ } | Sort-Object -Unique
}

<#
.SYNOPSIS
Reads the commit a change set left its base at: the common ancestor of HEAD and the base.

.PARAMETER Context
The build context.

.PARAMETER Base
The commit or branch the change set left.

.OUTPUTS
The common ancestor's SHA.
#>
function Get-ChangeSetAncestor {
    [CmdletBinding()]
    [OutputType([string])]
    param(
        [Parameter(Mandatory)] [psobject] $Context,
        [Parameter(Mandatory)] [string] $Base
    )

    $ancestor = "$(git -C $Context.RepositoryRoot merge-base $Base HEAD 2>$null)".Trim()

    if ($LASTEXITCODE -ne 0 -or -not $ancestor) {
        throw "No common ancestor of $Base and HEAD was found; name the base the change set left with -Base."
    }

    $ancestor
}

<#
.SYNOPSIS
Lists the root build properties file where a change set changed it in its version alone.

.DESCRIPTION
The root Directory.Build.props declares the version every package ships at. Its change is its version alone where
every line the change set adds or removes in it, since its common ancestor with the base, sets Version, VersionPrefix
or VersionSuffix. The packages carry that version, and nothing else the build makes reads it.

.PARAMETER Context
The build context.

.PARAMETER Base
The commit or branch the change set left.

.PARAMETER ChangedPath
The change set's files, as Get-ChangeSetPath lists them.

.OUTPUTS
Directory.Build.props, where its change is its version alone.
#>
function Get-VersionOnlyChangePath {
    [CmdletBinding()]
    [OutputType([string])]
    param(
        [Parameter(Mandatory)] [psobject] $Context,
        [Parameter(Mandatory)] [string] $Base,
        [AllowEmptyCollection()] [string[]] $ChangedPath = @()
    )

    $root = $Context.RepositoryRoot
    $ancestor = Get-ChangeSetAncestor -Context $Context -Base $Base

    foreach ($path in @($ChangedPath | Where-Object { $_ -ceq 'Directory.Build.props' })) {
        $diff = @(git -C $root diff --unified=0 --no-color --no-ext-diff $ancestor -- $path)

        if ($LASTEXITCODE -ne 0) {
            throw "git couldn't compare $path with $Base's common ancestor, $ancestor."
        }

        # The changed lines are those after the first hunk's header, past the file's own header.
        $isInHunks = $false
        $changed = [System.Collections.Generic.List[string]]::new()

        foreach ($line in $diff) {
            if ($line.StartsWith('@@')) { $isInHunks = $true }
            elseif ($isInHunks -and $line -match '^[+-]') { $changed.Add($line) }
        }

        if ($changed.Count -gt 0 -and @($changed | Where-Object { $_ -notmatch '^[+-]\s*<(?<name>Version|VersionPrefix|VersionSuffix)>[^<]*</\k<name>>\s*$' }).Count -eq 0) {
            $path
        }
    }
}

<#
.SYNOPSIS
Lists the files of the repository's that every project's build reads: those the root build files import, those an
import reads beside it, and the projects the root build files reference.

.DESCRIPTION
Reads the root Directory.Build.props and Directory.Build.targets for each Import whose project is a path under the
repository, named from $(MSBuildThisFileDirectory), and each imported file for every file it names from its own
$(MSBuildThisFileDirectory), as a task's code or a template it reads. An import a property names in whole is left out,
since it names no file of the repository's.

A project the root build files reference from $(MSBuildThisFileDirectory), as the analyzers every trimmable library
builds with, is built into the projects it's added to, so its folder and the folder of each project it references in
turn are listed too, each ending in a slash, which stands for every file under it.

.PARAMETER RepositoryRoot
The repository's root.

.OUTPUTS
Each file's path, and each project's folder ending in a slash, relative to the repository's root with forward slashes.
#>
function Get-SharedBuildPath {
    [CmdletBinding()]
    [OutputType([string])]
    param([Parameter(Mandatory)] [string] $RepositoryRoot)

    $relativeTo = { param($Path) [System.IO.Path]::GetRelativePath($RepositoryRoot, $Path) -replace '\\', '/' }

    $rootFiles = @(foreach ($name in 'Directory.Build.props', 'Directory.Build.targets') {
            $file = Join-Path $RepositoryRoot $name
            if (Test-Path -LiteralPath $file -PathType Leaf) { [System.IO.File]::ReadAllText($file) }
        })

    $imports = foreach ($text in $rootFiles) {
        foreach ($match in [regex]::Matches($text, '<Import\s+Project="\$\(MSBuildThisFileDirectory\)(?<path>[^"$]+)"')) {
            [System.IO.Path]::GetFullPath((Join-Path $RepositoryRoot ($match.Groups['path'].Value -replace '\\', '/')))
        }
    }

    # The projects the root build files reference, and each project those reference in turn.
    $projects = [System.Collections.Generic.HashSet[string]]::new([System.StringComparer]::OrdinalIgnoreCase)
    $pending = [System.Collections.Generic.Queue[string]]::new()

    foreach ($text in $rootFiles) {
        foreach ($match in [regex]::Matches($text, '<ProjectReference\s+Include="\$\(MSBuildThisFileDirectory\)(?<path>[^"$]+)"')) {
            $pending.Enqueue([System.IO.Path]::GetFullPath((Join-Path $RepositoryRoot ($match.Groups['path'].Value -replace '\\', '/'))))
        }
    }

    while ($pending.Count -gt 0) {
        $project = $pending.Dequeue()

        if ($projects.Add($project) -and (Test-Path -LiteralPath $project -PathType Leaf)) {
            foreach ($match in [regex]::Matches([System.IO.File]::ReadAllText($project), '<ProjectReference\s+Include="(?<path>[^"$]+)"')) {
                $pending.Enqueue([System.IO.Path]::GetFullPath((Join-Path (Split-Path -Parent $project) ($match.Groups['path'].Value -replace '\\', '/'))))
            }
        }
    }

    @(foreach ($project in $projects) {
            "$(& $relativeTo (Split-Path -Parent $project))/"
        }

        foreach ($import in @($imports)) {
            & $relativeTo $import

            if (Test-Path -LiteralPath $import -PathType Leaf) {
                $folder = Split-Path -Parent $import

                foreach ($match in [regex]::Matches([System.IO.File]::ReadAllText($import), '\$\(MSBuildThisFileDirectory\)(?<path>[^"''$<>()\s]+)')) {
                    & $relativeTo ([System.IO.Path]::GetFullPath((Join-Path $folder ($match.Groups['path'].Value -replace '\\', '/'))))
                }
            }
        }) | Sort-Object -Unique
}

<#
.SYNOPSIS
Tells whether every project's build reads a file: whether it's one of the files Get-SharedBuildPath lists, or lies under
one of the folders it lists.

.PARAMETER SharedBuildPath
The files and folders every project's build reads, as Get-SharedBuildPath lists them.

.PARAMETER Path
The file's path, relative to the repository's root with forward slashes.

.OUTPUTS
Whether every project's build reads the file.
#>
function Test-SharedBuildPath {
    [CmdletBinding()]
    [OutputType([bool])]
    param(
        [AllowEmptyCollection()] [string[]] $SharedBuildPath = @(),
        [Parameter(Mandatory)] [string] $Path
    )

    foreach ($shared in $SharedBuildPath) {
        if ($Path -eq $shared -or ($shared.EndsWith('/') -and $Path.StartsWith($shared, [System.StringComparison]::OrdinalIgnoreCase))) {
            return $true
        }
    }

    $false
}

<#
.SYNOPSIS
Lists the solution's projects under src that pack, each with its package's id and its folder.

.DESCRIPTION
A project packs where the solution holds it, it lies under src, its name starts with Forma., and its project file
doesn't set IsPackable to false. Its package is named formaui-net.X for its project Forma.X.

.PARAMETER Context
The build context.

.OUTPUTS
Each project, by its package's id, its project file's full path and its folder, the longest folder first, so a file is
given to the project nearest to it.
#>
function Get-PackedProject {
    [CmdletBinding()]
    [OutputType([psobject])]
    param([Parameter(Mandatory)] [psobject] $Context)

    $solutionFolder = Split-Path -Parent $Context.Solution
    $solutionProjects = [System.Collections.Generic.HashSet[string]]::new([string[]]@(([xml][System.IO.File]::ReadAllText($Context.Solution)).SelectNodes('//Project') | ForEach-Object { [System.IO.Path]::GetFullPath((Join-Path $solutionFolder ($_.Path -replace '\\', '/'))) }), [System.StringComparer]::OrdinalIgnoreCase)
    (Get-ProjectGraph -Context $Context).GetEnumerator() |
        Where-Object { $solutionProjects.Contains($_.Key) -and $_.Value.Folder.StartsWith('src/', [System.StringComparison]::Ordinal) -and [System.IO.Path]::GetFileNameWithoutExtension($_.Key).StartsWith('Forma.', [System.StringComparison]::Ordinal) -and [System.IO.File]::ReadAllText($_.Key) -notmatch '<IsPackable>\s*false\s*</IsPackable>' } |
        ForEach-Object { [pscustomobject]@{ PackageId = "formaui-net.$([System.IO.Path]::GetFileNameWithoutExtension($_.Key).Substring(6))"; Project = $_.Key; Folder = $_.Value.Folder } } |
        Sort-Object { $_.Folder.Length } -Descending
}

<#
.SYNOPSIS
Lists the packages whose files a change set can change, each with why.

.DESCRIPTION
A package is a project's under src that the solution holds and that packs, named formaui-net.X for its project
Forma.X; the examples' pack makes these and compares their files with eng/package-files.txt. A change set can change a
package's files where it changes the project's file or a properties or targets file in its folder, however it changes
it; where it adds, removes or renames any other file in its folder but C# or Razor code that compiles, code under a
build folder shipping as a file; and where it changes the package's files in eng/package-files.txt.

.PARAMETER Context
The build context.

.PARAMETER Base
The commit or branch the change set left.

.OUTPUTS
Each package, by its id, its project's full path and the reason it was chosen.
#>
function Get-ChangedPackage {
    [CmdletBinding()]
    [OutputType([psobject])]
    param(
        [Parameter(Mandatory)] [psobject] $Context,
        [Parameter(Mandatory)] [string] $Base
    )

    $root = $Context.RepositoryRoot
    $ancestor = Get-ChangeSetAncestor -Context $Context -Base $Base
    $statuses = @(git -C $root -c core.quotePath=false diff --name-status --find-renames $ancestor)

    if ($LASTEXITCODE -ne 0) {
        throw "git couldn't list the files changed since $Base's common ancestor, $ancestor."
    }

    # Each path changed, whether it was added, removed or renamed, a rename by both its paths, and each file Git doesn't
    # track yet, as added.
    $touched = @(
        foreach ($status in $statuses) {
            $fields = $status -split "`t"

            foreach ($changedPath in @($fields | Select-Object -Skip 1)) {
                [pscustomobject]@{ Path = $changedPath; IsMoved = $fields[0] -match '^[ADR]' }
            }
        }

        foreach ($untrackedPath in @(git -C $root -c core.quotePath=false ls-files --others --exclude-standard)) {
            [pscustomobject]@{ Path = $untrackedPath; IsMoved = $true }
        }
    ) | Where-Object { $_.Path -and $_.Path -notmatch '(^|/)(bin|obj)/' }

    $packed = @(Get-PackedProject -Context $Context)
    $chosen = [ordered]@{}

    foreach ($item in $touched) {
        $owner = Get-PathOwner -ProjectFolder $packed -Path $item.Path

        if (-not $owner -or $chosen.Contains($owner.PackageId)) {
            continue
        }

        $inProject = $item.Path.Substring($owner.Folder.Length)
        $projectName = [System.IO.Path]::GetFileNameWithoutExtension($owner.Project)
        $isBuildFile = $inProject -match '\.(csproj|props|targets)$'
        $isCompiledCode = $inProject -match '\.(cs|razor)$' -and $inProject -cnotmatch '(^|/)build[^/]*/'

        if ($isBuildFile) {
            $chosen[$owner.PackageId] = [pscustomobject]@{ PackageId = $owner.PackageId; Project = $owner.Project; Reason = "$($item.Path), which says what $projectName packs, changed" }
        }
        elseif ($item.IsMoved -and -not $isCompiledCode) {
            $chosen[$owner.PackageId] = [pscustomobject]@{ PackageId = $owner.PackageId; Project = $owner.Project; Reason = "$($item.Path) was added, removed or renamed in $projectName" }
        }
    }

    $list = 'eng/package-files.txt'

    if (@(git -C $root -c core.quotePath=false diff --name-only $ancestor -- $list).Count -gt 0) {
        $before = Read-PackageFileList -Text "$(git -C $root show "$($ancestor):$list" 2>$null | Out-String)"
        $after = Read-PackageFileList -Text $(if (Test-Path -LiteralPath (Join-Path $root $list)) { [System.IO.File]::ReadAllText((Join-Path $root $list)) } else { '' })

        foreach ($id in @($before.Keys) + @($after.Keys) | Sort-Object -Unique) {
            $listedBefore = if ($before.Contains($id)) { @($before[$id]) -join "`n" } else { $null }
            $listedAfter = if ($after.Contains($id)) { @($after[$id]) -join "`n" } else { $null }
            $owner = $packed | Where-Object PackageId -EQ $id | Select-Object -First 1

            if ($listedBefore -cne $listedAfter -and $owner -and -not $chosen.Contains($id)) {
                $chosen[$id] = [pscustomobject]@{ PackageId = $id; Project = $owner.Project; Reason = "its files in $list changed" }
            }
        }
    }

    $chosen.Values
}

<#
.SYNOPSIS
Reads what each browser check opens, off the checks' sources: the hosts it starts and the check pages it opens.

.DESCRIPTION
A check is a class whose own members include a fact or a theory. What a class opens is read member by member: each
member of every class of the checks' project opens what its body opens and what each member it calls does, outward, a
call read by its name, qualified by its class, by a class a using directive brings in, or within its own class and the
classes around it. A body opens a host where it names one of the fixture's members after a dot, each address member
starting the host its start method names, the islands host for a page opened without an address, the applications a web
view or an Android device runs, and a host's publish read as files; or where it reads the variable the browser step
names a web view's publish, an Android build or a publish in. A body opens the check pages its string literals give
the paths of, an interpolated address's path before its query among them, matched against the paths the check pages
answer at, and a check that opens a page by a path none of what it calls gives, or reads every page, may open any. A
theory has a web view's row where the set of rows its member data names, resolved as a call is, tags a row's runtime as
the web view.

.PARAMETER Context
The build context.

.OUTPUTS
Each check: its short name, its full name, its file, the hosts it opens (components, host, full, examples, webview,
android, or published where it reads a host's publish as files), the paths of the pages it opens, whether it may open
any page, and each of its facts and theories by its method's name, with the hosts that method opens and whether its
rows are the runtimes and whether one of its rows is tagged as a web view's runtime.
#>
function Get-BrowserCheckMap {
    [CmdletBinding()]
    [OutputType([psobject])]
    param([Parameter(Mandatory)] [psobject] $Context)

    $root = $Context.RepositoryRoot
    $checksFolder = Split-Path -Parent $Context.BrowserChecks
    $pagesFolder = Join-Path $root 'tests' 'e2e' 'Components' 'Forma.Blazor.Browser.Components.Checks'

    # The paths the check pages answer at, after their runtime segment.
    $pagePaths = [System.Collections.Generic.HashSet[string]]::new([System.StringComparer]::Ordinal)

    foreach ($page in [System.IO.Directory]::EnumerateFiles($pagesFolder, '*.razor', [System.IO.SearchOption]::AllDirectories)) {
        foreach ($match in [regex]::Matches([System.IO.File]::ReadAllText($page), '@page\s+"/\{Runtime\}/(?<path>[^"]+)"')) {
            $null = $pagePaths.Add($match.Groups['path'].Value)
        }
    }

    $sources = @(foreach ($file in [System.IO.Directory]::EnumerateFiles($checksFolder, '*.cs', [System.IO.SearchOption]::AllDirectories)) {
            if ($file -notmatch '[\\/](bin|obj)[\\/]') {
                [pscustomobject]@{ Path = $file; Text = [regex]::Replace([System.IO.File]::ReadAllText($file), '(?m)^\s*//.*$', '') }
            }
        })

    # The fixture's members, each with the host it opens.
    $startedHosts = @{ StartAsync = 'host'; StartStandaloneAsync = 'full'; StartComponentsAsync = 'components'; StartExampleAsync = 'examples' }
    $hostMembers = @{}
    $fixture = $sources | Where-Object { [System.IO.Path]::GetFileName($_.Path) -eq 'BrowserHost.cs' } | Select-Object -First 1

    if ($fixture) {
        foreach ($match in [regex]::Matches($fixture.Text, 'public Task<Uri> (?<member>\w+)\(\)\s*=>\s*GetStartedHostAsync\(nameof\(\w+\),\s*(?:\(\)\s*=>\s*)?(?<start>\w+)')) {
            if ($startedHosts.ContainsKey($match.Groups['start'].Value)) {
                $hostMembers[$match.Groups['member'].Value] = $startedHosts[$match.Groups['start'].Value]
            }
        }

        foreach ($match in [regex]::Matches($fixture.Text, 'public async Task<(?:\(WebViewApplication[^>]*\)|AndroidCheckApplication)>\s+(?<member>\w+)\(')) {
            $hostMembers[$match.Groups['member'].Value] = if ($match.Value -match 'WebViewApplication') { 'webview' } else { 'android' }
        }

        foreach ($match in [regex]::Matches($fixture.Text, 'public string (?<member>\w+Folder)\b')) {
            $hostMembers[$match.Groups['member'].Value] = 'published'
        }
    }

    $variableHosts = [ordered]@{ 'FORMA_BROWSER_WEBVIEW' = 'webview'; 'FORMA_BROWSER_ANDROID' = 'android'; 'FORMA_BROWSER_(HOST|FULL|COMPONENTS|EXAMPLES)\b' = 'published' }

    # Every class of the project but the fixture, by its name, with the classes around it, its file's using directives, and
    # its members, each a span of its body at the class's own depth, to the next member's.
    $classes = [System.Collections.Generic.List[psobject]]::new()
    $members = @{}

    # Each set of a theory's rows, by its class and its name, and whether one of its rows is tagged as a web view's runtime.
    $rowSets = @{}

    foreach ($source in $sources) {
        if ($source -eq $fixture) {
            continue
        }

        $text = $source.Text
        $namespace = if ($text -match '(?m)^namespace ([\w.]+);') { $Matches[1] } else { '' }
        $usings = @([regex]::Matches($text, '(?m)^using static [\w.]+\.(\w+);') | ForEach-Object { $_.Groups[1].Value })
        $declarations = @([regex]::Matches($text, '(?m)^(?<indent> *)(?:(?:public|internal|private|protected|static|sealed|abstract|partial|file)\s+)*(?:class|record|struct)\s+(?<name>\w+)'))
        $lines = $text -split "`n"

        foreach ($declaration in $declarations) {
            $indent = $declaration.Groups['indent'].Value.Length
            $name = $declaration.Groups['name'].Value
            $outers = @($declarations | Where-Object { $_.Index -lt $declaration.Index -and $_.Groups['indent'].Value.Length -lt $indent } | ForEach-Object { $_.Groups['name'].Value })
            $fullName = (@($outers) + $name) -join '+'

            # The class runs to the next line at its own depth or shallower that closes it.
            $start = $text.Substring(0, $declaration.Index).Split("`n").Count - 1
            $end = $lines.Count

            for ($line = $start + 1; $line -lt $lines.Count; $line++) {
                if ($lines[$line] -match "^ {0,$indent}\}") { $end = $line; break }
            }

            # Its members open at one indent deeper; a nested class's lines are its own.
            $memberIndent = ' ' * ($indent + 4)
            $memberStarts = @(for ($line = $start + 1; $line -lt $end; $line++) {
                    if ($lines[$line].StartsWith($memberIndent, [System.StringComparison]::Ordinal) -and $lines[$line].Length -gt $memberIndent.Length -and $lines[$line][$memberIndent.Length] -notin ' ', '{', '}', '[', ')', '.' -and $lines[$line] -match '\w+\s*(<[^>]*>)?\s*(\(|=>|\{|=|;|$)') { $line }
                })
            $classMembers = [System.Collections.Generic.List[psobject]]::new()
            $isChecks = $false

            for ($index = 0; $index -lt $memberStarts.Count; $index++) {
                $from = $memberStarts[$index]
                $to = if ($index + 1 -lt $memberStarts.Count) { $memberStarts[$index + 1] } else { $end }
                $header = $lines[$from]

                if ($header -match '\b(class|record|struct)\s+\w+') {
                    continue
                }

                $body = ($lines[$from..($to - 1)] -join "`n")
                $attributes = if ($from -gt 0) { $lines[[Math]::Max($start, $from - 3)..($from - 1)] -join "`n" } else { '' }
                $memberName = if ($header -match '(?<name>\w+)\s*(?:<[^>]*>)?\s*\(') { $Matches['name'] } elseif ($header -match '(?<name>\w+)\s*(?:=>|\{|=|;|$)') { $Matches['name'] } else { "line$from" }
                $isTest = $attributes -match '\[(Fact|Theory)\b' -or $body -match '^\s*\[(Fact|Theory)\b'
                $isChecks = $isChecks -or $isTest
                $hosts = [System.Collections.Generic.HashSet[string]]::new([System.StringComparer]::Ordinal)

                foreach ($member in $hostMembers.Keys) {
                    if ($body -match "\.$member\b") { $null = $hosts.Add($hostMembers[$member]) }
                }

                if ($body -match '\.OpenPageAsync\(\)' -and $hostMembers.ContainsKey('GetAddressAsync')) {
                    $null = $hosts.Add($hostMembers['GetAddressAsync'])
                }

                foreach ($variable in $variableHosts.Keys) {
                    if ($body -match $variable) { $null = $hosts.Add($variableHosts[$variable]) }
                }

                $pages = [System.Collections.Generic.HashSet[string]]::new([System.StringComparer]::Ordinal)

                foreach ($match in [regex]::Matches($body, '"(?<path>[a-z0-9][a-z0-9/-]*)(?=["?{])')) {
                    if ($pagePaths.Contains($match.Groups['path'].Value)) { $null = $pages.Add($match.Groups['path'].Value) }
                }

                $calls = @(
                    foreach ($match in [regex]::Matches($body, '\b(?<class>[A-Z]\w*)\.(?<member>[A-Z]\w*)\b')) { "$($match.Groups['class'].Value).$($match.Groups['member'].Value)" }
                    foreach ($match in [regex]::Matches($body, '(?<![.\w])(?<member>[A-Z]\w*)\s*(?:<[^>()]*>)?\(')) { "?.$($match.Groups['member'].Value)" }
                ) | Sort-Object -Unique

                if ($header -match '\bTheoryData<[^>]*>\s+(?<set>\w+)\s*\{\s*get;') {
                    $setKey = "$name.$($Matches['set'])"
                    $rowSets[$setKey] = $header -match '"webview"' -and $header -match 'WithTrait\("Runtime"'
                }

                $rowSetNames = @(foreach ($match in [regex]::Matches($attributes, 'MemberData\(nameof\((?:(?<class>\w+)\.)?(?<set>\w+)\)(?:\s*,\s*MemberType\s*=\s*typeof\((?<type>\w+)\))?')) {
                        $setOwner = if ($match.Groups['type'].Success) { $match.Groups['type'].Value } elseif ($match.Groups['class'].Success) { $match.Groups['class'].Value } else { '?' }
                        "$setOwner.$($match.Groups['set'].Value)"
                    })
                $entry = [pscustomobject]@{
                    Key            = "$name.$memberName"
                    Name           = $memberName
                    IsCheck        = $isTest
                    IsOverRuntimes = $header -match '\(.*\bstring runtime\b'
                    RowSetNames    = $rowSetNames
                    HasWebViewRow  = $false
                    Hosts          = $hosts
                    Pages          = $pages
                    ByPath         = $body -match 'OpenAsync\(\s*host\s*,\s*runtime\s*,'
                    AllPages       = $body -match 'ReadPagePaths'
                    Calls          = @($calls)
                    Scope          = @($name) + @($outers) + $usings
                }
                $classMembers.Add($entry)

                if (-not $members.ContainsKey($entry.Key)) { $members[$entry.Key] = [System.Collections.Generic.List[psobject]]::new() }
                $members[$entry.Key].Add($entry)
            }

            $classes.Add([pscustomobject]@{ Name = $fullName; FullName = "$namespace.$fullName"; File = $source.Path; IsChecks = $isChecks; Members = $classMembers })
        }
    }

    # Each member opens what the members it calls open, outward, a call resolved by its class, or by the classes in scope.
    foreach ($list in $members.Values) {
        foreach ($entry in $list) {
            $entry | Add-Member -NotePropertyName Callees -NotePropertyValue @(foreach ($call in $entry.Calls) {
                    $class, $member = $call.Split('.', 2)
                    $candidates = if ($class -eq '?') { $entry.Scope } else { @($class) }

                    foreach ($candidate in $candidates) {
                        if ($members.ContainsKey("$candidate.$member")) { $members["$candidate.$member"]; break }
                    }
                })
        }
    }

    # A theory has a web view's row where the set of rows it reads, resolved as a call is, holds one tagged as its runtime.
    foreach ($list in $members.Values) {
        foreach ($entry in $list) {
            foreach ($rowSetName in $entry.RowSetNames) {
                $class, $set = $rowSetName.Split('.', 2)
                $candidates = if ($class -eq '?') { $entry.Scope } else { @($class) }

                foreach ($candidate in $candidates) {
                    if ($rowSets.ContainsKey("$candidate.$set")) { $entry.HasWebViewRow = $entry.HasWebViewRow -or $rowSets["$candidate.$set"]; break }
                }
            }
        }
    }

    do {
        $isGrowing = $false

        foreach ($list in $members.Values) {
            foreach ($entry in $list) {
                foreach ($callee in $entry.Callees) {
                    foreach ($hostName in $callee.Hosts) { if ($entry.Hosts.Add($hostName)) { $isGrowing = $true } }
                    foreach ($pagePath in $callee.Pages) { if ($entry.Pages.Add($pagePath)) { $isGrowing = $true } }
                    if ($callee.ByPath -and -not $entry.ByPath) { $entry.ByPath = $true; $isGrowing = $true }
                    if ($callee.AllPages -and -not $entry.AllPages) { $entry.AllPages = $true; $isGrowing = $true }
                }
            }
        }
    } while ($isGrowing)

    foreach ($class in $classes) {
        if (-not $class.IsChecks) {
            continue
        }

        $hosts = [System.Collections.Generic.HashSet[string]]::new([System.StringComparer]::Ordinal)
        $pages = [System.Collections.Generic.HashSet[string]]::new([System.StringComparer]::Ordinal)
        $byPath = $false
        $allPages = $false
        $classChecks = @{}

        foreach ($entry in $class.Members) {
            $hosts.UnionWith($entry.Hosts)
            $pages.UnionWith($entry.Pages)
            $byPath = $byPath -or $entry.ByPath
            $allPages = $allPages -or $entry.AllPages

            if ($entry.IsCheck) {
                $classChecks[$entry.Name] = [pscustomobject]@{ Name = $entry.Name; Hosts = $entry.Hosts; IsOverRuntimes = $entry.IsOverRuntimes; HasWebViewRow = $entry.HasWebViewRow }
            }
        }

        [pscustomobject]@{ Name = $class.Name; FullName = $class.FullName; File = $class.File; Hosts = $hosts; Pages = $pages; AnyPage = $allPages -or ($byPath -and $pages.Count -eq 0); Checks = $classChecks }
    }
}

<#
.SYNOPSIS
Tells whether the check loop serves a fact or theory of a browser check, in one of its runtimes or in every one.

.DESCRIPTION
The loop serves the components host and the host the culture checks start. A method reading a published host, the full
client or the examples is one it doesn't serve, and so is a web view's or an Android device's runtime row. A method whose
rows are the runtimes opens a web view or an Android device in those rows alone, and any other method opening one is
the loop's in none of its rows.

.PARAMETER Check
The fact or theory, one of the Checks Get-BrowserCheckMap gives each check.

.PARAMETER Runtime
The runtime of the row asked about; every runtime the loop runs where it's empty.

.OUTPUTS
Whether the loop serves the method.
#>
function Test-LoopServedCheck {
    [CmdletBinding()]
    [OutputType([bool])]
    param(
        [Parameter(Mandatory)] [psobject] $Check,
        [AllowEmptyString()] [string] $Runtime = ''
    )

    if ($Runtime -in 'webview', 'android') {
        return $false
    }

    if (@($Check.Hosts | Where-Object { $_ -in 'full', 'examples', 'published' }).Count -gt 0) {
        return $false
    }

    $Check.IsOverRuntimes -or -not ($Check.Hosts.Contains('webview') -or $Check.Hosts.Contains('android'))
}

<#
.SYNOPSIS
Gives the text of a C# or Razor file with its comments and its string and character literals blanked, each character a
space but its line breaks, so the braces left are the code's.

.PARAMETER Text
The file's text.

.OUTPUTS
The text, as long as it was.
#>
function ConvertTo-CodeMask {
    [CmdletBinding()]
    [OutputType([string])]
    param([Parameter(Mandatory)] [AllowEmptyString()] [string] $Text)

    [regex]::Replace($Text, '//[^\n]*|/\*[\s\S]*?\*/|"""[\s\S]*?"""|@"(?:[^"]|"")*"|"(?:\\.|[^"\\\n])*"|''(?:\\[^\n]{1,6}?|[^''\\\n])''', {
            param($Match)
            [regex]::Replace($Match.Value, '[^\n]', ' ')
        })
}

<#
.SYNOPSIS
Gives the text of a C# or Razor file as it names types: without its comment lines, using directives and namespace
declarations, whose segments may spell a type's name but name none, and with each using alias as the type it stands for.

.DESCRIPTION
A using alias stands for its target without the target's namespaces, its type arguments included, since the code names
that target by the alias alone: `using Map = System.Collections.Generic.Dictionary<string, Foo>;` stands for
`Dictionary<string, Foo>`. A using statement, `using var x = new Foo();` or `using (…)`, names what it names.

.PARAMETER Text
The file's text.

.OUTPUTS
The text, each line holding a directive, a comment or a namespace declaration left empty.
#>
function ConvertTo-TypeNamingText {
    [CmdletBinding()]
    [OutputType([string])]
    param([Parameter(Mandatory)] [AllowEmptyString()] [string] $Text)

    $aliased = [regex]::Replace($Text, '(?m)^[ \t]*(?:global[ \t]+)?@?using[ \t]+\w+[ \t]*=[ \t]*(?<target>[^;\r\n]+?)[ \t]*;?[ \t]*(?://[^\r\n]*|/\*[^\r\n]*?\*/[ \t]*)?\r?$', {
            param($Match)
            [regex]::Replace($Match.Groups['target'].Value, '(?:@?\w+\s*\.\s*)+(?=\w)', '')
        })

    [regex]::Replace($aliased, '(?m)^[ \t]*(?:///?.*|(?:global[ \t]+)?using[ \t]+(?:static[ \t]+)?[\w.]+[ \t]*;.*|@using[ \t]+(?:static[ \t]+)?[\w.]+[ \t]*\r?|@?namespace\b.*)$', '')
}

<#
.SYNOPSIS
Indexes the types the product declares and the types and files naming each.

.DESCRIPTION
Each type is known by its name and the file declaring it, the file's path up to the first dot of its name, as Name@path;
a partial type and a component, by its name and its project's folder, so that all its parts in the project are one type.
In a file declaring a type by a name, the name stands for that type alone, and elsewhere for every type of the name; a
name after a dot is a member's.

.PARAMETER Path
The repository's C# and Razor files, relative to its root with forward slashes; those under src declare the types.

.PARAMETER NamingText
Each file's text as it names types, as ConvertTo-TypeNamingText gives it.

.PARAMETER ProjectFolder
The projects' folders, longest first, each ending in a slash.

.OUTPUTS
The files declaring each name, the types each file declares, each by its name, and the spans their declarations run
over, the interfaces each type implements, the private nested types, the files naming each name, and the types naming
each type.
#>
function Get-TypeGraph {
    [CmdletBinding()]
    [OutputType([psobject])]
    param(
        [Parameter(Mandatory)] [AllowEmptyCollection()] [string[]] $Path,
        [Parameter(Mandatory)] [hashtable] $NamingText,
        [AllowEmptyCollection()] [string[]] $ProjectFolder = @()
    )

    # The types the product declares, each by the files declaring it: a component by its markup and the code beside it,
    # and every class, record, struct, interface and enum by the code declaring it; the interfaces each implements; and
    # the span of its file each declaration runs over, its braces. A component's markup and code declare one type, and
    # two wrappers that each nest an AttachOptions declare two.
    $declaredBy = @{}
    $typesNamed = @{}
    $declares = @{}
    $keyIn = @{}
    $implements = @{}
    $spans = @{}
    $component = @{}
    $bases = [System.Collections.Generic.List[object]]::new()
    $privateTypes = [System.Collections.Generic.HashSet[string]]::new([System.StringComparer]::Ordinal)

    foreach ($file in $Path) {
        if (-not $file.StartsWith('src/', [System.StringComparison]::Ordinal)) {
            continue
        }

        $declarer = $file -replace '\.[^/]*$'
        $project = $ProjectFolder | Where-Object { $file.StartsWith($_, [System.StringComparison]::OrdinalIgnoreCase) } | Select-Object -First 1
        $keys = [System.Collections.Generic.Dictionary[string, string]]::new([System.StringComparer]::Ordinal)
        $fileSpans = [System.Collections.Generic.List[object]]::new()

        if ($file -match '/(?<component>[A-Z]\w*)\.razor$') {
            $keys[$Matches['component']] = "$($Matches['component'])@$(if ($project) { $project } else { $declarer })"
            $component[$file] = $keys[$Matches['component']]
        }

        $declarations = [regex]::Matches($NamingText[$file], '\b(?:class|record|struct|interface|enum)\s+(?<name>[A-Z]\w*)(?:<[^>{]*>)?\s*(?:\([^)]*\))?(?:\s*:(?<bases>[^{;]*))?')

        # Each brace of the code, past its strings and comments, by the one closing it.
        $mask = ConvertTo-CodeMask -Text $NamingText[$file]
        $closing = @{}
        $opened = [System.Collections.Generic.Stack[int]]::new()

        $isBalanced = $true

        foreach ($brace in [regex]::Matches($mask, '[{}]')) {
            if ($brace.Value -eq '{') { $opened.Push($brace.Index) } elseif ($opened.Count -gt 0) { $closing[$opened.Pop()] = $brace.Index } else { $isBalanced = $false }
        }

        # Where the braces don't balance, as where an interpolated string nests quotes the mask can't follow, each
        # declaration runs to the end of its file, which holds every name its braces could.
        if (-not $isBalanced -or $opened.Count -gt 0) {
            $closing = @{}
        }

        for ($index = 0; $index -lt $declarations.Count; $index++) {
            $match = $declarations[$index]
            $name = $match.Groups['name'].Value
            $lineStart = $NamingText[$file].LastIndexOf("`n", [System.Math]::Max($match.Index - 1, 0)) + 1
            $modifiers = $NamingText[$file].Substring($lineStart, $match.Index - $lineStart)

            # A partial type is its project's, so that all its parts there are one type.
            if (-not $keys.ContainsKey($name)) { $keys[$name] = "$name@$(if ($project -and $modifiers -match '\bpartial\b') { $project } else { $declarer })" }

            $key = $keys[$name]

            # A declaration runs over its braces, or to its semicolon where it has none.
            $bodyStart = $mask.IndexOfAny([char[]]'{;', $match.Index + $match.Length)
            $end = if ($bodyStart -lt 0) { $NamingText[$file].Length } elseif ($mask[$bodyStart] -eq ';') { $bodyStart + 1 } elseif ($closing.ContainsKey($bodyStart)) { $closing[$bodyStart] + 1 } else { $NamingText[$file].Length }
            $basesGroup = $match.Groups['bases']
            $fileSpans.Add(@($match.Index, $end, $key, $(if ($basesGroup.Success) { $basesGroup.Index } else { -1 }), $(if ($basesGroup.Success) { $basesGroup.Index + $basesGroup.Length } else { -1 })))

            # A nested type declared private, or private protected, in any of its parts is its container's alone.
            if ($modifiers -match '\bprivate\b') {
                $null = $privateTypes.Add($key)
            }

            # A service reaches the code naming the interface it is registered for; a component's interfaces mark what it
            # is, which the code naming them reads of every component alike.
            if ($file.EndsWith('.razor.cs', [System.StringComparison]::Ordinal) -or $file.EndsWith('.razor', [System.StringComparison]::Ordinal)) {
                continue
            }

            foreach ($base in [regex]::Matches($match.Groups['bases'].Value, '\bI[A-Z]\w*')) {
                $bases.Add(@($key, $base.Value, $file))
            }
        }

        $declares[$file] = [System.Collections.Generic.HashSet[string]]::new([string[]]@($keys.Values), [System.StringComparer]::Ordinal)
        $keyIn[$file] = $keys
        $spans[$file] = $fileSpans

        foreach ($name in $keys.Keys) {
            if (-not $declaredBy.ContainsKey($name)) { $declaredBy[$name] = [System.Collections.Generic.List[string]]::new() }
            if (-not $typesNamed.ContainsKey($name)) { $typesNamed[$name] = [System.Collections.Generic.HashSet[string]]::new([System.StringComparer]::Ordinal) }
            $declaredBy[$name].Add($file)
            $null = $typesNamed[$name].Add($keys[$name])
        }
    }

    # The types a name in a file stands for: the file's own type where it declares one by the name, and otherwise every
    # type the product declares by it, since nothing there tells them apart.
    $typesOf = {
        param($Name, $File)

        if ($keyIn.ContainsKey($File) -and $keyIn[$File].ContainsKey($Name)) { $keyIn[$File][$Name] } else { $typesNamed[$Name] }
    }

    # The types a name in a type's own base list stands for, never that type: an interface extending another of its name
    # extends that other one.
    $baseTypesOf = {
        param($Name, $File, $Type)

        @(if ($Type.Split('@')[0] -eq $Name) { $typesNamed[$Name] } else { & $typesOf $Name $File }) | Where-Object { $_ -ne $Type }
    }
    foreach ($base in $bases) {
        if (-not $typesNamed.ContainsKey($base[1])) {
            continue
        }

        if (-not $implements.ContainsKey($base[0])) { $implements[$base[0]] = [System.Collections.Generic.HashSet[string]]::new([System.StringComparer]::Ordinal) }
        foreach ($type in & $baseTypesOf $base[1] $base[2] $base[0]) { $null = $implements[$base[0]].Add($type) }
    }

    # Which files name each type the product declares, by its name, and which of the product's types name each type: each
    # one whose declaration runs over the name, the types holding the one nested deepest among them, and a component its
    # markup's nested types; or every type of its file where the name stands outside them all. A name after a dot is a
    # member's.
    $namedIn = @{}
    $users = @{}

    foreach ($file in $Path) {
        $fileSpans = $spans[$file]

        # A name the file declares a type by itself is its own type's, whatever the product declares by it.
        $own = [System.Collections.Generic.HashSet[string]]::new([System.StringComparer]::Ordinal)

        foreach ($match in [regex]::Matches($NamingText[$file], '\b(?:class|record|struct|interface|enum)\s+(?<name>[A-Z]\w*)')) {
            $null = $own.Add($match.Groups['name'].Value)
        }

        foreach ($match in [regex]::Matches($NamingText[$file], '(?<![.\w])[A-Z]\w*')) {
            $name = $match.Value

            if (-not $declaredBy.ContainsKey($name) -or ($own.Contains($name) -and -not $declaredBy[$name].Contains($file))) {
                continue
            }

            if (-not $namedIn.ContainsKey($name)) { $namedIn[$name] = [System.Collections.Generic.HashSet[string]]::new([System.StringComparer]::Ordinal) }
            $null = $namedIn[$name].Add($file)

            if (-not $declares.ContainsKey($file)) {
                continue
            }

            $user = @(foreach ($span in $fileSpans) { if ($match.Index -ge $span[0] -and $match.Index -lt $span[1]) { $span[2] } })
            $naming = if ($user.Count -gt 0) { @($user) + @(if ($component.ContainsKey($file)) { $component[$file] }) } else { $declares[$file] }

            $listing = @(foreach ($span in $fileSpans) { if ($match.Index -ge $span[3] -and $match.Index -lt $span[4]) { $span[2] } })
            $resolved = if ($listing.Count -gt 0) { & $baseTypesOf $name $file $listing[-1] } else { & $typesOf $name $file }

            foreach ($named in $resolved) {
                if (-not $users.ContainsKey($named)) { $users[$named] = [System.Collections.Generic.HashSet[string]]::new([System.StringComparer]::Ordinal) }

                foreach ($type in $naming) {
                    if ($type -ne $named) { $null = $users[$named].Add($type) }
                }
            }
        }
    }

    [pscustomobject]@{
        DeclaredBy   = $declaredBy
        Declares     = $declares
        KeyIn        = $keyIn
        Spans        = $spans
        Implements   = $implements
        PrivateTypes = $privateTypes
        NamedIn      = $namedIn
        Users        = $users
    }
}

<#
.SYNOPSIS
Finds the scripts importing each of the product's scripts.

.DESCRIPTION
An import is resolved as the browser resolves it, against the importer's address: a project's wwwroot is served at its
static web asset base path, _content/{project} unless the project sets another. A static import, an export from another
module and a dynamic import with a literal specifier each import, and so does a type a comment imports.

.PARAMETER Context
The build context.

.PARAMETER Graph
The projects, as Get-ProjectGraph gives them.

.OUTPUTS
A table from each script imported, relative to the repository's root with forward slashes, to the scripts importing it.
#>
function Get-ScriptImporter {
    [CmdletBinding()]
    [OutputType([hashtable])]
    param(
        [Parameter(Mandatory)] [psobject] $Context,
        [Parameter(Mandatory)] [hashtable] $Graph
    )

    $root = $Context.RepositoryRoot
    $importers = @{}
    $served = @(foreach ($project in $Graph.Keys) {
            if ($Graph[$project].Folder.StartsWith('src/', [System.StringComparison]::Ordinal)) {
                $projectName = [System.IO.Path]::GetFileNameWithoutExtension($project)
                $basePath = if ([System.IO.File]::ReadAllText($project) -match '<StaticWebAssetBasePath>(?<base>[^<]+)</StaticWebAssetBasePath>') { $Matches['base'].Replace('$(AssemblyName)', $projectName) } else { "_content/$projectName" }
                [pscustomobject]@{ Folder = "$($Graph[$project].Folder)wwwroot/"; Address = "$($basePath.Trim('/'))/" }
            }
        }) | Sort-Object { $_.Address.Length } -Descending
    $scripts = [System.Collections.Generic.HashSet[string]]::new([string[]]@(git -C $root ls-files --cached --others --exclude-standard -- 'src/*.js' 'src/*.mjs'), [System.StringComparer]::OrdinalIgnoreCase)

    foreach ($importer in $scripts) {
        $importerRoot = $served | Where-Object { $importer.StartsWith($_.Folder, [System.StringComparison]::OrdinalIgnoreCase) } | Select-Object -First 1
        $full = Join-Path $root $importer

        if (-not $importerRoot -or -not [System.IO.File]::Exists($full)) {
            continue
        }

        $address = $importerRoot.Address + $importer.Substring($importerRoot.Folder.Length)

        foreach ($match in [regex]::Matches([System.IO.File]::ReadAllText($full), '(?:\bfrom|\bimport)\s*\(?\s*[''"](?<specifier>\.{1,2}/[^''"]+|/[^''"]+)[''"]')) {
            $specifier = $match.Groups['specifier'].Value
            $segments = [System.Collections.Generic.List[string]]::new()

            foreach ($segment in @(if (-not $specifier.StartsWith('/')) { $address.Split('/') | Select-Object -SkipLast 1 }) + $specifier.Split('/')) {
                if ($segment -eq '..') { if ($segments.Count -gt 0) { $segments.RemoveAt($segments.Count - 1) } }
                elseif ($segment -and $segment -ne '.') { $segments.Add($segment) }
            }

            $importedAddress = $segments -join '/'
            $importedRoot = $served | Where-Object { $importedAddress.StartsWith($_.Address, [System.StringComparison]::OrdinalIgnoreCase) } | Select-Object -First 1
            $imported = if ($importedRoot) { $importedRoot.Folder + $importedAddress.Substring($importedRoot.Address.Length) }

            if ($imported -and $scripts.Contains($imported)) {
                if (-not $importers.ContainsKey($imported)) { $importers[$imported] = [System.Collections.Generic.List[string]]::new() }
                if (-not $importers[$imported].Contains($importer)) { $importers[$imported].Add($importer) }
            }
        }
    }

    $importers
}

<#
.SYNOPSIS
Works out the browser checks a set of changed files reaches, each with why it was chosen.

.DESCRIPTION
A check is chosen for what it opens, as Get-BrowserCheckMap reads it: check pages by their paths and hosts. A change
reaches the types it changes, a component by its markup, code, stylesheet or script, a type by the code declaring it,
and a script by the code naming its file, the other types of that code's file among them, and as each script importing
it, directly or through others; and each type reaches every type whose code names it, and every type declaring an interface of the product's that it implements
reaches the code naming the interface, where a check host or an example is built from the type's project, outward.
Types of one name are told apart by the file declaring them: in a file declaring a type by a name, the name stands for
that type alone, and elsewhere for every type of the name. A check page whose markup names a type reached is reached,
and so is a host whose code or pages name one, unless the type is a private nested type, which they can't name; and a
check is reached where it opens a page or a host reached, or where its file names a type reached of a product project
that the browser checks are built from and no host is.

A change reaches more where what it changed declares no type:

- a check's own file reaches its checks, and any other file of the browser checks' project every check;
- a check page reaches the checks opening it, a check page's part the checks opening the pages naming it, and any other
  file of the check pages' or the components host's projects every check opening the components host;
- any other file of a product project, a stylesheet or locale file among them, reaches the types of its folder where
  it holds any, and otherwise every check opening a host built from its project, but for a module in a folder named
  for the script beside it, {Name}/*.js behind {Name}.js, that some script imports, which reaches what its importers
  reach alone;
- the root build properties file where its change is the version alone, which only the packages carry, and
  eng/package-files.txt, which only the examples' pack reads, reach every check opening the example hosts;
- a support project of the tests, a file every project's build reads, as Get-SharedBuildPath lists them, any other
  file outside every project that the build reads, and a file declaring no type in a product project that the browser
  checks are built from and no host is reach every check;
- the documents, the workflows, the script tests, the build's own scripts, the task scripts and the sandbox reach none,
  but for a file a check reads, naming each segment of its path in a string literal, which reaches that check.

.PARAMETER Context
The build context.

.PARAMETER ChangedPath
The changed files, relative to the repository's root with forward slashes.

.PARAMETER VersionOnlyPath
The root build properties file where its change is the version alone, as Get-VersionOnlyChangePath lists it.

.OUTPUTS
Each check chosen, by its class's full name and its short name, with its facts and theories as Get-BrowserCheckMap gives
them, its reasons, and whether the change reaches every check.
#>
function Get-AffectedCheck {
    [CmdletBinding()]
    [OutputType([psobject])]
    param(
        [Parameter(Mandatory)] [psobject] $Context,
        [AllowEmptyCollection()] [string[]] $ChangedPath = @(),
        [AllowEmptyCollection()] [string[]] $VersionOnlyPath = @()
    )

    $root = $Context.RepositoryRoot
    $checksFolder = ([System.IO.Path]::GetRelativePath($root, (Split-Path -Parent $Context.BrowserChecks)) -replace '\\', '/') + '/'
    $pagesFolder = 'tests/e2e/Components/Forma.Blazor.Browser.Components.Checks/'
    $built = @($ChangedPath | Where-Object { $_ -notmatch $script:UnbuiltPath -or $_ -match $script:ExampleInputPath })

    # A check reads a file the build leaves alone, as the inventory reads the component catalog, by naming each segment of
    # the file's path in a string literal, so a change to such a file reaches the checks whose file names every segment.
    $checkSources = @{}
    $readPaths = [ordered]@{}
    $unbuiltPaths = @($ChangedPath | Where-Object { $_ -match $script:UnbuiltPath -and $_ -notmatch $script:ExampleInputPath })

    if ($unbuiltPaths.Count -gt 0) {
        foreach ($file in @(git -C $root ls-files --cached --others --exclude-standard -- $checksFolder | Where-Object { $_ -match '\.cs$' -and $_ -notmatch '(^|/)(bin|obj)/' })) {
            $full = [System.IO.Path]::GetFullPath((Join-Path $root $file))
            if ([System.IO.File]::Exists($full)) { $checkSources[$full] = [System.IO.File]::ReadAllText($full) }
        }

        foreach ($path in $unbuiltPaths) {
            $literals = @($path.Split('/') | ForEach-Object { "`"$_`"" })
            $readers = @($checkSources.Keys | Where-Object { $text = $checkSources[$_]; @($literals | Where-Object { -not $text.Contains($_) }).Count -eq 0 })
            if ($readers.Count -gt 0) { $readPaths[$path] = $readers }
        }
    }

    if ($built.Count -eq 0 -and $readPaths.Count -eq 0) {
        return
    }

    $graph = Get-ProjectGraph -Context $Context
    $checks = @(Get-BrowserCheckMap -Context $Context | ForEach-Object { $_ | Add-Member -NotePropertyName Reasons -NotePropertyValue ([System.Collections.Generic.List[string]]::new()) -PassThru })

    foreach ($path in $readPaths.Keys) {
        foreach ($check in $checks) {
            if ($readPaths[$path] -contains [System.IO.Path]::GetFullPath($check.File)) {
                $check.Reasons.Add("$([System.IO.Path]::GetFileName($check.File)) reads $path, which changed")
            }
        }
    }

    $files = @(git -C $root ls-files --cached --others --exclude-standard -- 'src' 'tests/e2e' 'examples' | Where-Object { $_ -match '\.(razor|cs)$' -and $_ -notmatch '(^|/)(bin|obj)/' })
    $texts = @{}

    foreach ($file in $files) {
        $full = Join-Path $root $file
        $texts[$file] = if ([System.IO.File]::Exists($full)) { ConvertTo-TypeNamingText -Text ([System.IO.File]::ReadAllText($full)) } else { '' }
    }

    $folders = Get-ProjectFolder -Graph $graph

    $typeGraph = Get-TypeGraph -Path $files -NamingText $texts -ProjectFolder @($folders | ForEach-Object Folder)
    $declaredBy = $typeGraph.DeclaredBy
    $declares = $typeGraph.Declares
    $keyIn = $typeGraph.KeyIn
    $spans = $typeGraph.Spans
    $implements = $typeGraph.Implements
    $privateTypes = $typeGraph.PrivateTypes
    $namedIn = $typeGraph.NamedIn
    $users = $typeGraph.Users

    # The hosts' own code and pages, each host by the folders of the projects it is built from that sit under tests/e2e, and the
    # examples by theirs.
    $hostFolders = [ordered]@{}

    foreach ($pair in @(@('components', $Context.BrowserComponents), @('host', $Context.BrowserHost), @('full', $Context.BrowserFull), @('webview', $Context.BrowserWebView), @('android', $Context.BrowserAndroid))) {
        $hostFolders[$pair[0]] = @(Get-ProjectClosure -Graph $graph -Project $pair[1] | Where-Object { $graph.ContainsKey($_) -and $graph[$_].Folder.StartsWith('tests/e2e/', [System.StringComparison]::Ordinal) -and $graph[$_].Folder -ne $pagesFolder } | ForEach-Object { $graph[$_].Folder })
    }

    $hostFolders['examples'] = @('examples/')
    $hostTitles = @{ components = 'the components host'; host = 'the host the culture checks start'; full = 'the full client'; webview = 'the WebView check host'; examples = 'the example hosts'; android = 'the Android check host' }
    $hostClosures = [ordered]@{}

    foreach ($pair in @(@('components', $Context.BrowserComponents), @('host', $Context.BrowserHost), @('full', $Context.BrowserFull), @('webview', $Context.BrowserWebView), @('android', $Context.BrowserAndroid))) {
        $hostClosures[$pair[0]] = [System.Collections.Generic.HashSet[string]]::new([string[]]@(Get-ProjectClosure -Graph $graph -Project $pair[1]), [System.StringComparer]::OrdinalIgnoreCase)
    }

    # The projects some host is built from, the examples' among them by the packages they reference, the package
    # formaui-net.X being the project Forma.X.
    $hostProjects = [System.Collections.Generic.HashSet[string]]::new([System.StringComparer]::OrdinalIgnoreCase)

    foreach ($closure in $hostClosures.Values) {
        $hostProjects.UnionWith($closure)
    }

    $examplePackages = @(Get-ChildItem -LiteralPath $Context.BrowserExamples -Recurse -Filter '*.csproj' -File | ForEach-Object { [regex]::Matches([System.IO.File]::ReadAllText($_.FullName), '<PackageReference\s+Include="formaui-net\.(?<name>[^"]+)"') } | ForEach-Object { "Forma.$($_.Groups['name'].Value)" } | Sort-Object -Unique)
    $exampleProjects = @($graph.Keys | Where-Object { $examplePackages -contains [System.IO.Path]::GetFileNameWithoutExtension($_) })

    if ($exampleProjects.Count -gt 0) {
        $hostProjects.UnionWith([string[]]@(Get-ProjectClosure -Graph $graph -Project $exampleProjects))
    }

    # The product's projects the browser checks are built from and no host is, such as a testing library, whose types
    # only the checks' own code can name.
    $checksOnly = [System.Collections.Generic.HashSet[string]]::new([string[]]@(Get-ProjectClosure -Graph $graph -Project $Context.BrowserChecks | Where-Object { $graph.ContainsKey($_) -and $graph[$_].Folder.StartsWith('src/', [System.StringComparison]::Ordinal) -and -not $hostProjects.Contains($_) }), [System.StringComparer]::OrdinalIgnoreCase)

    # Whether some host is built from the project declaring a type, by the path its name carries.
    $inHost = @{}
    $isInHost = {
        param($Type)

        $declarer = $Type.Substring($Type.IndexOf('@') + 1)

        if (-not $inHost.ContainsKey($declarer)) {
            $owner = Get-PathOwner -ProjectFolder $folders -Path $declarer
            $inHost[$declarer] = [bool]($owner -and $hostProjects.Contains($owner.Project))
        }

        $inHost[$declarer]
    }

    # The check pages, each by the paths it answers at and the names its markup uses.
    $pages = @(foreach ($file in $files) {
            if ($file.StartsWith($pagesFolder, [System.StringComparison]::Ordinal) -and $file.EndsWith('.razor', [System.StringComparison]::Ordinal)) {
                $names = [System.Collections.Generic.HashSet[string]]::new([System.StringComparer]::Ordinal)

                foreach ($match in [regex]::Matches($texts[$file], '\b[A-Z]\w*')) {
                    $null = $names.Add($match.Value)
                }

                [pscustomobject]@{
                    File  = $file
                    Name  = [System.IO.Path]::GetFileNameWithoutExtension($file)
                    Paths = @([regex]::Matches($texts[$file], '@page\s+"/\{Runtime\}/(?<path>[^"]+)"') | ForEach-Object { $_.Groups['path'].Value })
                    Names = $names
                }
            }
        })

    $everything = $null
    # What a change reaches, each in the order it was reached, so that a run gives the same reasons each time.
    $reachedTypes = [ordered]@{}
    $reachedPages = [ordered]@{}
    $reachedHosts = [ordered]@{}

    # A type reached reaches every type whose code names it, and, through each interface it implements, the code naming
    # that, outward, where some host is built from its project, since only there can it change what that code does; each
    # names the type the change reached first.
    $addType = {
        param($Name, $Reason)

        # Each type waits with the way it was reached: the types between it and the one changed, nearest first.
        $pending = [System.Collections.Generic.Queue[object]]::new()
        $pending.Enqueue(@($Name, ''))

        while ($pending.Count -gt 0) {
            $next, $way = $pending.Dequeue()

            if ($reachedTypes.Contains($next)) {
                continue
            }

            $nextName = $next.Split('@')[0]
            $reachedTypes[$next] = if ($way) { "$nextName names $way; $Reason" } else { $Reason }
            $named = @($next) + @(if ($implements.ContainsKey($next) -and (& $isInHost $next)) { $implements[$next] })

            foreach ($type in $named) {
                $typeName = $type.Split('@')[0]

                if ($type -ne $next -and -not $reachedTypes.Contains($type)) {
                    $reachedTypes[$type] = "$nextName implements $typeName; $($reachedTypes[$next])"
                }

                # The code naming an interface reached through a type implementing it names the implementer in its way.
                $userWay = if ($type -eq $next) {
                    if ($way) { "$typeName, which names $way" } else { $typeName }
                }
                else {
                    "$typeName; $nextName, which implements $typeName$(if ($way) { ", names $way" })"
                }

                if ($users.ContainsKey($type)) {
                    foreach ($user in $users[$type]) { $pending.Enqueue(@($user, $userWay)) }
                }
            }
        }
    }

    # A page reached reaches each page naming it, as a page names a part of the check pages.
    $addPage = {
        param($Page, $Reason)

        $pending = [System.Collections.Generic.Queue[object]]::new()
        $pending.Enqueue($Page)

        while ($pending.Count -gt 0) {
            $next = $pending.Dequeue()

            if ($reachedPages.Contains($next.File)) {
                continue
            }

            $reachedPages[$next.File] = $Reason

            foreach ($other in $pages) {
                if ($other.Names.Contains($next.Name) -and -not $reachedPages.Contains($other.File)) { $pending.Enqueue($other) }
            }
        }
    }

    # The scripts importing each of the product's scripts, where a script changed.
    $importers = if (@($built | Where-Object { $_ -match '^src/.+\.(js|mjs)$' }).Count -gt 0) { Get-ScriptImporter -Context $Context -Graph $graph } else { @{} }
    $sharedBuildPaths = @(Get-SharedBuildPath -RepositoryRoot $root)
    foreach ($path in $built) {
        if (Test-SharedBuildPath -SharedBuildPath $sharedBuildPaths -Path $path) {
            if (-not $everything) { $everything = "$path, which every project's build reads, changed" }
            continue
        }

        $owner = Get-PathOwner -ProjectFolder $folders -Path $path

        if (-not $owner) {
            if ($path -match '^examples/') {
                if (-not $reachedHosts.Contains('examples')) { $reachedHosts['examples'] = "$path, an example's, changed" }
            }
            elseif ($VersionOnlyPath -contains $path) {
                if (-not $reachedHosts.Contains('examples')) { $reachedHosts['examples'] = "$path changed the version alone, which the packages the example hosts restore carry" }
            }
            elseif ($path -eq 'eng/package-files.txt') {
                if (-not $reachedHosts.Contains('examples')) { $reachedHosts['examples'] = "$path, which the examples' pack checks each package's files against, changed" }
            }
            elseif (-not $everything) {
                $everything = "$path, which the build reads, changed"
            }

            continue
        }

        $project = $owner.Project
        $projectName = [System.IO.Path]::GetFileNameWithoutExtension($project)

        if ($owner.Folder -eq $checksFolder) {
            $own = @($checks | Where-Object { ([System.IO.Path]::GetRelativePath($root, $_.File) -replace '\\', '/') -eq $path })

            if ($own.Count -gt 0) {
                foreach ($check in $own) { $check.Reasons.Add("its check changed, $path") }
            }
            elseif (-not $everything) {
                $everything = "$path, which every check reads, changed"
            }

            continue
        }

        if ($owner.Folder.StartsWith('tests/support/', [System.StringComparison]::Ordinal)) {
            if (-not $everything) { $everything = "$path, in $projectName, which the checks share, changed" }
            continue
        }

        if ($owner.Folder -eq $pagesFolder) {
            $page = $pages | Where-Object { $_.File -eq $path } | Select-Object -First 1

            if ($page) {
                & $addPage $page "its check page changed, $path"
            }
            elseif (-not $reachedHosts.Contains('components')) {
                $reachedHosts['components'] = "$path, which every check page reads, changed"
            }

            continue
        }

        # A script reaches what each script importing it reaches, directly or through others, besides what it reaches
        # itself; a module in a folder named for the script beside it, {Name}/*.js behind {Name}.js, that some script
        # imports reaches nothing more of its own, since one that nothing imports by name may be loaded another way.
        $sources = [ordered]@{}
        $sources[$path] = $path
        $pendingScripts = [System.Collections.Generic.Queue[string]]::new()
        $pendingScripts.Enqueue($path)

        while ($pendingScripts.Count -gt 0) {
            $imported = $pendingScripts.Dequeue()

            if ($importers.ContainsKey($imported)) {
                foreach ($importer in $importers[$imported]) {
                    if (-not $sources.Contains($importer)) {
                        $sources[$importer] = "$($sources[$imported]), which $([System.IO.Path]::GetFileName($importer)) imports"
                        $pendingScripts.Enqueue($importer)
                    }
                }
            }
        }

        foreach ($source in @($sources.Keys)) {
            $shown = $sources[$source]
            $changed = if ($source -eq $path) { "$path changed" } else { "$shown, changed" }
            $sourceOwner = Get-PathOwner -ProjectFolder $folders -Path $source
            $sourceProjectName = [System.IO.Path]::GetFileNameWithoutExtension($sourceOwner.Project)

            if ($source.StartsWith('src/', [System.StringComparison]::Ordinal)) {
                $folder = (Split-Path -Parent $source) -replace '\\', '/'
                $fileName = [System.IO.Path]::GetFileName($source)

                # The types the file declares; for a file beside a component carrying its name, its stylesheet or script,
                # the component; and for a script, the types whose code names its file, and the other types of their
                # files. Each with what it is to the file.
                $typeReasons = [ordered]@{}

                if ($declares.ContainsKey($source)) {
                    foreach ($type in $declares[$source]) { $typeReasons[$type] = "$($type.Split('@')[0]) changed, $path" }
                }

                $owned = $fileName.Split('.')[0]

                if ($declaredBy.ContainsKey($owned)) {
                    foreach ($type in @($declaredBy[$owned] | Where-Object { ((Split-Path -Parent $_) -replace '\\', '/') -eq $folder } | ForEach-Object { $keyIn[$_][$owned] })) {
                        if (-not $typeReasons.Contains($type)) { $typeReasons[$type] = if ($source -eq $path) { "$owned changed, $path" } else { "$fileName is $owned's; $changed" } }
                    }
                }

                if ($source -match '\.(js|ts|mjs)$') {
                    $script = "$([System.IO.Path]::GetFileNameWithoutExtension($source)).js"
                    $sharers = [System.Collections.Generic.List[object]]::new()

                    foreach ($file in $files) {
                        if (-not $declares.ContainsKey($file) -or -not $texts[$file].Contains($script, [System.StringComparison]::Ordinal)) {
                            continue
                        }

                        # The type naming the script is the one declared deepest around where its file name stands.
                        $namers = @(@(foreach ($at in [regex]::Matches($texts[$file], [regex]::Escape($script))) {
                                @($spans[$file] | Where-Object { $at.Index -ge $_[0] -and $at.Index -lt $_[1] } | Sort-Object { $_[0] } | Select-Object -Last 1) | ForEach-Object { $_[2] }
                            }) | Select-Object -Unique)
                        $namingFile = [System.IO.Path]::GetFileName($file)

                        foreach ($namer in $namers) {
                            if (-not $typeReasons.Contains($namer)) { $typeReasons[$namer] = "$($namer.Split('@')[0]) names $script; $changed" }
                        }

                        foreach ($type in $declares[$file]) {
                            $sharers.Add(@($type, $(if ($namers.Count -gt 0) { "$($type.Split('@')[0]) shares $namingFile with $($namers[0].Split('@')[0]), which names $script; $changed" } else { "$namingFile, which declares $($type.Split('@')[0]), names $script; $changed" })))
                        }
                    }

                    foreach ($sharer in $sharers) {
                        if (-not $typeReasons.Contains($sharer[0])) { $typeReasons[$sharer[0]] = $sharer[1] }
                    }
                }

                if ($typeReasons.Count -gt 0) {
                    foreach ($pair in $typeReasons.GetEnumerator()) { & $addType $pair.Key $pair.Value }
                    continue
                }

                if ($importers.ContainsKey($source) -and $source -match '^(?<folder>src/.+)/(?<entry>[^/]+)/[^/]+\.(js|mjs)$' -and [System.IO.File]::Exists((Join-Path $root "$($Matches['folder'])/$($Matches['entry']).js"))) {
                    continue
                }

                # A file declaring no type reaches the types of its folder.
                $neighbors = @($files | Where-Object { ((Split-Path -Parent $_) -replace '\\', '/') -eq $folder -and $declares.ContainsKey($_) } | ForEach-Object { $declares[$_] } | Sort-Object -Unique)

                if ($neighbors.Count -gt 0) {
                    foreach ($neighbor in $neighbors) { & $addType $neighbor "$shown, beside $($neighbor.Split('@')[0]), changed" }
                    continue
                }

                if ($checksOnly.Contains($sourceOwner.Project)) {
                    if (-not $everything) { $everything = "$shown, in $sourceProjectName, which the browser checks are built from, changed" }
                    continue
                }

                if (-not $reachedHosts.Contains('examples')) { $reachedHosts['examples'] = "$shown, in $sourceProjectName, which the examples' packages carry, changed" }
            }

            # Any other file reaches every host built from its project.
            foreach ($name in $hostClosures.Keys) {
                if ($hostClosures[$name].Contains($sourceOwner.Project) -and -not $reachedHosts.Contains($name)) {
                    $reachedHosts[$name] = "$shown, in $sourceProjectName, which $($hostTitles[$name]) is built from, changed"
                }
            }
        }
    }

    # The types reached reach the check pages naming them, and the hosts whose code or pages name them, by their names
    # alone, since the hosts and pages declare none of the product's types; a private nested type is one they can't name.
    foreach ($type in $reachedTypes.Keys) {
        if ($privateTypes.Contains($type)) {
            continue
        }

        $name = $type.Split('@')[0]

        foreach ($page in $pages) {
            if ($page.Names.Contains($name)) { & $addPage $page $reachedTypes[$type] }
        }

        if ($namedIn.ContainsKey($name)) {
            foreach ($hostName in $hostFolders.Keys) {
                if ($reachedHosts.Contains($hostName)) {
                    continue
                }

                foreach ($file in $namedIn[$name]) {
                    if (@($hostFolders[$hostName] | Where-Object { $file.StartsWith($_, [System.StringComparison]::Ordinal) }).Count -gt 0) {
                        $reachedHosts[$hostName] = "$([System.IO.Path]::GetFileName($file)), of $($hostTitles[$hostName]), names $name; $($reachedTypes[$type])"
                        break
                    }
                }
            }
        }
    }

    # The types reached of a project the checks alone are built from reach the checks whose files name them.
    if ($checksOnly.Count -gt 0) {
        $checkTexts = @{}
        $namingChecks = [System.Collections.Generic.HashSet[object]]::new()

        foreach ($type in $reachedTypes.Keys) {
            $declarer = $type.Substring($type.IndexOf('@') + 1)
            $owner = Get-PathOwner -ProjectFolder $folders -Path $declarer

            if ($privateTypes.Contains($type) -or -not $owner -or -not $checksOnly.Contains($owner.Project)) {
                continue
            }

            $name = $type.Split('@')[0]

            foreach ($check in $checks) {
                if (-not $checkTexts.ContainsKey($check.File)) { $checkTexts[$check.File] = [System.IO.File]::ReadAllText($check.File) }
                if (-not $namingChecks.Contains($check) -and $checkTexts[$check.File] -match "(?<![.\w])$name\b") {
                    $check.Reasons.Add("$([System.IO.Path]::GetFileName($check.File)) names $name; $($reachedTypes[$type])")
                    $null = $namingChecks.Add($check)
                }
            }
        }
    }

    # The pages and hosts reached reach the checks opening them, a check that may open any page reaching any.
    $reachedPaths = [ordered]@{}

    foreach ($page in $pages) {
        if ($reachedPages.Contains($page.File)) {
            foreach ($pagePath in $page.Paths) { $reachedPaths[$pagePath] = $reachedPages[$page.File] }
        }
    }

    foreach ($check in $checks) {
        if ($everything) {
            $check.Reasons.Add($everything)
            continue
        }

        if ($check.AnyPage -and $reachedPaths.Count -gt 0) {
            $check.Reasons.Add(@($reachedPaths.Values)[0])
        }

        foreach ($pagePath in $check.Pages) {
            if ($reachedPaths.Contains($pagePath)) { $check.Reasons.Add($reachedPaths[$pagePath]) }
        }

        foreach ($hostName in $reachedHosts.Keys) {
            if ($check.Hosts.Contains($hostName)) {
                $check.Reasons.Add($reachedHosts[$hostName])
            }
        }

        # A check reading a host's publish as files is reached by a change to any host.
        if ($check.Hosts.Contains('published') -and $reachedHosts.Count -gt 0) {
            $check.Reasons.Add(@($reachedHosts.Values)[0])
        }
    }

    foreach ($check in $checks) {
        if ($check.Reasons.Count -gt 0) {
            [pscustomobject]@{ Name = $check.Name; FullName = $check.FullName; Checks = $check.Checks; Reasons = @($check.Reasons | Select-Object -Unique); Everything = [bool]$everything }
        }
    }
}

# A call of Path.Combine, its arguments holding calls of their own two deep.
$script:PathCombineCall = 'Path\.Combine\((?<arguments>(?:[^()]|\((?:[^()]|\([^()]*\))*\))*)\)'

<#
.SYNOPSIS
Lists the paths of the repository's that each project under tests reads as source, where its code finds the
repository's folder through RepositoryFolder.

.DESCRIPTION
A project's code names a path from the repository's root in a string literal, or in the literals Path.Combine is given
one after another, joined as one path's segments, whose first segment is an entry at the root, the path ending where its
first space does. A project whose code never names the RepositoryFolder type, by a call of RepositoryFolder.Find or a
using static of it, reads nothing, and isn't listed.

.PARAMETER Context
The build context.

.PARAMETER ProjectFolder
The projects, as Get-ProjectFolder lists them.

.OUTPUTS
A dictionary from each reading project's full path to the paths its code names, each with the file naming it first.
#>
function Get-TestReadPath {
    [CmdletBinding()]
    [OutputType([hashtable])]
    param(
        [Parameter(Mandatory)] [psobject] $Context,
        [Parameter(Mandatory)] [object[]] $ProjectFolder
    )

    $root = $Context.RepositoryRoot
    $rootEntries = [System.Collections.Generic.HashSet[string]]::new([string[]]@(Get-ChildItem -LiteralPath $root -Force | ForEach-Object Name), [System.StringComparer]::Ordinal)
    $codeFiles = @{}

    foreach ($file in @(git -C $root ls-files --cached --others --exclude-standard -- 'tests' | Where-Object { $_ -match '\.(cs|razor)$' -and $_ -notmatch '(^|/)(bin|obj)/' })) {
        $owner = Get-PathOwner -ProjectFolder $ProjectFolder -Path $file

        if ($owner) {
            if (-not $codeFiles.ContainsKey($owner.Project)) { $codeFiles[$owner.Project] = [System.Collections.Generic.List[string]]::new() }
            $codeFiles[$owner.Project].Add($file)
        }
    }

    $readPaths = @{}

    foreach ($project in $codeFiles.Keys) {
        $texts = [ordered]@{}

        foreach ($file in $codeFiles[$project]) {
            $full = Join-Path $root $file
            if ([System.IO.File]::Exists($full)) { $texts[$file] = [System.IO.File]::ReadAllText($full) }
        }

        if (@($texts.Values | Where-Object { $_ -cmatch '\bRepositoryFolder\b' }).Count -eq 0) {
            continue
        }

        $named = [ordered]@{}

        foreach ($file in $texts.Keys) {
            # The literals Path.Combine is given one after another are one path's segments, and every other literal a path of
            # its own.
            $paths = [System.Collections.Generic.List[string]]::new()

            foreach ($call in [regex]::Matches($texts[$file], $script:PathCombineCall)) {
                foreach ($run in [regex]::Matches($call.Groups['arguments'].Value, '"[^"\r\n]*"(?:\s*,\s*"[^"\r\n]*")*')) {
                    $paths.Add((@([regex]::Matches($run.Value, '"(?<text>[^"\r\n]*)"') | ForEach-Object { $_.Groups['text'].Value }) -join '/'))
                }
            }

            foreach ($match in [regex]::Matches([regex]::Replace($texts[$file], $script:PathCombineCall, ''), '"(?<text>[^"\r\n]*)"')) {
                $paths.Add($match.Groups['text'].Value)
            }

            foreach ($path in $paths) {
                $text = (($path -replace '\\+', '/') -split '\s', 2)[0].Trim('/')

                if ($text -and $rootEntries.Contains($text.Split('/')[0]) -and -not $named.Contains($text)) {
                    $named[$text] = [System.IO.Path]::GetFileName($file)
                }
            }
        }

        $readPaths[$project] = $named
    }

    $readPaths
}

<#
.SYNOPSIS
Lists the .NET test projects a set of changed files reaches, each with why.

.DESCRIPTION
A test project is one dotnet test runs, which its reference to the test SDK marks, as Resolve-TestProject finds them. A
changed file inside a project reaches each test project built from that project, directly or through another. A test
project whose code, or the code of a test project it is built from under tests, finds the repository's folder through
RepositoryFolder reads the repository's files as source: a changed file reaches it where it is, or lies under, a path
that code names from the repository's root, as "src", "README.md" or "src/Blazor/Forma.Blazor/Components" name one: a
string literal, or the literals Path.Combine is given one after another, joined as one path's segments, whose first
segment is an entry at the root, the path ending where its first space does. A file every project's build reads, as
Get-SharedBuildPath lists them, and any other file outside every project that the build reads, reaches every test
project; the root build properties file changed in its version alone, the list of each package's files, the examples'
files and the files nothing builds reach only the test projects reading them.

.PARAMETER Context
The build context.

.PARAMETER ChangedPath
The changed files, relative to the repository's root with forward slashes.

.PARAMETER VersionOnlyPath
The changed files whose change is the version alone, as Get-VersionOnlyChangePath lists them.

.OUTPUTS
Each test project reached, by its name and its project file's full path, with why, and whether the change reaches every
test project.
#>
function Get-AffectedTestProject {
    [CmdletBinding()]
    [OutputType([psobject])]
    param(
        [Parameter(Mandatory)] [psobject] $Context,
        [AllowEmptyCollection()] [string[]] $ChangedPath = @(),
        [AllowEmptyCollection()] [string[]] $VersionOnlyPath = @()
    )

    if ($ChangedPath.Count -eq 0) {
        return
    }

    $root = $Context.RepositoryRoot
    $graph = Get-ProjectGraph -Context $Context
    $testProjects = @($graph.Keys | Where-Object { Select-String -LiteralPath $_ -Pattern 'Microsoft.NET.Test.Sdk' -SimpleMatch -Quiet } | Sort-Object { [System.IO.Path]::GetFileNameWithoutExtension($_) })
    $nameOf = { param($Project) [System.IO.Path]::GetFileNameWithoutExtension($Project) }
    $sharedBuildPaths = @(Get-SharedBuildPath -RepositoryRoot $root)

    $folders = Get-ProjectFolder -Graph $graph
    $ownerOf = { param($Path) $owner = Get-PathOwner -ProjectFolder $folders -Path $Path; if ($owner) { $owner.Project } }

    $everything = $null

    foreach ($path in $ChangedPath) {
        if (Test-SharedBuildPath -SharedBuildPath $sharedBuildPaths -Path $path) {
            $everything = "$path, which every project's build reads, changed"
            break
        }

        if (-not (& $ownerOf $path) -and $path -notmatch $script:UnbuiltPath -and $VersionOnlyPath -notcontains $path) {
            $everything = "$path, which the build reads, changed"
            break
        }
    }

    if ($everything) {
        foreach ($project in $testProjects) {
            [pscustomobject]@{ Name = & $nameOf $project; Project = $project; Reasons = @($everything); Everything = $true }
        }

        return
    }

    $readPaths = Get-TestReadPath -Context $Context -ProjectFolder $folders

    foreach ($project in $testProjects) {
        $closure = @(Get-ProjectClosure -Graph $graph -Project $project)
        $reasons = [System.Collections.Generic.List[string]]::new()

        foreach ($path in $ChangedPath) {
            $owner = & $ownerOf $path

            if ($owner -and $owner -eq $project) {
                $reasons.Add("its own file changed, $path")
            }
            elseif ($owner -and $closure -contains $owner) {
                $reasons.Add("$path, in $(& $nameOf $owner), which it is built from, changed")
            }

            foreach ($reader in @($closure | Where-Object { $readPaths.ContainsKey($_) })) {
                $read = @($readPaths[$reader].Keys | Where-Object { $path -ceq $_ -or $path.StartsWith("$_/", [System.StringComparison]::Ordinal) } | Sort-Object Length -Descending | Select-Object -First 1)

                if ($read.Count -gt 0) {
                    $reasons.Add($(if ($read[0] -ceq $path) { "$($readPaths[$reader][$read[0]]) reads $path, which changed" } else { "$($readPaths[$reader][$read[0]]) reads the files under $($read[0]), and $path changed" }))
                    break
                }
            }
        }

        if ($reasons.Count -gt 0) {
            [pscustomobject]@{ Name = & $nameOf $project; Project = $project; Reasons = @($reasons | Select-Object -Unique); Everything = $false }
        }
    }
}

# The most facts and theories of a change set's browser checks the check loop runs while a change is made, about 300 checks
# once each runs in its runtimes.
$script:AffectedCheckLoopLimit = 50

<#
.SYNOPSIS
Tells whether the check loop runs the browser checks a change set reaches while it's made: none of them is chosen for
reaching every check, and they hold no more facts and theories than the limit.

.PARAMETER Check
The checks chosen, as Get-AffectedCheck gives them.

.OUTPUTS
Whether the check loop runs the checks.
#>
function Test-AffectedCheckFitsLoop {
    [CmdletBinding()]
    [OutputType([bool])]
    param([AllowEmptyCollection()] [psobject[]] $Check = @())

    if (@($Check | Where-Object { $_.Everything }).Count -gt 0) {
        return $false
    }

    $factAndTheoryCount = ($Check | ForEach-Object { $_.Checks.Count } | Measure-Object -Sum).Sum
    $factAndTheoryCount -le $script:AffectedCheckLoopLimit
}

<#
.SYNOPSIS
Packs the packages given and checks their files against eng/package-files.txt.

.DESCRIPTION
Each package is packed from its project, in Release, into the browser output's affected-packages folder, which the step
empties first, with no package validation, since the check reads the files alone. Its files are then compared with
the list for that package as Test-PackageFile compares them, the files found written to package-files.txt in that
folder.

.PARAMETER Context
The build context.

.PARAMETER Package
The packages, by their ids and their projects' full paths, as Get-ChangedPackage lists them.

.OUTPUTS
The step's result.
#>
function Invoke-PackageFileCheck {
    [CmdletBinding(SupportsShouldProcess)]
    [OutputType([psobject])]
    param(
        [Parameter(Mandatory)] [psobject] $Context,
        [Parameter(Mandatory)] [psobject[]] $Package
    )

    $output = Join-Path $Context.BrowserOutput 'affected-packages'
    $list = Join-Path $Context.RepositoryRoot 'eng' 'package-files.txt'
    $testPackageFile = ${function:Test-PackageFile}
    $ids = @($Package | ForEach-Object PackageId)

    Invoke-BuildStep -Name 'package files' -Target $Context.RepositoryRoot -Description "dotnet pack $($ids -join ', ') in Release, with no package validation, and check each package's files against eng/package-files.txt" -WhatIf:$WhatIfPreference -Command {
        if (Test-Path -LiteralPath $output) {
            Remove-Item -LiteralPath $output -Recurse -Force
        }

        foreach ($item in $Package) {
            dotnet pack $item.Project -c Release -o $output --nologo -v:q -p:EnablePackageValidation=false

            if ($LASTEXITCODE -ne 0) {
                return
            }
        }

        $differences = @(& $testPackageFile -Directory $output -ListPath $list -FoundPath (Join-Path $output 'package-files.txt') -PackageId $ids)

        if ($differences.Count -gt 0) {
            throw "The packages' files differ from eng/package-files.txt, and what the pack made is in $(Join-Path $output 'package-files.txt'):`n   $($differences -join "`n   ")"
        }

        Write-Host "   the files of $($ids -join ', ') match eng/package-files.txt"
    }.GetNewClosure()
}

<#
.SYNOPSIS
Lists the .NET test projects and the browser checks a change set reaches, each with why it was chosen, and runs them
where asked.

.DESCRIPTION
The change set is what HEAD and the working tree hold since their common ancestor with the base, as Get-ChangeSetPath
reads it, and the checks it reaches are worked out as Get-AffectedCheck sets out. Each check is listed with its first
reasons, then the filter selecting them. A check the loop doesn't serve, one reading a published host, the examples or
a web view, and the web view's and Android's rows of every check chosen, are named apart with the browser.ps1 command
that runs them. -Run hands the rest to the check loop, with the component checks' early runs, which a change set's
development gate runs for the components it reaches. A change set reaching no check runs none. One whose checks the loop
doesn't run, as Test-AffectedCheckFitsLoop decides, is told that the landing's affected set runs them, through the check
map's Reached check, and -Run runs none of them.

The .NET test projects the change set reaches, as Get-AffectedTestProject lists them, are listed with why and the
test.ps1 command that runs them, and -Run runs them first, as Test-Solution does, whether or not the loop runs the browser
checks. A change set reaching every test project runs none of them here: the fast gate runs the unit and bUnit
suites, and the landing's affected set every other suite, through the check map's Reached check.

The packages whose files the change set can change, as Get-ChangedPackage lists them, are listed with why, and -Run
checks their files once the test projects pass, as Invoke-PackageFileCheck does, whether or not the loop runs the
browser checks.

.PARAMETER Context
The build context.

.PARAMETER Base
The commit or branch the change set left, dev by default.

.PARAMETER Run
Runs the test projects chosen, checks the packages' files, then runs the checks chosen through the check loop, each
stage once the one before it passes.

.PARAMETER Visible
Opens a visible browser window rather than a headless one, for the checks run.

.PARAMETER Times
Repeats the checks run, continuing past a failure.

.OUTPUTS
The step's result, and the result of each stage -Run runs.
#>
function Invoke-AffectedCheck {
    [CmdletBinding(SupportsShouldProcess)]
    [OutputType([psobject])]
    param(
        [Parameter(Mandatory)] [psobject] $Context,
        [string] $Base = 'dev',
        [switch] $Run,
        [switch] $Visible,
        [ValidateRange(1, 10000)] [int] $Times = 1
    )

    if (-not $Run -and ($Visible -or $Times -ne 1)) {
        throw '-Visible and -Times say how the checks run, which -Run asks for.'
    }

    $getChangeSetPath = ${function:Get-ChangeSetPath}
    $getVersionOnlyChangePath = ${function:Get-VersionOnlyChangePath}
    $getChangedPackage = ${function:Get-ChangedPackage}
    $getAffectedTestProject = ${function:Get-AffectedTestProject}
    $packages = [System.Collections.Generic.List[psobject]]::new()
    $testProjects = [System.Collections.Generic.List[psobject]]::new()
    $getAffectedCheck = ${function:Get-AffectedCheck}
    $testLoopServedCheck = ${function:Test-LoopServedCheck}
    $testAffectedCheckFitsLoop = ${function:Test-AffectedCheckFitsLoop}
    $loopLimit = $script:AffectedCheckLoopLimit
    $selection = [pscustomobject]@{ Filter = $null; Everything = $false }
    $description = "list the .NET test projects and the browser checks the change set since $Base reaches, each with why, and the packages whose files it can change"

    if ($Run) {
        $description += ', then run those test projects, check those packages'' files against eng/package-files.txt and run the checks through the check loop with the component checks'' early runs'
    }

    $result = Invoke-BuildStep -Name 'affected' -Target $Context.RepositoryRoot -Description $description -WhatIf:$WhatIfPreference -Command {
        $paths = @(& $getChangeSetPath -Context $Context -Base $Base)
        $versionOnly = @(& $getVersionOnlyChangePath -Context $Context -Base $Base -ChangedPath $paths)
        $checks = @(& $getAffectedCheck -Context $Context -ChangedPath $paths -VersionOnlyPath $versionOnly)
        Write-Host ("   {0} files changed since {1}" -f $paths.Count, $Base)

        $reachedTests = @(& $getAffectedTestProject -Context $Context -ChangedPath $paths -VersionOnlyPath $versionOnly)

        if ($reachedTests.Count -gt 0 -and $reachedTests[0].Everything) {
            Write-Host "   every test project, since $($reachedTests[0].Reasons[0]); the fast gate runs the unit and bUnit suites, and the landing's affected set every other suite, through the check map's Reached check"
        }
        elseif ($reachedTests.Count -gt 0) {
            foreach ($test in $reachedTests) {
                $testProjects.Add($test)
                Write-Host "   the test project $($test.Name)"

                foreach ($reason in @($test.Reasons | Select-Object -First 3)) {
                    Write-Host "      $reason"
                }

                if ($test.Reasons.Count -gt 3) {
                    Write-Host "      and $($test.Reasons.Count - 3) more"
                }
            }

            Write-Host "   test.ps1 runs them: ./scripts/build/test.ps1 DotNet -Project $($reachedTests.Name -join ', ')"
        }
        else {
            Write-Host '   no test project reaches what changed'
        }

        foreach ($package in @(& $getChangedPackage -Context $Context -Base $Base)) {
            $packages.Add($package)
            Write-Host "   the files of $($package.PackageId), since $($package.Reason); -Run packs it and checks them against eng/package-files.txt"
        }

        if ($checks.Count -eq 0) {
            Write-Host '   no browser check reaches what changed'
            return
        }

        if ($checks[0].Everything) {
            $selection.Everything = $true
            Write-Host "   every browser check, since $($checks[0].Reasons[0]); the landing's affected set runs them, through the check map's Reached check"
            return
        }

        foreach ($check in $checks) {
            Write-Host "   $($check.Name)"

            foreach ($reason in @($check.Reasons | Select-Object -First 3)) {
                Write-Host "      $reason"
            }

            if ($check.Reasons.Count -gt 3) {
                Write-Host "      and $($check.Reasons.Count - 3) more"
            }
        }

        # A check is the loop's where it serves every fact and theory of it in every runtime but a web view's and Android's.
        $served = [System.Collections.Generic.List[psobject]]::new()
        $unserved = [System.Collections.Generic.List[psobject]]::new()

        foreach ($check in $checks) {
            if (@($check.Checks.Values | Where-Object { -not (& $testLoopServedCheck -Check $_) }).Count -eq 0) {
                $served.Add($check)
            }
            else {
                $unserved.Add($check)
            }
        }

        $terms = @($served | ForEach-Object { "FullyQualifiedName~$($_.FullName)." })
        $allTerms = @($checks | ForEach-Object { "FullyQualifiedName~$($_.FullName)." })

        Write-Host ''
        Write-Host "   the filter: $($allTerms -join '|')"
        $fitsLoop = & $testAffectedCheckFitsLoop -Check $checks

        if ($terms.Count -gt 0 -and $fitsLoop) {
            $selection.Filter = "($($terms -join '|'))&Runtime!=webview&Runtime!=android"
        }

        # What the loop doesn't serve runs through the browser step: the unserved checks, and the web view's rows of the rest.
        $webViewTerms = @($served | Where-Object { @($_.Checks.Values | Where-Object HasWebViewRow).Count -gt 0 } | ForEach-Object { "FullyQualifiedName~$($_.FullName)." })
        $apart = @($unserved | ForEach-Object { "FullyQualifiedName~$($_.FullName)." }) + @(if ($webViewTerms.Count -gt 0) { "($($webViewTerms -join '|'))&Runtime=webview" })
        $apartNames = @(
            if ($webViewTerms.Count -gt 0) { "the web view's rows" }
            if ($unserved.Count -gt 0) { $unserved.Name -join ', ' }
        )

        if ($apart.Count -gt 0) {
            Write-Host "   the loop doesn't serve $($apartNames -join ' or '); browser.ps1 runs them: ./scripts/build/browser.ps1 -Filter '$($apart -join '|')'"
        }

        if (-not $fitsLoop) {
            $factAndTheoryCount = ($checks | ForEach-Object { $_.Checks.Count } | Measure-Object -Sum).Sum
            Write-Host "   $factAndTheoryCount facts and theories, more than the $loopLimit the loop runs: the landing's affected set runs them, through the check map's Reached check, and the loop runs none"
        }
    }.GetNewClosure()

    $result

    if ($Run -and -not $WhatIfPreference -and $result.Passed -and $testProjects.Count -gt 0) {
        $testResult = Test-Solution -Context $Context -Project @($testProjects.Name)
        $testResult

        if (-not $testResult.Passed) {
            return
        }
    }

    if ($Run -and -not $WhatIfPreference -and $result.Passed -and $packages.Count -gt 0) {
        $packageResult = Invoke-PackageFileCheck -Context $Context -Package $packages
        $packageResult

        if (-not $packageResult.Passed) {
            return
        }
    }

    if ($Run -and -not $WhatIfPreference -and $result.Passed -and $selection.Filter) {
        Invoke-CheckLoop -Context $Context -Filter $selection.Filter -Early -Visible:$Visible -Times $Times
    }
    elseif ($Run -and $WhatIfPreference) {
        Invoke-BuildStep -Name 'test' -Target $Context.TestSelection -Description 'dotnet test, the test projects the change set reaches' -Command {} -WhatIf
        Invoke-CheckLoop -Context $Context -Filter 'the checks the change set reaches' -Early -Visible:$Visible -Times $Times -WhatIf
    }
}

# The gate's steps the fast gate doesn't run, each with the paths it reads, as -match reads them: the format check the
# code and what sets its style, the locale lint the locale files, its configuration and the code naming their keys, the
# task scripts' contract and the build's own cases the scripts and what the cases read, and the shuffled script tests
# the scripts and their tests.
$script:ReachedStepPath = [ordered]@{
    format  = '\.(cs|razor|csproj|props|targets|slnx)$|(^|/)\.editorconfig$|^global\.json$'
    locales = '(^|/)\.locales/|^src/Locales/|\.(cs|razor)$|^\.locali\.json$|^\.config/dotnet-tools\.json$|^global\.json$'
    tooling = '^scripts/|^build\.ps1$|^\.config/|^\.claude/dev-workflows\.json$|^global\.json$'
    shuffle = '(^|/)wwwroot/.*\.m?js$|^tests/scripts/'
}

<#
.SYNOPSIS
Works out the items of the check map's Reached check that a set of changed paths reaches, each with why.

.DESCRIPTION
The Reached check runs what a change reaches of the gate beyond the fast gate, on this machine and in the Linux tier.
Each part of it is an item, named as the check's selection names it, in the order the check runs them:

- format, locales, tooling and shuffle, the gate's steps the fast gate doesn't run, each where a changed path is one it
  reads;
- tests/<project>, each test project Get-AffectedTestProject reaches that the fast gate doesn't run;
- packages/<id>, each package Get-ChangedPackage names, where a changed path lies in a packed project's folder or is
  eng/package-files.txt;
- browser/<check>, each browser check Get-AffectedCheck reaches, by its class's full name, or browser where it reaches
  every check;
- linux/fast, the fast gate in the Linux tier, where the change reaches any test project, with linux/tests/<project>
  for each tests/<project>, and linux/browser or linux/browser/<check> for the browser checks, but for a check in the
  web view collection, which runs in WebView2 alone, on Windows.

A change that reaches every test project and every browser check reaches every item. The root build properties file's
version, and what each package's files gained, lost or renamed, are read since the common ancestor with the base.

.PARAMETER Context
The build context.

.PARAMETER ChangedPath
The changed paths, relative to the repository's root with forward slashes.

.PARAMETER Base
The commit or branch the change left, at whose common ancestor the root build properties file's version is compared.

.PARAMETER Everything
Every item, whatever changed.

.OUTPUTS
Each item, by its name, with why it was chosen.
#>
function Get-ReachedSelection {
    [CmdletBinding()]
    [OutputType([psobject])]
    param(
        [Parameter(Mandatory)] [psobject] $Context,
        [AllowEmptyCollection()] [string[]] $ChangedPath = @(),
        [string] $Base = 'origin/dev',
        [switch] $Everything
    )

    $item = { param([string] $Name, [string[]] $Reasons) [pscustomobject]@{ Name = $Name; Reasons = @($Reasons) } }
    $fastProjects = @(Get-FastTestProject -Context $Context | ForEach-Object BaseName)
    $packed = @(Get-PackedProject -Context $Context)

    if ($Everything) {
        $tests = @((Get-ProjectGraph -Context $Context).Keys |
                Where-Object { Select-String -LiteralPath $_ -Pattern 'Microsoft.NET.Test.Sdk' -SimpleMatch -Quiet } |
                ForEach-Object { [pscustomobject]@{ Name = [System.IO.Path]::GetFileNameWithoutExtension($_); Reasons = @('every item was asked for') } } |
                Where-Object Name -NotIn $fastProjects |
                Sort-Object Name)
        $checks = @([pscustomobject]@{ Everything = $true; Reasons = @('every item was asked for') })
        $packages = @($packed | ForEach-Object { [pscustomobject]@{ PackageId = $_.PackageId; Reason = 'every item was asked for' } })
        $steps = @($script:ReachedStepPath.Keys | ForEach-Object { & $item $_ 'every item was asked for' })
        $reachesTests = $true
    }
    else {
        $versionOnly = @(if ($ChangedPath -ccontains 'Directory.Build.props') { Get-VersionOnlyChangePath -Context $Context -Base $Base -ChangedPath $ChangedPath })
        $reachedTests = @(Get-AffectedTestProject -Context $Context -ChangedPath $ChangedPath -VersionOnlyPath $versionOnly)
        $checks = @(Get-AffectedCheck -Context $Context -ChangedPath $ChangedPath -VersionOnlyPath $versionOnly)
        $isWhole = $reachedTests.Count -gt 0 -and $reachedTests[0].Everything -and $checks.Count -gt 0 -and $checks[0].Everything

        if ($isWhole) {
            return Get-ReachedSelection -Context $Context -Everything
        }

        $tests = @($reachedTests | Where-Object Name -NotIn $fastProjects)
        $reachesTests = $reachedTests.Count -gt 0
        $steps = @(foreach ($step in $script:ReachedStepPath.Keys) {
                $reaching = @($ChangedPath | Where-Object { $_ -match $script:ReachedStepPath[$step] -and $versionOnly -notcontains $_ })
                if ($reaching.Count -gt 0) { & $item $step @($reaching | ForEach-Object { "$_ changed" }) }
            })

        $isPackagePath = $ChangedPath -ccontains 'eng/package-files.txt' -or @($ChangedPath | Where-Object { Get-PathOwner -ProjectFolder $packed -Path $_ }).Count -gt 0
        $packages = @(if ($isPackagePath) { Get-ChangedPackage -Context $Context -Base $Base })
    }

    $steps

    foreach ($test in $tests) {
        & $item "tests/$($test.Name)" $test.Reasons
    }

    foreach ($group in @($packages | Group-Object PackageId | Sort-Object Name)) {
        & $item "packages/$($group.Name)" @($group.Group.Reason)
    }

    $browser = @(
        if ($checks.Count -gt 0 -and $checks[0].Everything) { [pscustomobject]@{ FullName = ''; Suffix = ''; Reasons = $checks[0].Reasons } }
        else { $checks | ForEach-Object { [pscustomobject]@{ FullName = $_.FullName; Suffix = "/$($_.FullName)"; Reasons = $_.Reasons } } })

    # The classes in the web view collection, each by its full name, which the Linux tier skips whole.
    $webViewClasses = @(if (@($browser | Where-Object FullName).Count -gt 0) {
            $attribute = '\[Collection\(WebViewChecks\.Name\)\]\s*(?:\[[^\]]*\]\s*)*public\s+(?:sealed\s+)?(?:partial\s+)?class\s+(?<name>\w+)'
            foreach ($file in Get-ChildItem -LiteralPath (Split-Path -Parent $Context.BrowserChecks) -Filter '*.cs' -Recurse -File) {
                if ($file.FullName -match '[\\/](bin|obj)[\\/]') { continue }
                $source = [System.IO.File]::ReadAllText($file.FullName)
                $namespace = if ($source -match '(?m)^namespace\s+(?<namespace>[\w.]+)') { $Matches['namespace'] } else { '' }
                foreach ($match in [regex]::Matches($source, $attribute)) { "$namespace.$($match.Groups['name'].Value)" }
            }
        })

    foreach ($entry in $browser) {
        & $item "browser$($entry.Suffix)" $entry.Reasons
    }

    if ($reachesTests) {
        & $item 'linux/fast' 'the change reaches a test project'
    }

    foreach ($test in $tests) {
        & $item "linux/tests/$($test.Name)" $test.Reasons
    }

    foreach ($entry in @($browser | Where-Object { -not $_.FullName -or $_.FullName -cnotin $webViewClasses })) {
        & $item "linux/browser$($entry.Suffix)" $entry.Reasons
    }
}

<#
.SYNOPSIS
Runs the items of the check map's Reached check, in order, up to the first step that fails.

.DESCRIPTION
Each item runs as the gate runs its step, in the order Get-ReachedSelection gives them, and the run stops at the first
step that fails, as a change's checks do:

- format, locales, tooling and shuffle, as Test-SolutionFormat, Test-SolutionLocale, Test-BuildTooling and
  Test-BrowserScript -Shuffle on the commit's seed run them;
- the tests/ items, as Test-Solution runs the projects they name;
- the packages/ items, as Invoke-PackageFileCheck packs and checks them;
- the browser/ items, as Test-BrowserCheck runs the checks they name, or browser, every check, with the component
  checks' early runs, in every runtime this machine runs, a web view's among them;
- the linux/ items, as Test-LinuxCheck runs the fast gate, the test projects, and the browser checks with their early
  runs, in the Linux tier.

No selection runs every item.

.PARAMETER Context
The build context.

.PARAMETER Selection
The items, as Get-ReachedSelection names them.

.OUTPUTS
Each step's result.
#>
function Invoke-ReachedSelection {
    [CmdletBinding(SupportsShouldProcess)]
    [OutputType([psobject])]
    param(
        [Parameter(Mandatory)] [psobject] $Context,
        [AllowEmptyCollection()] [string[]] $Selection
    )

    if ($null -eq $Selection) {
        $Selection = @(Get-ReachedSelection -Context $Context -Everything | ForEach-Object Name)
    }

    $known = '^(format|locales|tooling|shuffle|browser|linux/fast|linux/browser|(tests|packages|browser|linux/tests|linux/browser)/[^/]+)$'
    $unknown = @($Selection | Where-Object { $_ -cnotmatch $known })

    if ($unknown.Count -gt 0) {
        throw "The Reached check has no item $($unknown -join ', '), where its items are format, locales, tooling, shuffle, tests/<project>, packages/<id>, browser, browser/<check> and the same under linux/."
    }

    $isAndroid = [bool](Get-PlatformCheck -Context $Context | Where-Object { $_.Name -eq 'android' -and $_.CanRun })
    $filterOf = { param([string[]] $Checks) (@($Checks | ForEach-Object { "FullyQualifiedName~$_." }) -join '|') }
    $named = { param([string] $Prefix) @($Selection | Where-Object { $_.StartsWith($Prefix, [System.StringComparison]::Ordinal) } | ForEach-Object { $_.Substring($Prefix.Length) }) }

    $tests = @(& $named 'tests/')
    $packageIds = @(& $named 'packages/')
    $packed = @(if ($packageIds.Count -gt 0) { Get-PackedProject -Context $Context })
    $missing = @($packageIds | Where-Object { $_ -notin $packed.PackageId })

    if ($missing.Count -gt 0) {
        throw "The Reached check names the package $($missing -join ', '), which no project of the solution's packs."
    }

    $hasFailed = { param($Result) @($Result | Where-Object { -not $_.PSObject.Properties['NotRun'] -and -not $_.Passed }).Count -gt 0 }
    $linuxTests = @(& $named 'linux/tests/')
    $steps = [System.Collections.Generic.List[scriptblock]]::new()
    if ($Selection -ccontains 'format') { $steps.Add({ Test-SolutionFormat -Context $Context -WhatIf:$WhatIfPreference }) }
    if ($Selection -ccontains 'locales') { $steps.Add({ Test-SolutionLocale -Context $Context -WhatIf:$WhatIfPreference }) }
    if ($Selection -ccontains 'tooling') { $steps.Add({ Test-BuildTooling -Context $Context -WhatIf:$WhatIfPreference }) }
    if ($Selection -ccontains 'shuffle') { $steps.Add({ Test-BrowserScript -Context $Context -Shuffle -Seed (Get-CommitSeed -Context $Context) -WhatIf:$WhatIfPreference }) }
    if ($tests.Count -gt 0) { $steps.Add({ Test-Solution -Context $Context -Project $tests -WhatIf:$WhatIfPreference }) }
    if ($packageIds.Count -gt 0) { $steps.Add({ Invoke-PackageFileCheck -Context $Context -Package @($packed | Where-Object PackageId -In $packageIds) -WhatIf:$WhatIfPreference }) }

    if ($Selection -ccontains 'browser') {
        $steps.Add({ Test-BrowserCheck -Context $Context -Android:$isAndroid -Early -WhatIf:$WhatIfPreference })
        if ($isAndroid) { $steps.Add({ Test-MobileExample -Context $Context -Platform Android -WhatIf:$WhatIfPreference }) }
    }
    elseif (@(& $named 'browser/').Count -gt 0) {
        $steps.Add({ Test-BrowserCheck -Context $Context -Android:$isAndroid -Early -Filter (& $filterOf (& $named 'browser/')) -WhatIf:$WhatIfPreference })
    }

    if ($Selection -ccontains 'linux/fast') { $steps.Add({ Test-LinuxCheck -Context $Context -Fast -WhatIf:$WhatIfPreference }) }

    if ($linuxTests.Count -gt 0) {
        $steps.Add({
                foreach ($test in $linuxTests) {
                    $result = @(Test-LinuxCheck -Context $Context -Project $test -WhatIf:$WhatIfPreference)
                    $result
                    if (& $hasFailed $result) { break }
                }
            })
    }

    if ($Selection -ccontains 'linux/browser') {
        $steps.Add({ Test-LinuxCheck -Context $Context -Browser -Early -WhatIf:$WhatIfPreference })
    }
    elseif (@(& $named 'linux/browser/').Count -gt 0) {
        $steps.Add({ Test-LinuxCheck -Context $Context -Browser -Early -Filter (& $filterOf (& $named 'linux/browser/')) -WhatIf:$WhatIfPreference })
    }

    foreach ($step in $steps) {
        $results = @(& $step)
        $results

        if (& $hasFailed $results) {
            break
        }
    }
}

<#
.SYNOPSIS
Builds the MAUI example host from the solution's packages for Android, iOS or Mac Catalyst, and drives it on the Android environment's emulator.

.DESCRIPTION
A Blazor Hybrid application on a phone, a tablet or a Mac takes Forma's packages as a host outside the repository
takes them, so the solution is packed at the version the root properties file declares, that version is cleared
from the packages folder the examples restore into first, and the MAUI example host is built from the packages for
the platform named, in Release, which trims it as the platform's own build does, so a package that doesn't load or
a trim warning there fails here. Each platform needs its workload, maui-android, maui-ios or maui-maccatalyst; iOS and Mac Catalyst
build on a Mac alone, and iOS builds for the simulator, which needs no signing. Where the Android environment
.config/android.json declares is installed as declared, the Android build is built with its JDK and installed on its
emulator, booted where it isn't running, and the MAUI example's smoke check on Android drives its web view, writing its
results to the browser output's mobile-results folder, which the step empties first; elsewhere the step says why, and
builds alone.

.PARAMETER Context
The build context.

.PARAMETER Platform
The platform the MAUI example host is built for: Android, iOS or MacCatalyst.

.OUTPUTS
The step's result.
#>
function Test-MobileExample {
    [CmdletBinding(SupportsShouldProcess)]
    [OutputType([psobject])]
    param(
        [Parameter(Mandatory)] [psobject] $Context,
        [Parameter(Mandatory)] [ValidateSet('Android', 'iOS', 'MacCatalyst')] [string] $Platform
    )

    $solution = $Context.Solution
    $examples = $Context.BrowserExamples
    $example = Join-Path $examples 'Forma.Examples.Maui'
    $themesMaui = $Context.ThemesMaui
    $checks = $Context.AndroidChecks
    $packagesOutput = Join-Path $Context.BrowserOutput 'packages'
    $resultsOutput = Join-Path $Context.BrowserOutput 'mobile-results'
    $version = $Context.Version
    $platformName = $Platform.ToLowerInvariant()
    $workload = "maui-$platformName"
    $isSimulator = $Platform -eq 'iOS'
    $androidEnvironment = if ($Platform -eq 'Android') { Get-AndroidEnvironment -Context $Context } else { $null }
    $invokeOnAndroidEmulator = ${function:Invoke-OnAndroidEmulator}
    $clearExamplePackage = ${function:Clear-ExamplePackage}
    $assertExamplePackagePath = ${function:Assert-ExamplePackagePath}
    $getBrowserCheckOutcome = ${function:Get-BrowserCheckOutcome}
    $writeCheckOutcome = ${function:Write-CheckOutcome}
    $writeBuildPhase = ${function:Write-BuildPhase}
    $convertXunitReport = ${function:ConvertFrom-XunitReport}
    $writeLatestPackageBaselineFile = ${function:Write-LatestPackageBaselineFile}

    $description = "dotnet pack the solution and build the MAUI example host from it for $Platform"

    if ($Platform -eq 'Android') {
        $description += if ($androidEnvironment.IsReady) {
            ", with the Android environment's JDK, then drive it on the Android environment's emulator, $($androidEnvironment.Serial), each smoke check reported as it finishes and what failed listed once they have run"
        }
        else {
            ", and not drive it, since $($androidEnvironment.Reason)"
        }
    }

    Invoke-BuildStep -Name 'mobile' -Target $example -Description $description -Timings $Context.Timings -WhatIf:$WhatIfPreference -Command {
        if (-not (dotnet workload list | Select-String -Pattern "^\s*$workload\s" -Quiet)) {
            throw "The MAUI example host for $Platform needs the $workload workload: dotnet workload install $workload"
        }

        if (Test-Path -LiteralPath $packagesOutput) {
            Remove-Item -LiteralPath $packagesOutput -Recurse -Force
        }

        # The packages are packed at the version a release would carry, each validated against the latest release's, as the
        # browser step packs them.
        $baselineArguments = @(& $writeLatestPackageBaselineFile -Context $Context)
        & $writeBuildPhase -Name 'packing the packages the example is built from'
        dotnet pack $solution -c Release -o $packagesOutput --nologo -v:q @baselineArguments

        if ($LASTEXITCODE -ne 0) {
            return
        }

        # The theme's MAUI part stands outside the solution and targets each platform; Android's example takes it, packed for Android.
        if ($platformName -eq 'android') {
            $themesArguments = @($themesMaui, '-c', 'Release', '-o', $packagesOutput, '-p:FormaMauiPlatforms=android', '--nologo', '-v:q') + $baselineArguments

            if ($androidEnvironment.IsReady) {
                $themesArguments += "-p:JavaSdkDirectory=$($androidEnvironment.JavaHome)", "-p:AndroidSdkDirectory=$($androidEnvironment.Sdk)"
            }

            dotnet pack @themesArguments

            if ($LASTEXITCODE -ne 0) {
                return
            }
        }

        & $clearExamplePackage -Examples $examples -Version $version

        $arguments = @($example, '-c', 'Release', "-p:FormaVersion=$version", "-p:FormaExamplePlatform=$platformName", '--force', '--nologo', '-v:q')

        if ($isSimulator) {
            $arguments += '-p:RuntimeIdentifier=iossimulator-arm64'
        }

        if ($androidEnvironment.IsReady) {
            $arguments += "-p:JavaSdkDirectory=$($androidEnvironment.JavaHome)", "-p:AndroidSdkDirectory=$($androidEnvironment.Sdk)"
        }

        & $writeBuildPhase -Name "building the MAUI example for $Platform"
        dotnet build @arguments

        if ($LASTEXITCODE -ne 0) {
            return
        }

        & $assertExamplePackagePath -Examples $examples

        if ($platformName -ne 'android') {
            return
        }

        if (-not $androidEnvironment.IsReady) {
            Write-Host "   The Android build is built and not driven, since $($androidEnvironment.Reason)"
            return
        }

        # The smoke checks run on the environment's emulator, which the run boots where it isn't running and stops once they end.
        $isFailed = & $invokeOnAndroidEmulator -Environment $androidEnvironment -Run {
            $build = Get-ChildItem -LiteralPath (Join-Path $example 'bin' 'Release') -Recurse -Filter '*-Signed.apk' | Sort-Object LastWriteTime | Select-Object -Last 1
            $previousAndroid = $env:FORMA_BROWSER_ANDROID
            $previousAndroidHome = $env:ANDROID_HOME
            $previousAndroidSerial = $env:ANDROID_SERIAL

            if (Test-Path -LiteralPath $resultsOutput) {
                Remove-Item -LiteralPath $resultsOutput -Recurse -Force
            }

            $runResults = Join-Path $resultsOutput 'run-1'
            $null = New-Item -ItemType Directory -Path $runResults -Force

            # The smoke checks report as the browser step's do, each as it finishes, and what failed is listed once they have run.
            try {
                $env:FORMA_BROWSER_ANDROID = $build.FullName
                $env:ANDROID_HOME = $androidEnvironment.Sdk
                $env:ANDROID_SERIAL = $androidEnvironment.Serial
                & $writeBuildPhase -Name "the MAUI example's smoke checks on Android"
                dotnet run --project $checks -c Release -- -reporter json -noColor -result-ctrf (Join-Path $runResults 'maui.json') | & $convertXunitReport -Suite 'maui'
                $LASTEXITCODE -ne 0
            }
            finally {
                $env:FORMA_BROWSER_ANDROID = $previousAndroid
                $env:ANDROID_HOME = $previousAndroidHome
                $env:ANDROID_SERIAL = $previousAndroidSerial
            }
        }

        $outcome = & $getBrowserCheckOutcome -Path $resultsOutput -RunCount 1 -ExpectedResult 'maui.json'
        & $writeCheckOutcome -Outcome $outcome -RunCount 1
        $global:LASTEXITCODE = if ($isFailed -or $outcome.FailingChecks.Count -gt 0 -or $outcome.MissingResults.Count -gt 0) { 1 } else { 0 }
    }.GetNewClosure()
}

<#
.SYNOPSIS
Tells which platform checks this machine can run, and why it can't run the others.

.DESCRIPTION
WebView2 runs on Windows alone, so its checks, the Blazor Hybrid examples and the examples' locale lint, which reads
them, run there. Android's checks, the components in its web view and the MAUI example's smoke check, need the
Android environment .config/android.json declares, installed as declared, and the maui-android workload to build
for it; the workload is asked about only where the environment is ready, since listing the workloads takes a while.

.PARAMETER Context
The build context.

.OUTPUTS
One object per platform, carrying its Name, whether it CanRun here and, where it can't, the Reason.
#>
function Get-PlatformCheck {
    [CmdletBinding()]
    [OutputType([psobject])]
    param([Parameter(Mandatory)] [psobject] $Context)

    [pscustomobject]@{
        Name   = 'webview'
        CanRun = [bool]$IsWindows
        Reason = if ($IsWindows) { $null } else { "WebView2's checks, the Blazor Hybrid examples and the examples' locale lint, which reads them: WebView2 runs on Windows alone" }
    }

    $androidEnvironment = Get-AndroidEnvironment -Context $Context
    $androidReason = if (-not $androidEnvironment.IsReady) {
        "Android's checks and the MAUI example's smoke check on Android: $($androidEnvironment.Reason)"
    }
    elseif (-not (dotnet workload list | Select-String -Pattern '^\s*maui-android\s' -Quiet)) {
        "Android's checks and the MAUI example's smoke check on Android: the maui-android workload isn't installed"
    }

    $global:LASTEXITCODE = 0

    [pscustomobject]@{
        Name   = 'android'
        CanRun = -not $androidReason
        Reason = $androidReason
    }
}

<#
.SYNOPSIS
Reads the Android environment the Android checks run in, as scripts/Install-Android.ps1 recorded installing it.

.DESCRIPTION
The environment is the one .config/android.json declares: the JDK the Android build runs with, the SDK holding the
packages the checks need, and the emulator they run on, on a console port of its own, which names its serial. It is
ready where the record Install-Android.ps1 keeps in .sandbox/android names the declaration as it
stands and the JDK and the emulator it installed are in place; otherwise the reason says what isn't so and the command
that makes it so.

.PARAMETER Context
The build context.

.OUTPUTS
The environment: whether it IsReady, the Reason where it isn't, its JavaHome, Sdk, AvdHome and Root, the Adb and the
Emulator programs of its SDK, and its emulator's Name, Port and Serial.
#>
function Get-AndroidEnvironment {
    [CmdletBinding()]
    [OutputType([psobject])]
    param([Parameter(Mandatory)] [psobject] $Context)

    $declaration = Get-Content -LiteralPath $Context.AndroidDeclaration -Raw | ConvertFrom-Json -AsHashtable
    $root = $Context.AndroidEnvironment
    $recordPath = Join-Path $root 'environment.json'
    $record = if (Test-Path -LiteralPath $recordPath) { Get-Content -LiteralPath $recordPath -Raw | ConvertFrom-Json -AsHashtable } else { $null }
    $avdHome = Join-Path $root 'avd'
    $emulator = $declaration.emulator
    $javaHome = if ($record -and $record.jdk) { if ($IsMacOS) { Join-Path $record.jdk 'Contents' 'Home' } else { $record.jdk } } else { $null }

    $reason = if (-not $record -or -not $record.declaration) {
        "the Android environment .config/android.json declares isn't installed: pwsh ./scripts/Install-Android.ps1"
    }
    elseif (($record.declaration | ConvertTo-Json -Depth 5 -Compress) -ne ($declaration | ConvertTo-Json -Depth 5 -Compress)) {
        "the Android environment was installed from an earlier .config/android.json: pwsh ./scripts/Install-Android.ps1 -Upgrade"
    }
    elseif (-not (Test-Path -LiteralPath (Join-Path $javaHome 'bin')) -or -not (Test-Path -LiteralPath (Join-Path $avdHome "$($emulator.name).avd" 'config.ini'))) {
        "the Android environment is missing its JDK or its emulator: pwsh ./scripts/Install-Android.ps1"
    }

    [pscustomobject]@{
        IsReady  = -not $reason
        Reason   = $reason
        JavaHome = $javaHome
        Sdk      = if ($record) { $record.sdk } else { $null }
        Adb      = if ($record) { Join-Path $record.sdk 'platform-tools' $(if ($IsWindows) { 'adb.exe' } else { 'adb' }) } else { $null }
        Emulator = if ($record) { Join-Path $record.sdk 'emulator' $(if ($IsWindows) { 'emulator.exe' } else { 'emulator' }) } else { $null }
        AvdHome  = $avdHome
        Root     = $root
        Name     = $emulator.name
        Port     = $emulator.port
        Serial   = "emulator-$($emulator.port)"
    }
}

<#
.SYNOPSIS
Starts a program that outlives its caller, its output in a log, holding none of the caller's handles.

.DESCRIPTION
Windows hands a program every handle its caller can pass on, the caller's own output among them, unless the shell starts
it, so a program left running would hold whatever reads the caller's output open for good; the shell redirects nothing,
so cmd writes the program's output to the log, in a console nobody sees. Elsewhere a program inherits only the output it
is given.

.PARAMETER FilePath
The program.

.PARAMETER ArgumentList
Its arguments.

.PARAMETER Log
The file its output goes to.

.OUTPUTS
The process started, cmd's on Windows, for a caller that waits on it alone.
#>
function Start-DetachedProcess {
    [CmdletBinding()]
    [OutputType([System.Diagnostics.Process])]
    param(
        [Parameter(Mandatory)] [string] $FilePath,
        [Parameter(Mandatory)] [string[]] $ArgumentList,
        [Parameter(Mandatory)] [string] $Log
    )

    if ($IsWindows) {
        $command = (@($FilePath) + $ArgumentList | ForEach-Object { if ($_ -match '[\s"]') { '"' + $_.Replace('"', '\"') + '"' } else { $_ } }) -join ' '

        return Start-Process -FilePath $env:ComSpec -ArgumentList "/d /s /c `"$command > `"$Log`" 2>&1`"" -WindowStyle Hidden -PassThru
    }

    Start-Process -FilePath $FilePath -ArgumentList $ArgumentList -RedirectStandardOutput $Log -RedirectStandardError "$Log.error" -PassThru
}

<#
.SYNOPSIS
Boots the Android environment's emulator where it isn't running, and waits until it has finished booting.

.DESCRIPTION
The emulator runs without a window on its console port, apart from any device another project attached; its output
goes to emulator.log beside the environment's record. An emulator already running is used as it is, and one booted
here that doesn't finish booting is stopped before the failure is reported. adb's server is started first, apart from
the caller as the emulator is, since a server a call starts outlives the call. A device without a GPU reports its own
services not responding, in dialogs that take the focus, and spends its time animating, neither of which is the
application's, so both are turned off.

.PARAMETER Environment
The environment, as Get-AndroidEnvironment reads it.

.OUTPUTS
Whether the emulator was booted here, rather than found running.
#>
function Start-AndroidEmulator {
    [CmdletBinding()]
    [OutputType([bool])]
    param([Parameter(Mandatory)] [psobject] $Environment)

    $adb = $Environment.Adb
    $log = Join-Path $Environment.Root 'emulator.log'

    # Waiting on the process alone, since the server it starts runs on.
    (Start-DetachedProcess -FilePath $adb -ArgumentList 'start-server' -Log (Join-Path $Environment.Root 'adb.log')).WaitForExit()

    $isBooted = { ((& $adb -s $Environment.Serial shell getprop sys.boot_completed 2>$null) -join '').Trim() -eq '1' }
    $isBootedHere = -not (& $isBooted)

    if ($isBootedHere) {
        $emulator = $Environment.Emulator
        $previousAvdHome = $env:ANDROID_AVD_HOME
        $env:ANDROID_AVD_HOME = $Environment.AvdHome

        try {
            Write-Host "   booting the emulator $($Environment.Name) on $($Environment.Serial)"
            $null = Start-DetachedProcess -FilePath $emulator -ArgumentList '-avd', $Environment.Name, '-port', "$($Environment.Port)", '-no-window', '-no-audio', '-no-boot-anim', '-no-metrics', '-no-snapshot-save' -Log $log
        }
        finally {
            $env:ANDROID_AVD_HOME = $previousAvdHome
        }

        $deadline = (Get-Date).AddMinutes(5)

        while (-not (& $isBooted)) {
            if ((Get-Date) -gt $deadline) {
                Stop-AndroidEmulator -Environment $Environment
                throw "The emulator $($Environment.Name) didn't finish booting on $($Environment.Serial) within five minutes; its output is in $log."
            }

            Start-Sleep -Seconds 5
        }
    }

    foreach ($setting in 'hide_error_dialogs 1', 'window_animation_scale 0', 'transition_animation_scale 0', 'animator_duration_scale 0') {
        & $adb -s $Environment.Serial shell settings put global $setting.Split(' ')[0] $setting.Split(' ')[1] 2>$null | Out-Null
    }

    $global:LASTEXITCODE = 0

    return $isBootedHere
}

<#
.SYNOPSIS
Stops the Android environment's emulator.

.DESCRIPTION
adb asks the emulator on the environment's console port to exit, which it does at once, whatever it was running.

.PARAMETER Environment
The environment, as Get-AndroidEnvironment reads it.
#>
function Stop-AndroidEmulator {
    [CmdletBinding()]
    param([Parameter(Mandatory)] [psobject] $Environment)

    Write-Host "   stopping the emulator $($Environment.Name) on $($Environment.Serial), which this run booted"
    & $Environment.Adb -s $Environment.Serial emu kill 2>$null | Out-Null
    $global:LASTEXITCODE = 0
}

<#
.SYNOPSIS
Runs what needs the Android environment's emulator on it, and stops the emulator once the run ends where the run booted it.

.DESCRIPTION
An emulator left running holds a core of the machine however idle it stands, so one booted for a run is stopped once the
run ends, passed or failed, and one the run found running, another run's or a person's, is left running. Without an
environment the run runs on its own.

.PARAMETER Environment
The environment, as Get-AndroidEnvironment reads it, or none where the run needs no emulator.

.PARAMETER Run
What runs on the emulator; it reads the caller's variables, and its output is the function's.

.OUTPUTS
What the run writes.
#>
function Invoke-OnAndroidEmulator {
    [CmdletBinding()]
    param(
        [AllowNull()] [psobject] $Environment,
        [Parameter(Mandatory)] [scriptblock] $Run
    )

    $isBootedHere = $null -ne $Environment -and (Start-AndroidEmulator -Environment $Environment)

    try {
        & $Run
    }
    finally {
        if ($isBootedHere) {
            Stop-AndroidEmulator -Environment $Environment
        }
    }
}

<#
.SYNOPSIS
Deletes what the build produced.

.DESCRIPTION
Removes every bin and obj under the repository, the artifacts folder where one exists, and the temporary
folders a run left in .sandbox/tmp, as one stopped partway does. What is generated and checked in, such as
the glyph and brand assets, is not build output and is left alone: it is the repository's content, produced
by a task script rather than by a build.

A task program is built outside the repository, into the SDK's own place in the system temp directory, so
each one is cleaned through the SDK, which knows where it put it. That reaches only the folder matching
what the file holds now; every earlier edit and rename left one behind, and -All is what removes those.

.PARAMETER Context
The build context.

.PARAMETER All
Also deletes every folder the SDK has left under its own root in the system temp directory, not only the
ones this repository's programs are built into. Those folders belong to whatever has been run from a
single .cs file on this machine, so this reaches past the repository; what it deletes is output, and
running any of those programs again rebuilds it.

.OUTPUTS
The step's result.
#>
function Clear-BuildOutput {
    [CmdletBinding(SupportsShouldProcess, ConfirmImpact = 'Medium')]
    [OutputType([psobject])]
    param(
        [Parameter(Mandatory)] [psobject] $Context,
        [switch] $All
    )

    $root = $Context.RepositoryRoot
    $temporaryFolder = $Context.TemporaryFolder

    # Found here for the same reason the build finds them here: a step's command carries values, not this
    # module's functions.
    $programs = Get-TaskProgram -Context $Context
    $artifacts = if ($All) { Get-RunFileArtifact } else { @() }
    $loopState = Join-Path $Context.LoopOutput 'state.json'
    $readState = ${function:Read-CheckLoopState}
    $stopKeptHost = ${function:Stop-KeptHost}

    $description = if ($All) {
        'stop the components host the check loop keeps, then delete every bin, obj and artifacts folder and .sandbox/tmp, and everything the SDK left in the temp directory'
    }
    else {
        'stop the components host the check loop keeps, then delete every bin, obj and artifacts folder and .sandbox/tmp'
    }

    Invoke-BuildStep -Name 'clean' -Target $root -Description $description -Timings $Context.Timings -WhatIf:$WhatIfPreference -Command {
        # The host the check loop keeps runs from its copy of the build under the artifacts, which it holds open.
        $state = & $readState -Path $loopState

        if ($state -and (& $stopKeptHost -KeptHost $state.Host)) {
            Write-Host 'Stopped the components host the check loop kept.'
        }

        # A build deletes what the build made. Installed packages under node_modules ship folders of their
        # own called bin, and .sandbox holds a person's work and the environments the checks install, a JDK's
        # bin among them, so neither is the build's to remove however much it looks like output; .sandbox/tmp
        # alone is the runs'.
        $excludedFolders = 'node_modules', '.sandbox'
        $separators = [char[]]@([System.IO.Path]::DirectorySeparatorChar, [System.IO.Path]::AltDirectorySeparatorChar)

        $folders = @(
            Get-ChildItem -LiteralPath $root -Include 'bin', 'obj' -Directory -Recurse -ErrorAction SilentlyContinue |
                Where-Object {
                    $parts = $_.FullName.Substring($root.Length).Split($separators, [StringSplitOptions]::RemoveEmptyEntries)
                    -not ($parts | Where-Object { $_ -in $excludedFolders })
                }
            Get-Item -LiteralPath (Join-Path $root 'artifacts') -ErrorAction SilentlyContinue
            Get-Item -LiteralPath $temporaryFolder -ErrorAction SilentlyContinue
        )

        foreach ($folder in $folders) {
            Remove-Item -LiteralPath $folder.FullName -Recurse -Force -ErrorAction SilentlyContinue
        }

        Write-Host ("Deleted {0} folder(s)." -f $folders.Count)

        # A file-based program builds into a folder of its own under the system temp directory, which
        # nothing deleted inside the repository reaches. The SDK knows where it put each one, so each is
        # cleaned through it rather than by guessing at a path. Where every such folder is going anyway,
        # there is nothing left for it to clean.
        if ($artifacts.Count -eq 0) {
            foreach ($program in $programs) {
                dotnet clean $program.FullName --nologo -v:q

                if ($LASTEXITCODE -ne 0) {
                    break
                }
            }

            Write-Host ("Cleaned {0} task program(s)." -f $programs.Count)
        }
        else {
            $freedBytes = 0

            foreach ($artifact in $artifacts) {
                foreach ($file in @(Get-ChildItem -LiteralPath $artifact.FullName -Recurse -File -ErrorAction SilentlyContinue)) {
                    $freedBytes += $file.Length
                }

                Remove-Item -LiteralPath $artifact.FullName -Recurse -Force -ErrorAction SilentlyContinue
            }

            Write-Host ("Deleted {0} folder(s) the SDK left in the temp directory, freeing {1:N0} MB." -f $artifacts.Count, ($freedBytes / 1MB))
        }
    }.GetNewClosure()
}

# ── The Linux tier ────────────────────────────────────────────────────────────

<#
.SYNOPSIS
Lists the documents Forma's packages ship, each by its path from the repository's root.

.DESCRIPTION
A package ships the README and the third-party notices beside its project, and each Markdown document its project
packs by name, as Forma.Blazor packs the repository's README. A project under src/ is a package unless it sets
IsPackable to false. A shipped document is read where it's installed, so the documents check pins each one, holding its
links into the repository to the release being made.

.PARAMETER RepositoryRoot
The repository whose projects are read.
#>
function Get-ShippedDocument {
    [CmdletBinding()]
    [OutputType([string])]
    param([Parameter(Mandatory)] [string] $RepositoryRoot)

    $root = [System.IO.Path]::GetFullPath($RepositoryRoot)
    $projects = @(git -C $root ls-files -- 'src/*.csproj')

    if ($LASTEXITCODE -ne 0) {
        throw "The projects under $root/src can't be listed, so the documents their packages ship are unknown."
    }

    $documents = foreach ($project in $projects) {
        $folder = Join-Path $root (Split-Path -Parent $project)
        $file = [xml] [System.IO.File]::ReadAllText((Join-Path $root $project))

        if ($file.SelectSingleNode('//PropertyGroup/IsPackable[normalize-space(.)="false"]')) {
            continue
        }

        $packed = @($file.SelectNodes('//ItemGroup/None[@Pack="true"]') | ForEach-Object { $_.GetAttribute('Include').Replace('\', '/') } | Where-Object { $_ -like '*.md' })

        foreach ($name in @('README.md', 'THIRD-PARTY-NOTICES.md') + $packed) {
            $path = [System.IO.Path]::GetFullPath((Join-Path $folder $name))

            if (Test-Path -LiteralPath $path -PathType Leaf) {
                [System.IO.Path]::GetRelativePath($root, $path).Replace('\', '/')
            }
        }
    }

    @($documents | Sort-Object -Unique)
}

<#
.SYNOPSIS
Tells which Dev-Workflows release the repository follows, and where its checkout is in the machine's Dev-Workflows home.

.PARAMETER RepositoryRoot
The repository whose install record, .claude/dev-workflows.json, names the release.
#>
function Get-DevWorkflowsCheckout {
    [CmdletBinding()]
    [OutputType([psobject])]
    param([Parameter(Mandatory)] [string] $RepositoryRoot)

    $record = Join-Path $RepositoryRoot '.claude' 'dev-workflows.json'

    if (-not (Test-Path -LiteralPath $record)) {
        throw "$record, which names the Dev-Workflows release the repository follows, is missing."
    }

    $release = (Get-Content -LiteralPath $record -Raw | ConvertFrom-Json).release

    if (-not $release) {
        throw "$record names no Dev-Workflows release."
    }

    $tag = "v$release"
    [pscustomobject]@{ Tag = $tag; Path = Join-Path $HOME '.dev-workflows' $tag }
}

<#
.SYNOPSIS
Imports the tooling of the Dev-Workflows release the repository follows, out of its checkout in the machine's
Dev-Workflows home.

.PARAMETER RepositoryRoot
The repository whose install record, .claude/dev-workflows.json, names the release.

.OUTPUTS
The module, whose commands a caller runs through its ExportedCommands.
#>
function Import-DevWorkflowsModule {
    [CmdletBinding()]
    [OutputType([psmoduleinfo])]
    param([Parameter(Mandatory)] [string] $RepositoryRoot)

    $release = Get-DevWorkflowsCheckout -RepositoryRoot $RepositoryRoot

    if (-not (Test-Path -LiteralPath $release.Path)) {
        throw "Dev-Workflows $($release.Tag), the release the repository follows, has no checkout at $($release.Path), which holds its tooling. This makes it: git clone --quiet --depth 1 --branch $($release.Tag) https://github.com/AlonSoft-net/Dev-Workflows $($release.Path)"
    }

    $module = Import-Module (Join-Path $release.Path 'modules' 'Dev-Workflows.psd1') -PassThru

    if (-not $module) {
        throw "Dev-Workflows $($release.Tag)'s manifest, in $($release.Path), loaded no module."
    }

    $module
}

<#
.SYNOPSIS
Writes the MSBuild file that gives package validation each package's baseline, its own previous version, and returns
the MSBuild argument that has a pack read it.

.DESCRIPTION
A package's previous version is its version in the release a pack compares against, as that release's release
manifest lists it: for a release's pack, the release its pack job's comparison pass compared against, and for every
other pack, the latest release at or below the product version, which is the product version's own once it's
released. From the first release candidate on, every break a release makes is a reviewed one, which the package
project's CompatibilitySuppressions.xml names, so a package whose previous version is a release candidate or a stable
release is compared with it. A baseline at that stage whose GitHub release holds no release manifest is refused.

Every other package declares that it has no baseline: one whose previous version is an earlier stage, whose breaks went
unvalidated, one new since that release, and in a release's pack one the release carries forward, which it packs at
its previous version and doesn't publish. A release with no release manifest, such as one before individual package
versions, gives no package a previous version. The file always declares each package one way or the other, so a pack
that reads it never fails for a missing baseline, and a pack that doesn't fails, unless it's the comparison pass's.

The release manifest is read through Dev-Workflows' Read-ReleaseManifest, and the latest release's through its
Get-ReleaseVersion and Read-BaselineManifest, which the caller imports, and which check the manifest against the
digests attached to its GitHub release.

.PARAMETER Decisions
The package-decisions.json a release's pack job's comparison pass wrote.

.PARAMETER Version
The product version a pack outside a release packs at, whose latest release at or below it the pack compares against.

.PARAMETER Repository
The repository whose GitHub releases hold the release manifests, as owner/name.

.PARAMETER Path
The MSBuild file to write.

.OUTPUTS
The MSBuild argument that names the file.
#>
function Write-PackageBaselineFile {
    [CmdletBinding(DefaultParameterSetName = 'Decisions')]
    [OutputType([string])]
    param(
        [Parameter(Mandatory, ParameterSetName = 'Decisions')] [string] $Decisions,
        [Parameter(Mandatory, ParameterSetName = 'Version')] [string] $Version,
        [Parameter(Mandatory)] [ValidatePattern('^[\w.-]+/[\w.-]+$')] [string] $Repository,
        [Parameter(Mandatory)] [string] $Path
    )

    # .NET reads a relative path from the process's directory, so the path is resolved from PowerShell's location.
    $Path = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Path)
    $manifestFolder = Join-Path (Split-Path -Parent $Path) 'baseline-manifest'
    $uncompared = @()

    # A release candidate or a stable release, which a later release is validated against.
    $validatedStage = '^\d+\.\d+\.\d+(-rc\.\d+)?$'

    if ($PSCmdlet.ParameterSetName -eq 'Decisions') {
        $pass = try {
            Get-Content -LiteralPath $Decisions -Raw -ErrorAction Stop | ConvertFrom-Json -ErrorAction Stop
        }
        catch {
            throw "The pack job's decisions in $Decisions can't be read: $($_.Exception.Message)"
        }

        $baseline = "$($pass.baseline)"
        $manifest = $null

        if ("$($pass.baselineManifest)") {
            $manifest = Read-ReleaseManifest -Repository $Repository -Version $baseline -Directory $manifestFolder

            if (-not $manifest) {
                throw "The decisions in $Decisions compare against $baseline's release manifest, which its GitHub release doesn't hold."
            }
        }

        # A package the release carries forward is packed at its previous version and dropped, and a package of another
        # ecosystem isn't .NET's, so neither is compared.
        $uncompared = @($pass.packages | Where-Object { $_.ecosystem -cne 'NuGet' -or -not $_.published } | ForEach-Object { "$($_.id)" })
    }
    elseif (@(Get-ReleaseVersion -Repository $Repository) -ccontains $Version) {
        # The product version is released already, so it's the latest release.
        $baseline = $Version
        $manifest = Read-ReleaseManifest -Repository $Repository -Version $Version -Directory $manifestFolder

        # A release's tag is pushed before its GitHub release attaches the manifest.
        if ($baseline -cmatch $validatedStage -and -not $manifest) {
            throw "The product version $Version is tagged, but its GitHub release holds no release manifest: the release is still publishing, or failed before it attached one. A pack of $Version compares with that release once it holds its manifest."
        }
    }
    else {
        $latest = Read-BaselineManifest -Repository $Repository -Version $Version -Directory $manifestFolder
        $baseline = "$($latest.Version)"
        $manifest = $latest.Manifest
    }

    # Every Forma release from the first release candidate on attaches its release manifest, so a baseline at that stage
    # without one is a release whose manifest can't be read, and a file that compared nothing would pass every break.
    if ($baseline -cmatch $validatedStage -and -not $manifest) {
        throw "The baseline $baseline is a release candidate or a stable release, whose GitHub release holds no release manifest to read each package's previous version from."
    }

    $compared = @(
        if ($manifest) {
            $manifest.packages.PSObject.Properties |
                Where-Object { "$($_.Value)" -cmatch $validatedStage -and $uncompared -cnotcontains $_.Name } |
                Sort-Object -Property Name
        }
    )
    $releaseName = [System.Security.SecurityElement]::Escape($(if ($baseline) { $baseline } else { 'no release' }))
    $lines = @(
        '<Project>'
        "    <!-- Each package's previous version in $releaseName, which package validation compares it with. -->"
        foreach ($package in $compared) {
            "    <PropertyGroup Condition=`"'`$(PackageId)' == '$([System.Security.SecurityElement]::Escape($package.Name))'`">"
            "        <PackageValidationBaselineVersion>$([System.Security.SecurityElement]::Escape("$($package.Value)"))</PackageValidationBaselineVersion>"
            '    </PropertyGroup>'
        }
        "    <!-- A package $releaseName gives no release candidate or stable version to compare with has no baseline. -->"
        "    <PropertyGroup Condition=`"'`$(PackageValidationBaselineVersion)' == ''`">"
        '        <PackageHasNoBaseline>true</PackageHasNoBaseline>'
        '    </PropertyGroup>'
        '</Project>'
    )

    $null = New-Item -ItemType Directory -Force -Path (Split-Path -Parent $Path)
    [System.IO.File]::WriteAllText($Path, ($lines -join "`n") + "`n")
    "-p:FormaPackageBaselines=$Path"
}

# The repository whose GitHub releases hold Forma's release manifests.
$script:ReleaseRepository = 'FormaUI/Forma'

<#
.SYNOPSIS
Writes the file that gives a pack outside a release each package's baseline, from the latest release at or below the
product version, and returns the MSBuild argument that has the pack read it.

.DESCRIPTION
The file is Write-PackageBaselineFile's, read from Forma's own releases through the tooling of the Dev-Workflows
release the repository follows, which the function imports from that release's checkout, and which reads GitHub
through gh.

.PARAMETER Context
The build context, whose product version the pack packs at.

.PARAMETER Path
The MSBuild file to write, by default package-baselines.props in the browser check's output.

.OUTPUTS
The MSBuild argument that names the file.
#>
function Write-LatestPackageBaselineFile {
    [CmdletBinding()]
    [OutputType([string])]
    param(
        [Parameter(Mandatory)] [psobject] $Context,
        [string] $Path = (Join-Path $Context.BrowserOutput 'package-baselines' 'package-baselines.props')
    )

    $null = Import-DevWorkflowsModule -RepositoryRoot $Context.RepositoryRoot
    Write-PackageBaselineFile -Version $Context.Version -Repository $script:ReleaseRepository -Path $Path
}

<#
.SYNOPSIS
Installs a release's complete set of packages into a consumer of its own, and checks what the consumer resolved
against the release manifest.

.DESCRIPTION
Writes a project into Path that references every package the release manifest lists, at its version, for Windows, the
one platform every package has an asset for. Path holds build files of its own, so no file of the repository's
reaches the project, and a NuGet configuration that takes Forma's packages from the folder of the packages the
release built, or from nuget.org, where a package the release carries forward is published, and every other package
from nuget.org. It restores the project into a packages folder in Path, and checks through Dev-Workflows'
Test-PackageResolution -Complete that it resolved every package the release manifest lists, directly or through
another, at the release manifest's version.

.PARAMETER RepositoryRoot
The repository whose Dev-Workflows release supplies Test-PackageResolution, and whose build properties name the target
framework.

.PARAMETER Manifest
The release manifest, or a file listing the packages and their versions as one does.

.PARAMETER Packages
The folder holding the packages the release built.

.PARAMETER Path
An empty folder, or none, for the consumer.

.OUTPUTS
Test-PackageResolution's check results, one for the consumer, or one naming the restore's failure.
#>
function Test-PackageSet {
    [CmdletBinding()]
    [OutputType([psobject])]
    param(
        [Parameter(Mandatory)] [string] $RepositoryRoot,
        [Parameter(Mandatory)] [string] $Manifest,
        [Parameter(Mandatory)] [string] $Packages,
        [Parameter(Mandatory)] [string] $Path
    )

    $devWorkflowsModule = Import-DevWorkflowsModule -RepositoryRoot $RepositoryRoot
    # .NET reads a relative path from the process's directory, so each path is resolved from PowerShell's location.
    $resolve = { param([string] $Item) $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Item) }
    $Manifest = & $resolve $Manifest
    $Packages = & $resolve $Packages
    $Path = & $resolve $Path

    if ((Test-Path -LiteralPath $Path) -and @(Get-ChildItem -LiteralPath $Path -Force).Count -gt 0) {
        throw "$Path isn't empty, and the package set's consumer is written into an empty folder."
    }

    $listed = try {
        (Get-Content -LiteralPath $Manifest -Raw -ErrorAction Stop | ConvertFrom-Json -ErrorAction Stop).packages.PSObject.Properties
    }
    catch {
        throw "The release manifest $Manifest can't be read: $($_.Exception.Message)"
    }

    $framework = [regex]::Match((Get-Content -LiteralPath (Join-Path $RepositoryRoot 'Directory.Build.props') -Raw), '<TargetFramework>(?<framework>[^<]+)</TargetFramework>').Groups['framework'].Value

    if (-not $framework) {
        throw "The repository's Directory.Build.props names no TargetFramework for the package set's consumer to target."
    }

    $escape = { param([string] $Text) [System.Security.SecurityElement]::Escape($Text) }
    $references = @(foreach ($package in @($listed) | Sort-Object -Property Name) {
            "        <PackageReference Include=`"$(& $escape $package.Name)`" Version=`"[$(& $escape "$($package.Value)")]`" />"
        })
    $null = New-Item -ItemType Directory -Force -Path $Path
    $files = [ordered]@{
        'Directory.Build.props'    = '<Project />'
        'Directory.Build.targets'  = '<Project />'
        'Directory.Packages.props' = '<Project><PropertyGroup><ManagePackageVersionsCentrally>false</ManagePackageVersionsCentrally></PropertyGroup></Project>'
        'PackageSet.csproj'        = @(
            '<Project Sdk="Microsoft.NET.Sdk">'
            '    <PropertyGroup>'
            "        <TargetFramework>$(& $escape $framework)-windows10.0.19041.0</TargetFramework>"
            '        <EnableWindowsTargeting>true</EnableWindowsTargeting>'
            '        <RestorePackagesPath>$(MSBuildThisFileDirectory)packages</RestorePackagesPath>'
            '    </PropertyGroup>'
            '    <ItemGroup>'
            $references
            '    </ItemGroup>'
            '</Project>'
        ) -join "`n"
        'nuget.config'             = @(
            '<configuration>'
            '    <packageSources>'
            '        <clear />'
            '        <add key="nuget.org" value="https://api.nuget.org/v3/index.json" protocolVersion="3" />'
            "        <add key=`"release`" value=`"$(& $escape $Packages)`" />"
            '    </packageSources>'
            '    <packageSourceMapping>'
            '        <clear />'
            '        <packageSource key="nuget.org">'
            '            <package pattern="*" />'
            '            <package pattern="formaui-net.*" />'
            '        </packageSource>'
            '        <packageSource key="release">'
            '            <package pattern="formaui-net.*" />'
            '        </packageSource>'
            '    </packageSourceMapping>'
            '</configuration>'
        ) -join "`n"
    }

    foreach ($name in $files.Keys) {
        [System.IO.File]::WriteAllText((Join-Path $Path $name), $files[$name] + "`n")
    }

    $restore = @(dotnet restore (Join-Path $Path 'PackageSet.csproj') --nologo 2>&1)

    if ($LASTEXITCODE -ne 0) {
        return & $devWorkflowsModule.ExportedCommands['New-CheckResult'] -Check 'PackageSet.csproj' -Holds $false -Detail "its restore failed with $($LASTEXITCODE):`n$(($restore | ForEach-Object { "$_" }) -join "`n")"
    }

    & $devWorkflowsModule.ExportedCommands['Test-PackageResolution'] -Manifest $Manifest -Path $Path -Complete
}

<#
.SYNOPSIS
Tells what the Linux tier runs in: the image, the SDK it installs, and the volumes it keeps.

.DESCRIPTION
The image is Microsoft's Playwright image for .NET at the tag of the Playwright package the checks reference, on the
Ubuntu CI's Linux runner runs, so its browsers and their dependencies are the ones the checks were written against.
The SDK is the one global.json pins. It is installed into a volume mounted over the image's .NET folder, which the
volume takes the image's .NET into the first time it is used, the .NET the image's PowerShell runs on, so the volume is
named for the image's tag. NuGet's packages are kept in a volume of their own, which any tag shares. The working tree's
copy and the build output it leaves are kept in a volume of the working tree's own, named for where it stands, so each
worktree builds on the output its last run left. The fast gate's script tests run on the Node the fast workflow sets up,
by its major version.

.PARAMETER Context
The build context.

.OUTPUTS
An object carrying the Image, the SdkVersion, the NodeVersion, the DotNetVolume, the NuGetVolume and the BuildVolume.
#>
function Get-LinuxTier {
    [CmdletBinding()]
    [OutputType([psobject])]
    param([Parameter(Mandatory)] [psobject] $Context)

    $tag = Get-LinuxImageTag -Place $Context.RepositoryRoot
    $settings = Get-Content -LiteralPath (Join-Path $Context.RepositoryRoot 'global.json') -Raw | ConvertFrom-Json -AsHashtable
    $sdk = if ($settings.ContainsKey('sdk')) { $settings.sdk['version'] }

    if (-not $sdk) {
        throw 'global.json pins no SDK version, which the Linux tier installs into its volume.'
    }

    $fastWorkflow = Join-Path $Context.RepositoryRoot '.github' 'workflows' 'fast.yml'
    $node = if (Test-Path -LiteralPath $fastWorkflow) { [regex]::Match((Get-Content -LiteralPath $fastWorkflow -Raw), "node-version:\s*'?(?<major>\d+)").Groups['major'].Value }

    if (-not $node) {
        throw 'The fast workflow names no Node version, which the Linux tier runs the script tests on.'
    }

    [pscustomobject]@{
        Image        = "mcr.microsoft.com/playwright/dotnet:$tag"
        SdkVersion   = $sdk
        NodeVersion  = $node
        DotNetVolume = "forma-linux-dotnet-$tag"
        NuGetVolume  = 'forma-linux-nuget'
        BuildVolume  = Get-LinuxBuildVolumeName -Place $Context.RepositoryRoot
    }
}

<#
.SYNOPSIS
Tells the tag of the image the Linux tier runs a working tree's checks in.

.DESCRIPTION
The tag is the version of the Playwright package the working tree's Directory.Packages.props names, on the Ubuntu CI's
Linux runner runs.

.PARAMETER Place
The working tree's folder.

.OUTPUTS
The tag.
#>
function Get-LinuxImageTag {
    [CmdletBinding()]
    [OutputType([string])]
    param([Parameter(Mandatory)] [string] $Place)

    $packagesFile = Join-Path $Place 'Directory.Packages.props'

    if (-not (Test-Path -LiteralPath $packagesFile -PathType Leaf)) {
        throw "$Place holds no Directory.Packages.props, which names the Playwright package the Linux tier takes its image from."
    }

    [xml] $packages = Get-Content -LiteralPath $packagesFile -Raw -ErrorAction Stop
    $playwright = $packages.SelectSingleNode("//PackageVersion[@Include='Microsoft.Playwright']")

    if (-not $playwright) {
        throw "$packagesFile names no version of Microsoft.Playwright, which the Linux tier takes its image from."
    }

    "v$($playwright.Version)-noble"
}

<#
.SYNOPSIS
Names the volume the Linux tier keeps a working tree's copy and build output in.

.DESCRIPTION
The volume is named for where the working tree stands, its full path in lowercase, so each worktree builds on the output
its last run left.

.PARAMETER Place
The working tree's folder.

.OUTPUTS
The volume's name.
#>
function Get-LinuxBuildVolumeName {
    [CmdletBinding()]
    [OutputType([string])]
    param([Parameter(Mandatory)] [string] $Place)

    $fullPlace = [System.IO.Path]::GetFullPath($Place).TrimEnd('\', '/').ToLowerInvariant()
    $placeHash = [System.Convert]::ToHexString([System.Security.Cryptography.SHA256]::HashData([System.Text.Encoding]::UTF8.GetBytes($fullPlace))).Substring(0, 12).ToLowerInvariant()

    "forma-linux-build-$placeHash"
}

<#
.SYNOPSIS
Tells which of the Linux tier's volumes and images no run uses any more.

.DESCRIPTION
A build volume stays while git lists the working tree it is named for, and the running tree's own always stays. A .NET
volume stays while its tag is one a listed working tree's Playwright package names, and each other tag's volume goes
with that tag's image. Where a listed working tree's tag can't be read, every .NET volume stays. A volume the tier
doesn't name, NuGet's among them, stays.

.PARAMETER Tier
What the Linux tier runs in, as Get-LinuxTier tells it.

.PARAMETER Place
The folder of every working tree git lists for the repository.

.PARAMETER Volume
The volumes Docker holds.

.OUTPUTS
An object carrying the Volumes and the Images no run uses, and the Unread problems that kept every .NET volume.
#>
function Get-StaleLinuxTierResource {
    [CmdletBinding()]
    [OutputType([psobject])]
    param(
        [Parameter(Mandatory)] [psobject] $Tier,
        [Parameter(Mandatory)] [string[]] $Place,
        [Parameter(Mandatory)] [AllowEmptyCollection()] [string[]] $Volume
    )

    $placedVolumes = @($Tier.BuildVolume) + @($Place | ForEach-Object { Get-LinuxBuildVolumeName -Place $_ })
    $staleBuildVolumes = @($Volume | Where-Object { $_ -clike 'forma-linux-build-*' -and $_ -cnotin $placedVolumes })

    $taggedVolumes = [System.Collections.Generic.List[string]]::new()
    $taggedVolumes.Add($Tier.DotNetVolume)
    $unread = [System.Collections.Generic.List[string]]::new()

    foreach ($tree in $Place) {
        try { $taggedVolumes.Add("forma-linux-dotnet-$(Get-LinuxImageTag -Place $tree)") }
        catch { $unread.Add($_.Exception.Message) }
    }

    $staleDotNetVolumes = if ($unread.Count -eq 0) { @($Volume | Where-Object { $_ -clike 'forma-linux-dotnet-*' -and $_ -cnotin $taggedVolumes }) } else { @() }
    $imageRepository = $Tier.Image.Substring(0, $Tier.Image.LastIndexOf(':'))

    [pscustomobject]@{
        Volumes = @($staleBuildVolumes) + @($staleDotNetVolumes)
        Images  = @($staleDotNetVolumes | ForEach-Object { "${imageRepository}:$($_.Substring('forma-linux-dotnet-'.Length))" })
        Unread  = @($unread)
    }
}

<#
.SYNOPSIS
Removes the Linux tier's volumes and images no run uses.

.DESCRIPTION
What Get-StaleLinuxTierResource tells no run uses, of the working trees git lists for the repository and the volumes
Docker holds, is removed. A volume or an image a container still uses stays, as Docker refuses it, with a warning, and
an image Docker doesn't hold is passed over. Each problem that kept every .NET volume is written as a warning.

.PARAMETER Tier
What the Linux tier runs in, as Get-LinuxTier tells it.

.PARAMETER RepositoryRoot
The working tree whose repository git lists the working trees of.
#>
function Remove-StaleLinuxTierResource {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)] [psobject] $Tier,
        [Parameter(Mandatory)] [string] $RepositoryRoot
    )

    $places = @(git -C $RepositoryRoot worktree list --porcelain | Where-Object { $_ -like 'worktree *' } | ForEach-Object { $_.Substring('worktree '.Length) })

    if ($LASTEXITCODE -ne 0 -or $places.Count -eq 0) {
        throw "git couldn't list the working trees of $RepositoryRoot, whose build volumes stay while it lists them."
    }

    $volumes = @(docker volume ls --quiet --filter 'name=forma-linux-')

    if ($LASTEXITCODE -ne 0) {
        throw 'Docker couldn''t list its volumes.'
    }

    $stale = Get-StaleLinuxTierResource -Tier $Tier -Place $places -Volume $volumes

    foreach ($problem in $stale.Unread) {
        Write-Warning "Every .NET volume and image stays, since a working tree's tag couldn't be read: $problem"
    }

    foreach ($staleVolume in $stale.Volumes) {
        $refusal = docker volume rm $staleVolume 2>&1
        if ($LASTEXITCODE -eq 0) { Write-Host "   removed the volume $staleVolume" } else { Write-Warning "Docker kept the volume $staleVolume`: $refusal" }
    }

    foreach ($staleImage in $stale.Images) {
        if (-not (docker image ls --quiet $staleImage)) {
            continue
        }

        $refusal = docker image rm $staleImage 2>&1
        if ($LASTEXITCODE -eq 0) { Write-Host "   removed the image $staleImage" } else { Write-Warning "Docker kept the image $staleImage`: $refusal" }
    }
}

<#
.SYNOPSIS
Makes a copy of a working tree match the tree exactly, leaving the build output beside it alone.

.DESCRIPTION
The copy the Linux tier builds is kept between runs, so its build output is too and a run builds incrementally. Each
file of the tree is copied where the copy doesn't hold it or holds other content, and stamped with the time it was
copied, so the build takes it as newer than its output whatever the two machines' clocks say; a file the copy already
holds as it is keeps its time, so the build leaves what it built from it alone. A file the copy took from the tree and
the tree no longer holds is deleted, as the copy's list of the files it took, kept beside it, names it. A file the copy
never took from the tree, the build output among them, is left alone.

.PARAMETER Source
The tree, as extracted.

.PARAMETER Destination
The copy.

.PARAMETER Manifest
The list of the files the copy took from the tree, which the sync reads and writes.
#>
function Sync-WorkingTreeCopy {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)] [string] $Source,
        [Parameter(Mandatory)] [string] $Destination,
        [Parameter(Mandatory)] [string] $Manifest
    )

    $sourceRoot = [System.IO.Path]::GetFullPath($Source)
    $files = @(Get-ChildItem -LiteralPath $sourceRoot -File -Recurse -Force |
            ForEach-Object { [System.IO.Path]::GetRelativePath($sourceRoot, $_.FullName) -replace '\\', '/' })
    $current = [System.Collections.Generic.HashSet[string]]::new([string[]]$files, [System.StringComparer]::Ordinal)

    if (Test-Path -LiteralPath $Manifest) {
        foreach ($taken in Get-Content -LiteralPath $Manifest) {
            if ($taken -and -not $current.Contains($taken)) {
                Remove-Item -LiteralPath (Join-Path $Destination $taken) -Force -ErrorAction SilentlyContinue
            }
        }
    }

    # The files are read through .NET rather than the file system provider, which takes a file whose name starts with a
    # dot for hidden on Linux and finds it only when forced.
    foreach ($file in $files) {
        $from = Join-Path $sourceRoot $file
        $to = Join-Path $Destination $file
        $isSame = [System.IO.File]::Exists($to) -and
            [System.IO.FileInfo]::new($to).Length -eq [System.IO.FileInfo]::new($from).Length -and
            [System.Convert]::ToHexString([System.Security.Cryptography.SHA256]::HashData([System.IO.File]::ReadAllBytes($to))) -eq
            [System.Convert]::ToHexString([System.Security.Cryptography.SHA256]::HashData([System.IO.File]::ReadAllBytes($from)))

        if (-not $isSame) {
            $null = [System.IO.Directory]::CreateDirectory([System.IO.Path]::GetDirectoryName($to))
            [System.IO.File]::Copy($from, $to, $true)
            [System.IO.File]::SetLastWriteTimeUtc($to, [datetime]::UtcNow)
        }
    }

    $null = New-Item -ItemType Directory -Path (Split-Path -Parent $Manifest) -Force
    Set-Content -LiteralPath $Manifest -Value $files
}

<#
.SYNOPSIS
Lists the files of a working tree as it stands, uncommitted changes among them.

.DESCRIPTION
A file is one git tracks or would track: tracked, or untracked and not ignored, and on disk, so a tracked file deleted
in the tree is left out and what git ignores, the build's output among it, never is listed.

.PARAMETER Root
The working tree's root.

.OUTPUTS
Each file's path from the root, with forward slashes.
#>
function Get-WorkingTreeFile {
    [CmdletBinding()]
    [OutputType([string])]
    param([Parameter(Mandatory)] [string] $Root)

    $listing = git -C $Root ls-files -z --cached --others --exclude-standard

    if ($LASTEXITCODE -ne 0) {
        throw "$Root is not a working tree git can list."
    }

    # A file in conflict is listed once for each side of it, so each path is given once.
    $listed = [System.Collections.Generic.HashSet[string]]::new([System.StringComparer]::Ordinal)

    foreach ($path in "$listing".Split([char]0, [System.StringSplitOptions]::RemoveEmptyEntries)) {
        if ($listed.Add($path) -and [System.IO.File]::Exists((Join-Path $Root $path))) {
            $path
        }
    }
}

<#
.SYNOPSIS
Writes the files of a working tree as it stands into a tar archive, each under its path from the root.

.PARAMETER Root
The working tree's root.

.PARAMETER Path
The archive written.
#>
function Write-WorkingTreeArchive {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)] [string] $Root,
        [Parameter(Mandatory)] [string] $Path
    )

    $stream = [System.IO.File]::Create($Path)
    $writer = [System.Formats.Tar.TarWriter]::new($stream, [System.Formats.Tar.TarEntryFormat]::Pax, $false)

    try {
        foreach ($file in Get-WorkingTreeFile -Root $Root) {
            $writer.WriteEntry((Join-Path $Root $file), $file)
        }
    }
    finally {
        $writer.Dispose()
        $stream.Dispose()
    }
}

<#
.SYNOPSIS
Copies into this run's progress feed what another run's feeds recorded since they were last read.

.DESCRIPTION
The run in the container writes its feed into a folder this run reads, and its events are written into this run's
feed as they come, so a watcher shows them under this run, which it can tell is still going. A line is copied once it
is complete, and the other run's own start and end are left out, since this run records its own.

.PARAMETER Folder
The folder the other run's feeds are written to.

.PARAMETER Offset
How far into each feed, by its name, the lines have been copied, which the call moves on.
#>
function Copy-ProgressEvent {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)] [string] $Folder,
        [Parameter(Mandatory)] [hashtable] $Offset
    )

    foreach ($feed in Get-ChildItem -LiteralPath $Folder -Filter '*.ndjson' -File -ErrorAction SilentlyContinue | Sort-Object -Property Name) {
        $start = if ($Offset.ContainsKey($feed.Name)) { [long]$Offset[$feed.Name] } else { 0L }
        $stream = [System.IO.File]::Open($feed.FullName, [System.IO.FileMode]::Open, [System.IO.FileAccess]::Read, [System.IO.FileShare]::ReadWrite -bor [System.IO.FileShare]::Delete)

        try {
            if ($stream.Length -le $start) {
                continue
            }

            $buffer = [byte[]]::new($stream.Length - $start)
            $stream.Position = $start
            $read = $stream.Read($buffer, 0, $buffer.Length)
            $lastNewline = if ($read -gt 0) { [array]::LastIndexOf($buffer, [byte]10, $read - 1) } else { -1 }

            if ($lastNewline -lt 0) {
                continue
            }

            $Offset[$feed.Name] = $start + $lastNewline + 1
            $lines = [System.Text.Encoding]::UTF8.GetString($buffer, 0, $lastNewline).Split("`n", [System.StringSplitOptions]::RemoveEmptyEntries)

            foreach ($line in $lines) {
                $progressEvent = try { $line | ConvertFrom-Json -AsHashtable } catch { $null }

                if ($progressEvent -and $progressEvent['type'] -ne 'run') {
                    Write-BuildProgress -ProgressEvent $progressEvent
                }
            }
        }
        finally {
            $stream.Dispose()
        }
    }
}

<#
.SYNOPSIS
Returns the run the Linux tier makes in its container: the Windows run's own script and its arguments, as the words
pwsh -File takes, so no shell reads them.

.DESCRIPTION
pwsh -File reads a word that starts with a dash as a parameter's name, so a value that starts with one is joined to its
parameter's name by a colon. The browser checks' examples pack reads the file of each package's baseline the Linux
tier's host writes, mounted at /baselines.

.PARAMETER Browser
Runs the browser checks, through browser.ps1.

.PARAMETER Project
Runs the test project of that name, through test.ps1.

.PARAMETER Fast
Runs the fast gate, through build.ps1.

.PARAMETER Filter
Runs only the browser checks or tests the filter selects, as dotnet test takes it.

.PARAMETER Early
Also runs the component checks' early runs.

.PARAMETER Times
Repeats the browser checks on the hosts the run built once.

.OUTPUTS
The script's path from the repository's root, then each of its arguments.
#>
function Get-LinuxCheckRun {
    [CmdletBinding()]
    [OutputType([string[]])]
    param(
        [Parameter(Mandatory, ParameterSetName = 'Browser')] [switch] $Browser,
        [Parameter(Mandatory, ParameterSetName = 'Project')] [string] $Project,
        [Parameter(Mandatory, ParameterSetName = 'Fast')] [switch] $Fast,
        [Parameter(ParameterSetName = 'Browser')] [Parameter(ParameterSetName = 'Project')] [string] $Filter,
        [Parameter(ParameterSetName = 'Browser')] [switch] $Early,
        [Parameter(ParameterSetName = 'Browser')] [int] $Times = 1
    )

    switch ($PSCmdlet.ParameterSetName) {
        'Browser' {
            @('./scripts/build/browser.ps1') + @(if ($Filter) { '-Filter', $Filter }) + @(if ($Early) { '-Early' }) + @(if ($Times -gt 1) { '-Times', "$Times" }) +
                @('-PackageProperties:-p:FormaPackageBaselines=/baselines/package-baselines.props')
        }
        'Project' {
            @('./scripts/build/test.ps1', 'DotNet', '-Project', $Project) + @(if ($Filter) { '-Filter', $Filter })
        }
        'Fast' {
            @('./build.ps1', 'Fast')
        }
    }
}

<#
.SYNOPSIS
Runs the browser checks, a test project or the fast gate on Linux, in a container, from the working tree as it stands.

.DESCRIPTION
The repository is developed on Windows and its checks run on Linux too, where some failures show alone, so this is the
Linux tier a developer runs locally, which finds such a failure in minutes rather than in CI. The run is a heavy run,
which starts once the machine has room, and starts a container of the image Get-LinuxTier names, sized as CI's Linux
runner is, four cores and 16 GB. The SDK global.json pins is installed into its volume once, and NuGet's packages are
kept in theirs, so a later run restores from it. The working tree is copied in as git lists it, uncommitted changes
among it and what git ignores left out, so nothing is built into the Windows build's output. It is synced into the copy
the working tree's build volume keeps, which Sync-WorkingTreeCopy makes match it exactly, its build output left alone,
so the build is incremental, and committed there to a repository of its own, since the build reads git; for the fast
gate, the host's branches and tags are fetched into it, since the documents check reads links at them. Google Chrome,
which the browser checks drive, is installed for them, and the file of each package's baseline the examples' pack
validates against is written here, from the latest release, and mounted for them read-only. The run is the one a Windows
run makes, browser.ps1, test.ps1 or build.ps1 Fast, and its progress is copied into this run's feed as it goes; the
browser checks' results are copied to where a Windows run writes them. The container is removed however the run ends,
and the volumes and the image are kept. As the run starts, what Get-StaleLinuxTierResource tells no run uses is
removed: the build volume of each working tree git no longer lists, and the .NET volume and the image of each
Playwright tag no listed working tree names. A volume or an image a container still uses stays, as Docker refuses it, with a warning.

.PARAMETER Context
The build context.

.PARAMETER Browser
Runs the browser checks, as browser.ps1 does.

.PARAMETER Project
Runs one test project, named rather than spelled out as a path, as test.ps1 DotNet -Project does.

.PARAMETER Fast
Runs the fast gate, as build.ps1 Fast does.

.PARAMETER Filter
Narrows the browser checks or the test project's tests, as dotnet test takes a filter.

.PARAMETER Early
Also runs the component checks' early runs.

.PARAMETER Times
Repeats the browser checks on the hosts the run built once, continuing past a failure.

.OUTPUTS
The step's result.
#>
function Test-LinuxCheck {
    [CmdletBinding(SupportsShouldProcess)]
    [OutputType([psobject])]
    param(
        [Parameter(Mandatory)] [psobject] $Context,
        [Parameter(Mandatory, ParameterSetName = 'Browser')] [switch] $Browser,
        [Parameter(Mandatory, ParameterSetName = 'Project')] [string] $Project,
        [Parameter(Mandatory, ParameterSetName = 'Fast')] [switch] $Fast,
        [Parameter(ParameterSetName = 'Browser')] [Parameter(ParameterSetName = 'Project')] [string] $Filter,
        [Parameter(ParameterSetName = 'Browser')] [switch] $Early,
        [Parameter(ParameterSetName = 'Browser')] [ValidateRange(1, 10000)] [int] $Times = 1
    )

    $tier = Get-LinuxTier -Context $Context
    $root = $Context.RepositoryRoot
    $temporaryFolder = $Context.TemporaryFolder
    $browserOutput = $Context.BrowserOutput
    $isBrowser = $PSCmdlet.ParameterSetName -eq 'Browser'

    $run = switch ($PSCmdlet.ParameterSetName) {
        'Browser' {
            Get-LinuxCheckRun -Browser -Filter $Filter -Early:$Early -Times $Times
        }
        'Project' {
            # A name that matches no project, or several, is refused here rather than in the container.
            $null = Resolve-TestProject -Context $Context -Name $Project
            Get-LinuxCheckRun -Project $Project -Filter $Filter
        }
        'Fast' {
            Get-LinuxCheckRun -Fast
        }
    }

    $runText = (@([System.IO.Path]::GetFileName($run[0])) + @($run | Select-Object -Skip 1 | ForEach-Object { if ($_ -match '\s|[~&|=]') { "'$_'" } else { $_ } })) -join ' '
    $commit = "$(git -C $root log -1 --format='%h %s' 2>$null)".Trim()
    # The run waits for the machine's room through the tooling of the Dev-Workflows release the repository follows,
    # imported as the step runs, so what a heavy run waits for moves with each release the repository takes.
    $importDevWorkflowsModule = ${function:Import-DevWorkflowsModule}
    $writeWorkingTreeArchive = ${function:Write-WorkingTreeArchive}
    $writeLatestPackageBaselineFile = ${function:Write-LatestPackageBaselineFile}
    $copyProgressEvent = ${function:Copy-ProgressEvent}
    $writeBuildPhase = ${function:Write-BuildPhase}
    $removeStaleLinuxTierResource = ${function:Remove-StaleLinuxTierResource}
    $image = $tier.Image
    $sdkVersion = $tier.SdkVersion
    $nodeVersion = $tier.NodeVersion
    $isFast = $PSCmdlet.ParameterSetName -eq 'Fast'

    # The fast gate checks the documents through the Dev-Workflows release the repository follows, so a fast run takes
    # that release's checkout into the container, read-only, at the same place in its home. The heavy run waits through
    # the same checkout, so a machine without it fails the run before it starts.
    $devWorkflows = $null
    $history = $null

    if ($isFast) {
        $release = Get-DevWorkflowsCheckout -RepositoryRoot $root
        $devWorkflows = [pscustomobject]@{ Checkout = $release.Path; Target = "/root/.dev-workflows/$($release.Tag)" }

        # The documents check reads a link at a tag or a commit from the repository's history, which the container's
        # repository of the tree doesn't hold, so the host's repository is mounted read-only and its branches and tags
        # fetched into the container's.
        $history = "$(git -C $root rev-parse --path-format=absolute --git-common-dir 2>$null)".Trim()

        if (-not $history) {
            throw "git couldn't name the repository folder of $root, whose history the documents check reads."
        }
    }

    $dotNetVolume = $tier.DotNetVolume
    $nuGetVolume = $tier.NuGetVolume
    $buildVolume = $tier.BuildVolume

    # Run in the container by bash, each reading what it needs from the environment it is given rather than from text
    # built around it.
    $installSdk = @'
set -euo pipefail
if ! dotnet --list-sdks 2>/dev/null | grep -q "^${FORMA_SDK} "; then
  curl -sSL https://dot.net/v1/dotnet-install.sh -o /tmp/dotnet-install.sh
  bash /tmp/dotnet-install.sh --version "$FORMA_SDK" --install-dir /usr/share/dotnet --no-path
  rm /tmp/dotnet-install.sh
fi
'@
    $commitTree = @'
set -euo pipefail
cd /work/src
git init -q
git add -A
git -c user.name='Forma Linux tier' -c user.email=linux@localhost commit -q --allow-empty -m "$FORMA_COMMIT"
if [ -d /history ]; then
  git -c safe.directory='*' fetch -q --no-write-fetch-head --no-auto-gc /history '+refs/heads/*:refs/remotes/host/*' '+refs/tags/*:refs/tags/*'
fi
'@
    $installNode = @'
set -euo pipefail
node=/work/node-$FORMA_NODE
if [ ! -x "$node/bin/node" ]; then
  name=$(curl -sSL "https://nodejs.org/dist/latest-v$FORMA_NODE.x/SHASUMS256.txt" | grep -o "node-v[0-9.]*-linux-x64.tar.gz" | head -1)
  rm -rf "$node" && mkdir -p "$node"
  curl -sSL "https://nodejs.org/dist/latest-v$FORMA_NODE.x/$name" | tar -xz -C "$node" --strip-components=1
fi
ln -sf "$node/bin/node" "$node/bin/npm" "$node/bin/npx" /usr/local/bin/
'@
    # Run in the container by PowerShell, from the module the tree carries: the copy kept in the build volume is made to
    # match the tree just extracted, its build output left alone.
    $syncTree = '& (Import-Module /stage/scripts/build/Forma.Build.psd1 -PassThru) { Sync-WorkingTreeCopy -Source /stage -Destination /work/src -Manifest /work/files }'
    $installChrome = @'
set -euo pipefail
curl -sSL https://dl.google.com/linux/direct/google-chrome-stable_current_amd64.deb -o /tmp/chrome.deb
apt-get update -qq
DEBIAN_FRONTEND=noninteractive apt-get install -y -qq /tmp/chrome.deb > /dev/null
rm /tmp/chrome.deb
google-chrome --version
'@

    $description = 'once the machine has room, remove the build volume of each working tree git no longer lists, and the .NET volume and the image of each Playwright tag no listed working tree names, '
    $description += "start a container of $image, four cores and 16 GB as CI's Linux runner, "
    $description += "with the .NET SDK $sdkVersion installed once into the volume $dotNetVolume and NuGet's packages kept in $nuGetVolume, "
    $description += "copy the working tree in, uncommitted changes among it, into the copy its build output is kept beside in $buildVolume, "
    $description += 'changing what changed and deleting what the tree no longer holds, '
    $description += if ($isBrowser) { "install Google Chrome, with the file of each package's baseline, written here from the latest release, mounted for the examples' pack, " } elseif ($isFast) { "with Node $nodeVersion for the script tests and the task programs' builds kept in the build volume, " } else { '' }
    $description += if ($isFast) { "with the Dev-Workflows checkout $($devWorkflows.Checkout) mounted for the documents check, and the history of $history fetched for it, " } else { '' }
    $description += "and run $runText there, its progress copied into this run's feed"
    $description += if ($isBrowser) { ' and its results to artifacts/browser/results' } else { '' }
    $description += ', then remove the container'

    Invoke-BuildStep -Name 'linux' -Target $image -Description $description -Timings $Context.Timings -WhatIf:$WhatIfPreference -Command {
        $devWorkflowsModule = & $importDevWorkflowsModule -RepositoryRoot $root
        $runFolder = Join-Path $temporaryFolder "linux-$([guid]::NewGuid().ToString('N'))"
        $container = "forma-linux-$([guid]::NewGuid().ToString('N').Substring(0, 12))"
        $isStarted = $false
        $code = 1

        & $devWorkflowsModule.ExportedCommands['Invoke-HeavyRun'] {
            try {
                docker version --format '{{.Server.Version}}' *> $null

                if ($LASTEXITCODE -ne 0) {
                    throw 'The Linux tier runs in Docker, which isn''t running here.'
                }

                & $writeBuildPhase -Name 'removing the volumes and images no run uses'
                & $removeStaleLinuxTierResource -Tier $tier -RepositoryRoot $root

                $progressFolder = Join-Path $runFolder 'progress'
                $baselineFolder = Join-Path $runFolder 'package-baselines'
                $archive = Join-Path $runFolder 'source.tar'
                $null = New-Item -ItemType Directory -Path $progressFolder -Force

                # The examples' pack validates each package against the latest release's, which the host reads through its
                # own GitHub access, so the container takes the file alone, read-only, and no token.
                if ($isBrowser) {
                    & $writeBuildPhase -Name "writing each package's baseline"
                    $null = & $writeLatestPackageBaselineFile -Context $Context -Path (Join-Path $baselineFolder 'package-baselines.props')
                }

                & $writeBuildPhase -Name 'copying the working tree'
                & $writeWorkingTreeArchive -Root $root -Path $archive

                & $writeBuildPhase -Name "starting a container of $image"
                $runArguments = @(
                    'run', '--detach', '--name', $container, '--cpus', '4', '--memory', '16g', '--shm-size', '2g'
                    '--mount', "type=volume,source=$dotNetVolume,target=/usr/share/dotnet"
                    '--mount', "type=volume,source=$nuGetVolume,target=/root/.nuget/packages"
                    '--mount', "type=volume,source=$buildVolume,target=/work"
                    '--mount', "type=bind,source=$progressFolder,target=/work/src/artifacts/progress"
                    if ($devWorkflows) { '--mount', "type=bind,source=$($devWorkflows.Checkout),target=$($devWorkflows.Target),readonly" }
                    if ($history) { '--mount', "type=bind,source=$history,target=/history,readonly" }
                    if ($isBrowser) { '--mount', "type=bind,source=$baselineFolder,target=/baselines,readonly" }
                    '--env', 'DOTNET_CLI_TELEMETRY_OPTOUT=1', '--env', 'DOTNET_NOLOGO=1', '--env', 'XDG_DATA_HOME=/work/data'
                    $image, 'sleep', 'infinity'
                )
                docker @runArguments > $null

                if ($LASTEXITCODE -ne 0) {
                    throw "A container of $image could not start."
                }

                $isStarted = $true
                docker cp $archive "${container}:/tmp/source.tar" > $null
                # The user's data folder, where Linux builds the task programs, is kept in the build volume with the rest.
                docker exec $container bash -c 'rm -rf /stage && mkdir -p /stage /work/src /work/data && tar -x -f /tmp/source.tar -C /stage && rm /tmp/source.tar'
                docker exec $container pwsh -NoProfile -Command $syncTree

                if ($LASTEXITCODE -ne 0) {
                    throw "The working tree could not be copied into $buildVolume."
                }

                & $writeBuildPhase -Name "installing the .NET SDK $sdkVersion where $dotNetVolume doesn't hold it"
                docker exec --env "FORMA_SDK=$sdkVersion" $container bash -c $installSdk

                if ($LASTEXITCODE -ne 0) {
                    throw "The .NET SDK $sdkVersion could not be installed."
                }

                docker exec --env "FORMA_COMMIT=$commit, as the working tree stands" $container bash -c $commitTree

                if ($LASTEXITCODE -ne 0) {
                    throw "The working tree could not be committed in the container, or the repository's history fetched there."
                }

                if ($isFast) {
                    & $writeBuildPhase -Name "installing Node $nodeVersion where $buildVolume doesn't hold it"
                    docker exec --env "FORMA_NODE=$nodeVersion" $container bash -c $installNode

                    if ($LASTEXITCODE -ne 0) {
                        throw "Node $nodeVersion could not be installed."
                    }
                }

                if ($isBrowser) {
                    & $writeBuildPhase -Name 'installing Google Chrome'
                    docker exec $container bash -c $installChrome

                    if ($LASTEXITCODE -ne 0) {
                        throw 'Google Chrome could not be installed.'
                    }
                }

                & $writeBuildPhase -Name "running $runText on Linux"
                $offset = @{}
                docker exec --workdir /work/src $container pwsh -NoProfile -File @run 2>&1 | ForEach-Object {
                    "$_"
                    & $copyProgressEvent -Folder $progressFolder -Offset $offset
                }

                $code = $LASTEXITCODE
                & $copyProgressEvent -Folder $progressFolder -Offset $offset

                if ($isBrowser) {
                    $results = Join-Path $browserOutput 'results'

                    if (Test-Path -LiteralPath $results) {
                        Remove-Item -LiteralPath $results -Recurse -Force
                    }

                    $null = New-Item -ItemType Directory -Path $browserOutput -Force
                    docker cp "${container}:/work/src/artifacts/browser/results" $browserOutput *> $null
                }
            }
            finally {
                if ($isStarted) {
                    docker rm --force $container *> $null
                }

                Remove-Item -LiteralPath $runFolder -Recurse -Force -ErrorAction SilentlyContinue
            }

            # The run's own code is the step's, set once the cleanup, whose commands set codes of their own, has run.
            $global:LASTEXITCODE = $code
        }
    }.GetNewClosure()
}

# ── The gate ──────────────────────────────────────────────────────────────────

<#
.SYNOPSIS
Runs the gate a change has to pass.

.DESCRIPTION
The documents' links, the build, the tests, the format check, the task programs and the browser script tests, so that
a person and a machine run the same checks and neither can drift from the other.

A build that fails skips the tests and the format check, since neither reads output that was never
produced. The task programs are built whatever the solution did, because nothing they contain depends on
it. The locale lint restores the linter the tool manifest pins before it runs, so a machine without it
fetches the pinned version rather than skipping the step. The tooling step runs every task script's contract
and the build's own cases.

The browser check runs every platform check the machine can: the components in Android's web view and the
MAUI example's smoke check on Android where the Android environment .config/android.json declares is installed as
declared and the maui-android workload installed, and WebView2's on Windows. Each one it can't run is named, with the
reason and the command that makes it run, before the first step and again in the summary.

The browser script tests run in the order each file declares them, and then, once they pass, with each file's
tests shuffled on a seed taken from the commit checked, its first eight hexadecimal digits, so a test passing only
after the one before it fails, the same commit runs the same order again, and each new commit tries another. The
step names the seed, which test.ps1 -Shuffle -Seed replays.

Fast checks the documents' links, builds the solution and the task programs, and runs the unit and bUnit suites from
that build, the browser script tests in their order and the task programs' tests, and nothing else, for feedback
within minutes.

The showcase is not a step. It is a foreground server that never exits, so it cannot belong to a run that
completes; it stays a check made by hand.

.PARAMETER Context
The build context.

.PARAMETER Target
Narrows the run to the .NET half, the script half or the browser, or runs the fast gate.

.OUTPUTS
Every step's result, in the order they ran.
#>
function Invoke-Gate {
    [CmdletBinding(SupportsShouldProcess)]
    [OutputType([psobject])]
    param(
        [Parameter(Mandatory)] [psobject] $Context,
        [ValidateSet('DotNet', 'Scripts', 'Browser', 'All', 'Fast')] [string] $Target = 'All'
    )

    $results = [System.Collections.Generic.List[psobject]]::new()

    # What the browser step's platforms need is known before anything builds, so a platform check this machine can't run
    # is named, with the command that makes it run, before the minutes the steps ahead of it take.
    $platforms = @(if ($Target -in 'Browser', 'All') { Get-PlatformCheck -Context $Context })

    foreach ($platform in @($platforms | Where-Object { -not $_.CanRun })) {
        Write-Host ("{0,-10} not run  {1}" -f $platform.Name, $platform.Reason)
    }

    if (-not $WhatIfPreference) {
        $steps = switch ($Target) {
            'Fast' { 'documents', 'build', 'test', 'scripts', 'tasks' }
            'DotNet' { 'documents', 'build', 'test', 'format', 'tasks', 'tooling', 'locales' }
            'Scripts' { 'scripts', 'shuffle' }
            'Browser' { 'browser' }
            'All' { 'documents', 'build', 'test', 'format', 'tasks', 'tooling', 'locales', 'scripts', 'shuffle', 'browser' }
        }

        if ($Target -in 'Browser', 'All' -and ($platforms | Where-Object { $_.Name -eq 'android' -and $_.CanRun })) {
            $steps += 'mobile'
        }

        Write-BuildProgress -ProgressEvent @{ type = 'plan'; steps = @($steps) }
    }

    # Every link and anchor the documents give, and every Mermaid diagram they hold, is checked first, in seconds, by
    # Dev-Workflows' documents check, from the release the repository follows. CI checks them in the documents job,
    # through the release's actions/documents, so a CI machine leaves the step to that job. The documents are held to the
    # documentation standard too, and each document a package ships links into the repository at the release being made,
    # the version the repository declares, since it's read where it's installed.
    if ($Target -in 'Fast', 'DotNet', 'All') {
        $root = $Context.RepositoryRoot
        $devWorkflows = Get-DevWorkflowsCheckout -RepositoryRoot $root
        $repository = $script:ReleaseRepository
        $release = "v$($Context.Version)"
        $shipped = @(Get-ShippedDocument -RepositoryRoot $root)
        $results.Add((Invoke-BuildStep -Name 'documents' -Target $root -Description "check every link and anchor the repository's Markdown documents give and every Mermaid diagram they hold, and the documents against the documentation standard, each of the $($shipped.Count) documents the packages ship linking into $repository at $release, through the documents check of Dev-Workflows $($devWorkflows.Tag)" -Timings $Context.Timings -WhatIf:$WhatIfPreference -Command {
                    if ($env:GITHUB_ACTIONS -eq 'true') {
                        Write-Host "   the workflow's documents job checks them, through Dev-Workflows' actions/documents"
                        $global:LASTEXITCODE = 0
                        return
                    }

                    if (-not (Test-Path -LiteralPath $devWorkflows.Path)) {
                        throw "Dev-Workflows $($devWorkflows.Tag), the release the repository follows, has no checkout at $($devWorkflows.Path), which holds its documents check. This makes it: git clone --quiet --depth 1 --branch $($devWorkflows.Tag) https://github.com/AlonSoft-net/Dev-Workflows $($devWorkflows.Path)"
                    }

                    $check = Join-Path $devWorkflows.Path 'actions' 'documents' 'Test-Document.ps1'
                    pwsh -NoProfile -Command {
                        param($Check, $Root, $Repository, $Release, $Shipped)
                        # The check exits with 1 where it fails and ends without an exit where it passes, so its own outcome,
                        # rather than the code of the last program it ran, decides.
                        & $Check -Root $Root -Repository $Repository -Release $Release -PinnedPath $Shipped -Exclude '.git', '.sandbox', 'node_modules', 'artifacts', 'bin', 'obj'
                        exit $(if ($?) { 0 } else { 1 })
                    } -args $check, $root, $repository, $release, $shipped
                }.GetNewClosure()))
    }

    if ($Target -eq 'Fast') {
        $build = Build-Solution -Context $Context -WhatIf:$WhatIfPreference
        $results.Add($build)

        if ($build.Passed) {
            $results.Add((Test-Solution -Context $Context -Fast -NoBuild -WhatIf:$WhatIfPreference))
        }
        else {
            Write-Host ''
            Write-Host 'Skipped the tests: they read a build that did not produce one.'
        }

        $results.AddRange([psobject[]]@(Test-BrowserScript -Context $Context -WhatIf:$WhatIfPreference))
        $results.Add((Build-TaskProgram -Context $Context -WhatIf:$WhatIfPreference))

        return $results
    }

    # The gate's checks write their outcomes to the gate's results, which the nightly job keeps for the nightly report.
    if ($Target -in 'DotNet', 'All') {
        $build = Build-Solution -Context $Context -WhatIf:$WhatIfPreference
        $results.Add($build)

        if ($build.Passed) {
            $results.Add((Test-Solution -Context $Context -NoBuild -ReportPath (Join-Path $Context.GateResults 'tests.json') -WhatIf:$WhatIfPreference))
            $results.Add((Test-SolutionFormat -Context $Context -WhatIf:$WhatIfPreference))
        }
        else {
            Write-Host ''
            Write-Host 'Skipped the tests and the format check: neither reads a build that did not produce one.'
        }

        $results.Add((Build-TaskProgram -Context $Context -WhatIf:$WhatIfPreference))
        $results.Add((Test-BuildTooling -Context $Context -ReportPath (Join-Path $Context.GateResults 'build-cases.json') -WhatIf:$WhatIfPreference))
        $results.Add((Test-SolutionLocale -Context $Context -WhatIf:$WhatIfPreference))
    }

    if ($Target -in 'Scripts', 'All') {
        $scriptResults = [psobject[]]@(Test-BrowserScript -Context $Context -ReportPath (Join-Path $Context.GateResults 'scripts.json') -WhatIf:$WhatIfPreference)
        $results.AddRange($scriptResults)

        if ($scriptResults[-1].Passed) {
            $results.AddRange([psobject[]]@(Test-BrowserScript -Context $Context -Shuffle -Seed (Get-CommitSeed -Context $Context) -ReportPath (Join-Path $Context.GateResults 'shuffle.json') -WhatIf:$WhatIfPreference))
        }
        else {
            Write-Host ''
            Write-Host 'Skipped the shuffled run: the script tests failed in their own order already.'
        }
    }

    if ($Target -in 'Browser', 'All') {
        $isAndroid = [bool]($platforms | Where-Object { $_.Name -eq 'android' -and $_.CanRun })
        $results.Add((Test-BrowserCheck -Context $Context -Android:$isAndroid -WhatIf:$WhatIfPreference))

        if ($isAndroid) {
            $results.Add((Test-MobileExample -Context $Context -Platform Android -WhatIf:$WhatIfPreference))
        }

        foreach ($platform in @($platforms | Where-Object { -not $_.CanRun })) {
            $results.Add([pscustomobject]@{ Name = $platform.Name; Passed = $true; Elapsed = [timespan]::Zero; NotRun = $platform.Reason })
        }
    }

    $results
}

