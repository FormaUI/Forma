#!/usr/bin/env pwsh
#Requires -Version 7

<#
.SYNOPSIS
Proves, with real packs, each behavior of package validation that the repository's packs rest on.

.DESCRIPTION
Package validation is the .NET SDK's, so what each of the repository's packs relies on it for is proven by packing:

- an accidental break fails, an intentional one suppressed alone passes, an accidental break beside a suppressed one
  still fails, and an obsolete suppression fails;
- advancing the baseline past a break removes the need for its suppression, and a pack that changes only its baseline,
  over the same build output, validates against the new one;
- the comparison pack and a package that declares it has no baseline pass where the suppression file holds baseline
  suppressions, a pack with neither a baseline nor that declaration fails, with or without a suppression file, and a
  consumer's pack with validation off passes;
- a baseline that can't be found fails, and a package validates against its version in the latest release, which
  Write-LatestPackageBaselineFile reads through gh;
- the theme's MAUI part, packed for one platform, validates the target it builds, and passes against the latest
  release where that release holds its other platform's target too, and, on Windows, packed for both.

The breaks are made by a package the run writes into its temporary folder, under the repository's own build files,
packed once as a baseline with members the package then drops, so they don't depend on what the repository's packages
break. The run takes one of the machine's run slots, needs the maui-android workload, and on Windows the maui-windows
workload too, and removes its temporary folder when it ends. The full gate runs it on every full run, the SDK taker's
among them, so a change of the SDK's validator fails there.

.EXAMPLE
./scripts/Test-PackageValidation.ps1

.EXAMPLE
./scripts/Test-PackageValidation.ps1 -WhatIf
#>

[CmdletBinding(SupportsShouldProcess)]
param()

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

Import-Module (Join-Path $PSScriptRoot 'build' 'Forma.Build.psd1')
$context = Initialize-BuildContext
$repositoryRoot = $context.RepositoryRoot
$culture = Join-Path $repositoryRoot 'src' 'Framework' 'Forma.Framework.Culture' 'Forma.Framework.Culture.csproj'
$maui = Join-Path $repositoryRoot 'src' 'Framework' 'Forma.Framework.Themes.Blazor.WebView.Maui' 'Forma.Framework.Themes.Blazor.WebView.Maui.csproj'
$platforms = @('android') + @(if ($IsWindows) { 'windows' })
$workloads = @($platforms | ForEach-Object { "maui-$_" })

$description = "pack a package of its own as a baseline and against it, with and without suppressions, at the comparison version and with validation off, and pack formaui-net.Framework.Culture and the theme's MAUI part, for $($platforms -join ' and ') alone$(if ($IsWindows) { ' and for both' }), against the latest release's baselines"

if (-not $PSCmdlet.ShouldProcess($repositoryRoot, $description)) {
    return
}

$installed = @(dotnet workload list | ForEach-Object { ("$_".Trim() -split '\s+')[0] })
$missing = @($workloads | Where-Object { $installed -cnotcontains $_ })

if ($missing.Count -gt 0) {
    throw "The MAUI part's packs need the workloads $($missing -join ' and '), which this machine lacks. This installs them: dotnet workload install $($missing -join ' ')"
}

$work = Join-Path $context.TemporaryFolder "package-validation-$([guid]::NewGuid().ToString('N'))"
$results = [System.Collections.Generic.List[psobject]]::new()

# The package the breaks are made with, whose project the repository's build files reach from the temporary folder.
$proof = Join-Path $work 'Forma.ValidationProof'
$proofProject = Join-Path $proof 'Forma.ValidationProof.csproj'
$proofId = 'formaui-net.ValidationProof'

# Writes the package's one type with the members named, beside the member every version keeps.
function Write-ProofSurface {
    param([Parameter(Mandatory)] [AllowEmptyCollection()] [string[]] $Members)

    $memberLines = @(foreach ($member in $Members) {
            ''
            "    /// <summary>The member $member.</summary>"
            "    public static int $member() => 0;"
        })
    $lines = @(
        'namespace Forma.ValidationProof;'
        ''
        '/// <summary>The members the package validation proof compares.</summary>'
        'public static class ProofSurface'
        '{'
        '    /// <summary>The member every version keeps.</summary>'
        '    public static int Kept() => 0;'
    ) + $memberLines + @('}')
    [System.IO.File]::WriteAllText((Join-Path $proof 'ProofSurface.cs'), ($lines -join "`n") + "`n")
}

