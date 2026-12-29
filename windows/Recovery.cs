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
            BeginOpening(!replace);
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
                    OpenPlayer(browser.CoreWebView2);
                } catch(COMException) { ShowRecovery(Stopped,true); }
                  catch(InvalidOperationException) { ShowRecovery(Stopped,true); }
            }
        }

        const string Stopped="Плеер остановился. Откройте его заново в этом окне.";
        const string Offline="Плеер не открылся. Проверьте подключение или повторите запуск.";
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
            var word=Ink.Face(17*scale,true);
            var body=Ink.Face(15*scale);
            var action=Ink.Face(15*scale,true);
            recovery.Disposed+=(_,e)=>{word.Dispose();body.Dispose();action.Dispose();};
            var logo=new Panel { AccessibleRole=AccessibleRole.Graphic,AccessibleName="Sona" };
            logo.Paint+=(_,e)=>{
                var x=logo.Width*.5f;
                Ink.Mark(e.Graphics,x-74*scale,1,46*scale,Color.White);
                Ink.Word(e.Graphics,x-6*scale,22*scale,word,Color.White);
            };
            var description=new Label { Text=message,Font=body,TextAlign=ContentAlignment.MiddleCenter,AutoSize=false,ForeColor=Ink.Grey(188) };
            Button Option(string name,bool primary,Action run) {
                if(SystemInformation.HighContrast){
                    var normal=new Button { Text=name,AutoSize=false,UseVisualStyleBackColor=true };
                    normal.Click+=(_,e)=>run();
                    return normal;
                }
                var key=new Surface("",name,run){Cursor=Cursors.Hand,Text=name};
                key.DrawContent=(g,level)=>{
                    var rect=new RectangleF(0,0,key.Width,key.Height);
                    var bg=primary?Ink.Grey(251-(int)(46*level)):Ink.Grey((int)(38*level));
                    var heading=primary?Color.Black:Ink.Grey(181+(int)(74*level));
                    if(key.Focused && ShowFocusCues){
                        Ink.Fill(g,Ink.Grey(151),rect,key.Height/2f);
                        rect.Inflate(-1*scale,-1*scale);
                        Ink.Fill(g,Color.Black,rect,key.Height/2f);
                    }
                    rect.Inflate(-2*scale,-2*scale);
                    Ink.Fill(g,bg,rect,key.Height/2f);
                    TextRenderer.DrawText(g,name,primary?action:body,key.ClientRectangle,heading,
                        TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine);
                };
                return key;
            }
            retry=Option("Повторить",true,RetryPage);
            var quit=Option("Выйти",false,()=>{exiting=true;Close();});
            recovery.Controls.AddRange(new Control[]{logo,description,retry,quit});
            var panel=recovery;
            void LayoutError() {
                int w=Math.Min(Pixels(356,0).Width,panel.ClientSize.Width-Pixels(32,0).Width);
                int x=(panel.ClientSize.Width-w)/2, y=(panel.ClientSize.Height-Pixels(0,228).Height)/2;
                logo.SetBounds(x,y,w,Pixels(0,48).Height);
                description.SetBounds(x,y+Pixels(0,54).Height,w,Pixels(0,64).Height);
                int width=Math.Min(w,Pixels(198,0).Width);
                int left=(panel.ClientSize.Width-width)/2;
                retry.SetBounds(left,y+Pixels(0,132).Height,width,Pixels(0,50).Height);
                quit.SetBounds(left,y+Pixels(0,186).Height,width,Pixels(0,42).Height);
            }
            panel.Resize+=(_,e)=>LayoutError();
            Controls.Add(panel);
            panel.BringToFront();
            LayoutError();
            retry.Focus();
        }
    }
}
