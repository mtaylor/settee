# Settee

![Settee logo](docs/icon.svg)

**One screen. Two adventures.**

Settee is a free, open-source, local-first Windows gaming launcher that lets you put independent gaming sessions side by side on the same TV or monitor. Play together from your sofa, even when a game does not offer native split-screen.

[Website](https://mtaylor.github.io/settee/) · [Download for Windows](https://github.com/mtaylor/settee/releases/latest) · [Report a problem](https://github.com/mtaylor/settee/issues) · [Contribute](CONTRIBUTING.md)

Licensed under [MIT](LICENSE). Everyone is welcome to use, fork and contribute to Settee.

## See Settee in action

[![Actual Dune: Awakening gameplay: Xbox Remote Play and GeForce NOW side by side](docs/media/demo.gif?v=2)](https://mtaylor.github.io/settee/#demo)

Two independent sessions, each with its own controller, on one TV. The introductory labels fade away to show the actual borderless gameplay layout. [Watch the full-quality video](https://mtaylor.github.io/settee/media/demo.mp4?v=2).

## What you can do

- Arrange independent gaming clients in single, side-by-side, top-and-bottom and four-pane layouts.
- Create reusable profiles and choose a default profile; configure a source once, then reuse it.
- Play an Xbox Remote Play stream alongside GeForce NOW, using separate controllers.
- Pick one of six arcade themes, with clear device names and platform logos.
- Launch or stop a session from Settee. In compatibility mode, use **Alt+Tab** to return to the control window.
- Keep settings and account credentials on your own PC; sign in directly to the original gaming apps.

## Settee vs Nucleus Co-op

[**Nucleus Co-op**](https://www.splitscreen.me/) is a great open-source tool for adding local split-screen to supported PC games. Settee takes a complementary approach: it arranges independent gaming sessions from different sources rather than launching multiple copies of a PC game.

| | Settee | Nucleus Co-op |
| --- | --- | --- |
| Primary use | Combine independent gaming sessions on one display | Local split-screen for supported PC games |
| Where games run | Xbox console via Greenlight, or in the cloud via GeForce NOW | Multiple local game instances on one Windows PC |
| Setup | Reusable platform sources and profiles | Game-specific handlers |
| Input | Console-paired controller plus PC controller in the tested setup | Per-instance input handling for supported games |
| Best for | Playing on a console and PC/cloud session together | Playing supported PC games together on one PC |

Both are free and open source. Choose Nucleus Co-op if your game has a suitable handler and you want local instances on one PC. Choose Settee if you already have separate gaming sessions and want to share the same TV or monitor. Each session still needs any required account, subscription or game access. Settee does not currently provide general-purpose controller isolation.

Learn more about Nucleus Co-op at its [official website](https://nucleus-coop.github.io/) and [FAQ](https://www.splitscreen.me/docs/faq/).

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

Each pane also has a **display mode**: **Fit** leaves the client's normal sizing behaviour unchanged; **Fill (experimental)** uses a centered 16:9 window and clips it to the pane. Fill preserves proportions but can crop the game HUD and client menus. It does not change the game's render resolution. Use Fit if a client resists resizing or clipping. Fill requires the native desktop app; the legacy browser launcher supports Fit only.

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

Settee is now a public, community-driven project. You don't need to be a developer to help.

- **Test and report bugs:** try Settee with your Windows version, GPU, controllers and display setup. [Open an issue](https://github.com/mtaylor/settee/issues/new) with reproducible steps; remove personal details and credentials from logs.
- **Suggest improvements:** share ideas for easier setup, layouts, accessibility, input handling and gaming clients in [GitHub Issues](https://github.com/mtaylor/settee/issues).
- **Build an adapter:** help bring more remote-play, cloud-gaming and local gaming clients to Settee using the [plugin contract](PLUGINS.md).
- **Contribute code or documentation:** [fork the repository](https://github.com/mtaylor/settee/fork), make a focused change, run the relevant tests and open a pull request.

Start with the [contribution guide](CONTRIBUTING.md), browse [good first issues](https://github.com/mtaylor/settee/labels/good%20first%20issue) or [help wanted](https://github.com/mtaylor/settee/labels/help%20wanted), and see the [public roadmap](ROADMAP.md). New platform support should be tested on Windows before being advertised as supported.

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
powershell -NoProfile -File .\scripts\Build.ps1 -Version 0.3.8
```

GitHub Actions compiles and tests PowerShell, runs JS tests and builds an Inno Setup installer, portable ZIP and SHA-256 checksums. Version tags publish preview releases automatically. An explicit `Release vX.Y.Z` commit on main also creates its tag and preview release only after the Windows build and tests pass. The public project website is hosted on [GitHub Pages](https://mtaylor.github.io/settee/) from the `docs/` directory. No third-party binaries are redistributed.

[MIT licensed](LICENSE), independent of Microsoft, Xbox, NVIDIA and Greenlight.

Platform marks identify compatible third-party services only, not endorsement. See [logo sources](docs/platform-logos/ATTRIBUTION.md).
