using System;
using System.Diagnostics;
using System.Windows.Forms;

namespace Sona {
    // The control keeps its real HWND, position and hit area. Only the ink
    // moves. Track the three changes independently so leaving the button
    // cannot interrupt a play/pause transition.
    sealed class Feedback : IDisposable {
        struct Channel {
            float from;
            long start;
            double duration;
            public float Value { get; private set; }
            public float Target { get; private set; }

            public void Move(float next, long now, double seconds, bool animate) {
                if(!animate) {
                    Value=Target=next;
                    return;
                }
                if(Target==next)return;
                from=Value;
                Target=next;
                start=now;
                duration=seconds*Stopwatch.Frequency;
            }
            public bool Advance(long now) {
                if(Value==Target)return false;
                var r=Math.Max(0,1-(now-start)/duration);
                Value=Target+(from-Target)*(float)(r*r*r);
                return Value!=Target;
            }
        }

        readonly Control control;
        Timer timer;
        Channel over, down, pause;
        public float Hover=>over.Value;
        public float Pressure=>down.Value;
        public float Playback=>pause.Value;
        public float Light=>Hover+(1-Hover)*Pressure;

        public Feedback(Control owner) { control=owner; }

        public void Set(bool hot,bool pressed,bool playing=false,bool animate=true) {
            if(control.IsDisposed||control.Disposing)return;
            bool move=animate&&control.IsHandleCreated&&control.Visible&&Ink.Motion;
            long now=Stopwatch.GetTimestamp();
            over.Move(hot?.73f:0,now,hot?.145:.195,move);
            down.Move(pressed?1:0,now,pressed?.085:.18,move);
            pause.Move(playing?1:0,now,.26,move);
            if(!move){
                timer?.Stop();
                control.Invalidate();
                return;
            }
            if(timer==null){
                timer=new Timer{Interval=15};
                timer.Tick+=Step;
            }
            timer.Start();
        }
        void Step(object sender,EventArgs e) {
            long now=Stopwatch.GetTimestamp();
            if(!(over.Advance(now) | down.Advance(now) | pause.Advance(now)))timer.Stop();
            control.Invalidate();
        }
        public void Dispose() { timer?.Dispose(); }
    }
}
