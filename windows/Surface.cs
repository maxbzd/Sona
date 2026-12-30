using System;
using System.Drawing;
using System.Windows.Forms;

namespace Sona {
    // Real buttons keep the window accessible to keyboard and UI Automation.
    // No animation timer is kept running once the pointer has settled.
    sealed class Surface : Button {
        string glyph;
        public string Glyph {
            get=>glyph;
            set {
                if(glyph==value)return;
                bool morph=(glyph=="play" && value=="pause")||(glyph=="pause" && value=="play");
                glyph=value;
                Transition(morph);
                Invalidate();
            }
        }
        public bool Primary, MaxTarget, KeepPointerFocus;
        public float IconSize=20;
        public float ScaleFactor=1;
        public Action<Graphics, float> DrawContent;
        readonly Feedback feedback;
        bool down,hot;
        public Surface(string icon,string label,Action handler) {
            feedback=new Feedback(this);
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
        void Transition(bool animate=true) {
            feedback?.Set(Enabled&&hot,Enabled&&down,glyph=="pause",animate);
        }
        protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);Hover(true);}
        protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);Hover(false);}
        protected override void OnMouseDown(MouseEventArgs e){base.OnMouseDown(e);if(e.Button==MouseButtons.Left)Press(true);}
        protected override void OnMouseUp(MouseEventArgs e){base.OnMouseUp(e);Press(false);}
        protected override void OnMouseCaptureChanged(EventArgs e) {base.OnMouseCaptureChanged(e);if(!Capture)Press(false);}
        protected override void OnVisibleChanged(EventArgs e){
            if(!Visible){hot=down=false;Transition(false);}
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
            var level=feedback.Light;
            if(DrawContent!=null){DrawContent(g,level);return;}
            float inset=Primary?5:4;
            float baseSize=Math.Min(Height,Width)-inset*s;
            float diameter=baseSize*(1-.05f*feedback.Pressure)+(Primary?feedback.Hover*2*s:0);
            if(Primary||level>0){
                var c=Primary?Ink.Grey(!Enabled?89:255-(int)(level*12+feedback.Pressure*28)):Ink.Grey(Math.Min(255,BackColor.R+(int)(42*level)));
                Ink.Fill(g,c,new RectangleF(cx-diameter/2,cy-diameter/2,diameter,diameter),diameter/2);
            }
            var color=Primary?Color.Black:!Enabled?Ink.Grey(92):Ink.Grey((int)(205+50*level));
            float size=IconSize*s*(1-.065f*feedback.Pressure);
            if(Glyph=="play"||Glyph=="pause")Ink.Playback(g,cx,cy,size,color,feedback.Playback);
            else Ink.Symbol(g,Glyph,cx,cy,size,color);
            if(Focused && ShowFocusCues) {
                using(var p=new Pen(Color.White,1.25f*s))
                    g.DrawEllipse(p,cx-diameter/2-.5f*s,cy-diameter/2-.5f*s,diameter+s,diameter+s);
            }
        }
        protected override void Dispose(bool disposing) {
            if(disposing)feedback?.Dispose();
            base.Dispose(disposing);
        }
    }
}
