# Local-only configuration server. No administrator rights, cloud, or persistent service.
param([switch]$NoBrowser,[string]$ReadyFile,[switch]$Desktop)
$ErrorActionPreference='Stop'
Import-Module (Join-Path $PSScriptRoot 'Workspace.psm1') -Force
Import-Module (Join-Path $PSScriptRoot 'Platforms.psm1') -Force
$web=Join-Path $PSScriptRoot 'web'
if (-not (Test-Path (Join-Path $web 'configure.html'))) { $web=Join-Path (Split-Path -Parent $PSScriptRoot) 'docs' }
$token=[guid]::NewGuid().ToString('N')+[guid]::NewGuid().ToString('N')
$listener=New-Object System.Net.Sockets.TcpListener ([System.Net.IPAddress]::Loopback),0
$utf8=New-Object System.Text.UTF8Encoding($false)
$configLog=Join-Path $env:LOCALAPPDATA 'Settee\configurator.log'
New-Item -ItemType Directory -Force -Path (Split-Path -Parent $configLog) | Out-Null
function Write-ConfigLog([string]$Message) {
    try { Add-Content -LiteralPath $configLog -Value ("{0:s} {1}" -f (Get-Date),$Message) -Encoding UTF8 } catch {}
}
function Read-HttpLine($Stream) {
    $bytes=New-Object 'System.Collections.Generic.List[byte]'
    while ($bytes.Count -lt 8192) {
        $b=$Stream.ReadByte()
        if ($b -lt 0) { throw 'Incomplete request.' }
        if ($b -eq 10) { return [Text.Encoding]::ASCII.GetString($bytes.ToArray()).TrimEnd([char]13) }
        $bytes.Add([byte]$b)
    }
    throw 'Request header too long.'
}
function Send-Response($Stream,[int]$Status,[string]$Type,[byte[]]$Body) {
    $reason=switch($Status){200{'OK'} 400{'Bad Request'} 403{'Forbidden'} 404{'Not Found'} default{'Error'}}
    $headers="HTTP/1.1 $Status $reason`r`nContent-Type: $Type`r`nContent-Length: $($Body.Length)`r`nConnection: close`r`nCache-Control: no-store`r`nX-Content-Type-Options: nosniff`r`nReferrer-Policy: no-referrer`r`nContent-Security-Policy: default-src 'self'; style-src 'self' 'unsafe-inline'; script-src 'self'; connect-src 'self'; frame-ancestors 'none'; base-uri 'none'`r`n`r`n"
    $head=[Text.Encoding]::ASCII.GetBytes($headers)
    $Stream.Write($head,0,$head.Length);$Stream.Write($Body,0,$Body.Length);$Stream.Flush()
}
function Json-Response($Stream,$Value,[int]$Status=200) {
    Send-Response $Stream $Status 'application/json; charset=utf-8' ($utf8.GetBytes(($Value | ConvertTo-Json -Depth 16 -Compress)))
}
try {
    $listener.Start()
    $port=$listener.LocalEndpoint.Port
    $origin="http://127.0.0.1:$port"
    $prefix="/$token/"
    $workspace=Read-SetteeWorkspace
    $catalog=@(Get-SetteePlatformCatalog)
    $logoFiles=@{}
    foreach ($plugin in $catalog) {
        if ($plugin.logo -and $plugin.logo -cmatch '^[a-z0-9-]+\.png$') {
            $logoFiles["platform-logos/$($plugin.logo)"]='image/png'
        }
    }
    if ($ReadyFile) { Set-Content -LiteralPath $ReadyFile -Value "$origin$prefix" -Encoding ascii }
    if (-not $NoBrowser) { Start-Process "$origin${prefix}configure.html" }
    Write-Host 'Settee v0.3.8 - Profiles and Sources. No games will start until you select Play.'
    Write-Host 'Configuration is open in your browser. Use Close when finished.'
    Write-ConfigLog 'Local configuration server started.'
    $closed=$false; $idle=(Get-Date).AddMinutes(30)
    while (-not $closed -and (Get-Date) -lt $idle) {
        if (-not $listener.Pending()) { Start-Sleep -Milliseconds 100; continue }
        $client=$listener.AcceptTcpClient()
        try {
            $client.ReceiveTimeout=1500;$client.SendTimeout=5000
            $stream=$client.GetStream()
            $line=Read-HttpLine $stream
            if ($line -notmatch '^(GET|POST) (/[^ ]*) HTTP/1\.[01]$') { throw 'Invalid request.' }
            $method=$Matches[1];$path=$Matches[2]
            $headers=@{}
            for ($i=0;$i -lt 64;$i++) {
                $line=Read-HttpLine $stream
                if ($line -eq '') { break }
                if ($line -notmatch '^([^:]+):\s*(.*)$') { throw 'Invalid header.' }
                $headers[$Matches[1].Trim()]=$Matches[2]
            }
            if ($i -eq 64 -or $headers['Host'] -ne "127.0.0.1:$port" -or -not $path.StartsWith($prefix,[StringComparison]::Ordinal)) {
                Json-Response $stream @{error='Forbidden'} 403;continue
            }
            $route=$path.Substring($prefix.Length)
            if ($method -eq 'GET') {
                if ($route -eq 'api/state') {
                    # Read again so executable paths discovered by the launcher are visible.
                    $workspace=Read-SetteeWorkspace
                    Json-Response $stream @{workspace=$workspace;plugins=$catalog}
                } else {
                    $files=@{'configure.html'='text/html; charset=utf-8';'workspace-ui.js'='application/javascript; charset=utf-8';'workspace-ui.css'='text/css; charset=utf-8';'workspace-model.js'='application/javascript; charset=utf-8';'icon.svg'='image/svg+xml';'icon-mono.svg'='image/svg+xml';'themes.json'='application/json; charset=utf-8'}
                    foreach ($key in $logoFiles.Keys) { $files[$key]=$logoFiles[$key] }
                    if (-not $files.ContainsKey($route)) { Json-Response $stream @{error='Not found'} 404;continue }
                    Send-Response $stream 200 $files[$route] ([IO.File]::ReadAllBytes((Join-Path $web $route)))
                }
            } else {
                # Random URL + exact origin + strict content type blocks cross-origin requests.
                if ($headers['Origin'] -ne $origin -or $headers['Content-Type'] -notmatch '^application/json(?:;|$)' -or $headers.ContainsKey('Transfer-Encoding')) { Json-Response $stream @{error='Forbidden'} 403;continue }
                $length=0
                if (-not [int]::TryParse($headers['Content-Length'],[ref]$length) -or $length -lt 2 -or $length -gt 1048576) { throw 'Invalid body length.' }
                $buffer=New-Object byte[] $length
                $offset=0
                while ($offset -lt $length) { $n=$stream.Read($buffer,$offset,$length-$offset); if ($n -le 0) { throw 'Incomplete body.' };$offset+=$n }
                $data=$utf8.GetString($buffer) | ConvertFrom-Json
                switch ($route) {
                    'api/save' { $workspace=ConvertTo-SetteeWorkspace $data;Save-SetteeWorkspace $workspace;Json-Response $stream @{workspace=$workspace};Write-ConfigLog 'Workspace saved.' }
                    'api/play' {
                        $workspace=Read-SetteeWorkspace
                        $plan=Get-SetteeLaunchPlan $workspace ([string]$data.id)
                        $id=$plan.Profile.id
                        if ($Desktop) {
                            $panes=@(foreach ($entry in $plan.Entries) {
                                $adapter=Get-SetteePlatform -Id $entry.Source.adapter
                                @{index=$entry.Index;name=$entry.Source.name;process=$adapter.ProcessName;role=$entry.Role;auto=($(if($entry.Role -eq 'game'){$entry.Source.settings.autoDetect}else{$true}))}
                            })
                            Json-Response $stream @{ok=$true;plan=@{profile=$plan.Profile;entries=$panes;compatibility=($workspace.windowMode -eq 'compatibility')}}
                            continue
                        }
                        if ($plan.Profile.paneFit | Where-Object {$_ -ne 'fit'}) { throw 'Zoom/Fill/native resolution requires Settee.exe. Use the desktop application or select Fit.' }
                        $script=Join-Path $PSScriptRoot 'Start-Settee.ps1'
                        Start-Process powershell.exe -WindowStyle Hidden -ArgumentList '-NoLogo','-NoProfile','-STA','-ExecutionPolicy','RemoteSigned','-File',('"' + $script + '"'),'-ProfileId',$id
                        Json-Response $stream @{ok=$true};Write-ConfigLog 'Profile launched; configuration remains open.'
                    }
                    'api/setup' {
                        $workspace=Read-SetteeWorkspace
                        $source=$workspace.sources | Where-Object id -EQ ([string]$data.id) | Select-Object -First 1
                        if (-not $source) { throw 'Source not found.' }
                        $script=Join-Path $PSScriptRoot 'Start-Settee.ps1'
                        Start-Process powershell.exe -WindowStyle Hidden -ArgumentList '-NoLogo','-NoProfile','-STA','-ExecutionPolicy','RemoteSigned','-File',('"' + $script + '"'),'-SetupSource',$source.id
                        Json-Response $stream @{ok=$true}
                    }
                    'api/ping' { Json-Response $stream @{ok=$true} }
                    'api/close' { Json-Response $stream @{ok=$true};$closed=$true }
                    default { Json-Response $stream @{error='Not found'} 404 }
                }
            }
            $idle=(Get-Date).AddMinutes(30)
        } catch { Write-ConfigLog ('Request error: '+$_.Exception.Message);try { Json-Response $stream @{error=$_.Exception.Message} 400 } catch {} }
        finally { $client.Close() }
    }
} catch {
    Write-Host $_.Exception.Message -ForegroundColor Red
    [void](Read-Host 'Press Enter to close')
    exit 1
} finally { $listener.Stop();Write-ConfigLog 'Local configuration server stopped.' }
