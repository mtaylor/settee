function Get-BrowserPlatformAdapter {
    @{
        Id = 'xbox-cloud-browser'
        Name = 'Xbox Cloud Gaming'
        Setup = 'Sign in to Xbox and choose a cloud-playable game available to your account.'
        ResolveLaunch = { 'https://www.xbox.com/play' }
        Capabilities = @{ BackgroundInput = 'unknown'; SameProviderConcurrency = 'unknown' }
    }
}
