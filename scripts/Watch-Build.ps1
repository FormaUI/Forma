#!/usr/bin/env pwsh
#Requires -Version 7

<#
.SYNOPSIS
Serves a page that shows the build's runs as they go, and opens it in the browser.

.DESCRIPTION
Every run of the gate or of a build action writes a progress feed to the repository's artifacts, and a run in a
worktree under .sandbox/worktrees to that worktree's. The page lists the runs started last, follows the newest as it
starts, and shows the run's steps against the time each took last, the phase a step is in, the test projects as they
finish, and every browser check as it starts and finishes: by component and runtime, the ones running now, the
failures with their messages, and the time a suite has left at the rate it is going.

The page is served on the loopback address alone, from the files beside this script, and reads the feeds as the
build writes them. Stop it with Ctrl+C. A watcher already serving on the port is opened rather than started again.

.PARAMETER Port
Where to listen.

.PARAMETER NoBrowser
Serves the page without opening it.

.EXAMPLE
./scripts/Watch-Build.ps1

.EXAMPLE
./scripts/Watch-Build.ps1 -Port 5300 -NoBrowser
#>

[CmdletBinding(SupportsShouldProcess)]
param(
    [ValidateRange(1024, 65535)]
    [int] $Port = 5199,

    [switch] $NoBrowser
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$repositoryRoot = Split-Path -Parent $PSScriptRoot
$page = Join-Path $PSScriptRoot 'watch'
$address = "http://localhost:$Port/"

# The page's own files, by the path the page asks for them at.
$pageFiles = @{
    '/'          = @{ Path = Join-Path $page 'index.html'; Type = 'text/html; charset=utf-8' }
    '/watch.css' = @{ Path = Join-Path $page 'watch.css'; Type = 'text/css; charset=utf-8' }
    '/watch.js'  = @{ Path = Join-Path $page 'watch.js'; Type = 'text/javascript; charset=utf-8' }
}

foreach ($file in $pageFiles.Values) {
    if (-not (Test-Path -LiteralPath $file.Path)) {
        throw "The page's file $($file.Path) is missing."
    }
}

# The most a feed answers at once; a longer feed is read over the requests after it.
$feedChunkSize = 4MB

# The feeds of the runs started last, the repository's and each worktree's, newest first, each named by its path from the
# repository's root, which is how the page asks for one.
function Get-ProgressFeed {
    $folders = @(
        Join-Path $repositoryRoot 'artifacts' 'progress'
        Get-ChildItem -LiteralPath (Join-Path $repositoryRoot '.sandbox' 'worktrees') -Directory -ErrorAction SilentlyContinue |
            ForEach-Object { Join-Path $_.FullName 'artifacts' 'progress' }
    )

    @(foreach ($folder in $folders) {
            if (Test-Path -LiteralPath $folder) {
                Get-ChildItem -LiteralPath $folder -Filter '*.ndjson' -File
            }
        }) |
        Sort-Object -Property Name -Descending |
        Select-Object -First 40 |
        ForEach-Object {
            $runRoot = Split-Path -Parent (Split-Path -Parent $_.DirectoryName)
            $place = [System.IO.Path]::GetRelativePath($repositoryRoot, $runRoot) -replace '\\', '/'

            [pscustomobject]@{
                Id    = [System.IO.Path]::GetRelativePath($repositoryRoot, $_.FullName) -replace '\\', '/'
                Path  = $_.FullName
                Place = if ($place -eq '.') { 'the repository' } else { $place }
            }
        }
}

# Reads a feed's first line, the run it records, and whether its last lines record the run's end.
function Read-RunHeader {
    param([Parameter(Mandatory)] [string] $Path)

    $stream = [System.IO.File]::Open($Path, [System.IO.FileMode]::Open, [System.IO.FileAccess]::Read, [System.IO.FileShare]::ReadWrite -bor [System.IO.FileShare]::Delete)

    try {
        $reader = [System.IO.StreamReader]::new($stream, [System.Text.Encoding]::UTF8, $false, 4096, $true)
        $run = try { $reader.ReadLine() | ConvertFrom-Json } catch { $null }
        $reader.Dispose()

        $tailLength = [Math]::Min($stream.Length, 2048)
        $stream.Position = $stream.Length - $tailLength
        $tail = [byte[]]::new($tailLength)
        $null = $stream.Read($tail, 0, $tailLength)
        $ending = [regex]::Match([System.Text.Encoding]::UTF8.GetString($tail), '"type":"run"[^\n]*"state":"(passed|failed)"|"state":"(passed|failed)"[^\n]*"type":"run"')
        $outcome = if ($ending.Success) { @($ending.Groups[1].Value, $ending.Groups[2].Value) | Where-Object { $_ } | Select-Object -First 1 } else { $null }

        [pscustomobject]@{ Run = $run; Outcome = $outcome }
    }
    finally {
        $stream.Dispose()
    }
}

# Whether the process that writes a feed is still running.
function Test-RunAlive {
    param($Run)

    if (-not $Run -or -not $Run.PSObject.Properties['pid']) {
        return $false
    }

    [bool](Get-Process -Id $Run.pid -ErrorAction SilentlyContinue)
}

function Send-Text {
    param(
        [Parameter(Mandatory)] [System.Net.HttpListenerResponse] $Response,
        [Parameter(Mandatory)] [AllowEmptyString()] [string] $Text,
        [string] $Type = 'application/json; charset=utf-8',
        [int] $Status = 200
    )

    $bytes = [System.Text.Encoding]::UTF8.GetBytes($Text)
    $Response.StatusCode = $Status
    $Response.ContentType = $Type
    $Response.Headers['Cache-Control'] = 'no-store'
    $Response.ContentLength64 = $bytes.Length
    $Response.OutputStream.Write($bytes, 0, $bytes.Length)
}

function Send-Runs {
    param([Parameter(Mandatory)] [System.Net.HttpListenerResponse] $Response)

    $runs = @(foreach ($feed in Get-ProgressFeed) {
            $header = Read-RunHeader -Path $feed.Path
            $run = $header.Run

            [ordered]@{
                id      = $feed.Id
                place   = $feed.Place
                command = if ($run -and $run.PSObject.Properties['command']) { $run.command } else { $null }
                commit  = if ($run -and $run.PSObject.Properties['commit']) { $run.commit } else { $null }
                time    = if ($run -and $run.PSObject.Properties['time']) { $run.time } else { $null }
                state   = if ($header.Outcome) { $header.Outcome } elseif (Test-RunAlive -Run $run) { 'running' } else { 'stopped' }
            }
        })

    Send-Text -Response $Response -Text (ConvertTo-Json -InputObject $runs -Depth 3 -Compress)
}

# Answers the feed's complete lines from the offset asked for, with the offset to ask from next and whether its run is
# still going.
function Send-Feed {
    param(
        [Parameter(Mandatory)] [System.Net.HttpListenerRequest] $Request,
        [Parameter(Mandatory)] [System.Net.HttpListenerResponse] $Response
    )

    $feed = Get-ProgressFeed | Where-Object { $_.Id -eq $Request.QueryString['run'] } | Select-Object -First 1

    if (-not $feed) {
        Send-Text -Response $Response -Text 'No such run.' -Type 'text/plain; charset=utf-8' -Status 404
        return
    }

    [long] $from = 0
    $null = [long]::TryParse($Request.QueryString['from'], [ref]$from)
    $stream = [System.IO.File]::Open($feed.Path, [System.IO.FileMode]::Open, [System.IO.FileAccess]::Read, [System.IO.FileShare]::ReadWrite -bor [System.IO.FileShare]::Delete)

    try {
        if ($from -lt 0 -or $from -gt $stream.Length) {
            $from = 0
        }

        $length = [int][Math]::Min($stream.Length - $from, $feedChunkSize)
        $buffer = [byte[]]::new($length)
        $stream.Position = $from
        $read = 0

        while ($read -lt $length) {
            $count = $stream.Read($buffer, $read, $length - $read)

            if ($count -eq 0) {
                break
            }

            $read += $count
        }
    }
    finally {
        $stream.Dispose()
    }

    # A line the build is still writing is left for the next request.
    $complete = [Array]::LastIndexOf($buffer, [byte]10, [Math]::Max($read - 1, 0)) + 1

    if ($read -eq 0) {
        $complete = 0
    }

    $header = Read-RunHeader -Path $feed.Path
    $Response.Headers['X-Next-Offset'] = "$($from + $complete)"
    $Response.Headers['X-Run-Alive'] = if (Test-RunAlive -Run $header.Run) { '1' } else { '0' }
    Send-Text -Response $Response -Text ([System.Text.Encoding]::UTF8.GetString($buffer, 0, $complete)) -Type 'application/x-ndjson; charset=utf-8'
}

function Send-Answer {
    param([Parameter(Mandatory)] [System.Net.HttpListenerContext] $Context)

    $path = $Context.Request.Url.AbsolutePath

    if ($Context.Request.HttpMethod -ne 'GET') {
        Send-Text -Response $Context.Response -Text 'Only GET is answered.' -Type 'text/plain; charset=utf-8' -Status 405
    }
    elseif ($pageFiles.ContainsKey($path)) {
        $file = $pageFiles[$path]
        Send-Text -Response $Context.Response -Text ([System.IO.File]::ReadAllText($file.Path)) -Type $file.Type
    }
    elseif ($path -eq '/runs') {
        Send-Runs -Response $Context.Response
    }
    elseif ($path -eq '/feed') {
        Send-Feed -Request $Context.Request -Response $Context.Response
    }
    else {
        Send-Text -Response $Context.Response -Text 'Not found.' -Type 'text/plain; charset=utf-8' -Status 404
    }
}

function Open-Page {
    if (-not $NoBrowser) {
        Start-Process $address
    }
}

if (-not $PSCmdlet.ShouldProcess($address, "serve the build's progress page from $page")) {
    return
}

# A watcher already on the port answers for its runs, and is opened rather than fought over; anything else there is
# reported and left alone.
$existing = try { Invoke-RestMethod -Uri "$($address)runs" -TimeoutSec 2 } catch { $null }

if ($null -ne $existing) {
    Write-Host "A watcher already serves $address."
    Open-Page
    return
}

$listener = [System.Net.HttpListener]::new()
$listener.Prefixes.Add($address)

try {
    $listener.Start()
}
catch {
    throw "Port $Port is held by something else; pass -Port to serve elsewhere. ($($_.Exception.Message))"
}

try {
    Write-Host "Watching the build's runs at $address. Ctrl+C stops."
    Open-Page

    while ($listener.IsListening) {
        $pending = $listener.GetContextAsync()

        # Waited for in short slices, so Ctrl+C is taken between them.
        while (-not $pending.Wait(250)) {
        }

        $context = $pending.Result

        try {
            Send-Answer -Context $context
        }
        catch {
            Write-Host ("{0} {1}: {2}" -f $context.Request.HttpMethod, $context.Request.Url.PathAndQuery, $_.Exception.Message)

            try {
                $context.Response.StatusCode = 500
            }
            catch {
                Write-Verbose 'The answer had started, so its status stands.'
            }
        }
        finally {
            $context.Response.Close()
        }
    }
}
finally {
    $listener.Close()
}
