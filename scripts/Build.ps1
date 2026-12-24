param(
    [ValidatePattern('^\d+\.\d+\.\d+(-[A-Za-z0-9.-]+)?$')][string]$Version = '0.3.8',
    [switch]$PortableOnly
)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$dist = Join-Path $root 'dist'
$stage = Join-Path $root 'build\portable'
New-Item -ItemType Directory -Force -Path $dist,$stage | Out-Null
Copy-Item -Path (Join-Path $root 'src\*') -Destination $stage -Recurse -Force
& (Join-Path $PSScriptRoot 'Build-Native.ps1')
Copy-Item -LiteralPath (Join-Path $root 'build\native\Settee.WindowMover.exe'),(Join-Path $root 'build\native\Settee.WorkspaceHost.exe') -Destination $stage -Force
Copy-Item -Path (Join-Path $root 'build\native\desktop\*') -Destination $stage -Recurse -Force
$web = Join-Path $stage 'web'
New-Item -ItemType Directory -Force -Path $web | Out-Null
Copy-Item -Path (Join-Path $root 'docs\*') -Destination $web -Recurse -Force
Copy-Item -Path (Join-Path $root 'LICENSE'),(Join-Path $root 'README.md') -Destination $stage -Force
$archive = Join-Path $dist "Settee-$Version-Portable.zip"
Compress-Archive -Path (Join-Path $stage '*') -DestinationPath $archive -Force
$packages = @($archive)
if (-not $PortableOnly) {
    $compiler = Join-Path ${env:ProgramFiles(x86)} 'Inno Setup 6\ISCC.exe'
    if (-not (Test-Path -LiteralPath $compiler)) {
        $cmd = Get-Command ISCC.exe -ErrorAction SilentlyContinue
        if (-not $cmd) { throw 'Install Inno Setup 6 from https://jrsoftware.org/isinfo.php first.' }
        $compiler = $cmd.Source
    }
    & $compiler "/DAppVersion=$Version" (Join-Path $root 'installer\Settee.iss')
    if ($LASTEXITCODE -ne 0) { throw "Inno Setup failed ($LASTEXITCODE)." }
    $setup = Join-Path $dist "Settee-$Version-Setup.exe"
    if (-not (Test-Path -LiteralPath $setup)) { throw 'Installer output missing.' }
    $packages += $setup
}
$packages | ForEach-Object {
    $hash = Get-FileHash -Algorithm SHA256 -LiteralPath $_
    "$($hash.Hash.ToLowerInvariant())  $(Split-Path -Leaf $_)"
} | Set-Content -LiteralPath (Join-Path $dist 'SHA256SUMS.txt') -Encoding ascii
