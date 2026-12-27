# Video-display platform adapter. Greenlight remains independently installed.
Import-Module (Join-Path (Split-Path -Parent $PSScriptRoot) 'Resolution.psm1')
function Get-PlatformAdapter {
    @{
        Id = 'greenlight'
        DisplayName = 'Greenlight'
        Role = 'video'
        ProcessName = 'Greenlight'
        ExecutableName = 'Greenlight'
        CandidatePaths = {
            param($launcherRoot)
            @(
                (Join-Path $env:LOCALAPPDATA 'Programs\Greenlight\Greenlight.exe'),
                (Join-Path $env:ProgramFiles 'Greenlight\Greenlight.exe'),
                (Join-Path $launcherRoot 'Greenlight.exe')
            )
        }
        LaunchArguments = {
            param($Settings)
            if ($Settings.consoleId) { "--connect=$($Settings.consoleId)" }
        }
        MatchesProcess = { param($Name) $Name -ieq 'Greenlight' }
        WindowPolicy = { param($Settings) @{Borderless=$Settings.borderless} }
        StreamModes = @(720,1080,1440)
        ConfigureResolution = {
            param([int]$Height)
            Update-SetteeResolutionFile -Path (Join-Path $env:APPDATA 'Greenlight\config.json') -Client 'greenlight' -Height $Height -IsRunning { [bool](Get-Process -Name 'Greenlight' -ErrorAction SilentlyContinue) }
        }
        StripNativeBorder = $true
    }
}
Export-ModuleMember -Function Get-PlatformAdapter
