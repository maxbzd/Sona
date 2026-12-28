using System;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace Sona {
    static class Program {
        [STAThread]
        static void Main() {
            using (var signal = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\Sona.Player.1", out bool first)) {
                if (!first) { signal.Set(); return; }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                using (var player = new Player()) {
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
        readonly WebView2 browser = new WebView2 { Dock = DockStyle.Fill, DefaultBackgroundColor = Color.Black, AllowExternalDrop = false };
        readonly NotifyIcon tray;
        readonly ToolStripMenuItem play, compact;
        readonly ToolStripItem backMode, nextMode;
        bool exiting, mini, ready, tip, full;
        Rectangle previous, normal;
        FormWindowState was, beforeFull;
        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);
        public Player() {
            Text = "Sona";
            Icon = System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            BackColor = Color.Black;
            MinimumSize = new Size(340,320);
            Size = new Size(Math.Min(1180,Screen.PrimaryScreen.WorkingArea.Width),Math.Min(800,Screen.PrimaryScreen.WorkingArea.Height));
            StartPosition = FormStartPosition.CenterScreen;
            Controls.Add(browser);
            var menu = new ContextMenuStrip { ShowImageMargin = false };
            menu.Items.Add("Открыть Sona",null,(_,e)=>Restore());
            compact = new ToolStripMenuItem("Мини-плеер",null,(_,e)=>SetMini(!mini));
            menu.Items.Add(compact);
            menu.Items.Add(new ToolStripSeparator());
            play = new ToolStripMenuItem("Слушать",null,(_,e)=>Send("play"));
            menu.Items.Add(play);
            backMode = menu.Items.Add("Предыдущий режим",null,(_,e)=>Send("previousMode"));
            nextMode = menu.Items.Add("Следующий режим",null,(_,e)=>Send("followingMode"));
            menu.Items.Add("Включить или выключить звук",null,(_,e)=>Send("mute"));
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Выйти",null,(_,e)=>{exiting=true;Close();});
            tray = new NotifyIcon { Icon=Icon, Text="Sona", ContextMenuStrip=menu, Visible=true };
            tray.MouseClick+=(_,e)=>{if(e.Button==MouseButtons.Left)Restore();};
            Shown+=Initialize;
#if SONA_SMOKE
            Shown+=TestWindow;
#endif
        }
        protected override void OnHandleCreated(EventArgs e) {
            base.OnHandleCreated(e);
            int dark = 1;
            DwmSetWindowAttribute(Handle,20,ref dark,4);
        }
        public void Restore() {
            if(mini)SetMini(false);
            Show();
            if(WindowState==FormWindowState.Minimized)WindowState=FormWindowState.Normal;
            Activate();
        }
        void SetMini(bool value) {
            if(!ready || full || value==mini)return;
            Show();
            if(WindowState==FormWindowState.Minimized)WindowState=FormWindowState.Normal;
            mini=value;
            if(value) {
                was=WindowState;
                WindowState=FormWindowState.Normal;
                previous=Bounds;
                var area=Screen.FromControl(this).WorkingArea;
                var size=SizeFromClientSize(new Size(380,310));
                Bounds=new Rectangle(area.Right-size.Width-20,area.Bottom-size.Height-20,size.Width,size.Height);
            } else {Bounds=previous;WindowState=was;}
            TopMost=value;
            compact.Text=value?"Развернуть":"Мини-плеер";
            Send(value?"mini":"normal");
            Activate();
        }
        void FullScreen(bool on) {
            if(full==on)return;
            full=on;
            if(on) {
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
        }
        void Send(string command) {
            if(ready && browser.CoreWebView2.Source==Home)browser.CoreWebView2.PostWebMessageAsString(command);
        }
        async void Initialize(object sender,EventArgs e) {
            try {
                var folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Sona","Profile");
                var env=await CoreWebView2Environment.CreateAsync(null,folder);
                await browser.EnsureCoreWebView2Async(env);
                if(IsDisposed)return;
                var core=browser.CoreWebView2;
                core.Settings.AreDefaultContextMenusEnabled=false;
                core.Settings.AreDevToolsEnabled=false;
                core.Settings.IsStatusBarEnabled=false;
                core.Settings.IsZoomControlEnabled=false;
                core.Settings.AreBrowserAcceleratorKeysEnabled=false;
                core.Settings.AreHostObjectsAllowed=false;
                core.Settings.IsPasswordAutosaveEnabled=false;
                core.NewWindowRequested+=(_,args)=>args.Handled=true;
                core.PermissionRequested+=(_,args)=>args.State=CoreWebView2PermissionState.Deny;
                core.DownloadStarting+=(_,args)=>args.Cancel=true;
                core.NavigationStarting+=(_,args)=>{
                    if(args.Uri!=Home){args.Cancel=true;return;}
                    ready=false;
                };
                core.NavigationCompleted+=async (_,args)=>{
                    if(IsDisposed)return;
                    if(!args.IsSuccess){
                        if(MessageBox.Show(this,"Проверьте подключение. Для первого запуска Sona нужен интернет.",
                            "Sona",MessageBoxButtons.RetryCancel)==DialogResult.Retry)core.Navigate(Home);
                        else {exiting=true;Close();}
                        return;
                    }
                    if(core.Source!=Home)return;
                    try {
                        using(var reader=new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("Sona.bridge.js")))
                            await core.ExecuteScriptAsync(reader.ReadToEnd());
                        if(IsDisposed)return;
                        ready=true;
                        Send(mini?"mini":"normal");
                    }catch(Exception ex){if(!IsDisposed)MessageBox.Show(this,ex.Message,"Sona");}
                };
                core.ContainsFullScreenElementChanged+=(_,args)=>FullScreen(core.ContainsFullScreenElement);
                core.WebMessageReceived+=(_,args)=>{
                    if(args.Source!=Home || core.Source!=Home)return;
                    switch(args.WebMessageAsJson){
                        case "\"mini\"":SetMini(!mini);break;
                        case "\"locked\"":backMode.Enabled=nextMode.Enabled=false;break;
                        case "\"modes\"":backMode.Enabled=nextMode.Enabled=true;break;
                        case "\"playing\"":play.Text="Пауза";break;
                        case "\"paused\"":play.Text="Слушать";break;
                    }
                };
                core.Navigate(Home);
            } catch(Exception error) {
                if(IsDisposed)return;
                MessageBox.Show(this,"Не удалось запустить плеер. Проверьте наличие Microsoft Edge WebView2 Runtime.\n\n"+error.Message,"Sona");
                exiting=true;Close();
            }
        }
        protected override void OnFormClosing(FormClosingEventArgs e) {
            if(!exiting && e.CloseReason==CloseReason.UserClosing){
                e.Cancel=true;Hide();
                if(!tip){tip=true;tray.ShowBalloonTip(3000,"Sona","Плеер в трее. Чтобы закрыть его, выберите «Выйти».",ToolTipIcon.Info);}
            }
            base.OnFormClosing(e);
        }
        protected override void Dispose(bool disposing) {
            if(disposing && tray!=null){tray.Visible=false;tray.ContextMenuStrip?.Dispose();tray.Dispose();}
            base.Dispose(disposing);
        }
    }
}
