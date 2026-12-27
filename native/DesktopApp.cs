using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

internal sealed class DesktopApp : Form {
    public sealed class Profile {public string id,name,layout;public int ratio,zoom;public string[] panes,paneFit;}
    public sealed class Entry {public int index;public string name,process,role;public bool auto;}
    public sealed class Plan {public Profile profile;public Entry[] entries;public bool compatibility;}
    public sealed class MessageData {public string action,theme;public Plan plan;}
    sealed class Pane {
        public Entry Entry;public Panel Panel;public Label Label;public NativeDock.Attachment Dock;
        public IntPtr Candidate;public int Stable;public DateTime NextScan;public bool Closed,Starting;
        public Process Launcher;
    }
    readonly string root, data, log;
    readonly string smokeFile;
    readonly JavaScriptSerializer json=new JavaScriptSerializer();
    readonly WebView2 web=new WebView2();
    readonly Panel games=new Panel();
    readonly MenuStrip header=new MenuStrip();
    readonly ToolStripMenuItem full=new ToolStripMenuItem("Full screen"), end=new ToolStripMenuItem("End session");
    readonly ToolStripMenuItem sourceMenu=new ToolStripMenuItem("Sources"), sessionMenu=new ToolStripMenuItem("Session");
    readonly Timer escapeTimer=new Timer();
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd,int attribute,ref int value,int size);
    [DllImport("user32.dll")] static extern bool SetCursorPos(int x,int y);
    [DllImport("user32.dll")] static extern void mouse_event(uint flags,uint dx,uint dy,uint data,UIntPtr extra);
    [DllImport("user32.dll")] static extern void keybd_event(byte key,byte scan,uint flags,UIntPtr extra);
    readonly Timer timer=new Timer();
    readonly List<Pane> panes=new List<Pane>();
    Process server;string url,session;
    Plan plan;bool playing,fullscreen,escapeHeld,closing,manualHeld,smokeDone;
    Rectangle normalBounds,compatibilityBounds;FormWindowState normalState;
    IntPtr lastForeground;bool groupForeground;

    DesktopApp(string baseDir,string testFile) {
        root=baseDir;smokeFile=testFile;
        data=Path.Combine((Environment.GetEnvironmentVariable("LOCALAPPDATA")??Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)),"Settee");
        Directory.CreateDirectory(data);log=Path.Combine(data,"launcher.log");
        Icon=System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath);Text="Settee";StartPosition=FormStartPosition.Manual;MinimumSize=new Size(640,440);
        Rectangle work=Screen.FromPoint(System.Windows.Forms.Cursor.Position).WorkingArea;
        int width=(int)(work.Width*0.90),height=(int)(work.Height*0.90);
        Bounds=new Rectangle(work.Left+(work.Width-width)/2,work.Top+(work.Height-height)/2,width,height);
        AutoScaleMode=AutoScaleMode.None;BackColor=Color.FromArgb(20,22,25);ForeColor=Color.White;
        header.RenderMode=ToolStripRenderMode.System;
        header.BackColor=SystemColors.MenuBar;header.ForeColor=SystemColors.MenuText;
        header.Items.Add(new ToolStripMenuItem("Main menu",null,delegate{Navigate("profiles");}));
        sessionMenu.DropDownItems.AddRange(new ToolStripItem[]{sourceMenu,new ToolStripSeparator(),end});
        header.Items.Add(sessionMenu);header.Items.Add(full);
        full.Alignment=ToolStripItemAlignment.Right;
        MainMenuStrip=header;
        end.Click+=delegate{EndSession(true);Navigate("profiles");};full.Click+=delegate{if(plan!=null){ShowGame();EnterFullscreen();}};
        web.Dock=DockStyle.Fill;web.DefaultBackgroundColor=BackColor;
        games.Dock=DockStyle.Fill;games.BackColor=BackColor;games.Visible=false;
        Controls.Add(web);Controls.Add(games);Controls.Add(header);header.Dock=DockStyle.Top;
        header.BringToFront();UpdateHeader();
        games.Resize+=delegate{LayoutPanes();};
        timer.Interval=200;timer.Tick+=delegate{Tick();};
        escapeTimer.Interval=15;escapeTimer.Tick+=delegate{PollEscape();};
        Shown+=async delegate{await Initialise();};
    }
    // Retain the native caption buttons and window behaviour; request Windows'
    // dark caption on supported versions (older systems retain their own styling).
    protected override void OnHandleCreated(EventArgs e){
        base.OnHandleCreated(e);int dark=1;
        try{if(DwmSetWindowAttribute(Handle,20,ref dark,4)!=0)DwmSetWindowAttribute(Handle,19,ref dark,4);}catch(EntryPointNotFoundException){}
    }
    // Poll only Escape during fullscreen. Never install a system-wide keyboard
    // hook: a blocked UI thread must not delay input delivery to other apps.
    void PollEscape(){
        bool pressed=(NativeDock.GetAsyncKeyState(0x1b)&0x8000)!=0;
        bool justPressed=pressed&&!escapeHeld;
        escapeHeld=pressed;
        if(justPressed&&fullscreen&&!closing&&ForegroundOwned())ExitFullscreen();
    }
    protected override bool ProcessCmdKey(ref Message msg,Keys keyData){
        if(keyData==Keys.Escape&&fullscreen){ExitFullscreen();return true;}
        return base.ProcessCmdKey(ref msg,keyData);
    }
    void Log(string text){try{File.AppendAllText(log,DateTime.Now.ToString("s")+" [desktop] "+text+Environment.NewLine);}catch{}}
    static string Quote(string s){return "\""+s+"\"";}
    static string Read(string p){
        try{using(var stream=new FileStream(p,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))
            using(var reader=new StreamReader(stream))return reader.ReadToEnd().Trim();}catch{return "";}
    }
    static void Write(string p,string s){File.WriteAllText(p,s);}
    Process PowerShell(string script,string args) {
        return Process.Start(new ProcessStartInfo("powershell.exe","-NoLogo -NoProfile -STA -WindowStyle Hidden -ExecutionPolicy RemoteSigned -File "+Quote(Path.Combine(root,script))+" "+args){UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=root});
    }
    async Task Initialise() {
        try {
            string ready=Path.Combine(data,"desktop-"+Guid.NewGuid().ToString("N")+".url");
            server=PowerShell("Configure-Settee.ps1","-Desktop -NoBrowser -ReadyFile "+Quote(ready));
            for(int i=0;i<150&&!File.Exists(ready);i++){if(server.HasExited)throw new Exception("Configuration server exited.");await Task.Delay(100);}
            url=Read(ready);if(File.Exists(ready))File.Delete(ready);
            if(!Uri.IsWellFormedUriString(url,UriKind.Absolute)||!url.StartsWith("http://127.0.0.1:"))throw new Exception("Configuration server did not start.");
            var environment=await CoreWebView2Environment.CreateAsync(null,Path.Combine(data,"WebView2"));
            await web.EnsureCoreWebView2Async(environment);
            var core=web.CoreWebView2;
            core.Settings.AreDevToolsEnabled=false;core.Settings.AreDefaultContextMenusEnabled=false;
            core.NavigationStarting+=delegate(object sender,CoreWebView2NavigationStartingEventArgs e){if(e.Uri!=url+"configure.html")e.Cancel=true;};
            core.NewWindowRequested+=delegate(object sender,CoreWebView2NewWindowRequestedEventArgs e){e.Handled=true;};
            core.WebMessageReceived+=OnMessage;
            core.NavigationCompleted+=async delegate(object sender,CoreWebView2NavigationCompletedEventArgs e){
                if(e.IsSuccess&&!String.IsNullOrEmpty(smokeFile)){
                    for(int i=0;i<100;i++){if(await core.ExecuteScriptAsync("!!document.querySelector('.home-profile')")=="true"){
                        if(header.Visible){Log("Smoke test failed: native menu visible on startup.");break;}
                        var area=Screen.FromControl(this).WorkingArea;
                        if(Width<area.Width*0.85||Height<area.Height*0.85){Log("Smoke test failed: initial window is too small.");break;}
                        await core.ExecuteScriptAsync("document.querySelector('.home-actions .primary').click()");break;
                    }await Task.Delay(100);}
                }
            };
            core.Navigate(url+"configure.html");
            timer.Start();
        }catch(Exception e){
            Log(e.ToString());
            MessageBox.Show("Settee could not open its desktop interface. Ensure the Microsoft Edge WebView2 Runtime is installed.\n\n"+e.Message,"Settee",MessageBoxButtons.OK,MessageBoxIcon.Error);
            Close();
        }
    }
    void OnMessage(object sender,CoreWebView2WebMessageReceivedEventArgs e) {
        if(e.Source!=url+"configure.html")return;
        try {
            var msg=json.Deserialize<MessageData>(e.WebMessageAsJson);
            if(msg.action=="play"){StartSession(msg.plan);}
            else if(msg.action=="theme"){ApplyTheme(msg.theme);}
            else if(msg.action=="close")Navigate("profiles");
            else if(msg.action=="resume"&&plan!=null){ShowGame();EnterFullscreen();}
            else if(msg.action=="end-session"&&plan!=null){EndSession(true);Navigate("profiles");}
        }catch(Exception ex){Log(ex.ToString());MessageBox.Show(ex.Message,"Settee");}
    }
    Color playerA=ColorTranslator.FromHtml("#EF4444"),playerB=ColorTranslator.FromHtml("#3987F5");
    void ApplyTheme(string id){
        string a="#EF4444",b="#3987F5",baseColor="#141619";
        switch(id){
            case "coinop":a="#FFCC00";b="#2678E8";baseColor="#171717";break;
            case "neon":a="#00D9F5";b="#E94CC4";baseColor="#13131D";break;
            case "fighting":a="#F67224";b="#367DDA";baseColor="#191919";break;
            case "16bit":a="#E6C832";b="#8062DF";baseColor="#171921";break;
            case "highscore":a="#F25246";b="#45C871";baseColor="#111A17";break;
        }
        playerA=ColorTranslator.FromHtml(a);playerB=ColorTranslator.FromHtml(b);BackColor=ColorTranslator.FromHtml(baseColor);games.BackColor=BackColor;
        foreach(Pane pane in panes)ColourPane(pane);
    }
    void ColourPane(Pane p){
        if(p.Entry==null){p.Panel.BackColor=BackColor;return;}
        Color c=p.Entry.index%2==0?playerA:playerB;
        p.Panel.BackColor=Color.FromArgb((c.R+BackColor.R*3)/4,(c.G+BackColor.G*3)/4,(c.B+BackColor.B*3)/4);
    }
    void Navigate(string page) {
        ExitFullscreen();
        bool independent=plan!=null&&plan.compatibility;
        if(!independent)playing=false;
        games.Visible=false;web.Visible=true;web.BringToFront();header.BringToFront();UpdateHeader();
        if(!independent)foreach(Pane p in panes)if(p.Dock!=null)p.Dock.Fit(BoundsFor(p),false,Log);
        if(web.CoreWebView2!=null)web.CoreWebView2.ExecuteScriptAsync("window.setteeNavigate && window.setteeNavigate("+json.Serialize(page)+")");
    }
    void ShowGame() {
        if(plan==null)return;
        if(plan.compatibility){
            // The configuration window stays normal, visible, and selectable in Alt-Tab.
            playing=true;games.Visible=false;web.Visible=true;web.BringToFront();UpdateHeader();
            foreach(Pane p in panes)if(p.Dock!=null){p.Dock.Fit(BoundsFor(p),WindowState!=FormWindowState.Minimized,Log);p.Dock.Raise();}
            var target=panes.FirstOrDefault(p=>p.Dock!=null&&p.Entry.role=="game")??panes.FirstOrDefault(p=>p.Dock!=null);
            if(target!=null)NativeDock.SetForegroundWindow(target.Dock.Target.Handle);
            return;
        }
        playing=true;web.Visible=false;games.Visible=true;games.BringToFront();if(header.Visible)header.BringToFront();LayoutPanes();UpdateHeader();
    }
    void EnterFullscreen(){
        if(fullscreen||plan==null||plan.compatibility)return;
        normalBounds=Bounds;normalState=WindowState;
        WindowState=FormWindowState.Normal;FormBorderStyle=FormBorderStyle.None;
        Bounds=Screen.FromControl(this).Bounds;
        fullscreen=true;header.Visible=false;LayoutPanes();
        escapeHeld=(NativeDock.GetAsyncKeyState(0x1b)&0x8000)!=0;escapeTimer.Start();
    }
    void ExitFullscreen(){
        if(!fullscreen)return;
        escapeTimer.Stop();fullscreen=false;FormBorderStyle=FormBorderStyle.Sizable;Bounds=normalBounds;WindowState=normalState;UpdateHeader();LayoutPanes();
    }
    void UpdateHeader(){
        bool active=plan!=null;
        header.Visible=active&&playing&&!fullscreen&&!plan.compatibility;
        if(header.Visible)header.BringToFront();
        sessionMenu.Visible=active;end.Enabled=active;sourceMenu.Enabled=active;full.Visible=active;
        if(web.CoreWebView2!=null)web.CoreWebView2.ExecuteScriptAsync("window.setteeSetSession && window.setteeSetSession("+(active?"true":"false")+")");
        Text=active?"Settee — "+plan.profile.name:"Settee";
    }
    string PaneFile(Pane p,string ext){return Path.Combine(session,"pane-"+p.Entry.index+"."+ext);}
    void StartSession(Plan p){
        if(p==null||p.profile==null||p.entries==null||!Regex.IsMatch(p.profile.id??"","^[a-zA-Z0-9_-]{1,64}$"))throw new Exception("Invalid profile.");
        int n=p.profile.layout=="single"?1:p.profile.layout=="grid"?4:2;
        if(p.profile.panes==null||p.profile.panes.Length!=n||p.profile.ratio<25||p.profile.ratio>75||p.entries.Any(x=>x.index<0||x.index>=n||!Regex.IsMatch(x.process??"","^[A-Za-z0-9_.-]+$")))throw new Exception("Invalid pane configuration.");
        if(p.profile.paneFit==null)p.profile.paneFit=Enumerable.Repeat("fit",n).ToArray();
        if(p.profile.paneFit.Length!=n||p.profile.paneFit.Any(x=>x!="fit"&&x!="fill"&&x!="zoom"&&x!="native"))throw new Exception("Invalid pane display mode.");
        if(p.profile.zoom<0||p.profile.zoom>100)throw new Exception("Invalid shared zoom.");
        if(plan!=null){
            if(plan.profile.id==p.profile.id&&plan.compatibility==p.compatibility&&plan.profile.layout==p.profile.layout&&plan.profile.ratio==p.profile.ratio&&plan.profile.zoom==p.profile.zoom&&plan.profile.panes.SequenceEqual(p.profile.panes)&&plan.profile.paneFit.SequenceEqual(p.profile.paneFit)){ShowGame();EnterFullscreen();return;}
            if(MessageBox.Show("End the current session and start "+p.profile.name+"?","Settee",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
            EndSession(false);
        }
        // Each session has its own cancellation/status state. Source launch scripts do not create windows for Settee.
        plan=p;compatibilityBounds=Screen.FromControl(this).Bounds;lastForeground=IntPtr.Zero;groupForeground=false;session=Path.Combine(data,"sessions",Guid.NewGuid().ToString("N"));Directory.CreateDirectory(session);Write(Path.Combine(session,"ready"),"ready");
        sourceMenu.DropDownItems.Clear();
        for(int i=0;i<n;i++){
            Entry entry=p.entries.FirstOrDefault(x=>x.index==i);
            var pane=new Pane{Entry=entry,Panel=new Panel{BackColor=Color.FromArgb(28,31,36)}};
            pane.Label=new Label{Dock=DockStyle.Fill,Text=entry==null?"Unused pane":entry.name+"\nStarting...",TextAlign=ContentAlignment.MiddleCenter,Font=new Font("Segoe UI",16),ForeColor=Color.FromArgb(185,189,196)};
            pane.Panel.Controls.Add(pane.Label);games.Controls.Add(pane.Panel);panes.Add(pane);ColourPane(pane);
            if(entry!=null){
                var item=new ToolStripMenuItem(entry.name);
                item.DropDownItems.Add("Open / reconnect",null,delegate{StartPane(pane);});
                item.DropDownItems.Add("Close source",null,delegate{ClosePane(pane,true);});
                sourceMenu.DropDownItems.Add(item);
            }
        }
        ShowGame();EnterFullscreen();foreach(Pane pane in panes)if(pane.Entry!=null)StartPane(pane);
        Log("Started profile "+p.profile.id+" with "+p.entries.Length+" sources; window mode="+(p.compatibility?"compatibility":"embedded"));
    }
    void LayoutPanes(){
        if(plan==null||plan.compatibility)return;
        int w=games.ClientSize.Width,h=games.ClientSize.Height;if(w<1||h<1)return;
        int x=w*plan.profile.ratio/100,y=h*plan.profile.ratio/100;
        for(int i=0;i<panes.Count;i++){
            Rectangle r;
            switch(plan.profile.layout){
                case "single":r=new Rectangle(0,0,w,h);break;
                case "side":r=i==0?new Rectangle(0,0,x,h):new Rectangle(x,0,w-x,h);break;
                case "stack":r=i==0?new Rectangle(0,0,w,y):new Rectangle(0,y,w,h-y);break;
                default:int a=w/2,b=h/2;r=new Rectangle(i%2==0?0:a,i/2==0?0:b,i%2==0?a:w-a,i/2==0?b:h-b);break;
            }
            panes[i].Panel.Bounds=r;
        }
        if(playing&&WindowState!=FormWindowState.Minimized)foreach(Pane p in panes)if(p.Dock!=null)p.Dock.Fit(BoundsFor(p),true,Log);
    }
    Rectangle BoundsFor(Pane p){
        if(!plan.compatibility)return p.Panel.RectangleToScreen(p.Panel.ClientRectangle);
        // Compatibility pane coordinates belong to the display, not the config window.
        Rectangle d=compatibilityBounds;int w=d.Width,h=d.Height,i=panes.IndexOf(p);
        int x=w*plan.profile.ratio/100,y=h*plan.profile.ratio/100;
        switch(plan.profile.layout){
            case "single":return d;
            case "side":return i==0?new Rectangle(d.Left,d.Top,x,h):new Rectangle(d.Left+x,d.Top,w-x,h);
            case "stack":return i==0?new Rectangle(d.Left,d.Top,w,y):new Rectangle(d.Left,d.Top+y,w,h-y);
            default:int a=w/2,b=h/2;return new Rectangle(d.Left+(i%2==0?0:a),d.Top+(i/2==0?0:b),i%2==0?a:w-a,i/2==0?b:h-b);
        }
    }
    int ZoomFor(Pane p){string mode=plan.profile.paneFit[p.Entry.index];return mode=="fill"?100:mode=="zoom"?plan.profile.zoom:0;}
    void StartPane(Pane p){
        if(p.Entry==null||p.Starting)return;
        p.Closed=false;p.Starting=true;p.NextScan=DateTime.MinValue;p.Stable=0;p.Candidate=IntPtr.Zero;
        if(File.Exists(PaneFile(p,"cancel")))File.Delete(PaneFile(p,"cancel"));
        Write(PaneFile(p,"status"),"Starting client...");Write(PaneFile(p,"busy"),"busy");
        p.Label.Text=p.Entry.name+"\nStarting...";
        if(p.Dock!=null){p.Dock.Detach(true);p.Dock=null;}
        p.Label.Visible=true;
        try{
            Rectangle target=BoundsFor(p);
            int zoom=ZoomFor(p);if(zoom>0)target=NativeDock.ZoomBounds(target,zoom);
            p.Launcher=PowerShell("Start-Settee.ps1","-DesktopClientOnly -ProfileId "+plan.profile.id+" -PaneIndex "+p.Entry.index+" -PaneWidth "+target.Width+" -PaneHeight "+target.Height+" -WorkspaceSession "+Quote(session));
        }catch(Exception ex){p.Starting=false;p.Label.Text=ex.Message;Log(ex.ToString());}
    }
    void ClosePane(Pane p,bool explicitClose) {
        if(p.Entry==null)return;
        p.Closed=true;p.Starting=false;Write(PaneFile(p,"cancel"),"cancel");
        bool owned=Read(PaneFile(p,"owned"))=="yes";
        if(p.Dock!=null){if(explicitClose||owned)p.Dock.Close();else p.Dock.Detach(true);p.Dock=null;}
        if(explicitClose||owned)foreach(var c in NativeDock.Find(p.Entry.process))NativeDock.PostMessage(c.Handle,0x10,IntPtr.Zero,IntPtr.Zero);
        p.Label.Visible=true;p.Label.Text=p.Entry.name+"\nClosed. Open from Sources.";
    }
    void EndSession(bool explicitClose) {
        if(plan==null)return;
        ExitFullscreen();Write(Path.Combine(session,"stop"),"stop");
        foreach(Pane p in panes){ClosePane(p,explicitClose);p.Panel.Dispose();}
        panes.Clear();plan=null;session=null;playing=false;games.Visible=false;web.Visible=true;web.BringToFront();header.BringToFront();UpdateHeader();
    }
    bool ForegroundOwned(){
        IntPtr fg=NativeDock.GetForegroundWindow();
        if(fg==Handle||NativeDock.GetAncestor(fg,2)==Handle)return true;
        foreach(Pane p in panes){if(p.Dock!=null&&NativeDock.MatchesProcess(fg,p.Dock.Target.Name,p.Dock.Target.Pid))return true;if(p.Entry!=null&&!p.Closed&&NativeDock.MatchesProcess(fg,p.Entry.process))return true;}
        return false;
    }
    void Tick(){
        if(closing||plan==null)return;
        bool manual=(NativeDock.GetAsyncKeyState(0x11)&0x8000)!=0&&(NativeDock.GetAsyncKeyState(0x12)&0x8000)!=0&&(NativeDock.GetAsyncKeyState(0x79)&0x8000)!=0;
        bool pickManual=manual&&!manualHeld;manualHeld=manual;
        bool visible=playing&&WindowState!=FormWindowState.Minimized;
        foreach(Pane p in panes){
            if(p.Entry==null||p.Closed)continue;
            if(p.Starting&&p.Launcher!=null&&p.Launcher.HasExited){p.Starting=false;p.Launcher.Dispose();p.Launcher=null;}
            if(p.Dock!=null&&!p.Dock.Alive){p.Dock.Detach(false);p.Dock=null;p.Label.Visible=true;p.Label.Text=p.Entry.name+"\nWaiting for client...";}
            if(p.Dock!=null)p.Dock.Fit(BoundsFor(p),visible,Log);
            if(!visible||DateTime.UtcNow<p.NextScan)continue;
            p.NextScan=DateTime.UtcNow.AddMilliseconds(400);
            var list=NativeDock.Find(p.Entry.process);
            NativeDock.Candidate candidate=null;
            if(pickManual)candidate=list.FirstOrDefault(c=>c.Foreground);
            if(candidate==null&&p.Entry.auto){
                if(p.Dock==null)candidate=list.FirstOrDefault();
                else candidate=list.FirstOrDefault(c=>c.Handle!=p.Dock.Target.Handle&&(c.Streamer&&!p.Dock.Target.Streamer||c.Full||c.Foreground&&p.Entry.role=="game"&&c.Rect.Width>=600&&c.Rect.Height>=400));
            }
            if(candidate!=null){
                if(candidate.Handle==p.Candidate)p.Stable++;else{p.Candidate=candidate.Handle;p.Stable=1;}
                if(p.Stable>=3||pickManual){
                    if(p.Dock!=null){p.Dock.Detach(true);p.Dock=null;}
                    p.Dock=new NativeDock.Attachment(candidate,p.Panel.Handle,plan.compatibility,ZoomFor(p));
                    if(p.Dock.Attach(Log)){if(ZoomFor(p)>0)p.Panel.BackColor=Color.Black;p.Label.Visible=false;p.Dock.Fit(BoundsFor(p),true,Log);p.Dock.Raise();}
                    else p.Dock=null;
                    p.Stable=0;p.Candidate=IntPtr.Zero;
                    Log("Selected "+candidate.Name+" hwnd "+candidate.Handle+" from "+candidate.Rect.Width+"x"+candidate.Rect.Height);
                }
            }else{p.Stable=0;p.Candidate=IntPtr.Zero;}
            if(p.Dock==null){
                var state=Read(PaneFile(p,"status"));if(state.Length>0)p.Label.Text=p.Entry.name+"\n"+state;
            }
        }
        IntPtr fg=NativeDock.GetForegroundWindow();
        bool own=visible&&panes.Any(p=>p.Dock!=null&&!p.Dock.Embedded)&&ForegroundOwned();
        // In compatibility mode, foregrounding Settee must not raise games over it.
        if(own&&(!groupForeground||lastForeground==Handle&&fg!=Handle)&&(!plan.compatibility||fg!=Handle)){
            foreach(Pane p in panes)if(p.Dock!=null)p.Dock.Raise();
        }
        groupForeground=own;lastForeground=fg;
        if(!smokeDone&&!String.IsNullOrEmpty(smokeFile)&&panes.Count==2&&panes.All(p=>p.Dock!=null&&(p.Dock.Embedded!=plan.compatibility))){
            smokeDone=true;if(plan.compatibility)SmokeCompatibility();else SmokeEscapeAndNavigation();
        }
    }
    async void SmokeEscapeAndNavigation(){
        try{
            // This is only exercised by the isolated CI smoke test. Click an embedded
            // client's pane and send a short real Escape press, not ExitFullscreen().
            var point=BoundsFor(panes[1]);SetCursorPos(point.Left+point.Width/2,point.Top+point.Height/2);
            mouse_event(0x0002,0,0,0,UIntPtr.Zero);mouse_event(0x0004,0,0,0,UIntPtr.Zero);
            await Task.Delay(150);
            if(!ForegroundOwned()){Activate();await Task.Delay(100);}
            if(!ForegroundOwned())throw new Exception("Could not focus Settee or embedded client.");
            keybd_event(0x1b,0,0,UIntPtr.Zero);await Task.Delay(40);keybd_event(0x1b,0,2,UIntPtr.Zero);
            for(int i=0;i<40&&fullscreen;i++)await Task.Delay(50);
            if(fullscreen||!header.Visible||FormBorderStyle!=FormBorderStyle.Sizable)throw new Exception("Escape failed to reveal the native menu.");
            if(panes.Any(p=>p.Dock==null||p.Dock.Embedded==plan.compatibility))throw new Exception("Escape lost a client or changed its window mode.");
            Log("Escape restored the menu with both embedded clients intact.");
            Navigate("profiles");
            if(header.Visible)throw new Exception("Native menu remained visible in configuration.");
            var core=web.CoreWebView2;
            await core.ExecuteScriptAsync("document.getElementById('nav-sources').click()");
            for(int i=0;i<30;i++){
                if(await core.ExecuteScriptAsync("document.querySelector('#view h1')?.textContent === 'Settings' && document.getElementById('nav-sources').getAttribute('aria-current') === 'page' && getComputedStyle(document.querySelector('header nav')).visibility === 'visible' && document.querySelector('.brand').getBoundingClientRect().top >= 12 && !document.getElementById('session-actions').hidden")=="true")break;
                if(i==29)throw new Exception("HTML navigation or session controls failed.");
                await Task.Delay(100);
            }
            for(int i=0;i<40&&panes.Any(p=>NativeDock.IsWindowVisible(p.Dock.Target.Handle));i++)await Task.Delay(50);
            if(panes.Any(p=>NativeDock.IsWindowVisible(p.Dock.Target.Handle)))throw new Exception("Clients remained visible in settings.");
            await core.ExecuteScriptAsync("document.getElementById('resume-game').click()");
            for(int i=0;i<40&&!fullscreen;i++)await Task.Delay(50);
            if(!fullscreen||!playing||header.Visible)throw new Exception("HTML Return to game did not restore fullscreen.");
            Write(smokeFile,"ready");
        }catch(Exception e){Log("Smoke test failed: "+e.ToString());}
    }
    async void SmokeCompatibility(){
        try{
            var core=web.CoreWebView2;
            if(fullscreen||!web.Visible||games.Visible||header.Visible||FormBorderStyle!=FormBorderStyle.Sizable)throw new Exception("Compatibility opened a fullscreen host instead of the normal configuration.");
            for(int i=0;i<40;i++){
                if(panes.All(p=>{NativeDock.RECT r;var expected=BoundsFor(p);return NativeDock.GetWindowRect(p.Dock.Target.Handle,out r)&&r.Left==expected.Left&&r.Top==expected.Top&&r.Width==expected.Width&&r.Height==expected.Height;}))break;
                if(i==39)throw new Exception("Compatibility windows did not fill the display panes.");
                await Task.Delay(50);
            }
            Activate();await Task.Delay(300);
            if(NativeDock.GetForegroundWindow()!=Handle)throw new Exception("Cannot foreground regular configuration while overlays run.");
            await core.ExecuteScriptAsync("document.getElementById('nav-sources').click()");
            for(int i=0;i<30;i++){
                if(await core.ExecuteScriptAsync("document.querySelector('#view h1')?.textContent === 'Settings' && !document.getElementById('session-actions').hidden")=="true")break;
                if(i==29)throw new Exception("Compatibility session controls missing.");
                await Task.Delay(100);
            }
            if(panes.Any(p=>!NativeDock.IsWindowVisible(p.Dock.Target.Handle)||NativeDock.GetParent(p.Dock.Target.Handle)==p.Panel.Handle))throw new Exception("Compatibility configuration detached or hid an independent source.");
            await core.ExecuteScriptAsync("document.getElementById('resume-game').click()");
            await Task.Delay(200);
            if(fullscreen||!web.Visible)throw new Exception("Compatibility resume changed the host window.");
            WindowState=FormWindowState.Minimized;
            for(int i=0;i<40&&panes.Any(p=>NativeDock.IsWindowVisible(p.Dock.Target.Handle));i++)await Task.Delay(50);
            if(panes.Any(p=>NativeDock.IsWindowVisible(p.Dock.Target.Handle)))throw new Exception("Minimising did not hide both overlays.");
            WindowState=FormWindowState.Normal;Activate();
            for(int i=0;i<40&&panes.Any(p=>!NativeDock.IsWindowVisible(p.Dock.Target.Handle));i++)await Task.Delay(50);
            if(panes.Any(p=>!NativeDock.IsWindowVisible(p.Dock.Target.Handle)))throw new Exception("Restoring lost an overlay.");
            var clients=panes.Select(p=>p.Dock.Target.Handle).ToArray();
            await core.ExecuteScriptAsync("document.getElementById('end-session').click()");
            for(int i=0;i<60&&(plan!=null||clients.Any(h=>NativeDock.IsWindow(h)));i++)await Task.Delay(100);
            if(plan!=null||clients.Any(h=>NativeDock.IsWindow(h)))throw new Exception("End session did not close the sources.");
            Log("Compatibility configuration stayed normal; display bounds, foreground, minimise/restore, and HTML end session passed.");
            Write(smokeFile,"ready");
        }catch(Exception e){Log("Smoke test failed: "+e.ToString());}
    }
    protected override void OnFormClosing(FormClosingEventArgs e){
        if(!closing){closing=true;timer.Stop();escapeTimer.Stop();EndSession(true);if(server!=null&&!server.HasExited)try{server.Kill();}catch{}}
        base.OnFormClosing(e);
    }
    [STAThread] static void Main(string[] args){
        bool created;using(var mutex=new System.Threading.Mutex(true,@"Local\Settee.Desktop",out created)){
            if(!created){MessageBox.Show("Settee is already running.","Settee");return;}
            NativeDock.SetProcessDpiAwarenessContext(new IntPtr(-4));
            NativeDock.SetThreadDpiAwarenessContext(new IntPtr(-4));
            Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
            string dir=AppDomain.CurrentDomain.BaseDirectory;
            string smoke=args.Length==2&&args[0]=="--smoke"?args[1]:null;
            Application.Run(new DesktopApp(dir,smoke));
        }
    }
}
