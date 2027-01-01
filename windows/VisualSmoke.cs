#if SONA_SMOKE
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Sona {
    sealed partial class Player {
        [DllImport("user32.dll",CharSet=CharSet.Unicode)]
        static extern IntPtr SendMessage(IntPtr hwnd,int msg,IntPtr wp,IntPtr lp);
        [DllImport("user32.dll")]
        static extern IntPtr WindowFromPoint(Point point);
        [DllImport("user32.dll",ExactSpelling=true)]
        static extern int GetWindowLongW(IntPtr hwnd,int index);
        static void CheckStripWindow(DeskStrip strip) {
            const int ExStyle=-20, expected=0x8|0x80|0x08000000;
            var style=GetWindowLongW(strip.Handle,ExStyle);
            if((style & expected)!=expected)
                throw new Exception($"Missing topmost, tool or no-activate style {style:X8}");
            if(strip.ContainsFocus || Form.ActiveForm==strip)
                throw new Exception("Showing the widget took focus");
        }
        static void CheckPointer(Control target) {
            var center=target.PointToScreen(new Point(target.Width/2,target.Height/2));
            if(!target.Visible || !target.Enabled || WindowFromPoint(center)!=target.Handle)
                throw new Exception("Blocked pointer target "+target.AccessibleName+" at "+center);
        }
        // Exercise the button's mouse path, not just its managed Click
        // callback. A strip over a document must leave text focus in place.
        static void ClickStripButton(DeskStrip strip,Surface button) {
            CheckPointer(button);
            if(strip.ContainsFocus || Form.ActiveForm==strip)
                throw new Exception("Widget already had focus before press");
            var point=(IntPtr)(((button.Height/2)<<16)|(button.Width/2));
            const int mouseDown=0x201,mouseUp=0x202,activate=0x21,client=1;
            var response=SendMessage(button.Handle,activate,strip.Handle,(IntPtr)((mouseDown<<16)|client));
            if(response.ToInt32()!=3)throw new Exception("Widget tried to activate on press: "+response);
            SendMessage(button.Handle,mouseDown,(IntPtr)1,point);
            if(strip.ContainsFocus || Form.ActiveForm==strip)
                throw new Exception("Widget took input focus on mouse down");
            SendMessage(button.Handle,mouseUp,IntPtr.Zero,point);
            if(strip.ContainsFocus || Form.ActiveForm==strip)
                throw new Exception("Widget took input focus on mouse up");
            if(!button.CanSelect)throw new Exception("Lost widget button accessibility");
        }
        async Task CheckStripDuringTyping() {
            // Focus a separate editor owned only by the test. The tray menu
            // above has its own activation rules and is not an editor.
            using(var draft=new Form { Text="Typing test",ShowInTaskbar=false,
                StartPosition=FormStartPosition.CenterScreen,Size=Pixels(250,96) }) {
                var input=new TextBox { Text="Sona",Dock=DockStyle.Fill,Multiline=true };
                draft.Controls.Add(input);
                draft.Show();
                draft.Activate();
                input.Focus();
                await Until(()=>input.Focused,"test document focus");
                input.Select(1,2);
                bool lost=false;
                input.LostFocus+=(_,e)=>lost=true;
                // Detect even a brief loss of focus while creating a new
                // topmost window, as well as on subsequent input.
                widget.release.PerformClick();
                ToggleWidget();
                await Until(()=>widget?.Visible==true,"repin while typing");
                CheckStripWindow(widget);
                if(lost || !input.Focused)throw new Exception("Pinning interrupted typing");
                int volume=levelPercent;
                void Wheel(int delta)=>SendMessage(widget.sound.Handle,0x20a,(IntPtr)(delta<<16),IntPtr.Zero);
                Wheel(-60);Wheel(-60);Wheel(-120);
                await Until(()=>levelPercent==volume-8,"widget wheel burst");
                if(!widget.AccessibleDescription.Contains("Громкость "+(volume-8)+"%"))
                    throw new Exception("Missing volume feedback");
                if(!widget.AccessibleDescription.Contains(Digits()))
                    throw new Exception("Volume feedback obscured the timer");
                await Task.Delay(120);
                Snap(widget,"widget-volume");
                Wheel(240);
                await Until(()=>levelPercent==volume,"widget wheel restore");
                ClickStripButton(widget,widget.sound);
                await Until(()=>silenced && active,"widget mute");
                ClickStripButton(widget,widget.sound);
                await Until(()=>!silenced && active,"widget sound");
                ClickStripButton(widget,widget.listen);
                await Until(()=>!active,"widget pause");
                ClickStripButton(widget,widget.listen);
                await Until(()=>active,"widget resume");
                widget.release.PerformClick();
                if(lost || !input.Focused || input.SelectionStart!=1 || input.SelectionLength!=2)
                    throw new Exception("Widget disturbed the test document selection");
            }
        }
        // Only a clean, disposable CI profile. Capture the test window,
        // never the entire monitor. There is no capture code in a release.
        void Snap(Control window,string name) {
            Directory.CreateDirectory("visual");
            var bounds=window.RectangleToScreen(window.ClientRectangle);
            if(bounds.Width<=0 || bounds.Height<=0)throw new Exception("Invalid snapshot bounds "+name);
            using(var bitmap=new Bitmap(bounds.Width,bounds.Height))
            using(var g=Graphics.FromImage(bitmap)) {
                g.CopyFromScreen(bounds.Location,Point.Empty,bounds.Size);
                bitmap.Save(Path.Combine("visual",name+".png"),ImageFormat.Png);
            }
        }
        async Task CheckFrame() {
            if(!customFrame || FrameHeight<=0 || !badge.Visible || browser.Top!=FrameHeight)
                throw new Exception("Title bar geometry "+FrameHeight+" "+browser.Top);
            await Verify("document.documentElement.hasAttribute('data-frame') && !document.querySelector('.tools').offsetWidth");
            await Task.Delay(430);
            await Verify("Number(getComputedStyle(document.body).opacity)===1");
            Snap(this,"window");
            foreach(var button in new[]{badge,download,smallView,quiet,screenView,minimise,hideWindow})
                CheckPointer(button);
            int Hit(int x,int y){
                var p=PointToScreen(new Point(x,y));
                return SendMessage(Handle,0x84,IntPtr.Zero,(IntPtr)((p.Y<<16)|(p.X&65535))).ToInt32();
            }
            if(Hit(Px(158),Px(18))!=2 || Hit(Px(158),Px(1))!=12 ||
               Hit(maximise.Left+Px(12),Px(18))!=9)throw new Exception("Title bar hit targets");
            var start=Bounds;
            void TryMaximise(int x,int y) {
                SendMessage(Handle,NcClick,(IntPtr)MaxButton,IntPtr.Zero);
                if(!Capture || WindowState!=FormWindowState.Normal)throw new Exception("Maximised on mouse down");
                SendMessage(Handle,0x202,IntPtr.Zero,(IntPtr)((y<<16)|x));
            }
            TryMaximise(Px(14),Px(140));
            if(Capture || WindowState!=FormWindowState.Normal)throw new Exception("Drag away from maximise");
            TryMaximise(maximise.Left+Px(12),Px(18));
            await Until(()=>WindowState==FormWindowState.Maximized,"maximise");
            await Task.Delay(270);
            Snap(this,"maximised");
            maximise.PerformClick();
            await Until(()=>WindowState==FormWindowState.Normal,"restore");
            if(Bounds!=start)throw new Exception($"Maximise changed placement {start} to {Bounds}");
            quiet.PerformClick();
            await Until(()=>quietView,"hide UI");
            await Verify("document.body.classList.contains('cinema')");
            await browser.CoreWebView2.ExecuteScriptAsync("document.querySelector('#restore').click()");
            await Until(()=>!quietView,"restore UI");
            screenView.PerformClick();
            await Until(()=>full && Padding.Top==0,"full screen");
            await Verify("document.documentElement.hasAttribute('data-hostfull')");
            await browser.CoreWebView2.ExecuteScriptAsync("document.querySelector('#full').click()");
            await Until(()=>!full && Padding.Top>0,"exit full screen");
            await Verify("!!document.querySelector('#saveSounds')");
            await Until(()=>download.Visible,"offline button");
            download.PerformClick();
            await Until(()=>dialogOpen && !compact.Enabled && !smallView.Enabled,"modal lock");
            await Verify("!!document.querySelector('dialog[open] .soundPack') && !document.querySelector('.getApp')");
            await Verify("!!navigator.serviceWorker.controller && !!document.querySelector('.soundBytes')?.textContent");
            SetMini(true);
            if(mini)throw new Exception("Modal lost to tray mini");
            await browser.CoreWebView2.ExecuteScriptAsync("document.querySelector('#close').click()");
            await Until(()=>!dialogOpen && compact.Enabled,"modal closed");
            var size=Size;
            Size=MinimumSize;
            await Task.Delay(410);
            if(badge.Bounds.IntersectsWith(download.Bounds)&&badge.Visible)throw new Exception("Narrow frame overlap");
            Snap(this,"minimum");
            foreach(var button in new[]{download,smallView,quiet,screenView,minimise,hideWindow})
                CheckPointer(button);
            Size=size;
            await Task.Delay(200);
        }
        [DllImport("dwmapi.dll")]
        static extern int DwmFlush();

        void CheckSlowInk(Opening cover,string name) {
            var key=cover.Restart;
            if(!cover.ClientRectangle.Contains(key.Bounds) || cover.Height-key.Bottom<Px(36))
                throw new Exception("Clipped launch controls");
            CheckPointer(key);
            DwmFlush();
            Snap(this,name);
            var box=RectangleToClient(key.RectangleToScreen(key.ClientRectangle));
            using(var frame=new Bitmap(Path.Combine("visual",name+".png"))) {
                // Distinguish the label from the outline. Also check the
                // wordmark and status separately to catch missing layers.
                int Ink(int from,int to,int margin) {
                    int light=0;
                    for(int y=box.Top+Px(from);y<box.Top+Px(to);y++)
                        for(int x=box.Left+Px(margin);x<box.Right-Px(margin);x++)
                            if(frame.GetPixel(x,y).R>=112)light++;
                    return light;
                }
                if(Ink(-115,-59,0)<70 || Ink(-52,-21,0)<50 || Ink(8,36,16)<55)
                    throw new Exception("Incomplete launch presentation in "+name);
            }
        }
        static void CheckPlayInk(Bitmap frame, Surface button) {
            // Test the presented pixels. A clickable child HWND can still
            // show the player behind it if it missed the first composition.
            var r=button.Bounds;
            int light=0;
            for(int y=r.Top;y<r.Bottom;y++)
                for(int x=r.Left;x<r.Right;x++)
                    if(frame.GetPixel(x,y).R>=180)light++;
            if(light<r.Width*r.Height/3)throw new Exception("Incomplete play button in tray capture: "+light);
        }
        async Task CheckFlyout(string name,bool interact) {
            var menu=tray.ContextMenuStrip;
            menu.Show(PointToScreen(new Point(25,45)));
            await Until(()=>card!=null && card.Visible && menu.Visible,"tray control surface");
            DwmFlush();
            Snap(menu,name+"-opening");
            await Task.Delay(190);
            DwmFlush();
            Snap(menu,name);
            var playButton=card.Controls.OfType<Surface>().Single(b=>b.Primary);
            foreach(string state in new[]{name+"-opening",name})
                using(var frame=new Bitmap(Path.Combine("visual",state+".png")))CheckPlayInk(frame,playButton);
            if(card.Location!=Point.Empty || card.Width!=menu.Width || menu.Height-card.Height!=1)
                throw new Exception($"Tray clipped: {card.Bounds} in {menu.ClientRectangle}");
            if(interact) {
                foreach(Control c in card.Controls)if(c.Enabled&&c.Visible)CheckPointer(c);
                foreach(Control c in card.Controls){
                    var b=c as Surface;
                    if(b?.Glyph=="volume"){b.PerformClick();break;}
                }
                await Until(()=>silenced,"tray mute");
                if(!menu.Visible)throw new Exception("Volume dismissed tray");
                await Until(()=>card.level.Level==0,"volume slider mute");
                mute.PerformClick();
                await Until(()=>!silenced && card.level.Level>0,"tray sound");
                var slider=card.level;
                var initial=slider.Level;
                void Pointer(int msg,int x){
                    SendMessage(slider.Handle,msg,(IntPtr)(msg==0x202?0:1),(IntPtr)((slider.Height/2<<16)|x));
                }
                Pointer(0x201,Px(30));
                Pointer(0x200,slider.Width/2);
                Pointer(0x202,slider.Width/2);
                await Until(()=>levelPercent==50 && slider.Level==50,"volume pointer");
                await Verify("level===0.5 && document.querySelector('#vol').value==='50'");
                await browser.CoreWebView2.ExecuteScriptAsync("setVolume(0.31)");
                await Until(()=>slider.Level==31,"volume from player");
                Snap(menu,"volume");
                SendMessage(slider.Handle,0x20a,(IntPtr)(120<<16),IntPtr.Zero);
                await Until(()=>slider.Level==35 && levelPercent==35,"volume wheel");
                slider.AccessibilityObject.Value=initial+"%";
                await Until(()=>levelPercent==initial,"volume accessibility");
                if(!menu.Visible)throw new Exception("Changing level dismissed the tray");
            }
            menu.Close();
        }
    }
}
#endif
