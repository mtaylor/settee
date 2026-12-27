# Experimental pre-launch resolution negotiation. No client settings are created.
Set-StrictMode -Version Latest
function Get-SetteeStreamHeight([int]$Width,[int]$Height,[int[]]$Modes) {
    if ($Width -lt 1 -or $Height -lt 1 -or -not $Modes.Count) { throw 'Invalid resolution input.' }
    $required=[Math]::Max($Height,[Math]::Ceiling($Width*9.0/16))
    $ordered=@($Modes | Sort-Object -Unique)
    $choice=$ordered | Where-Object {$_ -ge $required} | Select-Object -First 1
    if ($choice) { return [int]$choice }
    return [int]$ordered[-1]
}
# Find a direct property in a JSON object; do not rewrite unrelated objects or secrets.
# Tokenize strings as units so braces in strings do not affect depth.
function Get-JsonSpan([string]$Json,[string]$Key) {
    $tokens=[regex]::Matches($Json,'"(?:(?:\\.)|[^"\\])*"|[{}\[\]:,]|[^\s{}\[\]:,"]+')
    $depth=0; $found=$null
    for($i=0;$i -lt $tokens.Count;$i++){
        $t=$tokens[$i]
        if($depth -eq 1 -and $t.Value -ceq ('"'+$Key+'"') -and $i+2 -lt $tokens.Count -and $tokens[$i+1].Value -eq ':'){
            if($found){throw 'Duplicate configuration property.'}
            $first=$tokens[$i+2];$last=$first
            if($first.Value -in @('{','[')){
                $local=0
                for($j=$i+2;$j -lt $tokens.Count;$j++){
                    $last=$tokens[$j]
                    if($last.Value -in @('{','[')){$local++}
                    if($last.Value -in @('}',']')){$local--}
                    if($local -eq 0){break}
                }
            }
            $found=[pscustomobject]@{Start=$first.Index;Length=$last.Index+$last.Length-$first.Index;Value=$Json.Substring($first.Index,$last.Index+$last.Length-$first.Index)}
        }
        if($t.Value -in @('{','[')){$depth++}
        if($t.Value -in @('}',']')){$depth--}
    }
    return $found
}
function Set-JsonSpan([string]$Json,$Span,[string]$Value){
    return $Json.Substring(0,$Span.Start)+$Value+$Json.Substring($Span.Start+$Span.Length)
}
function Set-JsonNumber([string]$Json,[string]$Key,[int]$Value,[int[]]$Allowed){
    $span=Get-JsonSpan $Json $Key
    if(-not $span -or $span.Value -notmatch '^[0-9]+$' -or ($Allowed -and [int]$span.Value -notin $Allowed)){throw 'Unrecognised configuration field.'}
    Set-JsonSpan $Json $span ([string]$Value)
}
function Update-SetteeResolutionFile {
    param([string]$Path,[ValidateSet('greenlight','geforcenow')][string]$Client,[int]$Height,[scriptblock]$IsRunning={ $false },[int]$Width=0)
    if($Height -lt 720 -or $Height -gt 2160){return 'skipped: resolution unsupported'}
    if($Width -eq 0){$Width=[int]($Height*16/9)}
    if($Client -eq 'greenlight' -and ($Height -notin @(720,1080,1440) -or $Width -ne [int]($Height*16/9))){return 'skipped: resolution unsupported'}
    if($Client -eq 'geforcenow' -and ("{0}x{1}" -f $Width,$Height) -notin @('1280x720','1920x1080','2560x1440','3840x2160','3840x1080','2560x1080','3440x1440','3840x1600','2560x1600','3456x2160','1680x720')){return 'skipped: resolution unsupported'}
    # The file may contain account tokens. Never log its contents, copy it outside
    # its existing directory or leave a credential-bearing backup.
    if (& $IsRunning) { return 'skipped: client already running' }
    if(-not (Test-Path -LiteralPath $Path -PathType Leaf)){return 'skipped: configuration missing'}
    $temp=$null
    try {
        $item=Get-Item -LiteralPath $Path
        if($item.Length -gt 16777216 -or ($item.Attributes -band [IO.FileAttributes]::ReparsePoint)){return 'skipped: unexpected configuration file'}
        $raw=[IO.File]::ReadAllText($Path)
        $null=ConvertFrom-Json -InputObject $raw -ErrorAction Stop
        if($Client -eq 'greenlight'){
            if($Height -gt 1440){return 'skipped: resolution unsupported'}
            $block=Get-JsonSpan $raw 'settings'
            if(-not $block -or -not (Get-JsonSpan $block.Value 'stream_resolution')){return 'skipped: Greenlight build has no persisted resolution setting'}
            $updated=Set-JsonNumber $block.Value 'stream_resolution' $Height @(0,720,1080,1440)
            $next=Set-JsonSpan $raw $block $updated
        }else{
            $block=Get-JsonSpan $raw 'appSettingsConfig'
            if(-not $block){return 'skipped: unknown GeForce NOW settings schema'}
            $mode=Get-JsonSpan $block.Value 'streamingProfiles'
            $profile=Get-JsonSpan $block.Value 'customProfile'
            if(-not $mode -or $mode.Value -cne '"custom"' -or -not $profile){return 'skipped: no active custom streaming profile'}
            $fps=Get-JsonSpan $profile.Value 'fps'
            if(-not $fps -or $fps.Value -notmatch '^(30|60|120|144|165|240|360)$'){return 'skipped: unknown frame rate'}
            if($Width -ne [int]($Height*16/9) -and [int]$fps.Value -gt 120){return 'skipped: existing frame rate exceeds verified ultrawide modes'}
            # Preserve the chosen frame rate and every other setting. Entitlement
            # and device capabilities remain enforced by the client.
            $updated=Set-JsonNumber $profile.Value 'width' $Width @()
            $updated=Set-JsonNumber $updated 'height' $Height @()
            $next=Set-JsonSpan $raw $block (Set-JsonSpan $block.Value $profile $updated)
        }
        if($raw -ceq $next){return 'already configured'}
        $null=ConvertFrom-Json -InputObject $next -ErrorAction Stop
        # Atomic replacement; compare before replacing and refuse to write while running.
        $temp=Join-Path $item.DirectoryName ('.settee-'+[guid]::NewGuid().ToString('N')+'.tmp')
        [IO.File]::WriteAllText($temp,$next,(New-Object Text.UTF8Encoding($false)))
        if((& $IsRunning) -or [IO.File]::ReadAllText($Path) -cne $raw){return 'skipped: client settings changed during preflight'}
        [IO.File]::Replace($temp,$Path,[NullString]::Value)
        if([IO.File]::ReadAllText($Path) -cne $next){return 'skipped: configuration verification failed'}
        return 'configured (stream negotiation not yet verified)'
    }catch{return 'skipped: configuration format or write not supported'}
    finally{if($temp -and (Test-Path -LiteralPath $temp)){Remove-Item -LiteralPath $temp -Force -ErrorAction SilentlyContinue}}
}
Export-ModuleMember -Function Get-SetteeStreamHeight,Update-SetteeResolutionFile
