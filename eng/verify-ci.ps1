<#
.SYNOPSIS
Runs every MTM library continuous-integration gate locally.

.DESCRIPTION
The repository runs CI only on the local machine, not on a hosted runner. This script performs
the complete gate sequence from the repository root: the repository layout contract, the Spec Kit
setup check (only when the specify CLI is installed), and eng/verify-libraries.ps1 for the chosen
library family.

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

$root = Split-Path -Parent $PSScriptRoot
Push-Location $root
try {
    Write-Host '== Repository layout contract ==' -ForegroundColor Cyan
    & python -B eng/check-layout.py .
    if ($LASTEXITCODE -ne 0) { throw "eng/check-layout.py exited $LASTEXITCODE" }

    Write-Host ''
    Write-Host '== Spec Kit setup verification ==' -ForegroundColor Cyan
    if (Get-Command specify -ErrorAction SilentlyContinue) {
        & pwsh -NoProfile -File tools/spec-kit/verify-setup.ps1
        if ($LASTEXITCODE -ne 0) { throw "tools/spec-kit/verify-setup.ps1 exited $LASTEXITCODE" }
    }
    else {
        Write-Host '  SKIP  the specify CLI is not installed. Install it with: uv tool install specify-cli --force --from "git+https://github.com/github/spec-kit.git@v1.5.1"' -ForegroundColor Yellow
    }

    Write-Host ''
    Write-Host "== Library verification ($Library) ==" -ForegroundColor Cyan
    & pwsh -NoProfile -File eng/verify-libraries.ps1 -Library $Library
    if ($LASTEXITCODE -ne 0) { throw "eng/verify-libraries.ps1 exited $LASTEXITCODE" }

    Write-Host ''
    Write-Host 'Local CI passed.' -ForegroundColor Green
}
finally {
    Pop-Location
}
