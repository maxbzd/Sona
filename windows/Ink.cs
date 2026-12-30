using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Runtime.InteropServices;

namespace Sona {
    // The same paths are used at small sizes in the frame and in the flyout.
    static class Ink {
        public static Color Grey(int light) => Color.FromArgb(light,light,light);
        [DllImport("user32.dll",EntryPoint="SystemParametersInfoW")]
        static extern bool SystemParametersInfo(uint action,uint param,out bool value,uint flags);
        public static bool Motion {
            get {
                // Desktop animation is a different preference from menu fade.
                if(SystemInformation.HighContrast)return false;
                const uint GetClientAreaAnimation=0x1042;
                return SystemParametersInfo(GetClientAreaAnimation,0,out bool enabled,0)
                    ? enabled : SystemInformation.IsMenuAnimationEnabled;
            }
        }
        public static Font Face(float pixels, bool bold=false) =>
            new Font(bold?"Segoe UI Semibold":"Segoe UI",pixels,FontStyle.Regular,GraphicsUnit.Pixel);

        public static GraphicsPath Rounded(RectangleF r,float radius) {
            var path=new GraphicsPath();
            float d=Math.Min(radius*2,Math.Min(r.Width,r.Height));
            if(d<=0){path.AddRectangle(r);return path;}
            path.AddArc(r.Left,r.Top,d,d,180,90);
            path.AddArc(r.Right-d,r.Top,d,d,270,90);
            path.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);
            path.AddArc(r.Left,r.Bottom-d,d,d,90,90);
            path.CloseFigure();
            return path;
        }
        public static void Fill(Graphics g, Color color, RectangleF r,float radius) {
            using(var shape=Rounded(r,radius))
            using(var brush=new SolidBrush(color))g.FillPath(brush,shape);
        }
        // The three strokes of the actual Sona monogram. Reveal by distance so
        // frame pacing or a missed tick cannot change which point is reached.
        static PointF[] Curve(params float[] v) {
            var pts=new PointF[v.Length/2];
            for(int i=0;i<pts.Length;i++)pts[i]=new PointF(v[2*i],v[2*i+1]);
            using(var path=new GraphicsPath()) {
                path.AddBeziers(pts);
                path.Flatten(null,.03f);
                return path.PathPoints;
            }
        }
        static readonly PointF[][] mark={
            Curve(48,14,27,5,9,24,22,32,29,36,39,28,45,33,56,42,36,60,16,50),
            Curve(12,39,24,50,34,33,42,40),Curve(22,24,30,31,40,14,52,25)
        };
        static float Length(PointF a,PointF b) {
            float x=b.X-a.X,y=b.Y-a.Y;
            return (float)Math.Sqrt(x*x+y*y);
        }
        static void Stroke(Graphics g,Pen pen,PointF[] path,double fraction) {
            if(fraction>=1){g.DrawLines(pen,path);return;}
            if(fraction<=0)return;
            double left=0;
            for(int i=1;i<path.Length;i++)left+=Length(path[i-1],path[i]);
            left*=fraction;
            for(int i=1;i<path.Length;i++) {
                var a=path[i-1];var b=path[i];
                var d=Length(a,b);
                if(left<=d && d>0) {
                    var part=new PointF[i+1];
                    Array.Copy(path,part,i);
                    part[i]=new PointF(a.X+(float)(left/d)*(b.X-a.X),a.Y+(float)(left/d)*(b.Y-a.Y));
                    g.DrawLines(pen,part);
                    break;
                }
                left-=d;
            }
        }
        public static void Mark(Graphics g,float x,float y,float side,Color c,double phase=1) {
            var state=g.Save();
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.TranslateTransform(x,y);
            g.ScaleTransform(side/64,side/64);
            using(var pen=new Pen(c,side<36?4f:3.25f) {StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round}) {
                Stroke(g,pen,mark[0],phase);
                pen.Color=Color.FromArgb(c.A*3/4,c);
                Stroke(g,pen,mark[1],phase);
                Stroke(g,pen,mark[2],phase);
            }
            g.Restore(state);
        }
        public static void Word(Graphics g,float x,float cy,Font font,Color color) {
            using(var brush=new SolidBrush(color))
            using(var format=new StringFormat { Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center,FormatFlags=StringFormatFlags.NoWrap }) {
                foreach(char c in "SONA"){
                    g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                    g.DrawString(c.ToString(),font,brush,x,cy,format);
                    x+=font.Size*1.22f;
                }
            }
        }
        // The same two halves as the player. Overlap by one pixel at
        // rest to keep the filled triangle solid on low-DPI screens.
        public static void Playback(Graphics g,float cx,float cy,float side,Color color,float pause) {
            PointF Vertex(float x,float y,float u,float v) => new PointF(
                cx+(x+(u-x)*pause-.5f)*side,cy+(y+(v-y)*pause-.5f)*side);
            using(var brush=new SolidBrush(color)){
                g.FillPolygon(brush,new[]{
                    Vertex(.19f,.05f,.14f,.09f),Vertex(.58f,.26f,.39f,.09f),
                    Vertex(.58f,.74f,.39f,.91f),Vertex(.19f,.95f,.14f,.91f)});
                g.FillPolygon(brush,new[]{
                    Vertex(.54f,.24f,.61f,.09f),Vertex(.99f,.49f,.86f,.09f),
                    Vertex(.99f,.51f,.86f,.91f),Vertex(.54f,.76f,.61f,.91f)});
            }
        }
        public static void Symbol(Graphics g,string name,float cx,float cy,float side,Color color) {
            if(name=="mark"){Mark(g,cx-side/2,cy-side/2,side,color);return;}
            var state=g.Save();
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.TranslateTransform(cx-side/2,cy-side/2);
            g.ScaleTransform(side/24,side/24);
            using(var p=new Pen(color,1.55f) {StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round})
            using(var b=new SolidBrush(color)){
                void Line(float x1,float y1,float x2,float y2)=>g.DrawLine(p,x1,y1,x2,y2);
                void Lines(params int[] v) {
                    var points=new Point[v.Length/2];
                    for(int i=0;i<points.Length;i++)points[i]=new Point(v[2*i],v[2*i+1]);
                    g.DrawLines(p,points);
                }
                switch(name) {
                    case "close": Line(5,5,19,19);Line(19,5,5,19);break;
                    case "min": Line(4,12,20,12);break;
                    case "max": g.DrawRectangle(p,5,5,14,14);break;
                    case "restore": g.DrawRectangle(p,4,8,12,12);Lines(8,7,8,4,20,4,20,16,17,16);break;
                    case "replay": g.DrawArc(p,4,4,16,16,-140,291);Lines(6,2,6,8,12,8);break;
                    case "prev": Line(4,5,4,19);Lines(18,5,7,12,18,19,18,5);break;
                    case "next": Line(20,5,20,19);Lines(6,5,17,12,6,19,6,5);break;
                    case "mute":case "volume":
                        Lines(2,9,6,9,11,5,11,19,6,15,2,15,2,9);
                        if(name=="mute"){Line(15,9,21,15);Line(21,9,15,15);}
                        else {g.DrawArc(p,6,6,11,12,-48,96);g.DrawArc(p,2,2,19,20,-45,90);}
                        break;
                    case "pin":case "pinned":
                        if(name=="pin"){g.TranslateTransform(12,12);g.RotateTransform(34);g.TranslateTransform(-12,-12);}
                        if(name=="pinned")g.FillPolygon(b,new[]{new Point(7,4),new Point(17,4),new Point(17,11),new Point(20,15),new Point(4,15),new Point(7,11)});
                        Line(6,4,18,4);Lines(7,4,7,11,4,15,20,15,17,11,17,4);Line(12,15,12,22);break;
                    case "timer":g.DrawEllipse(p,3,3,18,18);Lines(12,7,12,12,16,14);break;
                    case "mini":g.DrawRectangle(p,2.5f,4.5f,19,15);g.DrawRectangle(p,11,11,7,5);break;
                    case "focus":
                        g.DrawBezier(p,2,12,7,3,17,3,22,12);g.DrawBezier(p,2,12,7,21,17,21,22,12);g.DrawEllipse(p,8.7f,8.7f,6.6f,6.6f);break;
                    case "full":Lines(8,4,4,4,4,8); Lines(16,4,20,4,20,8);Lines(4,16,4,20,8,20);Lines(16,20,20,20,20,16);break;
                    case "save": Line(12,3,12,15); Lines(7,10,12,15,17,10);Lines(3,15,3,20,21,20,21,15);break;
                    case "saved": Lines(5,11,10,16,20,6);break;
                    case "busy": g.DrawArc(p,4,4,16,16,-90,275);g.FillRectangle(b,9,9,6,6);break;
                    case "open": Lines(6,18,18,6,18,16);Line(18,6,8,6);break;
                    case "quit": Line(12,3,12,12); g.DrawArc(p,4,5,16,16,-54,288); break;
                }
            }
            g.Restore(state);
        }
    }
}
