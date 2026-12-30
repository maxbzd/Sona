using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Sona {
    // The app has one volume control in the web player. The card sends
    // percent values through its existing input handler, with immediate
    // pointer feedback instead of waiting for the round-trip on every move.
    sealed class LevelControl : Control {
        readonly Action<int> change;
        readonly float scale;
        readonly Feedback feedback;
        int value, wheel;
        bool dragging, hot;
        public LevelControl(float s,Action<int> apply) {
            feedback=new Feedback(this);
            change=apply;
            scale=s;
            SetStyle(ControlStyles.UserPaint|ControlStyles.DoubleBuffer|ControlStyles.Selectable|
                ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer,true);
            AccessibleRole=AccessibleRole.Slider;
            AccessibleName="Громкость";
            TabStop=true;
            Cursor=Cursors.Hand;
        }
        public int Level=>value;
        public void Receive(int percent) {
            if(!dragging && value!=percent)Display(percent);
        }
        void Display(int percent) {
            value=percent;
            Invalidate();
            if(IsHandleCreated)AccessibilityNotifyClients(AccessibleEvents.ValueChange,-1);
        }
        void Apply(int percent) {
            int next=Math.Max(0,Math.Min(100,percent));
            if(!Enabled || next==value)return;
            Display(next);
            change(next);
        }
        int At(int x)=>(int)Math.Round(100d*(x-9*scale)/Math.Max(1,Width-18*scale));
        protected override void OnMouseDown(MouseEventArgs e) {
            base.OnMouseDown(e);
            if(e.Button!=MouseButtons.Left)return;
            Focus();
            Capture=dragging=true;
            feedback.Set(hot,true);
            Apply(At(e.X));
            Invalidate();
        }
        protected override void OnMouseMove(MouseEventArgs e) {
            base.OnMouseMove(e);
            if(dragging)Apply(At(e.X));
        }
        protected override void OnMouseUp(MouseEventArgs e) {
            if(dragging && e.Button==MouseButtons.Left){
                Apply(At(e.X));
                dragging=Capture=false;
                feedback.Set(hot,false);
                Invalidate();
            }
            base.OnMouseUp(e);
        }
        protected override void OnMouseCaptureChanged(EventArgs e) {
            if(!Capture){dragging=false;feedback.Set(hot,false);Invalidate();}
            base.OnMouseCaptureChanged(e);
        }
        protected override void OnMouseWheel(MouseEventArgs e) {
            wheel+=e.Delta;
            int ticks=wheel/SystemInformation.MouseWheelScrollDelta;
            wheel%=SystemInformation.MouseWheelScrollDelta;
            if(ticks!=0)Apply(value+ticks*4);
            if(e is HandledMouseEventArgs handled)handled.Handled=true;
        }
        protected override bool IsInputKey(Keys keyData) {
            return keyData==Keys.Left||keyData==Keys.Right||keyData==Keys.Up||keyData==Keys.Down||
                keyData==Keys.Home||keyData==Keys.End||base.IsInputKey(keyData);
        }
        protected override void OnKeyDown(KeyEventArgs e) {
            switch(e.KeyData){
                case Keys.Left: case Keys.Down: Apply(value-1);break;
                case Keys.Right: case Keys.Up: Apply(value+1);break;
                case Keys.Home: Apply(0);break;
                case Keys.End: Apply(100);break;
                default: base.OnKeyDown(e);return;
            }
            e.Handled=true;
        }
        protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);hot=true;feedback.Set(true,dragging);}
        protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);hot=false;wheel=0;feedback.Set(false,dragging);}
        protected override void OnGotFocus(EventArgs e){base.OnGotFocus(e);Invalidate();}
        protected override void OnLostFocus(EventArgs e){base.OnLostFocus(e);Invalidate();}
        protected override void OnVisibleChanged(EventArgs e) {
            if(!Visible){hot=dragging=false;wheel=0;feedback?.Set(false,false,animate:false);}
            base.OnVisibleChanged(e);
        }
        protected override void OnPaint(PaintEventArgs e){
            var g=e.Graphics;
            g.SmoothingMode=SmoothingMode.AntiAlias;
            float inset=9*scale,y=Height*.5f,w=Width-inset*2,x=inset+w*value/100;
            float radius=scale*(5+feedback.Hover*1.4f+feedback.Pressure);
            var solid=Ink.Grey(!Enabled?95:224+(int)(31*feedback.Light));
            Ink.Fill(g,Ink.Grey(72),new RectangleF(inset,y-1.5f*scale,w,3*scale),1.5f*scale);
            if(x>inset)Ink.Fill(g,solid,new RectangleF(inset,y-1.5f*scale,x-inset,3*scale),1.5f*scale);
            using(var brush=new SolidBrush(solid))g.FillEllipse(brush,x-radius,y-radius,radius*2,radius*2);
            if(Focused && ShowFocusCues)ControlPaint.DrawFocusRectangle(g,ClientRectangle,Color.White,BackColor);
        }
        protected override void Dispose(bool disposing) {
            if(disposing)feedback?.Dispose();
            base.Dispose(disposing);
        }
        protected override AccessibleObject CreateAccessibilityInstance()=>new Range(this);
        sealed class Range : ControlAccessibleObject {
            readonly LevelControl slider;
            public Range(LevelControl parent):base(parent){slider=parent;}
            public override string Value {
                get=>slider.value+"%";
                set{if(int.TryParse(value?.TrimEnd('%'),out int n) && n>=0 && n<=100)slider.Apply(n);}
            }
        }
    }
}
