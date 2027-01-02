[CmdletBinding()]
param([ValidateSet('Both','Wayfinding','Screenshots')][string]$Library='Both',
      [switch]$Benchmark,[switch]$InteractiveHost)
$ErrorActionPreference='Stop'
function Invoke-CheckedProcess {
    param([string]$Executable,[string[]]$Arguments)
    Write-Host "$Executable $($Arguments -join ' ')"
    & $Executable @Arguments
    if ($LASTEXITCODE -ne 0) { throw "$Executable exited $LASTEXITCODE" }
}
Push-Location (Split-Path -Parent $PSScriptRoot)
try {
    $way='MTM_WinUI3_Library.Factory_Wayfinding'
    $shots='MTM_WinUI3_Library.Workflow_Screenshots'
    if (!(Test-Path "$shots.slnx")) { throw 'Run the staged script from repository eng.' }
    $common=@('-c','Release','-p:Platform=x64','--nologo')
    if ($Library -eq 'Both') { Invoke-CheckedProcess dotnet (@('build',"$shots.slnx") + $common) }
    if ($Library -ne 'Screenshots') {
        Invoke-CheckedProcess python @('-B','eng/wayfinding/guard.py','.')
        Invoke-CheckedProcess dotnet (@('test',"$way.Tests/$way.Tests.csproj") + $common)
        Invoke-CheckedProcess dotnet (@('test',"${way}.WinUI.Tests/${way}.WinUI.Tests.csproj") + $common)
        Invoke-CheckedProcess dotnet (@('build',"$way.TestHost/$way.TestHost.csproj") + $common)
        $cli=@('run','--project',"$way.Cli/$way.Cli.csproj",'-c','Release','-p:Platform=x64','--')
        Invoke-CheckedProcess dotnet ($cli+@('validate','maps/demo/map.json','F1','dock','rack'))
        Invoke-CheckedProcess dotnet ($cli+@('walk','maps/demo/map.json','a12'))
        if ($Benchmark) { Invoke-CheckedProcess dotnet ($cli+@('benchmark')) }
        if ($InteractiveHost) {
            New-Item -ItemType Directory -Force artifacts | Out-Null
            Invoke-CheckedProcess dotnet @('run','--project',"$way.TestHost/$way.TestHost.csproj",'-c','Release','-p:Platform=x64','--','--verify','--verify-output','artifacts/wayfinding-local.log')
        }
    }
    if ($Library -ne 'Wayfinding') {
        Invoke-CheckedProcess dotnet (@('build',"$shots/$shots.csproj") + $common)
        Invoke-CheckedProcess dotnet (@('test',"$shots.Tests/$shots.Tests.csproj") + $common)
        Invoke-CheckedProcess dotnet (@('test',"$shots.WinUI.Tests/$shots.WinUI.Tests.csproj") + $common)
        $publisher='.github/skills/mtm-screenshot-publish'
        Invoke-CheckedProcess python @('-B',"$publisher/payload/mtm-screenshot-annotate/scripts/test_check.py")
        Invoke-CheckedProcess python @('-B',"$publisher/scripts/test_publish.py")
    }
} finally { Pop-Location }
