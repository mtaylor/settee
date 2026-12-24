function Get-BrowserPlatformAdapter {
    @{
        Id = 'geforcenow-browser'
        Name = 'GeForce NOW'
        Setup = 'Sign in to NVIDIA, then select a game and complete any store sign-in.'
        ResolveLaunch = { 'https://play.geforcenow.com/' }
        Capabilities = @{ BackgroundInput = 'unknown'; SameProviderConcurrency = 'unknown' }
    }
}
