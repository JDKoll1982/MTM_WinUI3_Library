[CmdletBinding()]
param([string]$Repository = (Get-Location).Path)
$ErrorActionPreference = 'Stop'
Push-Location -LiteralPath $Repository
try {
    $name = 'MTM_WinUI3_Library.Factory_Wayfinding'
    python "$PSScriptRoot/guard.py" .
    if ($LASTEXITCODE) { throw 'Review source scan' }
    dotnet test "$name.Tests/$name.Tests.csproj" -p:Platform=x64
    if ($LASTEXITCODE) { throw 'Tests failed' }
    dotnet build "$name/$name.csproj" -p:Platform=x64
    if ($LASTEXITCODE) { throw 'WinUI build failed' }
    dotnet run --project "$name.Cli/$name.Cli.csproj" -- maps/demo/map.json walk a12
    if ($LASTEXITCODE) { throw 'CLI failed' }
} finally { Pop-Location }
