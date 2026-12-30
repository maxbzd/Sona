#if SONA_SMOKE
using System;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Sona {
    sealed partial class Player {
        readonly Stopwatch loadWatch=Stopwatch.StartNew();
        string launchTimes="";
        void MarkLaunch(string stage){
            if(launchTimes.Contains("firstPaint="))return;
            launchTimes+=" "+stage+"="+loadWatch.ElapsedMilliseconds;
        }
        // Only built into the test binary. Run with a fresh runner profile.
        async Task Until(Func<bool> check, string stage) {
            var watch=Stopwatch.StartNew();
            while(!check()) {
                if(watch.ElapsedMilliseconds>25000)throw new TimeoutException(stage);
                await Task.Delay(100);
            }
        }
        async Task Verify(string expression) {
            for(int i=0;i<60;i++) {
                if(await browser.CoreWebView2.ExecuteScriptAsync(expression)=="true")return;
                await Task.Delay(150);
            }
            throw new Exception(expression);
        }
        async Task<string> Usage(string label) {
            var processes=browser.CoreWebView2.Environment.GetProcessInfos();
            var ids=new System.Collections.Generic.HashSet<int>{Process.GetCurrentProcess().Id};
            foreach(var p in processes)ids.Add((int)p.ProcessId);
            long cpu=0,ram=0;
            var watch=Stopwatch.StartNew();
            for(int i=0;i<2;i++) {
                foreach(int id in ids) {
                    try {
                        using(var process=Process.GetProcessById(id)) {
                            cpu+=(i==0?-1:1)*process.TotalProcessorTime.Ticks;
                            if(i==1)ram+=process.PrivateMemorySize64;
                        }
                    } catch(ArgumentException) {} catch(InvalidOperationException) {}
                }
                if(i==0)await Task.Delay(4500);
            }
            return $" {label} {ram/1048576} MiB private, {cpu/10000d/watch.Elapsed.TotalSeconds:F0} ms CPU/s";
        }
        async void TestWindow(object sender,EventArgs e) {
            var report="smoke.txt";
            try {
                var cover=opening;
                // Snapshot encoding on the UI thread would itself stall the
                // stroke. Finish sampling actual frame intervals first.
                await Until(()=>opening==null || cover.RevealComplete,"launch stroke");
                if(opening!=null)Snap(this,"opening");
                await Until(()=>ready && opening==null,"WebView2 and first paint");
                if(!servedFromApp)throw new Exception("Fresh profile waited for the network document");
                if(cover==null || cover.revealFrames<6 || cover.biggestStep>42)
                    throw new Exception("Logo skipped on launch "+cover?.revealFrames+" frames, "+cover?.biggestStep+" ms");
                string startInfo=$" Ready in {loadWatch.ElapsedMilliseconds} ms. Logo {cover.revealFrames} frames, largest step {cover.biggestStep} ms, longest frame {cover.biggestGap} ms.{launchTimes}.";
                using(var sample=new Opening(scale,()=>{})){sample.Size=ClientSize;sample.SavePoses();}
                Exception frameFailure=null;
                try { await CheckFrame(); }catch(Exception error){frameFailure=error;}
                await CheckFlyout("tray",true);
                if(frameFailure!=null)throw frameFailure;
                await Verify("!document.querySelector('#launch') && typeof selectMode==='function'");
                await browser.CoreWebView2.ExecuteScriptAsync("selectMode(33,false)");
                await Verify("mainIndex()===33 && !playing");
                await browser.CoreWebView2.ExecuteScriptAsync("resetClock(25,true);document.querySelector('#miniWindow').click()");
                await Until(()=>TopMost && mini,"compact view");
                await Verify("document.documentElement.hasAttribute('data-mini') && document.querySelector('#play').offsetWidth>0");
                await Verify("document.querySelector('#miniCaption').innerText.includes('25:00') && document.querySelector('#miniCaption').innerText.includes('528')");
                await Until(()=>remaining==1500 && details.Text.Contains("25:00") && tray.Text.Contains("25:00"),"paused timer");
                await browser.CoreWebView2.ExecuteScriptAsync("document.querySelector('#miniCaption').click()");
                await Until(()=>!mini,"open timer in normal window");
                await Verify("!!document.querySelector('dialog[open] .timeInput')");
                await browser.CoreWebView2.ExecuteScriptAsync("document.querySelector('#close').click()");
                await Verify("!document.querySelector('dialog[open]')");
                SetMini(true);
                await Verify("document.documentElement.hasAttribute('data-mini')");
                await browser.CoreWebView2.ExecuteScriptAsync("document.querySelector('#miniPin').click()");
                await Until(()=>!TopMost && !pinned,"unpin");
                await Verify("document.querySelector('#miniPin').getAttribute('aria-pressed')==='false'");
                // The volume was changed in the tray. Its temporary value must
                // leave the visualiser after returning to the mini-player.
                await Verify("getComputedStyle(document.querySelector('#volumePct')).opacity==='0'");
                await Task.Delay(320);
                Snap(this,"mini");
                var location=Bounds;
                var outside=new System.Drawing.Rectangle(-24000,-16000,500,400);
                if(!Screen.FromRectangle(Fit(outside)).WorkingArea.Contains(Fit(outside)))throw new Exception("Orphaned window");
                SaveLayout();
                if(!System.IO.File.Exists(LayoutFile))throw new Exception("No persisted layout");
                SetMini(false);
                SetMini(true);
                if(Bounds!=location || TopMost)throw new Exception("Mini bounds or pin");
                mute.PerformClick();
                await Verify("level===0");
                mute.PerformClick();
                await Verify("level>0");
                if(!tray.Visible)throw new Exception("Missing tray icon");
                play.PerformClick();
                await Verify("playing && !loading && unit?.current?.hz===528");
                await Verify("/24:[0-5][0-9]/.test(document.querySelector('#miniCaption').innerText)");
                await Until(()=>remaining<1500 && remaining>1480 && progress>0,"live timer");
                await CheckFlyout("timer",false);
                var stats=await Usage("mini");
                var oldCore=browser.CoreWebView2;
                ToggleWidget();
                await Until(()=>widget?.Visible==true && !mini,"pin widget");
                if(!widget.TopMost || !ReferenceEquals(oldCore,browser.CoreWebView2) || !active)
                    throw new Exception("Widget replaced or paused the player");
                await Task.Delay(250);
                Snap(widget,"widget");
                foreach(Control button in widget.Controls)CheckPointer(button);
                var pinnedWindow=widget;
                var pinnedLocation=widget.Bounds;
                await CheckFlyout("with-widget",false);
                if(widget!=pinnedWindow || widget.Bounds!=pinnedLocation || !widget.Visible)
                    throw new Exception("Tray menu displaced the pinned widget");
                ClickStripButton(widget,widget.sound);
                await Until(()=>silenced && active,"widget mute");
                ClickStripButton(widget,widget.sound);
                await Until(()=>!silenced && active,"widget sound");
                ClickStripButton(widget,widget.listen);
                await Until(()=>!active,"widget pause");
                ClickStripButton(widget,widget.listen);
                await Until(()=>active,"widget resume");
                widget.release.PerformClick();
                if(widget!=null)throw new Exception("Widget still present after unpin");
                SetMini(true);
                Close();
                await Until(()=>!Visible,"hide to tray");
                var layout=System.IO.File.ReadAllLines(LayoutFile);
                if(!tip || layout.Length!=5 || layout[4]!="1")
                    throw new Exception("Tray explanation not remembered");
                await Task.Delay(8600);
                if(browser.CoreWebView2.IsSuspended)throw new Exception("Suspended during playback");
                await Verify("document.hidden");
                await Verify("scheduledFrame===null");
                stats+=await Usage("tray playing");
                await Verify("playing && ctx.state==='running'");
                Reveal();
                await Until(()=>Visible && mini && Bounds==location,"reveal last window");
                Restore();
                await Until(()=>Visible && !mini && !TopMost,"restore window");
                await Verify("!document.documentElement.hasAttribute('data-mini') && !document.querySelector('#miniCaption').offsetWidth");
                play.PerformClick();
                await Verify("!playing");
                await Until(()=>!active,"paused tray");
                var left=int.Parse(await browser.CoreWebView2.ExecuteScriptAsync("Math.ceil(room.left()-1e-7)"));
                if(remaining!=left || left<=0)throw new Exception($"Paused tray clock {remaining}, player {left}");
                details.PerformClick();
                await Verify("!!document.querySelector('dialog[open] .timeInput')");
                await Task.Delay(1100);
                await Verify("!playing && Math.ceil(room.left()-1e-7)==="+left);
                if(remaining!=left)throw new Exception($"Paused tray clock changed from {left} to {remaining}");
                await browser.CoreWebView2.ExecuteScriptAsync("document.querySelector('#close').click();resetClock(0)");
                await Until(()=>remaining<0 && details.Text=="Таймер","clear timer");
                Close();
                await Until(()=>!Visible,"pause inside tray");
                await Until(()=>browser.CoreWebView2.IsSuspended,"tray idle");
                Reveal();
                await Verify("!document.hidden && !playing");
                WindowState=FormWindowState.Minimized;
                await Until(()=>browser.CoreWebView2.IsSuspended,"automatic suspend");
                await Task.Delay(1500);
                if(idle.Enabled || suspendedPending)throw new Exception("Polling a suspended WebView");
                stats+=await Usage("tray suspended");
                play.PerformClick();
                await Until(()=>active,"wake from tray");
                await Verify("playing && ctx.state==='running'");
                Restore();
                await Verify("!document.hidden && playing");
                play.PerformClick();
                await Verify("!playing");
                // Exercise retry without interrupting connectivity on the runner.
                foreach(bool replace in new[]{false,true}) {
                    ShowRecovery(Unavailable,replace);
                    if(ready || !retry.Visible || play.Enabled || browser.Visible)throw new Exception("Broken recovery UI");
                    await Task.Delay(120);
                    Snap(this,"recovery");
                    retry.PerformClick();
                    await Until(()=>ready && opening==null && recovery==null,"reconnect");
                    await Verify("!!window.sonaStage && !playing && document.querySelectorAll('#miniCaption').length===1");
                }
                System.IO.File.WriteAllText(report,"PASS frame, menu, modal, WebView2, recovery, local 528 Hz, mini, pin, volume, timer, tray, restore, suspend, wake."+startInfo+stats);
            }catch(Exception ex){
                System.IO.File.WriteAllText(report,ex.ToString());
            }finally{
                exiting=true;
                Close();
            }
        }
    }
}
#endif
