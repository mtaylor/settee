// Cross-process native embedding regression; synthetic window has generic title and starts windowed.
using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows.Forms;
internal static class DockTest {
    static void Assert(bool value,string message){if(!value)throw new Exception(message);}
    static void Wait(Func<bool> predicate,string error){
        var until=DateTime.UtcNow.AddSeconds(10);
        while(DateTime.UtcNow<until){Application.DoEvents();if(predicate())return;Thread.Sleep(50);}
        throw new Exception(error);
    }
    [STAThread] static int Main(string[] args){
        Process child=null;NativeDock.Attachment dock=null;
        string file=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N"));
        try{
            NativeDock.SetProcessDpiAwarenessContext(new IntPtr(-4));
            NativeDock.SetThreadDpiAwarenessContext(new IntPtr(-4));
            Assert(NativeDock.FillBounds(new Rectangle(0,0,1920,2160))==new Rectangle(-960,0,3840,2160),"Side-by-side Fill geometry incorrect.");
            Assert(NativeDock.FillBounds(new Rectangle(0,0,3840,1080))==new Rectangle(0,-540,3840,2160),"Stacked Fill geometry incorrect.");
            Assert(NativeDock.FillBounds(new Rectangle(20,30,1920,1080))==new Rectangle(20,30,1920,1080),"16:9 pane should not be cropped.");
            Assert(NativeDock.ZoomBounds(new Rectangle(0,0,3840,1080),50)==new Rectangle(480,-270,2880,1620),"Stacked partial zoom incorrect.");
            Assert(NativeDock.ZoomBounds(new Rectangle(0,0,1920,2160),50)==new Rectangle(-480,270,2880,1620),"Side partial zoom incorrect.");
            using(var f=new Form{Width=900,Height=700,StartPosition=FormStartPosition.Manual,Left=20,Top=20}){
                var panel=new Panel{Dock=DockStyle.Fill};f.Controls.Add(panel);f.Show();
                child=Process.Start(args[0],"\""+file+"\"");
                Wait(()=>File.Exists(file),"Test client did not launch.");
                IntPtr hwnd=new IntPtr(long.Parse(File.ReadAllText(file)));
                f.Activate();
                NativeDock.Candidate candidate=null;
                Wait(()=>{candidate=NativeDock.Find("Settee.WindowTestHost").Find(c=>c.Handle==hwnd);return candidate!=null;},"Windowed, generic client was not detected.");
                Assert(candidate.Title=="GeForce NOW"&&!candidate.Full,"Unexpected synthetic client state.");
                dock=new NativeDock.Attachment(candidate,panel.Handle);
                Assert(dock.Attach(Console.WriteLine)&&dock.Embedded,"SetParent failed.");
                Assert(NativeDock.GetParent(hwnd)==panel.Handle,"Actual client is not a child of the host pane.");
                foreach(var size in new[]{new Size(860,640),new Size(610,440)}){
                    f.ClientSize=size;Application.DoEvents();
                    Wait(()=>{dock.Fit(panel.RectangleToScreen(panel.ClientRectangle),true,Console.WriteLine);
                        NativeDock.RECT r;NativeDock.GetWindowRect(hwnd,out r);return r.Width==panel.ClientSize.Width&&r.Height==panel.ClientSize.Height;
                    },"Child did not follow host resize.");
                }
                panel.Hide();Application.DoEvents();
                Assert(!NativeDock.IsWindowVisible(hwnd),"Child visible while pane is hidden.");
                panel.Show();Application.DoEvents();
                dock.Detach(true);
                Assert(NativeDock.GetParent(hwnd)!=panel.Handle,"Child was not detached.");
                // Crop an independent client without changing its parent.
                dock=new NativeDock.Attachment(candidate,panel.Handle,true,true);
                Assert(dock.Attach(Console.WriteLine)&&!dock.Embedded,"Compatibility attachment failed.");
                var target=new Rectangle(300,100,480,400);var expected=NativeDock.FillBounds(target);
                Wait(()=>{
                    dock.Fit(target,true,Console.WriteLine);
                    NativeDock.RECT r;NativeDock.GetWindowRect(hwnd,out r);
                    IntPtr region=NativeDock.CreateRectRgn(0,0,0,0);
                    try{return r.Left==expected.Left&&r.Top==expected.Top&&r.Width==expected.Width&&r.Height==expected.Height&&NativeDock.GetWindowRgn(hwnd,region)!=0;}
                    finally{NativeDock.DeleteObject(region);}
                },"Compatibility Fill did not position and clip the window.");
                Assert(NativeDock.GetParent(hwnd)!=panel.Handle,"Compatibility Fill changed the parent.");
                dock.Detach(true);dock=null;
                IntPtr restored=NativeDock.CreateRectRgn(0,0,0,0);
                try{Assert(NativeDock.GetWindowRgn(hwnd,restored)==0,"Fill region remained after detach.");}
                finally{NativeDock.DeleteObject(restored);}
                dock=new NativeDock.Attachment(candidate,panel.Handle,true,50);
                Assert(dock.Attach(Console.WriteLine),"Partial zoom attach failed.");
                var partial=new Rectangle(100,100,640,180);
                var zoomed=NativeDock.ZoomBounds(partial,50);
                Wait(()=>{
                    dock.Fit(partial,true,Console.WriteLine);
                    NativeDock.RECT r;NativeDock.GetWindowRect(hwnd,out r);
                    return r.Left==zoomed.Left&&r.Top==zoomed.Top&&r.Width==zoomed.Width&&r.Height==zoomed.Height&&dock.HasVisibleMat;
                },"Partial zoom did not position its client and black mat.");
                Assert(NativeDock.GetParent(hwnd)!=panel.Handle,"Partial zoom reparented the independent client.");
                dock.Fit(partial,false,Console.WriteLine);
                Wait(()=>!dock.HasVisibleMat,"Partial zoom mat was not hidden.");
                dock.Detach(true);dock=null;
                NativeDock.PostMessage(hwnd,0x10,IntPtr.Zero,IntPtr.Zero);
                Assert(child.WaitForExit(5000),"Child did not close gracefully.");
            }
            Console.WriteLine("Detected generic non-fullscreen client; real cross-process embedding, resize, hide, detach and graceful close passed.");
            return 0;
        }catch(Exception e){Console.Error.WriteLine(e);return 1;}
        finally{if(dock!=null)dock.Detach(true);if(child!=null&&!child.HasExited)child.Kill();if(File.Exists(file))File.Delete(file);}
    }
}
