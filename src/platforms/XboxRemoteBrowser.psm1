function Get-BrowserPlatformAdapter {
    @{
        Id = 'xbox-remote-browser'
        Name = 'Xbox Remote Play'
        Setup = 'Enable remote features on your Xbox, then sign in and choose your console.'
        ResolveLaunch = { 'https://www.xbox.com/remoteplay' }
        Capabilities = @{ BackgroundInput = 'unknown'; SameProviderConcurrency = 'unknown' }
    }
}
