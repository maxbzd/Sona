using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Web.WebView2.WinForms;

namespace Sona {
    sealed partial class Player {
        Panel recovery;
        Button retry;
        bool recoverBrowser;
        ulong navigation;
        static WebView2 NewBrowser() => new WebView2 {
            Dock=DockStyle.Fill,DefaultBackgroundColor=Color.Black,AllowExternalDrop=false
        };
        void ResetPage() {
            ready=active=busy=locked=dialogOpen=quietView=hasDownloads=false;
            saved=false;
            LayoutFrame();
            ResetClock();
            track="";
            generation++;
            idle.Stop();
            UpdateTray();
        }
        void CloseRecovery() {
            recoverBrowser=false;
            if(recovery==null)return;
            var old=recovery;
            recovery=null;
            retry=null;
            old.Dispose();
        }
        void RetryPage() {
            bool replace=recoverBrowser;
            CloseRecovery();
            BeginOpening();
            if(replace) {
                var old=browser;
                browser=NewBrowser();
                old.Dispose();
                Controls.Add(browser);
                opening.BringToFront();
                Initialize(this,EventArgs.Empty);
            }else{
                try {
                    browser.Visible=!Background;
                    browser.CoreWebView2.Navigate(Home);
                } catch(COMException) { ShowRecovery(Stopped,true); }
                  catch(InvalidOperationException) { ShowRecovery(Stopped,true); }
            }
        }

        const string Stopped="Плеер остановился. Откройте его заново в этом окне.";
        const string Offline="Проверьте подключение к интернету. Оно нужно для первого запуска.";
        const string Unavailable="Не удалось загрузить страницу плеера. Попробуйте ещё раз.";
        // Native controls are created only on an error, even if the web page
        // returned HTTP 200 but could not initialise the player.
        void ShowRecovery(string message,bool replace=false) {
            if(disposingNow || exiting || IsDisposed)return;
            recoverBrowser|=replace;
            if(recovery!=null)return;
            ResetPage();
            if(full)FullScreen(false);
            EndOpening();
            browser.Hide();
            recovery=new Panel { Dock=DockStyle.Fill,BackColor=Color.Black,ForeColor=Color.White };
            var logo=new Label { Text="S O N A",TextAlign=ContentAlignment.MiddleCenter,AutoSize=false };
            var description=new Label { Text=message,TextAlign=ContentAlignment.MiddleCenter,AutoSize=false,ForeColor=Color.Silver };
            retry=new Button { Text="Повторить",FlatStyle=FlatStyle.Flat,BackColor=Color.White,ForeColor=Color.Black,Cursor=Cursors.Hand };
            var quit=new Button { Text="Выйти",FlatStyle=FlatStyle.Flat,ForeColor=Color.Silver,Cursor=Cursors.Hand };
            retry.FlatAppearance.BorderSize=quit.FlatAppearance.BorderSize=0;
            retry.FlatAppearance.MouseOverBackColor=Color.Gainsboro;
            quit.FlatAppearance.MouseOverBackColor=Color.FromArgb(28,28,28);
            retry.Click+=(_,e)=>RetryPage();
            quit.Click+=(_,e)=>{exiting=true;Close();};
            recovery.Controls.AddRange(new Control[]{logo,description,retry,quit});
            var panel=recovery;
            void LayoutError() {
                int w=Math.Min(Pixels(356,0).Width,panel.ClientSize.Width-Pixels(32,0).Width);
                int x=(panel.ClientSize.Width-w)/2, y=(panel.ClientSize.Height-Pixels(0,204).Height)/2;
                logo.SetBounds(x,y,w,Pixels(0,30).Height);
                description.SetBounds(x,y+Pixels(0,35).Height,w,Pixels(0,64).Height);
                int width=Math.Min(w,Pixels(198,0).Width);
                int left=(panel.ClientSize.Width-width)/2;
                retry.SetBounds(left,y+Pixels(0,116).Height,width,Pixels(0,42).Height);
                quit.SetBounds(left,y+Pixels(0,164).Height,width,Pixels(0,38).Height);
            }
            panel.Resize+=(_,e)=>LayoutError();
            Controls.Add(panel);
            panel.BringToFront();
            LayoutError();
            retry.Focus();
        }
    }
}
