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
            if(ready && !disposingNow){
                if(!Background)browser.Focus();
                Send("reveal");
            }
        }
        void LoadingTimeout(object sender,EventArgs e){
            guard.Stop();
            if(!disposingNow && opening!=null)
                ShowRecovery("Загрузка заняла больше времени, чем обычно. Проверьте подключение и попробуйте ещё раз.",true);
        }

        sealed class Opening : Control {
            readonly Stopwatch time=new Stopwatch();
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
                    if(fadeAt<0 && !motion && elapsed>3100)tick.Stop();
                    else if(fadeAt<0 && (!motion || elapsed>760 && elapsed<3100))tick.Interval=120;
                    else if(fadeAt<0 && elapsed>3450)tick.Interval=50;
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
                // Begin at the first actual paint, not at control construction.
                // On a cold machine the runtime can take a while to initialise.
                if(!time.IsRunning)time.Start();
                Draw(e.Graphics,time.ElapsedMilliseconds,motion);
            }
            void Draw(Graphics g,long ms,bool animate) {
                double t=animate?Math.Min(ms/680d,1):1;
                double alpha=fadeAt<0?1:1-Math.Min(1,Math.Max(0,ms-fadeAt)/180d);
                double pose=t*t*(3-2*t);
                float x=Width*.5f,y=Height*.5f;
                Ink.Mark(g,x-74*s,y-23*s,46*s,Ink.Grey((int)(255*alpha)),pose);
                Ink.Word(g,x-6*s,y-s,word,Ink.Grey((int)(255*alpha*(animate?Math.Min(ms/320d,1):1))));
                if(ms>=3100) {
                    double appear=alpha*(animate?Math.Min(1,(ms-3100)/350d):1);
                    TextRenderer.DrawText(g,"Загружаем плеер",small,
                        new Rectangle(0,(int)(y+36*s),Width,(int)(28*s)),Ink.Grey((int)(158*appear)),TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.PreserveGraphicsTranslateTransform);
                    if(animate){
                        g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                        for(int i=-1;i<=1;i++){
                            double a=.5+.5*Math.Cos((ms-3100)*.004-i*1.05);
                            using(var b=new SolidBrush(Ink.Grey((int)((67+133*a)*appear))))
                                g.FillEllipse(b,x+(i*10-1.6f)*s,y+72*s,3.2f*s,3.2f*s);
                        }
                    }
                }
            }
#if SONA_SMOKE
            public void SavePoses() {
                System.IO.Directory.CreateDirectory("visual");
                using(var bitmap=new Bitmap((int)(310*s),(int)(158*s)))
                using(var g=Graphics.FromImage(bitmap)) {
                    g.TranslateTransform(bitmap.Width*.5f-Width*.5f,bitmap.Height*.5f-Height*.5f);
                    foreach(int ms in new[]{60,180,340,520,700,3550}) {
                        g.Clear(Color.Black);
                        Draw(g,ms,true);
                        bitmap.Save($"visual/intro-{ms:D4}.png",System.Drawing.Imaging.ImageFormat.Png);
                    }
                }
            }
#endif
            protected override void Dispose(bool disposing){
                if(disposing){tick.Dispose();word.Dispose();small.Dispose();}
                base.Dispose(disposing);
            }
        }
    }
}
