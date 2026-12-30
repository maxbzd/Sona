using System;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Sona {
    sealed partial class Player {
#if SONA_SMOKE
        // Keep the fresh WebView2 profile independent of the installed-app test.
        static readonly string DataFolder=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"SmokeData");
#else
        static readonly string DataFolder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Sona");
#endif
        static readonly string LayoutFile=Path.Combine(DataFolder,"window.txt");
        Rectangle compactBounds;
        FormWindowState lastState;
        bool pinned=true, active, busy, locked, suspendedPending;
        string track="";
        bool saved;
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
                if(data.Length!=4 && data.Length!=5)return;
                var converter=new RectangleConverter();
                var main=(Rectangle)converter.ConvertFromInvariantString(data[0]);
                var small=(Rectangle)converter.ConvertFromInvariantString(data[1]);
                if(main.Width<=0 || main.Height<=0)return;
                StartPosition=FormStartPosition.Manual;
                Bounds=Fit(main);
                compactBounds=small;
                pinned=data[2]!="0";
                tip=data.Length==5 && data[4]=="1";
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
                    pinned?"1":"0",state==FormWindowState.Maximized?"1":"0",tip?"1":"0"};
                Directory.CreateDirectory(DataFolder);
                File.WriteAllLines(LayoutFile,data);
            } catch(IOException) {} catch(UnauthorizedAccessException) {}
        }
        void UpdateTray() {
            play.Enabled=mute.Enabled=ready;
            compact.Enabled=ready&&!full&&!dialogOpen;
            nextMode.Enabled=backMode.Enabled=ready&&!locked&&!dialogOpen;
            DisplayClock();
            if(card?.Visible==true)card.Sync();
            widget?.Sync();
        }
        bool Background => !Visible || WindowState==FormWindowState.Minimized;
        bool CanSleep => ready && Background && !active && !busy && !exiting;
        void VisibilityChanged(object sender,EventArgs e) {
            if(IsDisposed || disposingNow || recovery!=null)return;
            if(WindowState!=FormWindowState.Minimized)lastState=WindowState;
            if(!ready){if(!Background)browser.Show();return;}
            if(!Background && !browser.Visible)Wake();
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
        void DownloadState(){
            if(download==null)return;
            download.Glyph=busy?"busy":saved?"saved":"save";
            download.AccessibleName=busy?"Загрузка звуков":saved?"Сохранённые звуки":"Звуки без интернета";
        }
        void OnCommand(string command) {
            if(string.IsNullOrEmpty(command))return;
            switch(command) {
                case "painted": painted=true;FirstPaint();return;
                case "restoreWindow": Restore();return;
                case "fullscreen": if(ready && !dialogOpen)FullScreen(!full);return;
                case "leaveFull": if(full)FullScreen(false);return;
                case "dialog": case "clear":dialogOpen=command=="dialog";LayoutFrame();break;
                case "quiet": case "controls":quietView=command=="quiet";LayoutFrame();break;
                case "saved": case "downloads":
                    saved=command=="saved";hasDownloads=true;
                    DownloadState();LayoutFrame();return;
                case "mini": SetMini(!mini);return;
                case "details": OpenDetails();return;
                case "pin":
                    if(!mini)return;
                    TopMost=pinned=!pinned;
                    Send(pinned?"pinned":"unpinned");
                    return;
                case "locked": case "modes":locked=command=="locked";break;
                case "playing": case "paused":
                    active=command=="playing";
                    ScheduleSleep();
                    break;
                case "muted": case "audible":silenced=command=="muted";mute.Text=silenced?"Включить звук":"Выключить звук";break;
                case "busy": case "idle":busy=command=="busy";DownloadState();ScheduleSleep();return;
                default:
                    if(command.StartsWith("volume:",StringComparison.Ordinal)){
                        if(command.Length<=10 && int.TryParse(command.Substring(7),System.Globalization.NumberStyles.None,
                            System.Globalization.CultureInfo.InvariantCulture,out int n) && n<=100) {
                            levelPercent=n;
                            if(card?.Visible==true)card.level.Receive(n);
                            widget?.LevelChanged();
                        }
                        return;
                    }
                    if(ReadClock(command))break;
                    if(!command.StartsWith("track:",StringComparison.Ordinal) || command.Length>49)return;
                    track=command.Substring(6).Trim();
                    foreach(var ch in track)if(char.IsControl(ch)){track="";break;}
                    break;
            }
            UpdateTray();
        }
    }
}
