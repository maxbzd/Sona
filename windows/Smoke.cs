#if SONA_SMOKE
using System;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Sona {
    sealed partial class Player {
        readonly Stopwatch loadWatch=Stopwatch.StartNew();
        string launchTimes="";
        TaskCompletionSource<bool> pauseController;

        // Hold an actual WebView2 controller in a disposable profile. Cross
        // the real timeout once, then force it for the explicit restart case.
        async Task CheckDelayedLaunch(bool restart) {
            var gate=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            pauseController=gate;
            ShowRecovery(Unavailable,true);
            retry.PerformClick();
            var view=browser;
            var cover=opening;
            try {
                await Until(()=>pauseController==null,"delayed controller");
                if(restart)LoadingTimeout(this,EventArgs.Empty);
                await Until(()=>cover.Restart?.Visible==true || recovery!=null,"slow launch choice");
                await Task.Delay(250);
                if(ready || cover!=opening || recovery!=null || !cover.Restart.Visible || guard.Enabled)
                    throw new Exception("A slow controller was treated as a failed navigation");
                if(restart) {
                    var size=Size;
                    // Size changes window bounds synchronously. CopyFromScreen
                    // before WM_PAINT would read a corner of the previous frame.
                    bool paintedSmall=false;
                    cover.Paint+=(_,e)=>paintedSmall=Size==MinimumSize;
                    Size=MinimumSize;
                    await Until(()=>paintedSmall,"paint after shrinking the launch window");
                    CheckSlowInk(cover,"waiting-small");
                    cover.Restart.PerformClick();
                    Size=size;
                    if(browser==view || !view.IsDisposed)throw new Exception("Stale controller retained");
                } else CheckSlowInk(cover,"waiting");
            } finally { gate.TrySetResult(true); }
            await Until(()=>ready && opening==null && recovery==null,"finish delayed startup");
            if((browser==view)==restart || !cover.IsDisposed || guard.Enabled)
                throw new Exception("Unexpected WebView replacement after delay");
            await Verify("!!window.sonaStage && !playing && document.querySelectorAll('#miniCaption').length===1");
        }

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
            // Keep private bytes at the end of the sample, and only count
            // CPU deltas from live processes observed at both ends. WebView2
            // can retire a helper while a page is becoming idle.
            var start=new System.Collections.Generic.Dictionary<int,long>();
            long cpu=0,ram=0;
            var watch=Stopwatch.StartNew();
            for(int i=0;i<2;i++) {
                var ids=new System.Collections.Generic.HashSet<int>();
                using(var host=Process.GetCurrentProcess())ids.Add(host.Id);
                foreach(var p in browser.CoreWebView2.Environment.GetProcessInfos())ids.Add((int)p.ProcessId);
                foreach(int id in ids) {
                    try {
                        using(var process=Process.GetProcessById(id)) {
                            long ticks=process.TotalProcessorTime.Ticks;
                            if(i==0)start[id]=ticks;
                            else {
                                if(start.TryGetValue(id,out long initial))cpu+=Math.Max(0,ticks-initial);
                                ram+=process.PrivateMemorySize64;
                            }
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
                await Verify("!document.hidden && !playing && scheduledFrame===null");
                var stats=await Usage("window paused");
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
                stats+=await Usage("mini");
                var oldCore=browser.CoreWebView2;
                ToggleWidget();
                await Until(()=>widget?.Visible==true && !mini,"pin widget");
                CheckStripWindow(widget);
                if(!ReferenceEquals(oldCore,browser.CoreWebView2) || !active)
                    throw new Exception("Widget replaced or paused the player");
                await Task.Delay(250);
                Snap(widget,"widget");
                foreach(Control button in widget.Controls)CheckPointer(button);
                var pinnedWindow=widget;
                var pinnedLocation=widget.Bounds;
                await CheckFlyout("with-widget",false);
                if(widget!=pinnedWindow || widget.Bounds!=pinnedLocation || !widget.Visible)
                    throw new Exception("Tray menu displaced the pinned widget");
                await CheckStripDuringTyping();
                if(widget!=null)throw new Exception("Widget still present after unpin");
                await Verify("!document.hidden && playing && unit?.current?.hz===528");
                stats+=await Usage("window playing");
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
                SendMessage(Handle,0x112,(IntPtr)0xf060,IntPtr.Zero); // WM_SYSCOMMAND / SC_CLOSE
                await Until(()=>!Visible,"system close to tray");
                await Until(()=>browser.CoreWebView2.IsSuspended,"tray idle");
                Reveal();
                await Verify("!document.hidden && !playing");
                WindowState=FormWindowState.Minimized;
                await Until(()=>browser.CoreWebView2.IsSuspended,"automatic suspend");
                await Task.Delay(1500);
                if(idle.Enabled || suspendedPending)throw new Exception("Polling a suspended WebView");
                stats+=await Usage("tray suspended");
                // Opening a native strip should cost no browser wake; the
                // first play press must work without revealing the player.
                ToggleWidget();
                await Until(()=>widget?.Visible==true,"show sleeping widget");
                CheckStripWindow(widget);
                if(!browser.CoreWebView2.IsSuspended)throw new Exception("Pinning woke a suspended player");
                ClickStripButton(widget,widget.listen);
                await Until(()=>active,"wake from pinned widget");
                await Verify("playing && ctx.state==='running' && document.hidden && scheduledFrame===null");
                if(WindowState!=FormWindowState.Minimized)throw new Exception("Widget revealed the main window");
                widget.release.PerformClick();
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
                await CheckDelayedLaunch(false);
                await CheckDelayedLaunch(true);
                System.IO.File.WriteAllText(report,"PASS frame, menu, modal, editor focus, system close, WebView2, late controller, explicit restart, recovery, local 528 Hz, mini, pin, volume, timer, tray, restore, suspend, widget wake."+startInfo+stats);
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
