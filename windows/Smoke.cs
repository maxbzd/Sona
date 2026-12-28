#if SONA_SMOKE
using System;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Sona {
    sealed partial class Player {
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
        async void TestWindow(object sender,EventArgs e) {
            var report="smoke.txt";
            try {
                await Until(()=>ready,"WebView2");
                await Verify("!document.querySelector('#launch') && typeof selectMode==='function'");
                await browser.CoreWebView2.ExecuteScriptAsync("selectMode(33,false)");
                await Verify("mainIndex()===33 && !playing");
                await browser.CoreWebView2.ExecuteScriptAsync("resetClock(25,true);document.querySelector('#miniWindow').click()");
                await Until(()=>TopMost && mini,"compact view");
                await Verify("document.documentElement.hasAttribute('data-mini') && document.querySelector('#play').offsetWidth>0");
                await Verify("document.querySelector('#miniCaption').innerText.includes('25:00') && document.querySelector('#miniCaption').innerText.includes('528')");
                if(!tray.Visible)throw new Exception("Missing tray icon");
                play.PerformClick();
                await Verify("playing && !loading && unit?.current?.hz===528");
                await Verify("/24:[0-5][0-9]/.test(document.querySelector('#miniCaption').innerText)");
                Close();
                await Until(()=>!Visible,"hide to tray");
                await Task.Delay(800);
                await Verify("playing && ctx.state==='running'");
                Restore();
                await Until(()=>Visible && !mini && !TopMost,"restore window");
                await Verify("!document.documentElement.hasAttribute('data-mini') && !document.querySelector('#miniCaption').offsetWidth");
                play.PerformClick();
                await Verify("!playing");
                System.IO.File.WriteAllText(report,"PASS WebView2, local 528 Hz, mini, tray, restore, pause");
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
