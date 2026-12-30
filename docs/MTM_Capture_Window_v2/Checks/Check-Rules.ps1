[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$ReceivingRoot,
    [string]$OutputFolder = 'docs\Tutorial Screenshots'
)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath $ReceivingRoot).Path
$settingsPath = Join-Path $env:LOCALAPPDATA 'MTM_WinUI3_Library\Workflow_Screenshots\settings.json'
if (Test-Path -LiteralPath $settingsPath) {
    try {
        $settings = Get-Content -LiteralPath $settingsPath -Raw | ConvertFrom-Json
        Write-Output "Root override = $($settings.repoRootOverride)"
        Write-Output "Configured folder = $($settings.outputFolderRelativePath)"
        if (!$PSBoundParameters.ContainsKey('OutputFolder') -and $settings.outputFolderRelativePath) {
            $OutputFolder = $settings.outputFolderRelativePath
        }
    } catch { Write-Warning 'Cannot parse settings. Check the active settings page.' }
}
Write-Output "Environment override = $env:MTM_WORKFLOW_SCREENSHOTS_REPO_ROOT"
$file = Join-Path (Join-Path $root $OutputFolder) 'workflow-triggers.json'
Write-Output "Compare this expected path with Capture details = $file"
git -C $root rev-parse HEAD
git -C $root status --short -- 'docs/Tutorial Screenshots/workflow-triggers.json'
if (!(Test-Path -LiteralPath $file -PathType Leaf)) { throw 'Missing or inaccessible file. Check the active checkout, output and overrides.' }
$data = Get-Content -Raw -LiteralPath $file | ConvertFrom-Json
Write-Output "Workflow entries = $(@($data.workflows).Count)"
Write-Output 'File readable from this shell. Verify the running host uses the same path and account.'
