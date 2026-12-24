[CmdletBinding(DefaultParameterSetName='Provider')]
param(
    [Parameter(Mandatory,ParameterSetName='Provider')]
    [ValidateSet('geforcenow-browser','xbox-cloud-browser','xbox-remote-browser')][string]$Provider,
    [Parameter(Mandatory,ParameterSetName='Diagnostic')][switch]$Diagnostic,
    [Parameter(ParameterSetName='Diagnostic')][ValidateRange(-1,3)][int]$ControllerSlot = -1,
    [ValidatePattern('^[a-zA-Z0-9][a-zA-Z0-9_-]{0,47}$')][string]$Profile = 'default',
    [ValidateRange(320,7680)][int]$Width = 960,
    [ValidateRange(240,4320)][int]$Height = 540
)
$ErrorActionPreference = 'Stop'
$app = Join-Path $PSScriptRoot 'Settee.exe'
if (-not (Test-Path -LiteralPath $app -PathType Leaf)) {
    $app = Join-Path (Split-Path -Parent $PSScriptRoot) 'build\portable\Settee.exe'
}
if (-not (Test-Path -LiteralPath $app -PathType Leaf)) { throw 'Settee.exe is missing. Build or extract the portable package.' }

if ($Diagnostic) {
    $arguments = @('--browser-diagnostic', $Profile, $ControllerSlot, $Width, $Height)
} else {
    Import-Module (Join-Path $PSScriptRoot 'Platforms.psm1') -Force
    $adapter = Get-SetteeBrowserPlatform -Id $Provider
    Write-Host $adapter.Setup
    Write-Host "Background input: $($adapter.Capabilities.BackgroundInput). Same-provider concurrency: $($adapter.Capabilities.SameProviderConcurrency)."
    $url = & $adapter.ResolveLaunch
    $arguments = @('--browser-runtime', $adapter.Id, $Profile, ('"' + $adapter.Name + '"'), ('"' + $url + '"'), $Width, $Height)
}
Start-Process -FilePath $app -ArgumentList $arguments
