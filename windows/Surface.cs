using System;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

namespace Sona {
    // Real buttons keep the window accessible to keyboard and UI Automation.
    // No animation timer is kept running once the pointer has settled.
    sealed class Surface : Button {
        string glyph;
        public string Glyph {
            get=>glyph;
            set { if(glyph!=value){glyph=value;Invalidate();} }
        }
        public bool Primary, MaxTarget, KeepPointerFocus;
        public float IconSize=20;
        public float ScaleFactor=1;
        public Action<Graphics, float> DrawContent;
        Timer timer;
        bool down,hot;
        double level,from,target;
        long start;
        public Surface(string icon,string label,Action handler) {
            Glyph=icon;
            AccessibleName=label;
            FlatStyle=FlatStyle.Flat;
            FlatAppearance.BorderSize=0;
            BackColor=Color.Black;
            ForeColor=Color.White;
            DoubleBuffered=true;
            UseVisualStyleBackColor=false;
            Click+=(_,e)=>handler();
            SetStyle(ControlStyles.ResizeRedraw|ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer,true);
        }
        public void Hover(bool value) {
            if(hot==value)return;
            hot=value;
            Transition();
        }
        public void Press(bool value) {
            if(down==value)return;
            down=value;
            Transition();
        }
        protected override void WndProc(ref Message m) {
            // Let the top-level HWND advertise the native maximise hit target.
            if(MaxTarget && m.Msg==0x84){m.Result=(IntPtr)(-1);return;}
            // WM_MOUSEACTIVATE on the strip protects only the window.
            // WinForms also focuses each selectable button on mouse down.
            // Suppress that one request, keeping keyboard and UIA intact.
            if(KeepPointerFocus && (m.Msg==0x201 || m.Msg==0x203) && GetStyle(ControlStyles.Selectable)){
                SetStyle(ControlStyles.Selectable,false);
                try { base.WndProc(ref m); }
                finally { SetStyle(ControlStyles.Selectable,true); }
                return;
            }
            base.WndProc(ref m);
        }
        void Transition() {
            double next=!Enabled?0:down?1:hot?.78:0;
            if(next==target)return;
            from=level;target=next;start=Stopwatch.GetTimestamp();
            if(IsDisposed||Disposing||!Visible||down||!Ink.Motion){
                level=target;timer?.Stop();Invalidate();return;
            }
            if(timer==null){
                timer=new Timer{Interval=16};
                timer.Tick+=Step;
            }
            timer.Start();
        }
        void Step(object sender,EventArgs e) {
            double t=Math.Min(1,(Stopwatch.GetTimestamp()-start)/(Stopwatch.Frequency*(target>from?.105:.155)));
            level=target+(from-target)*(1-t)*(1-t);
            if(t>=1)timer.Stop();
            Invalidate();
        }
        protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);Hover(true);}
        protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);Hover(false);}
        protected override void OnMouseDown(MouseEventArgs e){base.OnMouseDown(e);if(e.Button==MouseButtons.Left)Press(true);}
        protected override void OnMouseUp(MouseEventArgs e){base.OnMouseUp(e);Press(false);}
        protected override void OnMouseCaptureChanged(EventArgs e) {base.OnMouseCaptureChanged(e);if(!Capture)Press(false);}
        protected override void OnVisibleChanged(EventArgs e){
            if(!Visible){timer?.Stop();hot=down=false;level=target=0;}
            base.OnVisibleChanged(e);
        }
        protected override void OnEnabledChanged(EventArgs e){
            if(!Enabled)hot=down=false;
            base.OnEnabledChanged(e);Transition();Invalidate();
        }
        protected override void OnPaint(PaintEventArgs e) {
            var g=e.Graphics;
            g.Clear(BackColor);
            g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            float cx=ClientSize.Width*.5f, cy=ClientSize.Height*.5f;
            float s=ScaleFactor;
            if(DrawContent!=null){DrawContent(g,(float)level);return;}
            var diameter=Math.Min(Height-4*s,Width-4*s);
            if(Primary||level>0){
                var c=Primary?Ink.Grey(!Enabled?89:252-(int)(level*38)):Ink.Grey(Math.Min(255,BackColor.R+(int)(42*level)));
                Ink.Fill(g,c,new RectangleF(cx-diameter/2,cy-diameter/2,diameter,diameter),diameter/2);
            }
            Ink.Symbol(g,Glyph,cx,cy,IconSize*s,Primary?Color.Black:!Enabled?Ink.Grey(92):Ink.Grey((int)(205+50*level)));
            if(Focused && ShowFocusCues) {
                using(var p=new Pen(Color.White,1.25f*s))
                    g.DrawEllipse(p,cx-diameter/2-.5f*s,cy-diameter/2-.5f*s,diameter+s,diameter+s);
            }
        }
        protected override void Dispose(bool disposing) {
            if(disposing)timer?.Dispose();
            base.Dispose(disposing);
        }
    }
}