# Writes a file of each package's baseline that sets the given properties for one package, and returns the argument
# that has a pack read it.
function Write-BaselineFile {
    param(
        [Parameter(Mandatory)] [string] $Name,
        [Parameter(Mandatory)] [string] $PackageId,
        [Parameter(Mandatory)] [string] $Property,
        [Parameter(Mandatory)] [string] $Value
    )

    $path = Join-Path $work 'baselines' "$Name.props"
    $null = New-Item -ItemType Directory -Force -Path (Split-Path -Parent $path)
    $file = @"
<Project>
    <PropertyGroup Condition="'`$(PackageId)' == '$PackageId'">
        <$Property>$([System.Security.SecurityElement]::Escape($Value))</$Property>
    </PropertyGroup>
</Project>
"@
    [System.IO.File]::WriteAllText($path, $file + "`n")
    "-p:FormaPackageBaselines=$path"
}

# Writes a suppression file that suppresses the removal of each member named, and returns the argument that has a pack
# read it in place of the project's own.
function Write-SuppressionFile {
    param(
        [Parameter(Mandatory)] [string] $Name,
        [Parameter(Mandatory)] [AllowEmptyCollection()] [string[]] $Members
    )

    $path = Join-Path $work 'suppressions' "$Name.xml"
    $null = New-Item -ItemType Directory -Force -Path (Split-Path -Parent $path)
    $entries = foreach ($member in $Members) {
        @"
  <Suppression>
    <DiagnosticId>CP0002</DiagnosticId>
    <Target>M:Forma.ValidationProof.ProofSurface.$member</Target>
    <Left>lib/net11.0/Forma.ValidationProof.dll</Left>
    <Right>lib/net11.0/Forma.ValidationProof.dll</Right>
    <IsBaselineSuppression>true</IsBaselineSuppression>
  </Suppression>
"@
    }
    $file = @(
        '<?xml version="1.0" encoding="utf-8"?>'
        '<Suppressions xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance" xmlns:xsd="http://www.w3.org/2001/XMLSchema">'
    ) + @($entries) + @('</Suppressions>')
    [System.IO.File]::WriteAllText($path, ($file -join "`n") + "`n")
    "-p:CompatibilitySuppressionFilePath=$path"
}

# Packs a project with the arguments given, and holds the pack's exit code and log to the outcome the case expects.
function Test-Pack {
    param(
        [Parameter(Mandatory)] [string] $Name,
        [Parameter(Mandatory)] [string] $Project,
        [string[]] $Arguments = @(),
        [Parameter(Mandatory)] [ValidateSet('Passes', 'Fails')] [string] $Outcome,
        [string[]] $Expect = @(),
        [string[]] $Reject = @()
    )

    $log = Join-Path $work 'logs' "$($results.Count + 1).log"
    $null = New-Item -ItemType Directory -Force -Path (Split-Path -Parent $log)
    $output = Join-Path $work 'packages' "$($results.Count + 1)"
    dotnet pack $Project -c Release -o $output --nologo @Arguments *> $log
    $code = $LASTEXITCODE
    $text = [System.IO.File]::ReadAllText($log)
    $problems = @(
        if (($code -eq 0) -ne ($Outcome -eq 'Passes')) { "the pack exited with $code, where it $($Outcome.ToLowerInvariant())" }
        foreach ($pattern in $Expect) { if ($text -notmatch $pattern) { "its log holds nothing matching $pattern" } }
        foreach ($pattern in $Reject) { if ($text -match $pattern) { "its log holds $($Matches[0])" } }
    )
    $results.Add([pscustomobject]@{ Name = $Name; Passed = $problems.Count -eq 0; Problems = $problems })
    Write-Host ('  {0} {1}' -f $(if ($problems.Count -eq 0) { 'ok  ' } else { 'FAIL' }), $Name)

    foreach ($problem in $problems) {
        Write-Host "        $problem"
    }

    # The log goes with the temporary folder, so a failed case prints its errors, or its end where it holds none.
    if ($problems.Count -gt 0) {
        $lines = @($text -split "`r?`n" | Where-Object { $_.Trim() })
        $errors = @($lines | Where-Object { $_ -match '\berror\b' } | Select-Object -Unique -First 20)
        foreach ($line in $(if ($errors.Count -gt 0) { $errors } else { $lines | Select-Object -Last 20 })) {
            Write-Host "        | $($line.Trim())"
        }
    }

    # The package a pack writes for the run's own use, a baseline, is read from its output.
    Get-ChildItem -LiteralPath $output -Filter '*.nupkg' -ErrorAction SilentlyContinue | Select-Object -First 1 -ExpandProperty FullName
}

