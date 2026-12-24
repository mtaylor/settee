# Platform adapters (v2)

Settee separates **plugins**, **sources** (instances with settings) and **profiles** (layouts referencing sources). The reviewed registry in `src/Platforms.psm1` loads only bundled code. Arbitrary downloaded scripts and manifest paths are never loaded from profiles.

## Source manifest

Each plugin owns a JSON manifest beside its PowerShell module in `src/platforms/`. It declares `id`, `name`, `client`, `role` (video/game), `maxInstances`, optional `setup` text, optional `logo` filename and `fields`. The configurator renders the source form generically from these fields and the Windows validator applies their constraints. Supported field types: text (maxLength and optional pattern), boolean, and integer (min/max). Each field has a key, label, default, optional help and advanced flag. The common `executablePath` field is optional to users; the launcher resolves and validates the named client executable.

The optional logo is a lowercase PNG filename (letters, numbers and hyphens only) bundled in `docs/platform-logos/`. Use a transparent monochrome white mark for contrast on arcade colours. The local server serves only logos declared by reviewed plugin manifests. The UI falls back to the platform name when a logo is absent. The type picker is generated from registered plugins; do not add fake unsupported types.

Example: Greenlight's manifest declares its console ID and borderless toggle. GeForce NOW declares auto-detection and timeout. No Xbox-specific form exists in the generic configurator. No passwords or tokens are accepted. Setup delegates sign-in to the installed client.

## Module contract

Export `Get-PlatformAdapter`, returning a hashtable:

- Id, DisplayName, Role, ProcessName, ExecutableName.
- CandidatePaths(root): installed executable candidates.
- LaunchArguments(settings): validated individual arguments, not a shell command.
- MatchesProcess(name): own process only.
- WindowPolicy(settings): video policy (Borderless) or game policy (AutoDetect, TimeoutMinutes).
- StripNativeBorder: client capability.
- IsHomeWindow(window), TestGameWindow(window,full,zoomed,seenWindowedHome): required for game adapters.

Window records contain Handle, Title, Rect and Name. The core controls physical pixel geometry and native placement. Plugins must not install software, move unrelated windows, elevate privileges or collect credentials. `maxInstances` must reflect verified simultaneous use — current adapters are limited to one instance each. Multiple game adapters requiring focus will need further orchestration testing.

## Contribute

Add the reviewed manifest and module, register the adapter, validate fields and test the actual client at 100% and 200% Windows scaling. Add tests for launch args, process matching and capability constraints. Do not claim unsupported multi-instance or account functionality. See [CONTRIBUTING.md](CONTRIBUTING.md).

## Experimental Fill resolution preflight

A plugin may expose `StreamModes` (supported 16:9 heights) and
`ConfigureResolution(height)` (a bounded, pre-launch operation). The desktop
host supplies physical pane dimensions. Fill chooses the smallest mode covering
the full pre-crop frame, or the highest known mode if no mode covers it. Fit
and sign-in launches retain existing settings. Preflight failures must not stop
play. Only edit an existing, recognised client configuration while its client
is closed; do not log account data. A saved setting is not proof of a negotiated
stream. Current Greenlight support requires a build exposing the existing
`settings.stream_resolution` property (upstream PR #1752); GeForce NOW support
requires an existing active custom profile with numeric width/height/fps.
These are experimental client-specific integrations, not supported public APIs.
No client is installed, replaced, or terminated to configure resolution.

Plugins that expose exact native streaming modes declare `nativeResolutions`
in their manifest (strings such as `3840x1080`) and matching
`NativeResolutions` and `ConfigureNativeResolution(width,height)` in their
adapter. The desktop requests an exact listed physical pane size, never a
made-up custom mode, and uses uncropped placement if unavailable. Native panes
are excluded from the shared zoom slider.
