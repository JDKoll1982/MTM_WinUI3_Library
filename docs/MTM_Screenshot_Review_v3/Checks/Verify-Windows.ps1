[CmdletBinding()]
param([Parameter(Mandatory)][string]$LibraryRoot)
$ErrorActionPreference = 'Stop'
Push-Location -LiteralPath $LibraryRoot
try {
    $project = 'MTM_WinUI3_Library.Workflow_Screenshots'
    $test = "$project.Tests"
    $service = Join-Path "$project.Core" 'Services\Service_WorkflowScreenshotReview.cs'
    if (!(Select-String -LiteralPath $service -Pattern 'ReviewState Evaluate' -Quiet)) {
        throw 'Apply the review patch before running Windows tests.'
    }
    dotnet build "$project\$project.csproj" -p:Platform=x64 -c Debug
    if ($LASTEXITCODE) { throw 'WinUI build failed' }
    dotnet test "$test\$test.csproj" -p:Platform=x64 -c Debug --filter 'FullyQualifiedName~Service_WorkflowScreenshotReviewTests' --logger 'console;verbosity=normal'
    if ($LASTEXITCODE) { throw 'Review tests failed' }
    dotnet test "$test\$test.csproj" -p:Platform=x64 -c Debug --no-build
    if ($LASTEXITCODE) { throw 'Full suite failed' }
} finally { Pop-Location }
