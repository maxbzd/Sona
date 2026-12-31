using System;
using System.Drawing;
using System.Windows.Forms;

namespace Sona {
    sealed partial class Player {
        readonly ContextMenuStrip commands;
        NowPlaying card;
        bool silenced;
        int levelPercent=100;
        // The menu class reapplies its stock text/icon gutters during each
        // layout. A single control host must own every pixel, also at 150%.
        sealed class CardPopup : ContextMenuStrip {
            protected override Padding DefaultPadding=>Padding.Empty;
        }
        ContextMenuStrip BuildFlyout() {
            if(SystemInformation.HighContrast)return commands;
            card=new NowPlaying(this);
            var popup=new CardPopup {
                AutoSize=false,ShowImageMargin=false,ShowCheckMargin=false,
                Padding=Padding.Empty,Margin=Padding.Empty,BackColor=card.BackColor,
                Renderer=new ToolStripProfessionalRenderer(new MenuColors()){RoundedEdges=false},
                Size=new Size(card.Width,card.Height+1),AccessibleName="Управление Sona"
            };
            var host=new ToolStripControlHost(card){
                Margin=Padding.Empty,Padding=Padding.Empty,AutoSize=false,Size=card.Size
            };
            popup.Items.Add(host);
            popup.Opening+=(_,e)=>{
                card.Sync();
                // Contains(x, Bottom) is exclusive in the Framework menu
                // layout. The last coordinate must lie inside the menu.
                popup.Size=new Size(card.Width,card.Height+1);
                // Keep all corners black even without Windows 11 DWM rounding.
                using(var shape=Ink.Rounded(new RectangleF(0,0,card.Width,card.Height),Px(22))){
                    var old=popup.Region;
                    popup.Region=new Region(shape);
                    old?.Dispose();
                }
            };
            popup.Opened+=(_,e)=>card.Present();
            popup.PreviewKeyDown+=(_,e)=>{if(e.KeyCode==Keys.Tab)e.IsInputKey=true;};
            return popup;
        }

