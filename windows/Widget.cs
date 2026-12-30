using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace Sona {
    sealed partial class Player {
        DeskStrip widget;
        void ToggleWidget() {
            tray.ContextMenuStrip?.Close();
            if(widget!=null){RemoveWidget();return;}
            if(!ready||full)return;
            if(mini)SetMini(false);
            widget=new DeskStrip(this);
            widget.Show();
        }
        void RemoveWidget() {
            var old=widget;
            widget=null;
            old?.Dispose();
        }

        // A pinned control strip is useful over a document or editor. It has
        // no browser, rendering loop or clock. The main window can stay hidden.
        sealed class DeskStrip : Form {
            readonly Player app;
            readonly Font face,info;
            readonly string file=Path.Combine(DataFolder,"widget.txt");
            public readonly Surface sound;
            public readonly Surface release;
            public readonly Surface listen;
            string heading="",caption="";
            int bar=-1, wheel;
            bool showingLevel;
            public void LevelChanged(){
                if(showingLevel)Sync();
            }
            void ChangeLevel(object sender, MouseEventArgs e){
                if(e is HandledMouseEventArgs handled)handled.Handled=true;
                if(!app.ready || ModifierKeys!=Keys.None)return;
                wheel+=e.Delta;
                int unit=SystemInformation.MouseWheelScrollDelta;
                int steps=Math.Max(-3,Math.Min(3,wheel/unit));
                wheel%=unit;
                if(steps==0)return;
                showingLevel=true;
                app.Send("volumeBy:"+(steps*4));
            }
            float S=>app.scale;
            int P(float n)=>app.Px(n);
            protected override bool ShowWithoutActivation=>true;
            protected override CreateParams CreateParams {
                get {
                    var value=base.CreateParams;
                    // Setting Form.TopMost makes SetVisibleCore focus the first
                    // button after ShowWithoutActivation. Create the HWND in
                    // the topmost band instead, with no activation at any step.
                    const int AlwaysOnTop=0x8, ToolWindow=0x80, NoActivate=0x08000000;
                    value.ExStyle|=AlwaysOnTop|ToolWindow|NoActivate;
                    return value;
                }
            }
            public DeskStrip(Player owner) {
                app=owner;
                Text="Sona";
                AccessibleName="Виджет Sona";
                AutoScaleMode=AutoScaleMode.None;
                DoubleBuffered=true;
                FormBorderStyle=FormBorderStyle.None;
                StartPosition=FormStartPosition.Manual;
                ShowInTaskbar=false;
                BackColor=Color.Black;
                face=Ink.Face(14*S,true);
                info=Ink.Face(12*S);
                ClientSize=app.Pixels(332,70);
                var area=Screen.FromPoint(Cursor.Position).WorkingArea;
                var point=new Point(area.Right-Width-P(18),area.Bottom-Height-P(18));
                try {
                    if(File.Exists(file))point=(Point)new PointConverter().ConvertFromInvariantString(File.ReadAllText(file));
                }catch(Exception){ /* Use the current screen if the saved point is invalid. */ }
                Location=Clamp(point);
                using(var shape=Ink.Rounded(new RectangleF(0,0,Width,Height),P(24)))
                    Region=new Region(shape);
                Surface Add(string icon,string label,int x,int d,Action action){
                    var b=new Surface(icon,label,action){BackColor=BackColor,ScaleFactor=S,IconSize=18,KeepPointerFocus=true};
                    b.SetBounds(P(x),(Height-P(d))/2,P(d),P(d));
                    Controls.Add(b);
                    return b;
                }
                listen=Add("play","Слушать",8,55,()=>app.play.PerformClick());
                listen.IconSize=19;
                listen.Primary=true;
                sound=Add("volume","Выключить звук",241,40,()=>app.mute.PerformClick());
                sound.MouseEnter+=(_,e)=>{showingLevel=true;Sync();};
                sound.MouseLeave+=(_,e)=>{wheel=0;showingLevel=false;Sync();};
                sound.MouseWheel+=ChangeLevel;
                release=Add("pinned","Открепить виджет",282,40,app.RemoveWidget);
                Sync();
            }
            public void Sync() {
                if(IsDisposed)return;
                listen.Enabled=sound.Enabled=app.ready;
                listen.Glyph=app.active?"pause":app.completed?"replay":"play";
                listen.AccessibleName=app.play.Text;
                sound.Glyph=app.silenced?"mute":"volume";
                sound.AccessibleName=app.mute.Text;
                heading=app.track.Length==0?"Sona":app.track;
                // Keep the actual frequency legible even in this narrow view.
                const string solfeggio="Тоны Сольфеджио · ";
                if(heading.StartsWith(solfeggio,StringComparison.OrdinalIgnoreCase))
                    heading="Сольфеджио · "+heading.Substring(solfeggio.Length);
                caption=!app.ready?"Открыть Sona":app.completed?"Сеанс завершён":app.active?"Играет":"На паузе";
                if(app.remaining>=0)caption=app.Digits()+"   ·   "+caption;
                if(app.silenced&&app.ready)caption=(app.remaining>=0?app.Digits()+"   ·   ":"")+(app.active?"Без звука":"Пауза · Без звука");
                if(showingLevel && app.ready)
                    caption=(app.remaining>=0?app.Digits()+"   ·   ":"")+"Громкость "+app.levelPercent+"%";
                bar=app.remaining>=0?app.progress:-1;
                AccessibleDescription=heading+". "+caption;
                Invalidate(new Rectangle(P(65),P(4),P(174),Height-P(8)));
            }
            protected override void OnPaint(PaintEventArgs e){
                base.OnPaint(e);
                var g=e.Graphics;
                g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                int x=P(72),w=P(161),y=bar<0?14:11;
                var f=TextFormatFlags.EndEllipsis|TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix|
                    TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine;
                TextRenderer.DrawText(g,heading,face,new Rectangle(x,P(y),w,P(21)),Color.White,f);
                TextRenderer.DrawText(g,caption,info,new Rectangle(x,P(y+21),w,P(19)),Ink.Grey(180),f);
                if(bar>=0) {
                    Ink.Fill(g,Ink.Grey(59),new RectangleF(x,P(55),w,P(2)),S);
                    if(bar>0)Ink.Fill(g,Ink.Grey(222),new RectangleF(x,P(55),Math.Max(1,w*bar/1000),P(2)),S);
                }
                using(var edge=Ink.Rounded(new RectangleF(.5f,.5f,Width-1,Height-1),P(24)))
                using(var line=new Pen(Ink.Grey(59),S))g.DrawPath(line,edge);
            }
            Point Clamp(Point point){
                var area=Screen.FromRectangle(new Rectangle(point,Size)).WorkingArea;
                return new Point(Math.Max(area.Left,Math.Min(area.Right-Width,point.X)),Math.Max(area.Top,Math.Min(area.Bottom-Height,point.Y)));
            }
            protected override void OnResizeEnd(EventArgs e) {
                base.OnResizeEnd(e);
                Location=Clamp(Location);
                try {
                    Directory.CreateDirectory(DataFolder);
                    File.WriteAllText(file,new PointConverter().ConvertToInvariantString(Location));
                }catch(IOException){}catch(UnauthorizedAccessException){}
            }
            protected override void WndProc(ref Message m) {
                if(m.Msg==0x21){m.Result=(IntPtr)3;return;} // Control playback without stealing focus.
                if(m.Msg==NcHitTest){m.Result=(IntPtr)2;return;} // Drag by the label or background.
                if(m.Msg==0xa3){app.Restore();return;}
                base.WndProc(ref m);
                if(m.Msg==0x7e && app!=null && !IsDisposed)Location=Clamp(Location);
            }
            protected override void OnFormClosed(FormClosedEventArgs e) {
                if(app.widget==this)app.widget=null;
                base.OnFormClosed(e);
            }
            protected override void Dispose(bool disposing) {
                if(disposing){face?.Dispose();info?.Dispose();}
                base.Dispose(disposing);
            }
        }
    }
}
