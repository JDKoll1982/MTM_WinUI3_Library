<#
.SYNOPSIS
Runs the MTM library verification gate locally.

.DESCRIPTION
This repository uses local CI only: no hosted/GitHub Actions runs. This script is the single
verification gate. Run it from anywhere before reporting work as done. It performs, in order:

  1. Repository layout contract (eng/check-layout.py).
  2. Library verification for the chosen family: Release x64 build, all unit-test suites
     (including the Windows-targeted WinUI facade tests), and the library-specific checks in
     eng/verify-libraries.ps1.
  3. Formatting check (dotnet format --verify-no-changes).
  4. Spec Kit setup check when the specify CLI is installed.

Every stage prints progress and its elapsed time. The script exits non-zero on the first failure.

.PARAMETER Library
Library family passed to eng/verify-libraries.ps1: Both (default), Wayfinding or Screenshots.

.EXAMPLE
pwsh -NoProfile -File eng\verify-ci.ps1

.EXAMPLE
pwsh -NoProfile -File eng\verify-ci.ps1 -Library Screenshots
#>
[CmdletBinding()]
param(
    [ValidateSet('Both', 'Wayfinding', 'Screenshots')]
    [string]$Library = 'Both'
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

function Invoke-External {
    param(
        [Parameter(Mandatory)][string]$FilePath,
        [Parameter(Mandatory)][string[]]$Arguments
    )
    Write-Host ("  -> {0} {1}" -f $FilePath, ($Arguments -join ' ')) -ForegroundColor DarkGray
    & $FilePath @Arguments
    if ($LASTEXITCODE -ne 0) { throw "$FilePath exited with code $LASTEXITCODE" }
}

function Invoke-Stage {
    param(
        [Parameter(Mandatory)][int]$Index,
        [Parameter(Mandatory)][int]$Count,
        [Parameter(Mandatory)][string]$Name,
        [Parameter(Mandatory)][scriptblock]$Action
    )
    Write-Host ''
    Write-Host ("== [{0}/{1}] {2} ==" -f $Index, $Count, $Name) -ForegroundColor Cyan
    $stage = [System.Diagnostics.Stopwatch]::StartNew()
    try {
        & $Action
    }
    catch {
        $stage.Stop()
        Write-Host ("FAIL  {0} ({1:n1}s): {2}" -f $Name, $stage.Elapsed.TotalSeconds, $_.Exception.Message) -ForegroundColor Red
        throw
    }
    $stage.Stop()
    Write-Host ("PASS  {0} ({1:n1}s)" -f $Name, $stage.Elapsed.TotalSeconds) -ForegroundColor Green
}

$root = Split-Path -Parent $PSScriptRoot
$total = [System.Diagnostics.Stopwatch]::StartNew()
$exitCode = 0
Push-Location $root
try {
    Invoke-Stage -Index 1 -Count 4 -Name 'Repository layout contract' -Action {
        Invoke-External python @('-B', 'eng/check-layout.py', '.')
    }

    Invoke-Stage -Index 2 -Count 4 -Name "Library verification (build + tests + $Library checks)" -Action {
        Invoke-External pwsh @('-NoProfile', '-File', 'eng/verify-libraries.ps1', '-Library', $Library)
    }

    Invoke-Stage -Index 3 -Count 4 -Name 'Formatting check (dotnet format --verify-no-changes)' -Action {
        try {
            Invoke-External dotnet @('format', 'MTM_WinUI3_Library.Workflow_Screenshots.slnx', '--verify-no-changes', '--verbosity', 'minimal')
        }
        catch {
            Write-Host '  Run: dotnet format MTM_WinUI3_Library.Workflow_Screenshots.slnx' -ForegroundColor Yellow
            throw
        }
    }

    Invoke-Stage -Index 4 -Count 4 -Name 'Spec Kit setup verification' -Action {
        if (Get-Command specify -ErrorAction SilentlyContinue) {
            Invoke-External pwsh @('-NoProfile', '-File', 'tools/spec-kit/verify-setup.ps1')
        }
        else {
            Write-Host '  SKIP  the specify CLI is not installed. Install it with: uv tool install specify-cli --force --from "git+https://github.com/github/spec-kit.git@v1.5.1"' -ForegroundColor Yellow
        }
    }

    $total.Stop()
    Write-Host ''
    Write-Host ("Local CI passed in {0:n1}s." -f $total.Elapsed.TotalSeconds) -ForegroundColor Green
}
catch {
    $total.Stop()
    Write-Host ''
    Write-Host ("Local CI FAILED after {0:n1}s: {1}" -f $total.Elapsed.TotalSeconds, $_.Exception.Message) -ForegroundColor Red
    $exitCode = 1
}
finally {
    Pop-Location
}
exit $exitCode
