using System;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

namespace Sona {
    sealed partial class Player {
        Opening opening;
        readonly Timer guard=new Timer {Interval=20000};
        bool painted;

        void BeginOpening() {
            painted=false;
            if(opening==null){
                opening=new Opening(scale,EndOpening);
                Controls.Add(opening);
                opening.BringToFront();
            }
            guard.Stop();
            guard.Start();
        }
        void FirstPaint(){
            if(!ready || !painted || recovery!=null)return;
            MarkLaunch("firstPaint");
            guard.Stop();
            if(opening!=null)opening.Finish(Background);
        }
        void EndOpening() {
            guard.Stop();
            if(opening==null)return;
            var cover=opening;
            opening=null;
            cover.Dispose();
            LayoutFrame();
            if(ready && !Background && !disposingNow){
                browser.Focus();
                Send("reveal");
            }
        }
        void LoadingTimeout(object sender,EventArgs e){
            guard.Stop();
            if(!disposingNow && opening!=null)
                ShowRecovery("Загрузка заняла больше времени, чем обычно. Проверьте подключение и попробуйте ещё раз.",true);
        }

        sealed class Opening : Control {
            readonly Stopwatch time=Stopwatch.StartNew();
            readonly Timer tick=new Timer {Interval=15};
            readonly Font word,small;
            readonly float s;
            readonly Action done;
            readonly bool motion=Ink.Motion;
            long fadeAt=-1;
            public Opening(float scale,Action finished) {
                s=scale;done=finished;
                BackColor=Color.Black;
                AccessibleName="Запуск Sona";
                AccessibleRole=AccessibleRole.StaticText;
                SetStyle(ControlStyles.UserPaint|ControlStyles.DoubleBuffer|ControlStyles.AllPaintingInWmPaint|
                    ControlStyles.ResizeRedraw|ControlStyles.OptimizedDoubleBuffer,true);
                Dock=DockStyle.Fill;
                TabStop=false;
                word=Ink.Face(17*s,true);
                small=Ink.Face(14*s);
                tick.Tick+=(_,e)=>{
                    if(fadeAt>=0 && time.ElapsedMilliseconds>=fadeAt+180){tick.Stop();done();return;}
                    long elapsed=time.ElapsedMilliseconds;
                    if(fadeAt<0 && elapsed>3650)tick.Stop();
                    else if(fadeAt<0 && elapsed>760 && elapsed<3100)tick.Interval=120;
                    else tick.Interval=15;
                    Invalidate(new Rectangle((Width-(int)(310*s))/2,(Height-(int)(128*s))/2,(int)(310*s),(int)(156*s)));
                };
                tick.Start();
            }
            public void Finish(bool hidden) {
                if(fadeAt>=0)return;
                if(hidden || !motion){done();return;}
                fadeAt=Math.Max(760,time.ElapsedMilliseconds);
                tick.Interval=15;
                tick.Start();
            }
            protected override void OnPaint(PaintEventArgs e) {
                base.OnPaint(e);
                long ms=time.ElapsedMilliseconds;
                double t=motion?Math.Min(ms/680d,1):1;
                double alpha=fadeAt<0?1:1-Math.Min(1,Math.Max(0,ms-fadeAt)/180d);
                double pose=1-Math.Pow(1-t,3);
                float x=Width*.5f,y=Height*.5f;
                Ink.Mark(e.Graphics,x-74*s,y-23*s,46*s,Ink.Grey((int)(255*alpha)),pose);
                Ink.Word(e.Graphics,x-6*s,y-s,word,Ink.Grey((int)(255*alpha*(motion?Math.Min(ms/320d,1):1))));
                if(ms>=3100) {
                    int gray=(int)(158*alpha*(motion?Math.Min(1,(ms-3100)/350d):1));
                    TextRenderer.DrawText(e.Graphics,"Загружаем плеер…",small,
                        new Rectangle(0,(int)(y+40*s),Width,(int)(28*s)),Ink.Grey(gray),TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
                }
            }
            protected override void Dispose(bool disposing){
                if(disposing){tick.Dispose();word.Dispose();small.Dispose();}
                base.Dispose(disposing);
            }
        }
    }
}
