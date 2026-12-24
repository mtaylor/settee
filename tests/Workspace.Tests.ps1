$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
Import-Module (Join-Path $root 'src\Workspace.psm1') -Force
Import-Module (Join-Path $root 'src\Platforms.psm1') -Force
function Assert($condition,[string]$message) { if (-not $condition) { throw $message } }
function Reject($action) { $failed=$false;try { & $action | Out-Null } catch { $failed=$true };Assert $failed 'Unexpected acceptance.' }
$previous=$env:LOCALAPPDATA
$temp=Join-Path ([IO.Path]::GetTempPath()) ('settee-test-'+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory $temp | Out-Null
$env:LOCALAPPDATA=$temp
$server=$null
try {
    $legacy=Join-Path $temp 'Settee'
    New-Item -ItemType Directory $legacy | Out-Null
    @{schemaVersion=1;xboxSide='right';leftPercent=40;xboxConsoleId='F4000C7189B1AD52'} | ConvertTo-Json | Set-Content (Join-Path $legacy 'profile.json')
    $w=Read-SetteeWorkspace
    Assert ($w.sources.Count -eq 2 -and $w.profiles[0].panes[0] -eq 'pc' -and $w.profiles[0].ratio -eq 40) 'Migration failed.'
    Assert ($w.sources[0].settings.consoleId -eq 'F4000C7189B1AD52') 'Console migration failed.'
    Assert ($w.windowMode -eq 'compatibility') 'Default mode must be compatibility.'
    Assert ($w.profiles[0].paneFit.Count -eq 2 -and $w.profiles[0].paneFit[0] -eq 'fit') 'Legacy profiles must default to Fit.'
    $w.profiles[0].paneFit=@('fill','fit')
    Assert ((ConvertTo-SetteeWorkspace $w).profiles[0].paneFit[0] -eq 'fill') 'Fill mode rejected.'
    $w.profiles[0].paneFit=@('bad','fit');Reject { ConvertTo-SetteeWorkspace $w }
    $w.profiles[0].paneFit=@('fill');Reject { ConvertTo-SetteeWorkspace $w }
    $w.profiles[0].paneFit=@('zoom','zoom');$w.profiles[0].zoom=55
    Assert ((ConvertTo-SetteeWorkspace $w).profiles[0].zoom -eq 55) 'Shared zoom rejected.'
    $w.profiles[0].zoom=101;Reject { ConvertTo-SetteeWorkspace $w };$w.profiles[0].zoom=55
    $w.profiles[0].paneFit=@('native','zoom')
    Assert ((ConvertTo-SetteeWorkspace $w).profiles[0].paneFit[0] -eq 'native') 'Native GFN rejected.'
    $w.profiles[0].paneFit=@('zoom','native');Reject { ConvertTo-SetteeWorkspace $w }
    $w.profiles[0].paneFit=@('fill','fit')
    $w.windowMode='embedded'
    Assert ((ConvertTo-SetteeWorkspace $w).windowMode -eq 'embedded') 'Embedded mode rejected.'
    $w.windowMode='invalid';Reject { ConvertTo-SetteeWorkspace $w };$w.windowMode='embedded'
    Save-SetteeWorkspace $w
    $w=Read-SetteeWorkspace
    Assert ($w.profiles.Count -eq 1) 'Persistence failed.'
    Assert ($w.profiles[0].paneFit[0] -eq 'fill') 'Fill persistence failed.'
    $plan=Get-SetteeLaunchPlan $w 'together'
    Assert ($plan.Entries.Count -eq 2 -and $plan.Entries[0].Role -eq 'game') 'Launch order failed.'
    $w.profiles[0].panes=@('','pc')
    $partial=Get-SetteeLaunchPlan $w 'together'
    Assert ($partial.Entries.Count -eq 1 -and $partial.Entries[0].Index -eq 1) 'Empty pane did not preserve geometry.'
    $w=Read-SetteeWorkspace
    foreach ($layout in 'single','side','stack','grid') {
        $r=@(Get-SetteePaneRects 3841 2161 @{layout=$layout;ratio=40})
        $expected=@{single=1;side=2;stack=2;grid=4}[$layout]
        Assert ($r.Count -eq $expected) 'Pane count failed.'
        $area=0;foreach ($p in $r) {$area+=$p.Width*$p.Height;Assert ($p.X+$p.Width -le 3841 -and $p.Y+$p.Height -le 2161) 'Pane overflow.'}
        Assert ($area -eq 3841*2161) 'Pane area mismatch.'
    }
    $w.profiles[0].layout='grid';$w.profiles[0].panes=@('pc','xbox','pc','xbox');$w.profiles[0].paneFit=@('fit','fit','fit','fit')
    $w=ConvertTo-SetteeWorkspace $w
    Reject { Get-SetteeLaunchPlan $w 'together' }
    $w.profiles[0].panes[0]='missing'
    Reject { ConvertTo-SetteeWorkspace $w }
    $w=Read-SetteeWorkspace
    $w.sources[0].settings.consoleId='--fullscreen'
    Reject { ConvertTo-SetteeWorkspace $w }
    # Exercise the real local HTTP bridge without opening a browser or launching clients.
    $ready=Join-Path $temp 'ready.txt';$script=Join-Path $root 'src\Configure-Settee.ps1'
    $server=Start-Process powershell.exe -ArgumentList '-NoProfile','-ExecutionPolicy','RemoteSigned','-File',('"' + $script + '"'),'-NoBrowser','-ReadyFile',('"' + $ready + '"') -PassThru -RedirectStandardOutput (Join-Path $temp 'server-out.txt') -RedirectStandardError (Join-Path $temp 'server-err.txt')
    $until=(Get-Date).AddSeconds(30)
    while (-not (Test-Path $ready) -and (Get-Date) -lt $until) { Start-Sleep -Milliseconds 250; if ($server.HasExited) { break } }
    if (-not (Test-Path $ready)) { throw ('Local server did not start: '+(Get-Content (Join-Path $temp 'server-out.txt') -Raw -ErrorAction SilentlyContinue)) }
    $url=(Get-Content $ready -Raw).Trim();$origin=([uri]$url).GetLeftPart([System.UriPartial]::Authority)
    $state=Invoke-RestMethod ($url+'api/state')
    Assert ($state.plugins.Count -eq 2 -and $state.workspace.profiles.Count -eq 1) 'Local state failed.'
    foreach ($plugin in $state.plugins) {
        Assert ($plugin.logo -match '^[a-z0-9-]+\.png$') 'Plugin logo missing.'
        $asset=Invoke-WebRequest -UseBasicParsing ($url+'platform-logos/'+$plugin.logo)
        Assert ($asset.StatusCode -eq 200 -and $asset.Headers['Content-Type'] -eq 'image/png') 'Plugin logo was not served.'
    }
    Reject { Invoke-WebRequest -UseBasicParsing ($url+'platform-logos/not-bundled.png') }
    $html=Invoke-WebRequest -UseBasicParsing ($url+'configure.html')
    Assert ($html.Content -match 'Settee') 'Local UI failed.'
    $state.workspace.profiles[0].name='Updated via browser'
    $body=$state.workspace | ConvertTo-Json -Depth 12
    Reject { Invoke-RestMethod ($url+'api/save') -Method Post -ContentType 'application/json' -Body $body }
    $saved=Invoke-RestMethod ($url+'api/save') -Method Post -Headers @{Origin=$origin} -ContentType 'application/json' -Body $body
    Assert ($saved.workspace.profiles[0].name -eq 'Updated via browser') 'Direct local save failed.'
    Invoke-RestMethod ($url+'api/close') -Method Post -Headers @{Origin=$origin} -ContentType 'application/json' -Body '{}' | Out-Null
    Assert ($server.WaitForExit(5000)) 'Server did not close.'
    Write-Host 'Workspace migration, plugin settings, layout, launch validation and local configuration bridge passed.'
} finally {
    if ($server -and -not $server.HasExited) { $server.Kill() }
    $env:LOCALAPPDATA=$previous
    Remove-Item -LiteralPath $temp -Recurse -Force
}
