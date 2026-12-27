Set-StrictMode -Version Latest
Import-Module (Join-Path $PSScriptRoot 'Profile.psm1')
Import-Module (Join-Path $PSScriptRoot 'Platforms.psm1')
function Get-Value($Object,[string]$Key,$Default=$null) {
    if ($Object -is [System.Collections.IDictionary]) {
        if ($Object.Contains($Key)) { return ,$Object[$Key] }
    } elseif ($null -ne $Object -and $Object.PSObject.Properties[$Key]) { return ,$Object.$Key }
    return ,$Default
}
function Get-WorkspacePath { Join-Path (Get-SetteeDataPath) 'workspace.json' }
function Test-Id($Id) { $Id -is [string] -and $Id -cmatch '^[a-zA-Z0-9_-]{1,64}$' }
function Test-Name($Name) { $Name -is [string] -and $Name.Trim().Length -gt 0 -and $Name.Length -le 100 }
function ConvertTo-SetteeWorkspace($InputObject) {
    if ((Get-Value $InputObject 'schemaVersion') -ne 2) { throw 'Unsupported workspace version.' }
    $catalog = @(Get-SetteePlatformCatalog)
    $sources=@(); $profiles=@(); $sourceIds=@{}; $profileIds=@{}
    $rawSources=Get-Value $InputObject 'sources'; $rawProfiles=Get-Value $InputObject 'profiles'
    if ($rawSources -isnot [array] -or $rawProfiles -isnot [array] -or $rawSources.Count -gt 100 -or $rawProfiles.Count -gt 100) { throw 'Invalid workspace collections.' }
    foreach ($s in $rawSources) {
        $id=Get-Value $s 'id'; $name=Get-Value $s 'name'; $plugin=Get-Value $s 'adapter'
        if (-not (Test-Id $id) -or -not (Test-Name $name) -or $sourceIds.ContainsKey($id)) { throw 'Invalid or duplicate source.' }
        $manifest=$catalog | Where-Object id -CEQ $plugin | Select-Object -First 1
        if (-not $manifest) { throw "Unknown source platform: $plugin" }
        $settings=[ordered]@{}; $raw=Get-Value $s 'settings'
        foreach ($f in $manifest.fields) {
            $v=Get-Value $raw $f.key $f.default
            switch ($f.type) {
                'text' {
                    if ($v -isnot [string] -or $v.Length -gt $f.maxLength) { throw "Invalid $($f.label)." }
                    if ($f.PSObject.Properties['pattern'] -and $v -cnotmatch $f.pattern) { throw "Invalid $($f.label)." }
                }
                'boolean' { if ($v -isnot [bool]) { throw "Invalid $($f.label)." } }
                'integer' { if (($v -isnot [int] -and $v -isnot [long]) -or $v -lt $f.min -or $v -gt $f.max) { throw "Invalid $($f.label)." } }
                default { throw 'Unsupported plugin field type.' }
            }
            $settings[$f.key]=$v
        }
        $record=[pscustomobject]@{id=$id;name=$name.Trim();adapter=$plugin;settings=$settings}
        $sources+= $record; $sourceIds[$id]=$record
    }
    $counts=@{single=1;side=2;stack=2;grid=4}
    foreach ($p in $rawProfiles) {
        $id=Get-Value $p 'id'; $name=Get-Value $p 'name'; $type=Get-Value $p 'layout'
        if (-not (Test-Id $id) -or -not (Test-Name $name) -or $profileIds.ContainsKey($id) -or $type -isnot [string] -or -not $counts.ContainsKey($type)) { throw 'Invalid or duplicate profile.' }
        $ratio=Get-Value $p 'ratio' 50
        if (($ratio -isnot [int] -and $ratio -isnot [long]) -or $ratio -lt 25 -or $ratio -gt 75) { throw 'Split ratio must be 25-75.' }
        $panes=Get-Value $p 'panes'
        if ($panes -isnot [array] -or $panes.Count -ne $counts[$type]) { throw 'Incorrect number of panes.' }
        foreach ($ref in $panes) { if ($ref -isnot [string] -or ($ref -ne '' -and -not $sourceIds.ContainsKey($ref))) { throw 'Pane refers to a missing source.' } }
        $paneFit=Get-Value $p 'paneFit' (@('fit') * $panes.Count)
        if ($paneFit -isnot [array] -or $paneFit.Count -ne $panes.Count) { throw 'Incorrect number of pane display modes.' }
        foreach ($mode in $paneFit) { if ($mode -isnot [string] -or $mode -cnotin @('fit','fill','zoom','native')) { throw 'Invalid pane display mode.' } }
        $zoom=Get-Value $p 'zoom' $(if($paneFit -contains 'fill'){100}else{0})
        if (($zoom -isnot [int] -and $zoom -isnot [long]) -or $zoom -lt 0 -or $zoom -gt 100) { throw 'Shared zoom must be 0-100.' }
        for($i=0;$i -lt $panes.Count;$i++){
            if($paneFit[$i] -eq 'native'){
                $ref=$panes[$i]
                if(-not $ref){throw 'Native resolution requires a source.'}
                $m=$catalog | Where-Object id -CEQ $sourceIds[$ref].adapter | Select-Object -First 1
                if(-not $m.PSObject.Properties['nativeResolutions'] -or -not $m.nativeResolutions.Count){throw 'Source does not support native resolution.'}
            }
        }
        $profiles += [pscustomobject]@{id=$id;name=$name.Trim();layout=$type;ratio=$ratio;panes=@($panes);paneFit=@($paneFit);zoom=[int]$zoom}
        $profileIds[$id]=$true
    }
    $default=Get-Value $InputObject 'defaultProfileId' ''
    if ($default -isnot [string] -or ($default -ne '' -and -not $profileIds.ContainsKey($default))) { throw 'Missing default profile.' }
    $theme=Get-Value $InputObject 'theme' 'arcade'
    if ($theme -isnot [string] -or $theme -cnotin @('arcade','coinop','neon','fighting','16bit','highscore')) { throw 'Unknown appearance theme.' }
    $windowMode=Get-Value $InputObject 'windowMode' 'compatibility'
    if ($windowMode -isnot [string] -or $windowMode -cnotin @('embedded','compatibility')) { throw 'Invalid window mode.' }
    [pscustomobject]@{schemaVersion=2;windowMode=$windowMode;sources=@($sources);profiles=@($profiles);defaultProfileId=$default;theme=$theme}
}
function Read-SetteeWorkspace {
    $path=Get-WorkspacePath
    if (Test-Path -LiteralPath $path) { return ConvertTo-SetteeWorkspace (Get-Content -LiteralPath $path -Raw | ConvertFrom-Json) }
    $old=Read-SetteeProfile
    $apps=Join-Path (Get-SetteeDataPath) 'applications.json'
    if (-not (Test-Path -LiteralPath $apps)) { $apps=Join-Path $env:LOCALAPPDATA 'Xbox-GFN-SplitScreen\launcher.json' }
    $g='';$n=''
    if (Test-Path -LiteralPath $apps) {
        $a=Get-Content -LiteralPath $apps -Raw | ConvertFrom-Json
        $g=Get-Value $a 'Greenlight' ''; $n=Get-Value $a 'GeForceNow' ''
    }
    $panes=if ($old.xboxSide -eq 'left') { @('xbox','pc') } else { @('pc','xbox') }
    ConvertTo-SetteeWorkspace @{
        schemaVersion=2
        sources=@(
            @{id='xbox';name='My Xbox';adapter='greenlight';settings=@{consoleId=$old.xboxConsoleId;borderless=$old.borderlessXbox;executablePath=$g}},
            @{id='pc';name='GeForce NOW';adapter='geforcenow';settings=@{autoDetect=$old.autoDetectGame;timeoutMinutes=$old.timeoutMinutes;executablePath=$n}}
        )
        profiles=@(@{id='together';name='Play together';layout='side';ratio=$old.leftPercent;panes=@($panes)})
        defaultProfileId='together'
    }
}
function Save-SetteeWorkspace($Workspace) {
    $w=ConvertTo-SetteeWorkspace $Workspace
    $dir=Get-SetteeDataPath
    New-Item -ItemType Directory -Path $dir -Force | Out-Null
    $temp=Join-Path $dir ('workspace-'+[guid]::NewGuid().ToString('N')+'.tmp')
    try {
        $w | ConvertTo-Json -Depth 12 | Set-Content -LiteralPath $temp -Encoding UTF8
        Move-Item -LiteralPath $temp -Destination (Get-WorkspacePath) -Force
    } finally { if (Test-Path -LiteralPath $temp) { Remove-Item -LiteralPath $temp } }
}
function Get-SetteePaneRects([int]$Width,[int]$Height,$Profile) {
    if ($Width -lt 1 -or $Height -lt 1) { throw 'Invalid display.' }
    $x=[int][Math]::Floor($Width*$Profile.ratio/100); $y=[int][Math]::Floor($Height*$Profile.ratio/100)
    $hx=[int][Math]::Floor($Width/2); $hy=[int][Math]::Floor($Height/2)
    switch ($Profile.layout) {
        single { [pscustomobject]@{X=0;Y=0;Width=$Width;Height=$Height} }
        side { [pscustomobject]@{X=0;Y=0;Width=$x;Height=$Height}; [pscustomobject]@{X=$x;Y=0;Width=$Width-$x;Height=$Height} }
        stack { [pscustomobject]@{X=0;Y=0;Width=$Width;Height=$y}; [pscustomobject]@{X=0;Y=$y;Width=$Width;Height=$Height-$y} }
        grid {
            foreach ($row in 0,1) { foreach ($col in 0,1) {
                [pscustomobject]@{X=$col*$hx;Y=$row*$hy;Width=$(if($col){$Width-$hx}else{$hx});Height=$(if($row){$Height-$hy}else{$hy})}
            }}
        }
        default { throw 'Unsupported layout.' }
    }
}
function Get-SetteeLaunchPlan($Workspace,[string]$ProfileId) {
    $p=$Workspace.profiles | Where-Object id -EQ $ProfileId | Select-Object -First 1
    if (-not $p) { throw 'Select a profile in Configure Settee first.' }
    $catalog=@(Get-SetteePlatformCatalog); $seen=@{}; $plan=@()
    for ($i=0;$i -lt $p.panes.Count;$i++) {
        $id=$p.panes[$i]
        if (-not $id) { continue }
        $s=$Workspace.sources | Where-Object id -EQ $id | Select-Object -First 1
        $m=$catalog | Where-Object id -EQ $s.adapter | Select-Object -First 1
        if (-not $seen.ContainsKey($s.adapter)) { $seen[$s.adapter]=0 }
        $seen[$s.adapter]++
        if ($seen[$s.adapter] -gt $m.maxInstances) { throw "$($m.name) supports only $($m.maxInstances) simultaneous pane(s) in this version." }
        $plan+= [pscustomobject]@{Index=$i;Source=$s;Role=$m.role}
    }
    if (-not $plan.Count) { throw "Assign at least one source." }
    [pscustomobject]@{Profile=$p;Entries=@($plan)}
}
Export-ModuleMember -Function Read-SetteeWorkspace,Save-SetteeWorkspace,ConvertTo-SetteeWorkspace,Get-SetteePaneRects,Get-SetteeLaunchPlan
