using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Sona {
    sealed partial class Player {
        // Keep the real sizeable HWND. Let DWM own the shadow, keyboard
        // system menu, Snap and the bounds of a maximised window.
        readonly bool customFrame=!SystemInformation.HighContrast;
        Surface badge, minimise, maximise, hideWindow, download, smallView, screenView, quiet;
        Font brandFace;
        bool dialogOpen, quietView, hasDownloads, hotMax, maxPressed;
        bool framed => customFrame && !full;
        int Px(float n)=>(int)Math.Round(n*scale);
        int FrameHeight=>!framed?0:Px(mini?36:50);
        const int NcHitTest=0x84, NcMove=0xa0, NcClick=0xa1, NcLeave=0x2a2, MaxButton=9;
        [StructLayout(LayoutKind.Sequential)]
        struct Tracking {public int Size,Flags; public IntPtr Window; public int Time;}
        [DllImport("user32.dll")]
        static extern bool TrackMouseEvent(ref Tracking data);
        [DllImport("user32.dll")]
        static extern int GetSystemMetrics(int metric);
        // WinForms stores ClientSize when a window minimises or maximises.
        // Our top edge already contains the caption; adding the system caption
        // a second time would grow the window with each restore.
        protected override Size SizeFromClientSize(Size clientSize) {
            var size=base.SizeFromClientSize(clientSize);
            if(framed)size.Height=clientSize.Height+(size.Width-clientSize.Width)/2;
            return size;
        }
        // Framework 4.8 also has an internal restore path which calls
        // AdjustWindowRect directly, bypassing the public sizing override.
        // Only discard that exact redundant resize inside WM_WINDOWPOSCHANGED.
        int positionChange;
        Size normalSize,normalClient;
        bool restorePending;
        protected override void SetBoundsCore(int x,int y,int width,int height,BoundsSpecified specified){
            if(framed && restorePending && (specified & BoundsSpecified.Height)!=0 &&
               width==normalSize.Width && height==base.SizeFromClientSize(normalClient).Height)
                height=normalSize.Height;
            base.SetBoundsCore(x,y,width,height,specified);
        }
        void BuildFrame() {
            if(!customFrame)return;
            brandFace=Ink.Face(12.5f*scale,true);
            Surface Add(string icon,string label,Action click,float size=20) {
                var btn=new Surface(icon,label,click){IconSize=size,ScaleFactor=scale};
                Controls.Add(btn);
                btn.BringToFront();
                return btn;
            }
            badge=Add("mark","Управление Sona",()=>{
                if(tray?.ContextMenuStrip==null)return;
                tray.ContextMenuStrip.Show(badge,new Point(0,badge.Height+Px(4)));
            });
            badge.DrawContent=(g,level)=>{
                float y=badge.Height*.5f;
                var color=Ink.Grey(224+(int)(31*level));
                if(level>0)Ink.Fill(g,Ink.Grey((int)(35*level)),new RectangleF(0,1,badge.Width,badge.Height-2),y);
                Ink.Mark(g,Px(7),y-14*scale,28*scale,color);
                if(badge.Width>=Px(90))Ink.Word(g,43*scale,y-.5f*scale,brandFace,color);
                if(badge.Focused&&ShowFocusCues)
                    ControlPaint.DrawFocusRectangle(g,badge.ClientRectangle,Color.White,Color.Black);
            };
            download=Add("save","Звуки без интернета",()=>Send("downloads"));
            smallView=Add("mini","Мини-плеер",()=>SetMini(true));
            quiet=Add("focus","Скрыть интерфейс",()=>Send("cinema"));
            screenView=Add("full","На весь экран",()=>FullScreen(true));
            minimise=Add("min","Свернуть",()=>WindowState=FormWindowState.Minimized,16);
            maximise=Add("max","Развернуть",ToggleMax,16);
            maximise.MaxTarget=true;
            hideWindow=Add("close","Скрыть в трей",Close,16);
            LayoutFrame();
        }
        void ToggleMax(){
            WindowState=WindowState==FormWindowState.Maximized?FormWindowState.Normal:FormWindowState.Maximized;
        }
        void LayoutFrame(){
            if(badge==null || disposingNow || WindowState==FormWindowState.Minimized)return;
            int height=FrameHeight;
            if(Padding.Top!=height)Padding=new Padding(0,height,0,0);
            bool actions=framed&&!mini&&ready&&!quietView&&recovery==null&&opening==null;
            bool narrow=ClientSize.Width<Px(464);
            int cell=Px(narrow?36:44),size=Px(mini?30:36);
            int top=(height-size)/2, right=ClientSize.Width-Px(6);
            void Place(Surface key,bool show,bool enabled=true) {
                key.Visible=show;
                if(!show)return;
                key.Enabled=enabled;
                right-=cell;
                key.SetBounds(right+(cell-size)/2,top,size,size);
            }
            bool large=WindowState==FormWindowState.Maximized;
            maximise.Glyph=large?"restore":"max";
            maximise.AccessibleName=large?"Восстановить":"Развернуть";
            Place(hideWindow,framed);
            Place(maximise,framed);
            Place(minimise,framed);
            right-=Px(narrow?4:22);
            Place(screenView,actions,!dialogOpen);
            Place(quiet,actions,!dialogOpen);
            Place(smallView,actions,!dialogOpen);
            Place(download,actions&&hasDownloads,!dialogOpen);
            badge.Visible=framed&&ready&&opening==null&&!quietView&&right>=Px(48);
            badge.SetBounds(Px(7),top,right>=Px(120)?Px(107):Px(40),size);
            if(!framed)maximise.Hover(false);
            Invalidate(new Rectangle(0,0,ClientSize.Width,height));
        }
        protected override void OnResize(EventArgs e) {
            base.OnResize(e);
            LayoutFrame();
        }
        protected override void OnPaint(PaintEventArgs e) {
            base.OnPaint(e);
            if(screenView==null||!screenView.Visible||ClientSize.Width<Px(464))return;
            var x=(screenView.Right+minimise.Left)/2;
            using(var p=new Pen(Ink.Grey(48),scale))e.Graphics.DrawLine(p,x,Px(17),x,Px(33));
        }
        bool FrameEvent(ref Message m) {
            if(!framed || disposingNow)return false;
            if(m.Msg==0x47) {
                positionChange++;
                try {base.WndProc(ref m);}
                finally {positionChange--;}
                if(positionChange==0 && !disposingNow){
                    if(WindowState==FormWindowState.Normal) {
                        if(restorePending && Width==normalSize.Width && Height!=normalSize.Height &&
                           Height==base.SizeFromClientSize(normalClient).Height) {
                            restorePending=false;
                            Height=normalSize.Height;
                        }
                        normalSize=Size;
                        normalClient=ClientSize;
                        restorePending=false;
                    }else restorePending=!normalSize.IsEmpty;
                }
                return true;
            }
            if(m.Msg==0x83 && m.WParam!=IntPtr.Zero) { // WM_NCCALCSIZE
                int top=Marshal.ReadInt32(m.LParam,4);
                base.WndProc(ref m);
                int border=WindowState==FormWindowState.Maximized?GetSystemMetrics(33)+GetSystemMetrics(92):0;
                Marshal.WriteInt32(m.LParam,4,top+border);
                m.Result=IntPtr.Zero;
                return true;
            }
            if(m.Msg==NcHitTest && maximise!=null) {
                long pos=m.LParam.ToInt64();
                var pt=PointToClient(new Point((short)pos,(short)(pos>>16)));
                if(pt.Y>=0 && pt.Y<FrameHeight && pt.X>=0 && pt.X<ClientSize.Width) {
                    if(WindowState!=FormWindowState.Maximized && pt.Y<Px(5))
                        m.Result=(IntPtr)(pt.X<Px(9)?13:pt.X>=ClientSize.Width-Px(9)?14:12);
                    else m.Result=(IntPtr)(maximise.Bounds.Contains(pt)?MaxButton:2);
                    return true;
                }
            }
            if(m.Msg==NcMove && maximise!=null) {
                bool over=m.WParam.ToInt32()==MaxButton;
                if(over!=hotMax){
                    hotMax=over;
                    maximise.Hover(over);
                    if(over) {
                        var tracking=new Tracking{Size=Marshal.SizeOf(typeof(Tracking)),Window=Handle,Flags=0x12};
                        TrackMouseEvent(ref tracking);
                    }
                }
            }
            if(m.Msg==NcLeave && hotMax){hotMax=false;maximise.Hover(false);}
            // Windows still sees HTMAXBUTTON for Snap. Like a normal button,
            // a drag away from the caption cancels the click on release.
            if(m.Msg==NcClick && m.WParam.ToInt32()==MaxButton) {
                maxPressed=true;
                Capture=true;
                maximise.Press(true);
                m.Result=IntPtr.Zero;
                return true;
            }
            if(maxPressed && (m.Msg==0x200 || m.Msg==0x202)) {
                long pos=m.LParam.ToInt64();
                bool inside=maximise.Bounds.Contains((short)pos,(short)(pos>>16));
                hotMax=inside;
                maximise.Hover(inside);
                if(m.Msg==0x202) {
                    maxPressed=false;
                    maximise.Press(false);
                    Capture=false;
                    if(inside)maximise.PerformClick();
                }else maximise.Press(inside);
                m.Result=IntPtr.Zero;
                return true;
            }
            if(maxPressed && (m.Msg==0x215 || m.Msg==0x1f)){
                hotMax=maxPressed=false;
                maximise.Hover(false);
                maximise.Press(false);
            }
            return false;
        }
    }
}