        sealed class NowPlaying : UserControl {
            readonly Player app;
            readonly Surface pin,power,volume,back,listen,next,clock,small,show;
            readonly Font brand,title,desc,label;
            public readonly LevelControl level;
            readonly float s;
            string heading="",status="",remainingText="";
            int ratio=-1;
            int P(float n)=>(int)Math.Round(n*s);
            public NowPlaying(Player owner) {
                app=owner;s=owner.scale;
                AutoScaleMode=AutoScaleMode.None;
                BackColor=Color.Black;
                Size=new Size(P(324),P(282));
                DoubleBuffered=true;
                AccessibleName="Плеер Sona";
                brand=Ink.Face(11*s,true);
                title=Ink.Face(20*s,true);
                desc=Ink.Face(13*s);
                label=Ink.Face(13.5f*s,true);
                Surface Add(string glyph,string text,int x,int y,int w,int h,Action click,float icon=20){
                    var b=new Surface(glyph,text,click){ScaleFactor=s,IconSize=icon,BackColor=BackColor};
                    b.SetBounds(P(x),P(y),P(w),P(h));
                    Controls.Add(b);
                    return b;
                }
                void Dismiss()=>app.tray.ContextMenuStrip.Close();
                back=Add("prev","Предыдущий режим",69,122,42,42,()=>app.backMode.PerformClick());
                listen=Add("play","Слушать",134,115,56,56,()=>app.play.PerformClick(),19);
                listen.Primary=true;
                next=Add("next","Следующий режим",213,122,42,42,()=>app.nextMode.PerformClick());
                volume=Add("volume","Выключить звук",12,172,42,42,()=>app.mute.PerformClick());
                level=new LevelControl(s,n=>app.Send("volume:"+n)){BackColor=BackColor};
                level.SetBounds(P(54),P(174),P(216),P(38));
                Controls.Add(level);
                clock=Add("timer","Таймер",270,172,42,42,()=>{Dismiss();app.OpenDetails();});
                small=Add("mini","Мини-плеер",10,230,148,42,()=>{Dismiss();app.SetMini(!app.mini);});
                small.DrawContent=(g,h)=>TextButton(g,small,app.mini?"Развернуть":"Мини-плеер",h);
                show=Add("open","Открыть Sona",166,230,148,42,()=>{Dismiss();app.Restore();});
                show.DrawContent=(g,h)=>TextButton(g,show,"Открыть",h);
                pin=Add("pin","Закрепить виджет",187,6,38,38,app.ToggleWidget,17);
                power=Add("quit","Выйти из Sona",227,6,87,38,()=>{
                    Dismiss();
                    app.exiting=true;
                    app.Close();
                });
                power.DrawContent=(g,h)=>TextButton(g,power,"Выйти",h);
                foreach(Control c in Controls)c.PreviewKeyDown+=(_,e)=>{
                    if(e.KeyCode==Keys.Tab || e.KeyCode==Keys.Right || e.KeyCode==Keys.Left)e.IsInputKey=true;
                };
            }
            public void Present() {
                if(listen.Enabled)listen.Focus();else show.Focus();
                // A ToolStrip host clips its native child windows. With a
                // busy WebView behind it, WM_PAINT for the buttons may lose
                // the first frame to the parent's background. Flush the
                // pending paint for the entire small card on show only.
                Invalidate(true);
                Update();
                foreach(Control child in Controls)if(child.Visible)child.Update();
            }
            protected override bool ProcessCmdKey(ref Message msg,Keys keys){
                if(keys==Keys.Escape){app.tray.ContextMenuStrip.Close();return true;}
                if(keys==Keys.Tab || keys==(Keys.Tab|Keys.Shift) || keys==Keys.Right || keys==Keys.Left) {
                    SelectNextControl(ActiveControl,keys==Keys.Tab||keys==Keys.Right,true,true,true);return true;
                }
                return base.ProcessCmdKey(ref msg,keys);
            }
            void TextButton(Graphics g,Surface b,string text,float hover) {
                int half=b.Height/2;
                var rect=b.ClientRectangle;
                var c=!b.Enabled?Ink.Grey(92):Ink.Grey((b==power?175:217)+(int)(38*hover));
                if(hover>0)Ink.Fill(g,Ink.Grey((int)(42*hover)),rect,half);
                int icon=b==power?P(16):P(19),gap=P(9);
                var face=b==power?desc:label;
                var flags=TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix|TextFormatFlags.NoPadding;
                var width=TextRenderer.MeasureText(g,text,face,rect.Size,flags).Width;
                var start=Math.Max(0,(b.Width-width-icon-gap)/2);
                Ink.Symbol(g,b.Glyph,start+icon*.5f,half,icon,c);
                int left=start+icon+gap;
                TextRenderer.DrawText(g,text,face,new Rectangle(left,0,b.Width-left,b.Height),c,flags);
                if(b.Focused&&ShowFocusCues)ControlPaint.DrawFocusRectangle(g,rect,Color.White,BackColor);
            }
            public void Sync() {
                pin.Enabled=app.ready&&!app.full;
                pin.Glyph=app.widget==null?"pin":"pinned";
                pin.AccessibleName=app.widget==null?"Закрепить виджет":"Открепить виджет";
                volume.Glyph=app.silenced?"mute":"volume";
                volume.AccessibleName=app.mute.Text;
                listen.Glyph=app.active?"pause":app.completed?"replay":"play";
                listen.AccessibleName=app.play.Text;
                small.AccessibleName=app.compact.Text;
                clock.AccessibleName=app.details.Text;
                level.Enabled=volume.Enabled=listen.Enabled=app.ready;
                level.Receive(app.levelPercent);
                clock.Enabled=app.ready&&!app.dialogOpen;
                back.Enabled=next.Enabled=app.nextMode.Enabled;
                small.Enabled=app.compact.Enabled;
                heading=!app.ready?(app.recovery==null?"Открываем Sona":"Sona"):(app.track.Length>0?app.track:"Sona");
                status=!app.ready?(app.recovery==null?"Загрузка…":"Требуется подключение"):
                    app.completed?"Сеанс завершён":app.active?"Играет":"На паузе";
                if(app.silenced && app.ready)status+="  ·  Без звука";
                remainingText=app.remaining>=0?app.Digits():"";
                ratio=app.remaining>=0?app.progress:-1;
                AccessibleDescription=heading+" · "+status+" "+remainingText;
                Invalidate();
                small.Invalidate();
            }
            protected override void OnPaint(PaintEventArgs e){
                base.OnPaint(e);
                var g=e.Graphics;
                g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                Ink.Mark(g,P(17),P(12),P(26),Color.White);
                Ink.Word(g,P(52),P(25),brand,Ink.Grey(223));
                var flags=TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix|TextFormatFlags.NoPadding|TextFormatFlags.EndEllipsis;
                TextRenderer.DrawText(g,heading,title,new Rectangle(P(22),P(47),P(280),P(30)),Color.White,flags);
                TextRenderer.DrawText(g,status,desc,new Rectangle(P(23),P(75),P(196),P(23)),Ink.Grey(167),flags);
                if(ratio>=0) {
                    TextRenderer.DrawText(g,remainingText,label,new Rectangle(P(216),P(75),P(85),P(23)),Ink.Grey(224),flags|TextFormatFlags.Right);
                    Ink.Fill(g,Ink.Grey(55),new RectangleF(P(23),P(102),P(278),P(2)),s);
                    if(ratio>0)Ink.Fill(g,Ink.Grey(225),new RectangleF(P(23),P(102),Math.Max(1,P(278)*ratio/1000),P(2)),s);
                }
                using(var line=new Pen(Ink.Grey(49),Math.Max(1,s))){
                    g.DrawLine(line,P(22),P(220),P(302),P(220));
                    g.DrawLine(line,P(162),P(242),P(162),P(260));
                    using(var edge=Ink.Rounded(new RectangleF(.5f,.5f,Width-1,Height-1),P(22)))
                        g.DrawPath(line,edge);
                }
            }
            protected override void Dispose(bool disposing){
                if(disposing){brand?.Dispose();title?.Dispose();desc?.Dispose();label?.Dispose();}
                base.Dispose(disposing);
            }
        }
    }
}
