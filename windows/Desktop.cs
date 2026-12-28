using System;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Sona {
    sealed partial class Player {
        static readonly string DataFolder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Sona");
        static readonly string LayoutFile=Path.Combine(DataFolder,"window.txt");
        Rectangle compactBounds;
        FormWindowState lastState;
        bool pinned=true, active, busy, locked, suspendedPending;
        string track="";
        readonly Timer idle=new Timer { Interval=8000 };
        int generation;

        Rectangle Fit(Rectangle rect) {
            var area=Screen.FromRectangle(rect).WorkingArea;
            int width=Math.Max(MinimumSize.Width,Math.Min(area.Width,rect.Width));
            int height=Math.Max(MinimumSize.Height,Math.Min(area.Height,rect.Height));
            return new Rectangle(Math.Max(area.Left,Math.Min(rect.X,area.Right-width)),
                Math.Max(area.Top,Math.Min(rect.Y,area.Bottom-height)),width,height);
        }
        void LoadLayout() {
            try {
                if(!File.Exists(LayoutFile))return;
                var data=File.ReadAllLines(LayoutFile);
                if(data.Length!=4)return;
                var converter=new RectangleConverter();
                var main=(Rectangle)converter.ConvertFromInvariantString(data[0]);
                var small=(Rectangle)converter.ConvertFromInvariantString(data[1]);
                if(main.Width<=0 || main.Height<=0)return;
                StartPosition=FormStartPosition.Manual;
                Bounds=Fit(main);
                compactBounds=small;
                pinned=data[2]!="0";
                if(data[3]=="1")WindowState=lastState=FormWindowState.Maximized;
            } catch(Exception) { /* A damaged preference must not prevent launch. */ }
        }
        void SaveLayout() {
            try {
                var converter=new RectangleConverter();
                var main=mini?previous:full?normal:WindowState==FormWindowState.Normal?Bounds:RestoreBounds;
                var state=mini?was:full?beforeFull:lastState;
                if(mini)compactBounds=WindowState==FormWindowState.Normal?Bounds:RestoreBounds;
                var data=new[]{converter.ConvertToInvariantString(main),converter.ConvertToInvariantString(compactBounds),
                    pinned?"1":"0",state==FormWindowState.Maximized?"1":"0"};
                Directory.CreateDirectory(DataFolder);
                File.WriteAllLines(LayoutFile,data);
            } catch(IOException) {} catch(UnauthorizedAccessException) {}
        }
        void UpdateTray() {
            play.Enabled=mute.Enabled=ready;
            compact.Enabled=ready&&!full;
            nextMode.Enabled=backMode.Enabled=ready&&!locked;
            var label=ready && track.Length>0?"Sona · "+track+(active?"":" · Пауза"):"Sona";
            if(Text!=label)Text=label;
            if(tray.Text!=label)tray.Text=label;
        }
        bool Background => !Visible || WindowState==FormWindowState.Minimized;
        bool CanSleep => ready && Background && !active && !busy && !exiting;
        void VisibilityChanged(object sender,EventArgs e) {
            if(IsDisposed || disposingNow)return;
            if(WindowState!=FormWindowState.Minimized)lastState=WindowState;
            if(!ready){if(!Background)browser.Show();return;}
            if(!Background)Wake();
            browser.Visible=!Background;
            ScheduleSleep();
        }
        bool disposingNow;
        void ScheduleSleep() {
            if(CanSleep) { if(!idle.Enabled && !suspendedPending)idle.Start(); }
            else idle.Stop();
        }
        // WebView2 manages its memory target when using TrySuspendAsync. Never
        // suspend an active clock, audio stream, download or a foreground view.
        async void SleepIfIdle(object sender,EventArgs e) {
            idle.Stop();
            if(!CanSleep || suspendedPending)return;
            var version=generation;
            suspendedPending=true;
            try {
                var core=browser.CoreWebView2;
                bool slept=await core.TrySuspendAsync();
                if(!disposingNow && slept && (!CanSleep || generation!=version))core.Resume();
            } catch(COMException) {} catch(InvalidOperationException) {} catch(NotImplementedException) {}
            finally {
                suspendedPending=false;
                if(!disposingNow && version!=generation)ScheduleSleep();
            }
        }
        void Wake() {
            generation++;
            idle.Stop();
            try {
                var core=browser.CoreWebView2;
                if(core!=null && (suspendedPending || core.IsSuspended))core.Resume();
            } catch(COMException) {} catch(InvalidOperationException) {} catch(NotImplementedException) {}
        }
        void OnCommand(string command) {
            switch(command) {
                case "mini": SetMini(!mini);return;
                case "pin":
                    if(!mini)return;
                    TopMost=pinned=!pinned;
                    Send(pinned?"pinned":"unpinned");
                    return;
                case "locked": case "modes":locked=command=="locked";break;
                case "playing": case "paused":
                    active=command=="playing";
                    play.Text=active?"Пауза":"Слушать";
                    ScheduleSleep();
                    break;
                case "muted": case "audible":mute.Text=command=="muted"?"Включить звук":"Выключить звук";return;
                case "busy": case "idle":busy=command=="busy";ScheduleSleep();return;
                default:
                    if(!command.StartsWith("track:",StringComparison.Ordinal) || command.Length>49)return;
                    track=command.Substring(6).Trim();
                    foreach(var ch in track)if(char.IsControl(ch)){track="";break;}
                    break;
            }
            UpdateTray();
        }
    }
}