$guard = 'has no baseline for package validation'
$unnecessary = 'unnecessary'
$devWorkflowsModule = Import-DevWorkflowsModule -RepositoryRoot $repositoryRoot

# The slot's holder names the folder the run is made from, the location it's taken in.
Push-Location -LiteralPath $repositoryRoot
try {
    $slot = & $devWorkflowsModule.ExportedCommands['Enter-RunSlot']
}
finally {
    Pop-Location
}

try {
    $null = New-Item -ItemType Directory -Force -Path $proof
    [System.IO.File]::WriteAllText($proofProject, @'
<Project Sdk="Microsoft.NET.Sdk">

    <PropertyGroup>
        <Description>A package the package validation proof packs.</Description>
        <IsPackable>true</IsPackable>
    </PropertyGroup>

</Project>
'@ + "`n")

    Write-Host 'The breaks, against a baseline of the run''s own package:'

    # The first baseline holds two members the package then drops, and the second the package as it then stands.
    Write-ProofSurface -Members @('First', 'Second')
    $firstBaseline = Test-Pack -Name 'the package packs as the first baseline' -Project $proofProject -Arguments @('-p:Version=1.0.0-proof.1', '-p:PackageHasNoBaseline=true') -Outcome Passes
    Write-ProofSurface -Members @()
    $secondBaseline = Test-Pack -Name 'the package packs as the second baseline, which holds its breaks' -Project $proofProject -Arguments @('-p:Version=1.0.0-proof.2', '-p:PackageHasNoBaseline=true') -Outcome Passes

    if (-not $firstBaseline -or -not $secondBaseline) {
        throw "The run's own package packed no baseline, so no break can be proven."
    }

    $againstFirst = Write-BaselineFile -Name 'first' -PackageId $proofId -Property 'PackageValidationBaselinePath' -Value $firstBaseline
    $againstSecond = Write-BaselineFile -Name 'second' -PackageId $proofId -Property 'PackageValidationBaselinePath' -Value $secondBaseline
    $bothSuppressed = Write-SuppressionFile -Name 'both' -Members @('First', 'Second')

    Test-Pack -Name 'an accidental break fails' -Project $proofProject -Arguments @($againstFirst) -Outcome Fails -Expect @('CP0002.*ProofSurface\.First', 'CP0002.*ProofSurface\.Second') | Out-Null
    Test-Pack -Name 'an accidental break beside a suppressed one still fails' -Project $proofProject -Arguments @($againstFirst, (Write-SuppressionFile -Name 'first' -Members @('First'))) -Outcome Fails -Expect @('CP0002.*ProofSurface\.Second') -Reject @('CP0002.*ProofSurface\.First') | Out-Null
    Test-Pack -Name 'an obsolete suppression fails' -Project $proofProject -Arguments @($againstFirst, (Write-SuppressionFile -Name 'obsolete' -Members @('First', 'Second', 'Kept'))) -Outcome Fails -Expect @($unnecessary) | Out-Null
    Test-Pack -Name 'an intentional break, suppressed alone, passes' -Project $proofProject -Arguments @($againstFirst, $bothSuppressed) -Outcome Passes -Reject @('error CP\d{4}') | Out-Null
    Test-Pack -Name 'a pack that changes only its baseline, over the same build output, validates against the new one' -Project $proofProject -Arguments @($againstSecond, $bothSuppressed) -Outcome Fails -Expect @($unnecessary) | Out-Null
    Test-Pack -Name 'advancing the baseline past a break removes the need for its suppression' -Project $proofProject -Arguments @($againstSecond) -Outcome Passes -Reject @('error CP\d{4}') | Out-Null

    Write-Host 'A pack without a baseline:'
    Test-Pack -Name 'the comparison pack passes where the suppression file holds baseline suppressions' -Project $proofProject -Arguments @('-p:Version=0.0.0-fingerprint', $bothSuppressed) -Outcome Passes -Reject @($guard, 'error CP\d{4}') | Out-Null
    Test-Pack -Name 'a package that declares it has no baseline passes where the suppression file holds baseline suppressions' -Project $proofProject -Arguments @('-p:PackageHasNoBaseline=true', $bothSuppressed) -Outcome Passes -Reject @($guard, 'error CP\d{4}') | Out-Null
    Test-Pack -Name 'a pack with neither a baseline nor that declaration fails, with a suppression file' -Project $proofProject -Arguments @($bothSuppressed) -Outcome Fails -Expect @("$proofId $guard") | Out-Null
    Test-Pack -Name 'a pack with neither a baseline nor that declaration fails, without a suppression file' -Project $proofProject -Outcome Fails -Expect @("$proofId $guard") | Out-Null
    Test-Pack -Name 'a consumer''s pack with validation off passes without a baseline' -Project $proofProject -Arguments @('-p:EnablePackageValidation=false') -Outcome Passes -Reject @($guard) | Out-Null

    Write-Host 'The latest release''s baselines:'
    $latest = Write-LatestPackageBaselineFile -Context $context -Path (Join-Path $work 'latest' 'package-baselines.props')
    $unfound = Write-BaselineFile -Name 'unfound' -PackageId 'formaui-net.Framework.Culture' -Property 'PackageValidationBaselineVersion' -Value '1.0.0-rc.0'

    Test-Pack -Name 'a baseline that can''t be found fails' -Project $culture -Arguments @($unfound) -Outcome Fails -Expect @('NU1102') | Out-Null
    Test-Pack -Name 'a package validates against its version in the latest release' -Project $culture -Arguments @($latest) -Outcome Passes -Reject @($guard, 'error CP\d{4}') | Out-Null

    # Android's build takes the JDK and the SDK the repository's Android environment installed, where it did, and the
    # machine's own otherwise.
    $android = Get-AndroidEnvironment -Context $context
    $androidArguments = @(if ($android.IsReady) { "-p:JavaSdkDirectory=$($android.JavaHome)", "-p:AndroidSdkDirectory=$($android.Sdk)" })

    if (-not $android.IsReady) {
        Write-Host "  The Android packs build with the machine's own JDK and SDK, since $($android.Reason)"
    }

    foreach ($platform in $platforms) {
        $platformArguments = @("-p:FormaMauiPlatforms=$platform", $latest) + $androidArguments
        Test-Pack -Name "the theme's MAUI part packed for $platform alone passes against the latest release" -Project $maui -Arguments $platformArguments -Outcome Passes -Reject @('PKV\d{3}', 'error CP\d{4}') | Out-Null
        Test-Pack -Name "the theme's MAUI part packed for $platform alone fails a break in the target it builds" -Project $maui -Arguments ($platformArguments + '-p:AssemblyVersion=0.0.0.1') -Outcome Fails -Expect @('CP0003') -Reject @('PKV\d{3}') | Out-Null
    }

    if ($IsWindows) {
        Test-Pack -Name "the theme's MAUI part packed for both platforms passes against the latest release" -Project $maui -Arguments (@('-p:FormaMauiPlatforms=android%3Bwindows', $latest) + $androidArguments) -Outcome Passes -Reject @('PKV\d{3}', 'error CP\d{4}') | Out-Null
    }
}
finally {
    try {
        & $devWorkflowsModule.ExportedCommands['Exit-RunSlot'] -Slot $slot
    }
    finally {
        Remove-Item -LiteralPath $work -Recurse -Force -ErrorAction SilentlyContinue
    }
}

$failed = @($results | Where-Object { -not $_.Passed })
Write-Host ''

if ($failed.Count -gt 0) {
    Write-Host ('{0} of {1} cases failed.' -f $failed.Count, $results.Count)
    exit 1
}

Write-Host ('All {0} cases passed.' -f $results.Count)
exit 0
