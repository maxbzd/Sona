using System;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace Sona {
    static class Program {
        [DllImport("shell32.dll", CharSet=CharSet.Unicode, ExactSpelling=true)]
        static extern int SetCurrentProcessExplicitAppUserModelID(string id);
        [STAThread]
        static void Main() {
            using (var signal = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\Sona.Player.1", out bool first)) {
                if (!first) { signal.Set(); return; }
                SetCurrentProcessExplicitAppUserModelID("Sona.Player");
                // Find the installed runtime while WinForms is painting the
                // first window. All WebView and COM objects stay on this STA.
                var lookup=Player.LocateRuntime();
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                using (var player = new Player(lookup)) {
                    var handle = player.Handle;
                    var listener = ThreadPool.RegisterWaitForSingleObject(signal, (_, timeout) => {
                        try { player.BeginInvoke(new Action(player.Restore)); }
                        catch (InvalidOperationException) { }
                    }, null, Timeout.Infinite, false);
                    try { Application.Run(player); }
                    finally { listener.Unregister(null); }
                }
            }
        }
    }

    sealed partial class Player : Form {
        const string Home = "https://maxbzd.github.io/Sona/";
        WebView2 browser=NewBrowser();
        readonly NotifyIcon tray;
        readonly ToolStripMenuItem play, compact;
        readonly ToolStripItem backMode, nextMode, mute, details;
        bool exiting, mini, ready, tip, full;
        Rectangle previous, normal;
        FormWindowState was, beforeFull;
        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);
        readonly float scale;
        Size Pixels(int width,int height) => new Size((int)Math.Round(width*scale),(int)Math.Round(height*scale));
        Task lookup;
        public Player(Task lookup) {
            this.lookup=lookup;
            Text = "Sona";
            Icon = System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            BackColor = Color.Black;
            using(var screen=Graphics.FromHwnd(IntPtr.Zero))scale=screen.DpiX/96f;
            MinimumSize=SizeFromClientSize(Pixels(324,customFrame?316:280));
            var initial=Pixels(1180,800);
            var workArea=Screen.PrimaryScreen.WorkingArea;
            Size=new Size(Math.Min(initial.Width,workArea.Width),Math.Min(initial.Height,workArea.Height));
            StartPosition = FormStartPosition.CenterScreen;
            LoadLayout();
            Controls.Add(browser);
            BuildFrame();
            guard.Tick+=LoadingTimeout;
            var menu=commands=CreateMenu();
            menu.Items.Add("Открыть Sona",null,(_,e)=>Restore());
            compact = new ToolStripMenuItem("Мини-плеер",null,(_,e)=>SetMini(!mini));
            menu.Items.Add(compact);
            menu.Items.Add(new ToolStripSeparator());
            play = new ToolStripMenuItem("Слушать",null,(_,e)=>Send("play"));
            menu.Items.Add(play);
            details=menu.Items.Add("Таймер",null,(_,e)=>OpenDetails());
            backMode = menu.Items.Add("Предыдущий режим",null,(_,e)=>Send("previousMode"));
            nextMode = menu.Items.Add("Следующий режим",null,(_,e)=>Send("followingMode"));
            mute=menu.Items.Add("Выключить звук",null,(_,e)=>Send("mute"));
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Выйти",null,(_,e)=>{exiting=true;Close();});
            tray = new NotifyIcon { Icon=Icon, Text="Sona", ContextMenuStrip=BuildFlyout(), Visible=true };
            tray.BalloonTipClicked+=(_,e)=>Reveal();
            tray.MouseClick+=(_,e)=>{
                if(e.Button==MouseButtons.Left)Reveal();
                if(e.Button==MouseButtons.Middle)play.PerformClick();
            };
            UpdateTray();
            idle.Tick+=SleepIfIdle;
            VisibleChanged+=VisibilityChanged;
            Resize+=VisibilityChanged;
            // The first visible frame already owns the native launch view,
            // even when loading the WebView2 runtime stalls the UI thread.
            Load+=(_,e)=>BeginOpening(false);
            Shown+=Initialize;
#if SONA_SMOKE
            Shown+=TestWindow;
#endif
        }
        bool presented;
        protected override void SetVisibleCore(bool value) {
            if (!value || presented) {
                base.SetVisibleCore(value);
                return;
            }
            presented=true;
            // On a fresh profile DWM can expose an unpainted white client
            // area before Shown. Commit the native cover in the same call
            // that shows the form, before loading WebView2. Restores, tray
            // activations and the mini-player use ordinary window behaviour.
            const int cloak = 13; // DWMWA_CLOAK
            var window = IsHandleCreated ? Handle : IntPtr.Zero;
            int hold=1;
            bool buffered=window!=IntPtr.Zero && DwmSetWindowAttribute(window,cloak,ref hold,4)==0;
            try {
                base.SetVisibleCore(true);
                if (!IsDisposed && Visible) {
                    Update();
                    opening?.Update();
                }
            } finally {
                if(buffered){
                    hold=0;
                    DwmSetWindowAttribute(window,cloak,ref hold,4);
                }
            }
        }
        protected override void OnHandleCreated(EventArgs e) {
            base.OnHandleCreated(e);
            int dark = 1;
            DwmSetWindowAttribute(Handle,20,ref dark,4);
        }
        public void Restore() {
            if(mini)SetMini(false);
            Reveal();
        }
        void Reveal() {
            Show();
            if(WindowState==FormWindowState.Minimized)WindowState=lastState;
            if(WindowState==FormWindowState.Normal && !full)Bounds=Fit(Bounds);
            Activate();
        }
        void SetMini(bool value) {
            if(!ready || full || value==mini || (value && dialogOpen))return;
            Show();
            if(WindowState==FormWindowState.Minimized)WindowState=lastState;
            mini=value;
            if(value) {
                RemoveWidget();
                was=WindowState;
                WindowState=FormWindowState.Normal;
                previous=Bounds;
                var area=Screen.FromControl(this).WorkingArea;
                var size=SizeFromClientSize(Pixels(380,customFrame?346:310));
                Bounds=Fit(compactBounds.IsEmpty?new Rectangle(area.Right-size.Width-20,area.Bottom-size.Height-20,size.Width,size.Height):compactBounds);
            } else {
                compactBounds=WindowState==FormWindowState.Normal?Bounds:RestoreBounds;
                WindowState=FormWindowState.Normal;
                Bounds=Fit(previous);
                WindowState=was;
            }
            LayoutFrame();
            TopMost=value&&pinned;
            compact.Text=value?"Развернуть":"Мини-плеер";
            Send(value?"mini":"normal");
            if(value)Send(pinned?"pinned":"unpinned");
            Activate();
        }
        void FullScreen(bool on) {
            if(full==on || mini)return;
            full=on;
            UpdateTray();
            if(on) {
                RemoveWidget();
                beforeFull=WindowState;
                WindowState=FormWindowState.Normal;
                normal=Bounds;
                FormBorderStyle=FormBorderStyle.None;
                Bounds=Screen.FromControl(this).Bounds;
            } else {
                FormBorderStyle=FormBorderStyle.Sizable;
                Bounds=normal;
                WindowState=beforeFull;
            }
            LayoutFrame();
            SendFrame();
        }
        void SendFrame(){
            Send(full?"full":customFrame?"framed":"window");
        }
        void Send(string command) {
            if(!ready || disposingNow)return;
            try {
                var core=browser.CoreWebView2;
                if(core==null || core.Source!=Home)return;
                Wake();
                core.PostWebMessageAsString(command);
                ScheduleSleep();
            } catch(COMException) { ShowRecovery(Stopped,true); }
              catch(InvalidOperationException) { ShowRecovery(Stopped,true); }
        }
#if !SONA_SMOKE
        [System.Diagnostics.Conditional("SONA_SMOKE")]
        void MarkLaunch(string stage) { }
#endif
        async void Initialize(object sender,EventArgs e) {
            MarkLaunch("shown");
            BeginOpening(false);
            var view=browser;
            bool Obsolete()=>disposingNow || IsDisposed || view!=browser;
            try {
                var folder=Path.Combine(DataFolder,"Profile");
                opening?.Update();
                if(lookup!=null){
                    var locating=lookup;
                    lookup=null;
                    await locating;
                    if(Obsolete() || recovery!=null)return;
                }
                MarkLaunch("located");
                var environment=CoreWebView2Environment.CreateAsync(null,folder);
                MarkLaunch("creating");
                var env=await environment;
                if(Obsolete())return;
                MarkLaunch("environment");
                var request=view.EnsureCoreWebView2Async(env);
                MarkLaunch("attaching");
                opening?.StartStroke();
                await request;
                MarkLaunch("controller");
#if SONA_SMOKE
                if(pauseController!=null){
                    var barrier=pauseController;
                    pauseController=null;
                    await barrier.Task;
                }
#endif
                if(Obsolete() || recovery!=null)return;
                var core=browser.CoreWebView2;
                core.Settings.AreDefaultContextMenusEnabled=false;
                core.Settings.AreDevToolsEnabled=false;
                core.Settings.IsStatusBarEnabled=false;
                core.Settings.IsZoomControlEnabled=false;
                core.Settings.AreBrowserAcceleratorKeysEnabled=false;
                core.Settings.AreHostObjectsAllowed=false;
                core.Settings.IsPasswordAutosaveEnabled=false;
                await core.AddScriptToExecuteOnDocumentCreatedAsync(
                    "if(window===top && location.href==='https://maxbzd.github.io/Sona/')window.__sonaDesktop='windows'");
                if(Obsolete() || recovery!=null)return;
                core.NewWindowRequested+=(_,args)=>args.Handled=true;
                core.PermissionRequested+=(_,args)=>args.State=CoreWebView2PermissionState.Deny;
                core.DownloadStarting+=(_,args)=>args.Cancel=true;
                core.NavigationStarting+=(_,args)=>{
                    if(Obsolete() || args.Uri!=Home){args.Cancel=true;return;}
                    navigation=args.NavigationId;
                    ResetPage();
                    BeginOpening();
                };
                core.NavigationCompleted+=async (_,args)=>{
                    MarkLaunch("document");
                    var id=args.NavigationId;
                    if(Obsolete() || id!=navigation || recovery!=null)return;
                    if(!args.IsSuccess) { ShowRecovery(Offline);return; }
                    try {
                        if(core.Source!=Home || args.HttpStatusCode>=400) { ShowRecovery(Unavailable);return; }
                        string script;
                        using(var reader=new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("Sona.bridge.js")))
                            script=reader.ReadToEnd();
                        var result=await core.ExecuteScriptAsync(script);
                        if(Obsolete() || id!=navigation || recovery!=null)return;
                        if(result!="true") { ShowRecovery(Unavailable);return; }
                        MarkLaunch("bridge");
                        ready=true;
                        SendFrame();
                        UpdateTray();
                        LayoutFrame();
                        FirstPaint();
                        VisibilityChanged(this,EventArgs.Empty);
                        Send(mini?"mini":"normal");
                        if(mini)Send(pinned?"pinned":"unpinned");
                    }catch(Exception){if(!Obsolete() && id==navigation)ShowRecovery(Stopped,true);}
                };
                core.ProcessFailed+=(_,args)=>{
                    if(Obsolete())return;
                    var kind=args.ProcessFailedKind;
                    bool replace=kind==CoreWebView2ProcessFailedKind.BrowserProcessExited;
                    if(replace || kind==CoreWebView2ProcessFailedKind.RenderProcessExited)
                        ShowRecovery(Stopped,replace);
                };
                core.ContainsFullScreenElementChanged+=(_,args)=>{
                    if(!Obsolete() && ready)FullScreen(core.ContainsFullScreenElement);
                };
                core.WebMessageReceived+=(_,args)=>{
                    if(Obsolete() || recovery!=null || args.Source!=Home)return;
                    try { if(core.Source==Home)OnCommand(args.TryGetWebMessageAsString()); }
                    catch(ArgumentException) { }
                    catch(COMException) { ShowRecovery(Stopped,true); }
                    catch(InvalidOperationException) { ShowRecovery(Stopped,true); }
                };
                MarkLaunch("navigate");
                OpenPlayer(core);
            } catch(Exception) {
                if(!Obsolete())ShowRecovery("Проверьте, что установлен Microsoft Edge WebView2 Runtime и доступна папка профиля.",true);
            }
        }
        protected override void OnFormClosing(FormClosingEventArgs e) {
            bool toTray=!exiting && e.CloseReason==CloseReason.UserClosing;
            bool explain=toTray && !tip;
            if(explain)tip=true;
            SaveLayout();
            if(toTray){
                e.Cancel=true;
                // Let WebView2 see the control hide while its parent is still visible.
                browser.Hide();
                Hide();
                if(explain)tray.ShowBalloonTip(3000,"Sona","Нажмите, чтобы вернуть плеер. Для выхода выберите «Выйти» в меню значка рядом с часами.",ToolTipIcon.Info);
            }
            base.OnFormClosing(e);
        }
        protected override void Dispose(bool disposing) {
            if(disposing) { disposingNow=true;RemoveWidget();idle.Dispose();guard.Dispose();brandFace?.Dispose();ReleaseTaskbar(); }
            if(disposing && tray!=null){tray.Visible=false;var popup=tray.ContextMenuStrip;tray.ContextMenuStrip=null;popup?.Dispose();if(commands!=popup)commands.Dispose();tray.Dispose();}
            base.Dispose(disposing);
        }
    }
}
