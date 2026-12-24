// Independent native window embedding. Preserve original top-level state on detach.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

internal static class NativeDock {
    internal const int GWL_STYLE=-16, GWL_EXSTYLE=-20;
    internal const uint WS_CHILD=0x40000000, WS_POPUP=0x80000000, WS_FRAME=0x00CF0000, WS_APPWINDOW=0x00040000;
    [StructLayout(LayoutKind.Sequential)] internal struct RECT { public int Left,Top,Right,Bottom; public int Width {get{return Right-Left;}} public int Height {get{return Bottom-Top;}} }
    internal delegate bool EnumFn(IntPtr h,IntPtr p);
    [DllImport("user32.dll")] internal static extern bool SetProcessDpiAwarenessContext(IntPtr value);
    [DllImport("user32.dll")] internal static extern IntPtr SetThreadDpiAwarenessContext(IntPtr value);
    [DllImport("user32.dll")] internal static extern IntPtr GetWindowDpiAwarenessContext(IntPtr h);
    [DllImport("user32.dll")] internal static extern bool AreDpiAwarenessContextsEqual(IntPtr a,IntPtr b);
    [DllImport("user32.dll",SetLastError=true)] internal static extern IntPtr SetParent(IntPtr child,IntPtr parent);
    [DllImport("user32.dll")] internal static extern IntPtr GetParent(IntPtr h);
    [DllImport("user32.dll")] internal static extern IntPtr GetAncestor(IntPtr h,uint flags);
    [DllImport("user32.dll")] internal static extern bool IsWindow(IntPtr h);
    [DllImport("user32.dll")] internal static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] internal static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] internal static extern bool IsZoomed(IntPtr h);
    [DllImport("user32.dll")] internal static extern bool ShowWindow(IntPtr h,int cmd);
    [DllImport("user32.dll")] internal static extern bool ShowWindowAsync(IntPtr h,int cmd);
    [DllImport("user32.dll")] internal static extern bool EnumWindows(EnumFn callback,IntPtr p);
    [DllImport("user32.dll")] internal static extern bool GetWindowRect(IntPtr h,out RECT r);
    [DllImport("user32.dll")] internal static extern bool GetClientRect(IntPtr h,out RECT r);
    [DllImport("user32.dll")] internal static extern int GetWindowRgn(IntPtr h,IntPtr region);
    [DllImport("user32.dll",SetLastError=true)] internal static extern int SetWindowRgn(IntPtr h,IntPtr region,bool redraw);
    [DllImport("gdi32.dll")] internal static extern IntPtr CreateRectRgn(int l,int t,int r,int b);
    [DllImport("gdi32.dll")] internal static extern bool DeleteObject(IntPtr obj);
    // Center a 16:9 client over the requested pane, preserving the source ratio.
    internal static Rectangle FillBounds(Rectangle pane) {
        int w=pane.Width,h=pane.Height;
        if((long)w*9>=(long)h*16)h=(int)Math.Ceiling(w*9.0/16);
        else w=(int)Math.Ceiling(h*16.0/9);
        return new Rectangle(pane.X-(w-pane.Width)/2,pane.Y-(h-pane.Height)/2,w,h);
    }
    // Linear interpolation between the largest inscribed and smallest covering 16:9 frame.
    internal static Rectangle ZoomBounds(Rectangle pane,int percent) {
        if(percent>=100)return FillBounds(pane);
        double fit=Math.Min(pane.Width/16.0,pane.Height/9.0),cover=Math.Max(pane.Width/16.0,pane.Height/9.0);
        double scale=fit+(cover-fit)*Math.Max(0,percent)/100.0;
        int w=Math.Max(1,(int)Math.Round(16*scale,MidpointRounding.AwayFromZero));
        int h=Math.Max(1,(int)Math.Round(9*scale,MidpointRounding.AwayFromZero));
        return new Rectangle(pane.X+(pane.Width-w)/2,pane.Y+(pane.Height-h)/2,w,h);
    }
    // Non-activating black mat behind a partially zoomed independent client.
    sealed class ZoomMat : Form {
        public ZoomMat(){FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;BackColor=Color.Black;StartPosition=FormStartPosition.Manual;AutoScaleMode=AutoScaleMode.None;}
        protected override bool ShowWithoutActivation {get{return true;}}
        protected override CreateParams CreateParams {get{var p=base.CreateParams;p.ExStyle|=0x08000080;return p;}}
    }
    [DllImport("user32.dll")] internal static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] internal static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] internal static extern short GetAsyncKeyState(int vk);
    [DllImport("user32.dll")] internal static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] internal static extern int GetWindowText(IntPtr h,StringBuilder text,int n);
    [DllImport("user32.dll",EntryPoint="GetWindowLongW",SetLastError=true)] internal static extern int GetWindowLong(IntPtr h,int index);
    [DllImport("user32.dll",EntryPoint="SetWindowLongW",SetLastError=true)] internal static extern int SetWindowLong(IntPtr h,int index,int value);
    [DllImport("user32.dll",SetLastError=true)] internal static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int height,uint flags);
    [DllImport("user32.dll")] internal static extern IntPtr GetWindow(IntPtr h,uint cmd);
    [DllImport("user32.dll")] internal static extern bool PostMessage(IntPtr h,uint message,IntPtr w,IntPtr l);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h,int attribute,out int value,int size);

    internal sealed class Candidate {
        public IntPtr Handle; public uint Pid; public string Name,Title; public RECT Rect; public bool Foreground,Full,Streamer;
        public int Score {get {return (Streamer?100:0)+(Full?50:0)+(Foreground?20:0)+(int)Math.Min(10,(long)Rect.Width*Rect.Height/1000000);}}
    }
    internal static bool MatchesProcess(IntPtr h,string prefix,uint expected=0) {
        uint pid;if(!IsWindow(h)||GetWindowThreadProcessId(h,out pid)==0||(expected!=0&&expected!=pid))return false;
        try{using(var p=Process.GetProcessById((int)pid))return p.ProcessName.StartsWith(prefix,StringComparison.OrdinalIgnoreCase);}catch{return false;}
    }
    internal static List<Candidate> Find(string prefix) {
        var list=new List<Candidate>();IntPtr fg=GetForegroundWindow();
        EnumWindows(delegate(IntPtr h,IntPtr p){
            if(!IsWindowVisible(h)||IsIconic(h)||!MatchesProcess(h,prefix))return true;
            if(GetWindow(h,4)!=IntPtr.Zero||(GetWindowLong(h,GWL_EXSTYLE)&0x80)!=0)return true; // owned dialogs/tool windows
            int cloaked;if(DwmGetWindowAttribute(h,14,out cloaked,4)==0&&cloaked!=0)return true;
            RECT r;if(!GetWindowRect(h,out r)||r.Width<300||r.Height<200)return true;
            uint pid;GetWindowThreadProcessId(h,out pid);
            string name;try{using(var proc=Process.GetProcessById((int)pid))name=proc.ProcessName;}catch{return true;}
            var title=new StringBuilder(256);GetWindowText(h,title,title.Capacity);
            Rectangle screen=Screen.FromHandle(h).Bounds;
            list.Add(new Candidate{Handle=h,Pid=pid,Name=name,Title=title.ToString(),Rect=r,Foreground=h==fg,Full=r.Width>=screen.Width-16&&r.Height>=screen.Height-16,Streamer=name.IndexOf("Streamer",StringComparison.OrdinalIgnoreCase)>=0});
            return true;
        },IntPtr.Zero);
        list.Sort((a,b)=>b.Score.CompareTo(a.Score));return list;
    }
    internal sealed class Attachment {
        public readonly Candidate Target;public readonly IntPtr Pane;public bool Embedded,FallbackHidden;
        readonly int style,exStyle;readonly RECT bounds;
        readonly bool compatibility;readonly int zoom;ZoomMat mat;Rectangle matBounds;bool framePending;Rectangle lastRequested;DateTime nextRetry;
        bool regionChecked,regionApplied,fillBlocked;Rectangle lastCrop;int fillRetries;
        // Only clip top-level windows in opt-in Fill mode; never replace a client-owned region.
        public Attachment(Candidate c,IntPtr pane,bool compatibilityMode=false,bool fillMode=false):this(c,pane,compatibilityMode,fillMode?100:0){}
        public Attachment(Candidate c,IntPtr pane,bool compatibilityMode,int zoomPercent){Target=c;Pane=pane;compatibility=compatibilityMode;zoom=Math.Max(0,Math.Min(100,zoomPercent));style=GetWindowLong(c.Handle,GWL_STYLE);exStyle=GetWindowLong(c.Handle,GWL_EXSTYLE);GetWindowRect(c.Handle,out bounds);}
        public bool Alive {get{return MatchesProcess(Target.Handle,Target.Name,Target.Pid);}}
        public bool Attach(Action<string> log) {
            if(!Alive||!IsWindow(Pane))return false;
            IntPtr h=Target.Handle;
            if(IsZoomed(h)||IsIconic(h)){if(compatibility)ShowWindowAsync(h,9);else ShowWindow(h,9);}
            framePending=true;nextRetry=DateTime.MinValue;
            if(compatibility){
                // No SetParent, ownership changes, input hooks, or input queue attachment.
                SetWindowLong(h,GWL_STYLE,unchecked((int)((uint)style&~WS_FRAME)));
                log("Compatibility overlay: independent "+Target.Name+" hwnd "+h);
                return true;
            }
            if(!AreDpiAwarenessContextsEqual(GetWindowDpiAwarenessContext(h),GetWindowDpiAwarenessContext(Pane)))log("DPI contexts differ; attempting native embedding.");
            SetWindowLong(h,GWL_STYLE,unchecked((int)(((uint)style&~(WS_POPUP|WS_FRAME))|WS_CHILD)));
            SetWindowLong(h,GWL_EXSTYLE,unchecked((int)((uint)exStyle&~WS_APPWINDOW)));
            SetParent(h,Pane);
            Embedded=GetParent(h)==Pane;
            if(!Embedded){int error=Marshal.GetLastWin32Error();RestoreStyles();SetWindowLong(h,GWL_STYLE,unchecked((int)((uint)style&~WS_FRAME)));log("SetParent failed ("+error+"); using compatibility placement.");}
            else log("Embedded "+Target.Name+" hwnd "+h+" into pane "+Pane);
            return true;
        }
        void RestoreStyles() {
            if(!Alive)return;
            SetWindowLong(Target.Handle,GWL_STYLE,style);SetWindowLong(Target.Handle,GWL_EXSTYLE,exStyle);
        }
        bool CanClip(Action<string> log) {
            if(regionChecked)return !fillBlocked;
            regionChecked=true;
            IntPtr region=CreateRectRgn(0,0,0,0);
            if(region==IntPtr.Zero){fillBlocked=true;log("Fill unavailable: could not allocate region.");return false;}
            int result=GetWindowRgn(Target.Handle,region);
            DeleteObject(region);
            if(result!=0){fillBlocked=true;log("Fill unavailable: client has its own window region. Using Fit.");}
            return !fillBlocked;
        }
        bool SetCrop(Rectangle crop,Action<string> log) {
            if(regionApplied&&lastCrop==crop)return true;
            IntPtr region=CreateRectRgn(crop.Left,crop.Top,crop.Right,crop.Bottom);
            if(region==IntPtr.Zero){log("Fill could not allocate a clipping region.");return false;}
            // On success Windows owns the region; never delete a transferred handle.
            if(SetWindowRgn(Target.Handle,region,true)==0){DeleteObject(region);log("Fill could not clip the window; using Fit.");return false;}
            regionApplied=true;lastCrop=crop;return true;
        }
        void ClearCrop(Action<string> log) {
            if(!regionApplied)return;
            if(Alive&&SetWindowRgn(Target.Handle,IntPtr.Zero,true)==0){log("Could not remove Fill clipping; retrying on detach.");return;}
            regionApplied=false;lastCrop=Rectangle.Empty;
        }
        void HideMat(){if(mat!=null&&IsWindowVisible(mat.Handle))ShowWindowAsync(mat.Handle,0);}
        void PlaceMat(Rectangle pane,Rectangle frame,bool force=false){
            if(zoom<=0||frame.Width>=pane.Width&&frame.Height>=pane.Height){HideMat();return;}
            if(mat==null)mat=new ZoomMat();
            if(force||matBounds!=pane||!IsWindowVisible(mat.Handle)){
                matBounds=pane;
                SetWindowPos(mat.Handle,Target.Handle,pane.X,pane.Y,pane.Width,pane.Height,0x0050);
            }
        }
        internal bool HasVisibleMat {get{return mat!=null&&IsWindowVisible(mat.Handle);}}
        public void Fit(Rectangle screenBounds,bool visible,Action<string> log) {
            if(!Alive||screenBounds.Width<1||screenBounds.Height<1)return;
            IntPtr h=Target.Handle;
            if(Embedded&&GetParent(h)!=Pane){log("Client detached itself; attempting to reattach.");Attach(log);}
            if(Embedded) {
                RECT r;if(!GetClientRect(Pane,out r)||r.Width<1||r.Height<1)return;
                Rectangle pane=new Rectangle(screenBounds.X,screenBounds.Y,r.Width,r.Height);
                Rectangle desired=zoom>0?ZoomBounds(pane,zoom):pane;
                RECT actual;GetWindowRect(h,out actual);
                if(framePending||actual.Width!=desired.Width||actual.Height!=desired.Height||actual.Left!=desired.Left||actual.Top!=desired.Top){
                    if(!ShouldFit(desired))return;
                    // Child windows are naturally clipped by the pane.
                    SetWindowPos(h,IntPtr.Zero,desired.Left-pane.Left,desired.Top-pane.Top,desired.Width,desired.Height,0x4014u|(framePending?0x20u:0u));
                    framePending=false;
                }
                return;
            }
            if(!visible){HideMat();if(!FallbackHidden){ShowWindowAsync(h,0);FallbackHidden=true;}return;}
            if(FallbackHidden){ShowWindowAsync(h,4);FallbackHidden=false;framePending=true;}
            Rectangle requested=screenBounds;
            if(zoom>0&&!fillBlocked&&CanClip(log))requested=ZoomBounds(screenBounds,zoom);
            RECT curr;GetWindowRect(h,out curr);
            bool matches=curr.Left==requested.Left&&curr.Top==requested.Top&&curr.Width==requested.Width&&curr.Height==requested.Height;
            if(matches)fillRetries=0;
            if(framePending||!matches||requested!=lastRequested){
                if(!ShouldFit(requested))return;
                if(requested!=screenBounds){
                    // Crop in window coordinates, not screen coordinates. The top-level
                    // client keeps its own input queue and does not overlap adjacent panes.
                    Rectangle intersection=Rectangle.Intersect(screenBounds,requested);
                    Rectangle crop=new Rectangle(intersection.Left-requested.Left,intersection.Top-requested.Top,intersection.Width,intersection.Height);
                    if(!SetCrop(crop,log)||++fillRetries>4){
                        fillBlocked=true;requested=screenBounds;ClearCrop(log);
                        log("Fill unavailable: client rejected the crop or bounds. Using Fit.");
                    }
                }else ClearCrop(log);
                bool ok=SetWindowPos(h,IntPtr.Zero,requested.X,requested.Y,requested.Width,requested.Height,0x4214u|(framePending?0x20u:0u));
                framePending=false;
                if(ok)PlaceMat(screenBounds,requested);
                if(!ok){
                    HideMat();
                    log("Compatibility placement failed: "+Marshal.GetLastWin32Error());
                    if(requested!=screenBounds){fillBlocked=true;ClearCrop(log);framePending=true;}
                }
            }
        }
        bool ShouldFit(Rectangle requested){
            if(!framePending&&requested==lastRequested&&DateTime.UtcNow<nextRetry)return false;
            lastRequested=requested;nextRetry=DateTime.UtcNow.AddMilliseconds(1000);return true;
        }
        public void Raise(){
            // Raise only on a group foreground transition, never continuously or topmost.
            if(!Embedded&&!FallbackHidden&&Alive){SetWindowPos(Target.Handle,IntPtr.Zero,0,0,0,0,0x4213);if(HasVisibleMat)SetWindowPos(mat.Handle,Target.Handle,0,0,0,0,0x0013);}
        }
        public void Detach(bool restoreBounds) {
            if(mat!=null){mat.Dispose();mat=null;}
            if(!Alive)return;
            IntPtr h=Target.Handle;
            if(GetParent(h)==Pane)SetParent(h,IntPtr.Zero);
            ClearCrop(delegate(string message){Debug.WriteLine(message);});
            RestoreStyles();
            if(FallbackHidden)ShowWindowAsync(h,4);
            if(restoreBounds)SetWindowPos(h,IntPtr.Zero,bounds.Left,bounds.Top,bounds.Width,bounds.Height,compatibility?0x4234u:0x34u);
            else SetWindowPos(h,IntPtr.Zero,0,0,0,0,compatibility?0x4237u:0x37u);
            Embedded=false;
        }
        public void Close(){bool alive=Alive;Detach(false);if(alive)PostMessage(Target.Handle,0x10,IntPtr.Zero,IntPtr.Zero);}
    }
}
