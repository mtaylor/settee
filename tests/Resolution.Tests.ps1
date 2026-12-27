$ErrorActionPreference='Stop'
Import-Module (Join-Path (Split-Path -Parent $PSScriptRoot) 'src\Resolution.psm1') -Force
function Assert($condition,$message){if(-not $condition){throw $message}}
Assert ((Get-SetteeStreamHeight 3840 1080 @(720,1080,1440)) -eq 1440) 'Xbox ceiling failed.'
Assert ((Get-SetteeStreamHeight 3840 1080 @(720,1080,1440,2160)) -eq 2160) 'GFN Fill target failed.'
Assert ((Get-SetteeStreamHeight 1920 1080 @(720,1080,1440,2160)) -eq 1080) 'Native-size target failed.'
$temp=Join-Path ([IO.Path]::GetTempPath()) ('settee-resolution-'+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory $temp | Out-Null
try{
 $path=Join-Path $temp 'config.json'
 $raw='{"auth":{"token":"synthetic\\test}"},"settings":{"stream_resolution":0,"other":1}}'
 [IO.File]::WriteAllText($path,$raw)
 Assert ((Update-SetteeResolutionFile $path greenlight 1440) -like 'configured*') 'Greenlight change failed.'
 Assert ([IO.File]::ReadAllText($path) -ceq $raw.Replace('"stream_resolution":0','"stream_resolution":1440')) 'Greenlight modified other values.'
 $raw='{"auth":{"secret":"fake"},"appSettingsConfig":{"streamingProfiles":"custom","customProfile":{"width":1920,"height":1080,"fps":60,"vSync":1,"networkInfo":{"width":42}}},"other":{"width":99}}'
 [IO.File]::WriteAllText($path,$raw)
 Assert ((Update-SetteeResolutionFile $path geforcenow 2160) -like 'configured*') 'GFN change failed.'
 $expected=$raw.Replace('"width":1920,"height":1080','"width":3840,"height":2160')
 Assert ([IO.File]::ReadAllText($path) -ceq $expected) 'GFN modified other values.'
 Assert ((Update-SetteeResolutionFile $path geforcenow 1440 -IsRunning {$true}) -like 'skipped*') 'Running client not protected.'
 Assert ([IO.File]::ReadAllText($path) -ceq $expected) 'Running client was modified.'
 Assert ((Update-SetteeResolutionFile $path geforcenow 1080 -Width 3840) -like 'configured*') '32:9 native request failed.'
 Assert ([IO.File]::ReadAllText($path) -ceq $expected.Replace('"width":3840,"height":2160','"width":3840,"height":1080')) 'Native resolution modified unrelated settings.'
 Assert ((Update-SetteeResolutionFile $path geforcenow 1080 -Width 3000) -like 'skipped*') 'Unlisted native resolution accepted.'
 [IO.File]::WriteAllText($path,'{"settings":{"other":1}}')
 Assert ((Update-SetteeResolutionFile $path greenlight 1440) -like 'skipped*') 'Unknown Greenlight build not protected.'
 Assert ([IO.File]::ReadAllText($path) -ceq '{"settings":{"other":1}}') 'Unknown config modified.'
 Assert (@(Get-ChildItem -LiteralPath $temp -Force).Count -eq 1) 'Temporary configuration left behind.'
}finally{Remove-Item -LiteralPath $temp -Recurse -Force}
Write-Host 'Resolution planning and guarded configuration edits passed.'
