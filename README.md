# Settee

![Settee logo](docs/icon.svg)

**One screen. Two adventures.**

Settee is a free, local-first Windows gaming launcher that lets you put independent gaming sessions side by side on the same TV or monitor. Play together from your sofa, even when a game does not offer native split-screen.

[Download Windows installer](https://github.com/mtaylor/settee/releases) · [Report a problem](https://github.com/mtaylor/settee/issues)

## What you can do

- Arrange independent gaming clients in single, side-by-side, top-and-bottom and four-pane layouts.
- Create reusable profiles and choose a default profile; configure a source once, then reuse it.
- Play an Xbox Remote Play stream alongside GeForce NOW, using separate controllers.
- Pick one of six arcade themes, with clear device names and platform logos.
- Launch or stop a session from Settee. In compatibility mode, use **Alt+Tab** to return to the control window.
- Keep settings and account credentials on your own PC; sign in directly to the original gaming apps.

## Getting started

### 1. Install

You need a Windows 10/11 x64 PC, the Microsoft Edge WebView2 Runtime (normally bundled with Windows 11), a display, and the clients you intend to use.

1. Open the [releases page](https://github.com/mtaylor/settee/releases) and download the **Settee-Setup.exe** file for the version you want (its filename includes the version). The portable ZIP is also available.
2. Run the installer and leave **Launch Settee** selected when it finishes. For the portable ZIP, extract it and open `Settee.exe`.
3. Install [Greenlight](https://github.com/unknownskl/greenlight) for Xbox Remote Play and/or [GeForce NOW](https://www.nvidia.com/geforce-now/download/) separately. Install [WebView2](https://developer.microsoft.com/microsoft-edge/webview2/) if Windows does not already have it.

The installers are currently unsigned. Check the release's SHA-256 checksums and obtain the package only from the project repository. The portable archive may need to be unblocked before extraction; changing global PowerShell execution policy is not required.

### 2. Add your gaming sources

Open **Settings → My sources → Add source**. Select a platform, choose a memorable name (for example, *Living room Xbox*) and fill in the relevant settings.

| Source | What to configure |
| --- | --- |
| Xbox Remote Play | Open Greenlight and sign in. Select your console. Optionally enter its 16-character console ID so a fresh Greenlight launch can connect automatically. Leave it blank for manual connection. |
| GeForce NOW | Sign in to the GeForce NOW client. Enable automatic game positioning (the default). Launch your chosen game in the client when prompted. |

Settee never asks for your Xbox or NVIDIA password. Account sign-in and game subscriptions are handled by the original apps.

### 3. Create a profile

Open **Profiles → New profile**. Choose a layout, assign a source to each pane, adjust the split ratio if desired, and give the setup a name. Save it. You can also set it as your default profile.

The preview uses your chosen arcade colours, with the device name centred and its platform logo at the bottom left.

### 4. Play together

Select **Play**. Settee opens each client and positions its window. On your Xbox, keep the controller paired directly to the console; the second controller belongs to the PC for GeForce NOW.

**Compatibility mode is recommended.** The clients remain independent borderless windows, avoiding cross-process embedding issues. To stop the session, press **Alt+Tab** to return to Settee, then choose **End session**. Closing Settee also requests closure of the selected clients.

For experimental embedded mode, change **Settings → Window management** and restart the session. Press **Esc** during fullscreen playback to reveal session controls. Native embedding may affect input responsiveness; switch back to compatibility if you experience lag.

## Supported platforms and limits

| Platform | Adapter | Status |
| --- | --- | --- |
| Xbox Remote Play | Greenlight | One stream, video-only recommended with controller paired to Xbox |
| GeForce NOW | Native Windows client | One session, automatic window positioning |

The four-pane layout is available, but only one instance of each currently supported adapter can be launched concurrently. Additional platforms and multi-monitor support are future work. Settee does not route local controller inputs to separate apps, modify subscriptions, bypass service rules, capture HDMI, or add multiplayer to a game.

### Compatibility reports

The project demo shows both clients side by side. The exact Windows, display, and client versions
for the demo have not been recorded here. The other rows are examples of setups to try and report.

| Windows version | Display | DPI scaling | Layout | Client versions | Result |
| --- | --- | --- | --- | --- | --- |
| Not recorded | One TV, resolution not recorded | Not recorded | Side-by-side, separate controllers | Greenlight and GeForce NOW, versions not recorded | [Project demo](#see-settee-in-action) shows both sessions running. Exact configuration is unverified. |
| Windows 10 x64 | One 1080p display | 100% | Side-by-side, equal panes, Fit | Record both versions when testing | No compatibility report yet. |
| Windows 11 x64 | One 4K display | 200% | Side-by-side, unequal panes, Fit | Record both versions when testing | No compatibility report yet. |

To share a result, [open an issue](https://github.com/mtaylor/settee/issues/new) with your Settee
version, the table details, your GPU, and reproducible steps. Say whether automatic placement
worked and whether Ctrl+Alt+F10 helped. Include only relevant log excerpts after removing console
IDs, credentials, account identifiers, and personal paths. Crop or redact screenshots to remove
personal information.

## Troubleshooting

| Problem | Try this |
| --- | --- |
| Input is slow | Use compatibility mode and restart the profile. |
| Xbox won't connect | Open Greenlight from source settings and confirm the console is online and signed in. |
| GeForce NOW isn't positioned | Make sure automatic positioning is enabled; start a game rather than staying in the client home screen. If automatic detection is disabled, use Ctrl+Alt+F10 on the focused game window. |
| Controller buttons aren't working in Xbox stream | Pair the Xbox controller directly to the console; disable Greenlight keyboard-to-gamepad emulation if needed. |
| Need to stop playing | Alt+Tab back to Settee, select End session. |

Settings live at `%LOCALAPPDATA%\Settee\workspace.json`; diagnostic logs are in `%LOCALAPPDATA%\Settee\launcher.log` and `configurator.log`. Do not share your console ID or credentials. Older profile data is preserved during migration.

## Contribute

Settee uses a lightweight Windows desktop shell, WebView2, PowerShell and native Win32 helpers. Its reviewed plugin architecture supports platform-specific launch and settings logic, including logos and source metadata. New platform support and compatibility testing are welcome.

[Plugin contract](PLUGINS.md) · [Contribution guide](CONTRIBUTING.md)

## Development

- `src/platforms/`: reviewed adapter modules and source-field manifests.
- `src/Workspace.psm1`: validation, migration, launch capability checks, geometry and persistence.
- `src/Start-Settee.ps1`: DPI-aware launcher and video placement.
- `native/NativeDock.cs`: independent cross-process window embedding and positioning.
- `src/Configure-Settee.ps1`: temporary local configuration bridge.
- `docs/`: public landing page and bundled local configurator.
- [Plugin contract](PLUGINS.md) · [Contributing](CONTRIBUTING.md)

On Windows:

```powershell
powershell -NoProfile -File .\tests\Profile.Tests.ps1
powershell -NoProfile -File .\tests\Workspace.Tests.ps1
powershell -NoProfile -File .\tests\NativeMover.Tests.ps1
node --test tests/config.test.js tests/workspace.test.js
powershell -NoProfile -File .\scripts\Build.ps1 -Version 0.3.7
```

GitHub Actions compiles and tests PowerShell, runs JS tests and builds an Inno Setup installer, portable ZIP and SHA-256 checksums. Version tags publish preview releases automatically. An explicit `Release vX.Y.Z` commit on main also creates its tag and preview release only after the Windows build and tests pass. GitHub Pages is prepared but disabled until the repository is made public. No third-party binaries are redistributed.

MIT licensed, independent of Microsoft, Xbox, NVIDIA and Greenlight.

Platform marks identify compatible third-party services only, not endorsement. See [logo sources](docs/platform-logos/ATTRIBUTION.md).

### Experimental Fill quality and FOV (development)

For Fill, the desktop launcher attempts to set a suitable 16:9 stream
resolution before launching a closed client. On a 4K stacked profile this
targets 2560x1440 for a compatible Greenlight build and 3840x2160 for an
existing GeForce NOW custom profile. The client may reject a mode because of
membership, hardware or network limits. The launch log distinguishes a
configuration write from an unavailable setting; it does not claim the actual
decoded resolution. Existing running clients and unrecognised configurations
are left untouched. Stock Greenlight can negotiate with the console but does
not expose an explicit resolution setting yet; see
[upstream PR #1752](https://github.com/unknownskl/greenlight/pull/1752).
The GeForce NOW integration uses the locally persisted custom profile schema
documented by [gfnlauncher](https://github.com/robertotucci/gfnlauncher/blob/main/docs/gfn-api.md).
The optional FOV calculator in the profile editor estimates how much to
increase an existing game FOV to compensate for central cropping. It does not
alter game settings. Actual FOV limits and conventions vary by game.

The shared zoom slider applies one crop amount to all non-native panes (0%
Fit, 100% Fill), with black bars in partially filled panes. Native resolution
is optional per source: GeForce NOW can request exact listed modes, e.g.
3840x1080 for a 4K stacked pane. Unsupported sizes or unavailable client
settings leave the client uncropped. No controller interception or new input
hooks are used. Existing Fit/Fill profiles keep their individual modes.
