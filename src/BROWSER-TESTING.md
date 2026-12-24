# Browser Streaming Runtime preview

Extract the portable ZIP into its own folder. From PowerShell in that folder, launch one provider preview.

```powershell
.\Start-BrowserStreaming.ps1 -Provider geforcenow-browser -Profile personal
```

Use `xbox-cloud-browser` for Xbox Cloud Gaming or `xbox-remote-browser` for Xbox Remote Play. Sign in inside the session. Reuse the profile name to reuse its browser storage. Close the preview before testing another provider. The preview uses WebView2's controller and decoder paths. Service acceptance of WebView2, sign-in, stream playback, background input, and provider concurrency are unverified. The status bar shows the decoder name when WebView2 reports one and resolution, estimated FPS and frame drops when it can read playback metrics from the page. Verify GPU video-decode activity separately.

## Test two sessions with a foreground game

1. Connect the native game's controller and two XInput controllers for streaming. Windows assigns XInput slots 0 through 3. Confirm each slot by moving one controller and observing the assigned pane.
2. Start two diagnostic sessions with distinct profile names and controller slots.

   ```powershell
   .\Start-BrowserStreaming.ps1 -Diagnostic -Profile left -ControllerSlot 0 -Width 720 -Height 480
   .\Start-BrowserStreaming.ps1 -Diagnostic -Profile right -ControllerSlot 1 -Width 720 -Height 480
   ```

3. Start a local game in windowed or borderless mode, arrange the browser windows so both are visible, and leave the game in the foreground. Check that each controller moves only its assigned destination. Confirm that both browser animation counters update and that browser activations remain zero. Repeat with one pane covered or minimized and record frame and input behavior separately.
4. If you use stock HidHide, manually allowlist the extracted `Settee.exe` that reads the diagnostic controllers. Cloak only the streaming devices and verify the native game's controller still works. Confirm isolation by trying each streaming pad in the game. XInput devices can require hiding both the HID and XUSB nodes. A Raw Input game can still receive cloaked controller input. Restore the previous HidHide settings when finished. [HidHide setup](https://docs.nefarius.at/projects/HidHide/Simple-Setup-Guide/) · [XInput and backup instructions](https://docs.nefarius.at/projects/HidHide/CLI-Usage/) · [Raw Input limitation](https://docs.nefarius.at/projects/HidHide/FAQ/)
5. Disconnect a streaming pad and check that its pane clears input. Reopen the diagnostic session after confirming the new slot assignment. XInput slots can change after hot-plug, so this preview treats slots as test assignments.

The diagnostic page blocks the browser's built-in Gamepad API and receives its assigned XInput state through a local-only bridge. That verifies the diagnostic route. Provider pages still use WebView2's own input path, so the launcher permits one foreground provider preview at a time and keeps provider mode exclusive of diagnostics. Production coexistence requires an input backend that can enforce per-session controller exposure for provider pages.

Browser profiles and diagnostic snapshots are stored under `%LOCALAPPDATA%\Settee\BrowserStreaming`. Each diagnostic profile's `diagnostic.json` records page focus and visibility, animation FPS, controller updates, viewport, and foreground transitions. Use distinct profile names to test isolation. Close and reopen one profile and check that its load count increases independently.
