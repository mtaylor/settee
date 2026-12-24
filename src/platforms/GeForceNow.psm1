# Interactive cloud gaming platform adapter. GeForce NOW is separately installed.
Import-Module (Join-Path (Split-Path -Parent $PSScriptRoot) 'Resolution.psm1')
function Get-PlatformAdapter {
    @{
        Id = 'geforcenow'
        DisplayName = 'GeForce NOW'
        Role = 'game'
        ProcessName = 'GeForceNOW'
        ExecutableName = 'GeForceNOW'
        CandidatePaths = {
            param($launcherRoot)
            @(
                (Join-Path $env:LOCALAPPDATA 'NVIDIA Corporation\GeForceNOW\CEF\GeForceNOW.exe'),
                (Join-Path $env:LOCALAPPDATA 'NVIDIA Corporation\GeForceNOW\GeForceNOW.exe'),
                (Join-Path $env:ProgramFiles 'NVIDIA Corporation\GeForceNOW\CEF\GeForceNOW.exe')
            )
        }
        LaunchArguments = { param($Profile) }
        MatchesProcess = { param($Name) $Name -match '^GeForceNOW' }
        IsHomeWindow = {
            param($Window)
            [string]::IsNullOrWhiteSpace($Window.Title) -or $Window.Title -match '^(NVIDIA\s+)?GeForce\s*NOW\s*$'
        }
        TestGameWindow = {
            param($Window,$Full,$Zoomed,$SeenWindowedHome)
            $generic = [string]::IsNullOrWhiteSpace($Window.Title) -or $Window.Title -match '^(NVIDIA\s+)?GeForce\s*NOW\s*$'
            $Full -and (-not $Zoomed) -and ((-not $generic) -or $SeenWindowedHome -or ($Window.Name -match 'Streamer'))
        }
        WindowPolicy = { param($Settings) @{AutoDetect=$Settings.autoDetect;TimeoutMinutes=$Settings.timeoutMinutes} }
        StreamModes = @(720,1080,1440,2160)
        ConfigureResolution = {
            param([int]$Height)
            Update-SetteeResolutionFile -Path (Join-Path $env:LOCALAPPDATA 'NVIDIA Corporation\GeForceNOW\sharedstorage.json') -Client 'geforcenow' -Height $Height -IsRunning { [bool](Get-Process -Name 'GeForceNOW' -ErrorAction SilentlyContinue) }
        }
        NativeResolutions = @('1280x720','1920x1080','2560x1440','3840x2160','3840x1080','2560x1080','3440x1440','3840x1600','2560x1600','3456x2160','1680x720')
        ConfigureNativeResolution = {
            param([int]$Width,[int]$Height)
            Update-SetteeResolutionFile -Path (Join-Path $env:LOCALAPPDATA 'NVIDIA Corporation\GeForceNOW\sharedstorage.json') -Client 'geforcenow' -Height $Height -Width $Width -IsRunning { [bool](Get-Process -Name 'GeForceNOW' -ErrorAction SilentlyContinue) }
        }
        StripNativeBorder = $false
    }
}
Export-ModuleMember -Function Get-PlatformAdapter
