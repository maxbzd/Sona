using System;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Microsoft.Web.WebView2.Core;

namespace Sona {
    sealed partial class Player {
        public static Task LocateRuntime() {
            if(Directory.Exists(Path.Combine(DataFolder,"Profile")))return null;
            return Task.Run(()=>{
                // The loader can take several hundred ms the first time it
                // locates Edge. CreateAsync below remains the definitive check.
                try { CoreWebView2Environment.GetAvailableBrowserVersionString(); }
                catch(Exception) { }
            });
        }
#if SONA_SMOKE
        bool servedFromApp;
#endif
        // Never hold the first paint behind a DNS lookup. Only one GET of
        // the exact player document may use the embedded HTML. The worker's
        // own fetches and the separately downloaded media are untouched.
        void OfferDocument(CoreWebView2 core) {
            const CoreWebView2WebResourceContext kind=CoreWebView2WebResourceContext.Document;
            const CoreWebView2WebResourceRequestSourceKinds from=CoreWebView2WebResourceRequestSourceKinds.Document;
            void Respond(object sender,CoreWebView2WebResourceRequestedEventArgs evt) {
                try {
                    if(evt.Request.Uri!=Home || evt.Request.Method!="GET")return;
                    core.WebResourceRequested-=Respond;
                    core.RemoveWebResourceRequestedFilter(Home,kind,from);
                    using(var source=Assembly.GetExecutingAssembly().GetManifestResourceStream("Sona.player.gz")){
                        if(source==null)return;
                        var html=new MemoryStream(560000);
                        using(var reader=new GZipStream(source,CompressionMode.Decompress))
                            reader.CopyTo(html);
                        html.Position=0;
                        evt.Response=core.Environment.CreateWebResourceResponse(html,200,"OK",
                            "Content-Type: text/html; charset=utf-8\r\nCache-Control: no-store\r\nX-Content-Type-Options: nosniff");
#if SONA_SMOKE
                        MarkLaunch("response");
                        servedFromApp=true;
#endif
                    }
                } catch(IOException) {} catch(InvalidDataException) {} catch(COMException) {}
                  catch(InvalidOperationException) {}
            }
            try {
                core.AddWebResourceRequestedFilter(Home,kind,from);
                core.WebResourceRequested+=Respond;
            } catch(NotImplementedException) {} catch(COMException) {}
        }
        void OpenPlayer(CoreWebView2 core) {
            OfferDocument(core);
            try{
                var request=core.Environment.CreateWebResourceRequest(Home,"GET",null,"X-Sona-Window: 1");
                core.NavigateWithWebResourceRequest(request);
            } catch(NotImplementedException){core.Navigate(Home);}
        }
    }
}
