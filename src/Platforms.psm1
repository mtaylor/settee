Set-StrictMode -Version Latest
# Only reviewed, bundled code is loaded. Profiles cannot refer to arbitrary plugin paths.
$registry = @{
    greenlight = 'Greenlight.psm1'
    geforcenow = 'GeForceNow.psm1'
}
function Get-SetteePlatform {
    param([Parameter(Mandatory)][string]$Id,[ValidateSet('video','game')][string]$Role)
    if (-not $registry.ContainsKey($Id)) { throw "Unknown platform adapter: $Id" }
    $path = Join-Path (Join-Path $PSScriptRoot 'platforms') $registry[$Id]
    $module = Import-Module -Name $path -Force -PassThru -Scope Local
    $adapter = & $module { Get-PlatformAdapter }
    if ($adapter.Id -ne $Id -or ($Role -and $adapter.Role -ne $Role)) { throw "Platform $Id does not support role $Role." }
    foreach ($field in @('CandidatePaths','LaunchArguments','MatchesProcess','WindowPolicy')) {
        if ($adapter[$field] -isnot [scriptblock]) { throw "Platform $Id lacks $field." }
    }
    if ($adapter.Role -eq 'game' -and ($adapter.TestGameWindow -isnot [scriptblock] -or $adapter.IsHomeWindow -isnot [scriptblock])) { throw "Platform $Id lacks game detection." }
    $adapter
}
function Get-SetteePlatformCatalog {
    foreach ($id in @($registry.Keys | Sort-Object)) {
        $manifest = Get-Content -LiteralPath (Join-Path (Join-Path $PSScriptRoot 'platforms') "$id.json") -Raw | ConvertFrom-Json
        $adapter = Get-SetteePlatform -Id $id
        if ($manifest.id -ne $adapter.Id -or $manifest.role -ne $adapter.Role) { throw "Plugin manifest mismatch: $id" }
        if ($manifest.PSObject.Properties['logo'] -and $manifest.logo -and $manifest.logo -cnotmatch '^[a-z0-9-]+\.png$') { throw "Invalid logo filename: $id" }
        $manifest
    }
}
function Get-SetteeBrowserPlatform {
    param([Parameter(Mandatory)][string]$Id)
    $modules = @{
        'geforcenow-browser' = 'GeForceNowBrowser.psm1'
        'xbox-cloud-browser' = 'XboxCloudBrowser.psm1'
        'xbox-remote-browser' = 'XboxRemoteBrowser.psm1'
    }
    if (-not $modules.ContainsKey($Id)) { throw "Unknown browser platform adapter: $Id" }
    $module = Import-Module (Join-Path (Join-Path $PSScriptRoot 'platforms') $modules[$Id]) -Force -PassThru -Scope Local
    $adapter = & $module { Get-BrowserPlatformAdapter }
    if ($adapter.Id -ne $Id -or $adapter.ResolveLaunch -isnot [scriptblock]) { throw "Invalid browser adapter: $Id" }
    $adapter
}
Export-ModuleMember -Function Get-SetteePlatform,Get-SetteePlatformCatalog,Get-SetteeBrowserPlatform
