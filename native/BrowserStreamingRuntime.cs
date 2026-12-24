using System;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Web.Script.Serialization;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using Timer = System.Windows.Forms.Timer;

internal sealed class BrowserStreamingRuntime : Form
{
    const string DiagnosticUrl = "https://settee-diagnostic.invalid/";
    readonly WebView2 browser = new WebView2 { Dock = DockStyle.Fill };
    readonly Label status = new Label { Dock = DockStyle.Bottom, Height = 38, Padding = new Padding(6) };
    readonly Timer inputTimer = new Timer { Interval = 16 };
    readonly string dataFolder;
    readonly Uri startUrl;
    readonly int slot;
    readonly bool diagnostic;
    bool pageReady, hadController, disconnected;
    string focusMode = "pending";
    string decoder = "unreported";
    string videoStats = "Stream metrics unavailable";
    string title;
    VideoSample previousVideo;
    int navigationGeneration;
    bool sampling;
    long? lastPacket;
    IntPtr priorForeground;
    int foregroundTransitions, activations;
    readonly JavaScriptSerializer json = new JavaScriptSerializer();

    internal static bool IsLaunch(string[] args)
    {
        return args.Length > 0 && (args[0] == "--browser-runtime" || args[0] == "--browser-diagnostic");
    }

    internal static void Run(string[] args)
    {
        try
        {
            bool probe = args[0] == "--browser-diagnostic";
            if (args.Length != (probe ? 5 : 7)) throw new ArgumentException("Use Start-BrowserStreaming.ps1 to launch a session.");
            string source = probe ? "diagnostic" : Key(args[1]);
            string profile = Key(args[probe ? 1 : 2]);
            int slot = probe ? Number(args[2], -1, 3) : -1;
            int width = Number(args[probe ? 3 : 5], 320, 7680);
            int height = Number(args[probe ? 4 : 6], 240, 4320);
            Uri url = new Uri(probe ? DiagnosticUrl : args[4], UriKind.Absolute);
            if (url.Scheme != Uri.UriSchemeHttps || url.UserInfo.Length != 0) throw new ArgumentException("The browser launch URL must use HTTPS.");
            string localData = Environment.GetEnvironmentVariable("LOCALAPPDATA") ??
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string root = Path.Combine(localData, "Settee", "BrowserStreaming");
            Directory.CreateDirectory(root);
            using (AcquireMode(root, probe))
            using (Acquire("profile-" + source + "." + profile, "This browser profile is already running."))
            using (slot < 0 ? null : Acquire("xinput-" + slot, "This XInput slot is already assigned."))
            using (var session = new BrowserStreamingRuntime(
                Path.Combine(root, source, profile), url, probe, slot,
                (probe ? "Browser diagnostic" : args[3]) + " - " + profile, new Size(width, height)))
            {
                Application.Run(session);
            }
        }
        catch (Exception error)
        {
            Environment.ExitCode = 1;
            MessageBox.Show(error.Message, "Settee Browser Streaming", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    static string Key(string value)
    {
        if (!Regex.IsMatch(value, @"\A[a-z0-9][a-z0-9_-]{0,47}\z", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant) ||
            Regex.IsMatch(value, @"\A(con|prn|aux|nul|com[0-9]|lpt[0-9])\z", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
            throw new ArgumentException("Invalid browser profile or source ID.");
        return value.ToLowerInvariant();
    }

    static int Number(string value, int min, int max)
    {
        int number;
        if (!int.TryParse(value, out number) || number < min || number > max) throw new ArgumentException("Invalid browser launch option.");
        return number;
    }

    static FileStream AcquireMode(string root, bool probe)
    {
        string path = Path.Combine(root, "launch.lock");
        try
        {
            using (var gate = new Mutex(false, @"Local\Settee.BrowserStreaming.launch-file"))
            {
                try { gate.WaitOne(); }
                catch (AbandonedMutexException) { }
                try
                {
                    if (!File.Exists(path))
                        using (File.Open(path, FileMode.OpenOrCreate, FileAccess.Write, FileShare.ReadWrite)) { }
                }
                finally { gate.ReleaseMutex(); }
            }
            return probe
                ? File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read)
                : File.Open(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        }
        catch (IOException error)
        {
            throw new InvalidOperationException("Provider testing requires an exclusive browser run. Close the current provider session or diagnostic windows first.", error);
        }
    }

    static Mutex Acquire(string key, string message)
    {
        bool created;
        var lease = new Mutex(true, @"Local\Settee.BrowserStreaming." + key, out created);
        if (created) return lease;
        lease.Dispose();
        throw new InvalidOperationException(message);
    }

    BrowserStreamingRuntime(string dataFolder, Uri startUrl, bool diagnostic, int slot, string title, Size viewport)
    {
        this.dataFolder = dataFolder;
        this.startUrl = startUrl;
        this.diagnostic = diagnostic;
        this.slot = slot;
        Text = this.title = title;
        AutoScaleMode = AutoScaleMode.Dpi;
        StartPosition = FormStartPosition.Manual;
        var screen = Screen.PrimaryScreen.WorkingArea;
        Location = new Point(screen.Left + (slot == 1 ? screen.Width / 2 : 0), screen.Top);
        ClientSize = viewport + new Size(0, status.Height);
        Controls.Add(browser);
        Controls.Add(status);
        status.Text = "Starting WebView2...";
        priorForeground = NativeDock.GetForegroundWindow();
        browser.Resize += delegate { if (pageReady && !diagnostic) ShowProviderStatus(); };
        if (diagnostic) inputTimer.Tick += delegate { UpdateDiagnostic(); };
        else
        {
            inputTimer.Interval = 1000;
            inputTimer.Tick += async delegate { await SampleVideo(); };
        }
        Shown += async delegate { await Initialize(); };
    }

    protected override bool ShowWithoutActivation { get { return diagnostic; } }

    protected override CreateParams CreateParams
    {
        get
        {
            var parameters = base.CreateParams;
            if (diagnostic) parameters.ExStyle |= 0x08000000; // WS_EX_NOACTIVATE
            return parameters;
        }
    }

    protected override void WndProc(ref Message message)
    {
        if (diagnostic && message.Msg == 0x21) // WM_MOUSEACTIVATE
        {
            message.Result = new IntPtr(3); // MA_NOACTIVATE
            return;
        }
        if (diagnostic && message.Msg == 0x6 && (message.WParam.ToInt64() & 0xffff) != 0) activations++;
        base.WndProc(ref message);
    }

    async Task Initialize()
    {
        try
        {
            var environment = await CoreWebView2Environment.CreateAsync(null, Path.Combine(dataFolder, "webview"));
            if (IsDisposed || Disposing) return;
            await browser.EnsureCoreWebView2Async(environment);
            if (IsDisposed || Disposing) return;
            var core = browser.CoreWebView2;
            core.Settings.AreHostObjectsAllowed = false;
            core.Settings.IsWebMessageEnabled = diagnostic;
            core.Settings.AreDefaultScriptDialogsEnabled = false;
            core.NavigationStarting += delegate(object sender, CoreWebView2NavigationStartingEventArgs e)
            {
                Uri target;
                e.Cancel = !Uri.TryCreate(e.Uri, UriKind.Absolute, out target) || target.Scheme != Uri.UriSchemeHttps ||
                    target.UserInfo.Length != 0 || (diagnostic && target.AbsoluteUri != DiagnosticUrl);
                if (!e.Cancel)
                {
                    pageReady = false;
                    navigationGeneration++;
                    decoder = "unreported";
                    previousVideo = null;
                    videoStats = "Stream metrics unavailable";
                }
            };
            core.NewWindowRequested += async delegate(object sender, CoreWebView2NewWindowRequestedEventArgs e)
            {
                e.Handled = true;
                if (!diagnostic && e.IsUserInitiated && IsPopupUrl(e.Uri)) await OpenPopup(environment, e);
            };
            core.ProcessFailed += delegate
            {
                pageReady = false;
                inputTimer.Stop();
                status.Text = "Browser process failed. Close and reopen this session to recover its profile.";
            };
            core.NavigationCompleted += delegate(object sender, CoreWebView2NavigationCompletedEventArgs e)
            {
                pageReady = e.IsSuccess && (!diagnostic || core.Source == DiagnosticUrl);
                lastPacket = null;
                if (!e.IsSuccess) SetError("Navigation failed: " + e.WebErrorStatus);
                else if (!diagnostic) ShowProviderStatus();
            };
            core.SourceChanged += delegate
            {
                Uri destination;
                if (!diagnostic && Uri.TryCreate(core.Source, UriKind.Absolute, out destination))
                    Text = title + " | " + destination.IdnHost;
            };
            if (diagnostic)
            {
                byte[] document = File.ReadAllBytes(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "browser", "diagnostic.html"));
                core.AddWebResourceRequestedFilter(DiagnosticUrl, CoreWebView2WebResourceContext.Document);
                core.WebResourceRequested += delegate(object sender, CoreWebView2WebResourceRequestedEventArgs e)
                {
                    e.Response = environment.CreateWebResourceResponse(new MemoryStream(document, false), 200, "OK",
                        "Content-Type: text/html; charset=utf-8\r\n" +
                        "Permissions-Policy: gamepad=(), hid=(), usb=(), serial=()\r\n" +
                        "Content-Security-Policy: default-src 'none'; script-src 'unsafe-inline'; style-src 'unsafe-inline'");
                };
                core.WebMessageReceived += SaveDiagnosticSnapshot;
                try
                {
                    await core.CallDevToolsProtocolMethodAsync("Emulation.setFocusEmulationEnabled", "{\"enabled\":true}");
                    focusMode = "enabled";
                }
                catch (COMException) { focusMode = "unavailable"; }
                catch (ArgumentException) { focusMode = "unavailable"; }
                if (IsDisposed || Disposing) return;
            }
            else
            {
                // The browser controls GPU selection and fallback. CDP reports decoder names when available.
                core.GetDevToolsProtocolEventReceiver("Media.playerPropertiesChanged").DevToolsProtocolEventReceived += OnMediaProperties;
                try { await core.CallDevToolsProtocolMethodAsync("Media.enable", "{}"); }
                catch (COMException) { }
                catch (ArgumentException) { }
                if (IsDisposed || Disposing) return;
            }
            inputTimer.Start();
            core.Navigate(startUrl.AbsoluteUri);
        }
        catch (Exception error)
        {
            if (!IsDisposed && !Disposing) SetError("Browser session could not start: " + error.Message);
        }
    }

    void SetError(string message)
    {
        status.Text = message;
        if (!diagnostic) return;
        try { File.WriteAllText(Path.Combine(dataFolder, "error.txt"), message); }
        catch (IOException) { }
    }

    static bool IsPopupUrl(string value)
    {
        Uri uri;
        return value == "about:blank" || (Uri.TryCreate(value, UriKind.Absolute, out uri) &&
            uri.Scheme == Uri.UriSchemeHttps && uri.UserInfo.Length == 0);
    }

    async Task OpenPopup(CoreWebView2Environment environment, CoreWebView2NewWindowRequestedEventArgs request)
    {
        var deferral = request.GetDeferral();
        var popup = new Form { Text = Text + " - Sign-in", ClientSize = new Size(850, 650),
            StartPosition = FormStartPosition.CenterParent };
        var view = new WebView2 { Dock = DockStyle.Fill };
        popup.Controls.Add(view);
        try
        {
            // Initialize the target with the same environment and profile as its opener.
            popup.Owner = this;
            var handle = popup.Handle;
            await view.EnsureCoreWebView2Async(environment);
            if (IsDisposed || Disposing || popup.IsDisposed) return;
            var core = view.CoreWebView2;
            core.Settings.AreHostObjectsAllowed = false;
            core.Settings.IsWebMessageEnabled = false;
            core.NavigationStarting += delegate(object sender, CoreWebView2NavigationStartingEventArgs e) { e.Cancel = !IsPopupUrl(e.Uri); };
            core.SourceChanged += delegate
            {
                Uri destination;
                if (Uri.TryCreate(core.Source, UriKind.Absolute, out destination) && destination.Scheme == Uri.UriSchemeHttps)
                    popup.Text = "Sign-in - " + destination.IdnHost;
            };
            core.NewWindowRequested += delegate(object sender, CoreWebView2NewWindowRequestedEventArgs e) { e.Handled = true; };
            core.WindowCloseRequested += delegate { popup.Close(); };
            request.NewWindow = core;
            popup.Show();
        }
        catch (Exception)
        {
            if (!IsDisposed && !Disposing) status.Text = "Sign-in window could not open. Retry from the provider page.";
        }
        finally
        {
            if (!popup.Visible) popup.Dispose();
            deferral.Complete();
        }
    }

    void OnMediaProperties(object sender, CoreWebView2DevToolsProtocolEventReceivedEventArgs e)
    {
        var payload = json.DeserializeObject(e.ParameterObjectAsJson) as System.Collections.Generic.Dictionary<string, object>;
        object properties;
        if (payload == null || !payload.TryGetValue("properties", out properties)) return;
        var entries = properties as object[];
        if (entries == null) return;
        foreach (var entry in entries)
        {
            var property = entry as System.Collections.Generic.Dictionary<string, object>;
            object name, value;
            if (property != null && property.TryGetValue("name", out name) && Equals(name, "kVideoDecoderName") &&
                property.TryGetValue("value", out value) && value is string)
            {
                decoder = (string)value;
                ShowProviderStatus();
            }
        }
    }

    void ShowProviderStatus()
    {
        status.Text = "Provider preview (foreground) | " + browser.ClientSize.Width + " x " + browser.ClientSize.Height +
            " viewport px | " + videoStats + "\r\nDecoder: " + decoder + " | Background input and concurrency unverified";
    }

    sealed class VideoSample
    {
        public int Width { get; set; }
        public int Height { get; set; }
        public long Total { get; set; }
        public long Dropped { get; set; }
        public double Time { get; set; }
    }

    async Task SampleVideo()
    {
        if (!pageReady || sampling) return;
        sampling = true;
        int generation = navigationGeneration;
        try
        {
            string raw = await browser.CoreWebView2.ExecuteScriptAsync(@"(() => {
                const video = Array.from(document.querySelectorAll('video'))
                    .filter(element => !element.paused && element.videoWidth && element.getVideoPlaybackQuality)
                    .sort((a, b) => b.videoWidth * b.videoHeight - a.videoWidth * a.videoHeight)[0];
                if (!video) return null;
                const stats = video.getVideoPlaybackQuality();
                return { Width: video.videoWidth, Height: video.videoHeight,
                    Total: stats.totalVideoFrames, Dropped: stats.droppedVideoFrames, Time: performance.now() };
            })()");
            if (IsDisposed || Disposing || !pageReady || generation != navigationGeneration) return;
            var sample = json.Deserialize<VideoSample>(raw);
            videoStats = "Stream metrics unavailable";
            if (sample != null)
            {
                videoStats = sample.Width + " x " + sample.Height + " stream px";
                var previous = previousVideo;
                if (previous != null && sample.Time > previous.Time && sample.Total >= previous.Total && sample.Dropped >= previous.Dropped)
                {
                    long drops = sample.Dropped - previous.Dropped;
                    double fps = Math.Max(0, sample.Total - previous.Total - drops) * 1000 / (sample.Time - previous.Time);
                    videoStats += " | " + Math.Round(fps) + " FPS | " + drops + " drops since last sample";
                }
            }
            previousVideo = sample;
            ShowProviderStatus();
        }
        catch (COMException) { }
        catch (InvalidOperationException) { }
        catch (ArgumentException) { }
        finally { sampling = false; }
    }

    void SaveDiagnosticSnapshot(object sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        if (!pageReady || e.Source != DiagnosticUrl) return;
        string path = Path.Combine(dataFolder, "diagnostic.json");
        try
        {
            File.WriteAllText(path + ".tmp", json.Serialize(new
            {
                timestamp = DateTime.UtcNow.ToString("o"),
                slot, focusMode, foregroundTransitions, activations,
                page = json.DeserializeObject(e.WebMessageAsJson)
            }));
            if (File.Exists(path)) File.Replace(path + ".tmp", path, null);
            else File.Move(path + ".tmp", path);
        }
        catch (IOException) { }
    }

    void UpdateDiagnostic()
    {
        IntPtr foreground = NativeDock.GetForegroundWindow();
        if (foreground != priorForeground) foregroundTransitions++;
        priorForeground = foreground;
        if (!pageReady) return;
        XInputState sample = default(XInputState);
        bool connected = slot >= 0 && !disconnected && XInputGetState(slot, out sample) == 0;
        if (hadController && !connected) disconnected = true;
        hadController |= connected;
        // The slot may refer to another device after unplugging. Require an explicit relaunch.
        string controller = disconnected ? "Disconnected - reopen to assign" : connected ? "Connected" : "Waiting";
        if (slot < 0) controller = "Unassigned";
        var core = browser.CoreWebView2;
        long packet = connected ? sample.Packet : -1L;
        if (packet != lastPacket)
        {
            lastPacket = packet;
            if (!connected) sample = default(XInputState);
            core.PostWebMessageAsJson(json.Serialize(new
            {
                connected, buttons = sample.Buttons, lx = sample.LeftX, ly = sample.LeftY,
                rx = sample.RightX, ry = sample.RightY, lt = sample.LeftTrigger, rt = sample.RightTrigger
            }));
        }
        status.Text = "XInput " + (slot < 0 ? "" : slot + " ") + controller + " | Focus emulation: " + focusMode +
            " | Foreground changes: " + foregroundTransitions + " | Browser activations: " + activations;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) inputTimer.Dispose();
        base.Dispose(disposing);
    }

    [StructLayout(LayoutKind.Sequential)]
    struct XInputState
    {
        public uint Packet;
        public ushort Buttons;
        public byte LeftTrigger, RightTrigger;
        public short LeftX, LeftY, RightX, RightY;
    }

    [DllImport("xinput1_4.dll")]
    static extern uint XInputGetState(int slot, out XInputState state);
}
