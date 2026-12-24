param([string]$Package = (Join-Path (Split-Path -Parent $PSScriptRoot) 'build\portable'))
$ErrorActionPreference = 'Stop'
$package = (Resolve-Path -LiteralPath $Package).Path
$app = Join-Path $package 'Settee.exe'
Import-Module (Join-Path $package 'Platforms.psm1') -Force
foreach ($id in 'geforcenow-browser','xbox-cloud-browser','xbox-remote-browser') {
    $adapter = Get-SetteeBrowserPlatform $id
    if (([uri](& $adapter.ResolveLaunch)).Scheme -ne 'https' -or
        $adapter.Capabilities.BackgroundInput -ne 'unknown' -or
        $adapter.Capabilities.SameProviderConcurrency -ne 'unknown') {
        throw "Invalid preview capabilities or endpoint for $id."
    }
}

$oldData = $env:LOCALAPPDATA
$env:LOCALAPPDATA = Join-Path ([IO.Path]::GetTempPath()) ('settee-browser-' + [guid]::NewGuid().ToString('N'))
$data = Join-Path $env:LOCALAPPDATA 'Settee\BrowserStreaming\diagnostic'
$left = $null
$right = $null
function Wait-Snapshot($Profile, $Process, $Visits) {
    $path = Join-Path $data "$Profile\diagnostic.json"
    $errorPath = Join-Path $data "$Profile\error.txt"
    $until = (Get-Date).AddSeconds(20)
    do {
        if ($Process.HasExited) { throw "Browser diagnostic $Profile exited early." }
        if (Test-Path -LiteralPath $errorPath) { throw (Get-Content -LiteralPath $errorPath -Raw) }
        if (Test-Path -LiteralPath $path) {
            $snapshot = Get-Content -LiteralPath $path -Raw | ConvertFrom-Json
            if ($snapshot.page.visits -eq $Visits) { return $snapshot }
        }
        Start-Sleep -Milliseconds 100
    } until ((Get-Date) -ge $until)
    throw "Browser diagnostic $Profile did not report profile load $Visits."
}
function Close-Diagnostic($Process) {
    $Process.Refresh()
    if (-not $Process.CloseMainWindow() -or -not $Process.WaitForExit(10000)) {
        throw 'Browser diagnostic window did not close.'
    }
}
try {
    $left = Start-Process $app -ArgumentList '--browser-diagnostic','left',0,550,360 -PassThru
    $right = Start-Process $app -ArgumentList '--browser-diagnostic','right',1,550,360 -PassThru
    $a = Wait-Snapshot left $left 1
    $b = Wait-Snapshot right $right 1
    if ($a.slot -ne 0 -or $b.slot -ne 1 -or $a.activations -ne 0 -or $b.activations -ne 0 -or
        -not $a.page.gamepadBlocked -or -not $b.page.gamepadBlocked) {
        throw 'Browser diagnostics shared an assignment, activated a window, or exposed the built-in Gamepad API.'
    }
    Close-Diagnostic $left
    $left = Start-Process $app -ArgumentList '--browser-diagnostic','left',0,550,360 -PassThru
    $null = Wait-Snapshot left $left 2
    $null = Wait-Snapshot right $right 1
    Close-Diagnostic $left
    Close-Diagnostic $right
    Write-Host 'Packaged browser runtime opened two non-activating diagnostic sessions, blocked native Gamepad APIs and restored independent profile storage.'
} finally {
    foreach ($process in ($left,$right)) {
        if ($process -and -not $process.HasExited) { $process.Kill() }
    }
    $testData = $env:LOCALAPPDATA
    $env:LOCALAPPDATA = $oldData
    # Only remove the unique directory this test allocated under the OS temp directory.
    $resolved = [IO.Path]::GetFullPath($testData)
    $temp = [IO.Path]::GetTempPath().TrimEnd('\') + '\'
    if ($resolved.StartsWith($temp, [StringComparison]::OrdinalIgnoreCase) -and
        (Split-Path -Leaf $resolved) -match '^settee-browser-[a-f0-9]{32}$') {
        Remove-Item -LiteralPath $resolved -Recurse -Force -ErrorAction SilentlyContinue
    }
}
