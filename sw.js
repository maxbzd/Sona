// This worker is scoped to one Pages project. Keep the two standalone
// documents separate because their relative resource paths differ.
const base=self.registration.scope
const prefix='sona-shell:'+base+':'
const version=prefix+'ae40a90dd88004fd4670'
const absolute=path=>new URL(path,base).href
const pages=new Map(['','design/'].flatMap(path=>[
 [absolute(path),absolute(path)], [absolute(path+'index.html'),absolute(path)]
]))
const shell=new Map(Object.entries({"":"sha256-k3UujH1ONrnq5z4kZDuAK24oYzrTbt4Ja34w8wQ/HuY=","design/":"sha256-C2vjW+2YHyWlM/Zq6ubvV97e2Kev+7V/cJg8qj6TjW4=","design/sona.svg":"sha256-f0GBpCjO2R1XZT6S/JPXphcieB/wqnWvrKsLkbkfwg8=","offline.json":"sha256-e7H/eoxkbrrZB4eKckjoovkVCK+SQgR8aBldXhIj3+I=","manifest.webmanifest":"sha256-FGTSbxZxZ0x6vne5HP8gZkk61Ftpe5DJE6z5ZdaBvFE=","sona-192.png":"sha256-d6V4WCftNDwmtMpJDjfaEl9TkgisvP6YitvZlcHWwsc=","sona-512.png":"sha256-3/uLN2PqgfcBrOqs2yzYNM56QYvZM0NcaV3Batdlnik=","sona-mask.png":"sha256-/8Mvdxo1CMcNqNBAB5vGyivZHSj3wpwtRFJaO+hefGI="}).map(([path,hash])=>[absolute(path),hash]))
self.addEventListener('install',event=>event.waitUntil((async()=>{
 const cache=await caches.open(version)
 try{
  // Cache.addAll commits atomically. Integrity covers both documents,
  // the offline catalog, manifest and icons without touching saved audio.
  await cache.addAll([...shell].map(([url,integrity])=>new Request(url,{
   cache:'reload',redirect:'error',integrity
  })))
 }catch(error){
  await caches.delete(version)
  throw error
 }
 await self.skipWaiting()
})()))
self.addEventListener('activate',event=>event.waitUntil((async()=>{
 for(const key of await caches.keys())if(key.startsWith(prefix)&&key!==version)await caches.delete(key)
 await self.clients.claim()
})()))
async function navigate(request,key){
 // Native windows should open from the installed shell immediately. A new
 // worker stages updated pages in its own cache for the next launch.
 const cached=await caches.match(key,{cacheName:version})
 if(!cached)return fetch(request)
 if(request.headers.get('X-Sona-Window')==='1')return cached

 // fetch resolves at the headers. A response may then stall, end in the
 // middle of a script, or contain a hosting error page with a 200 status.
 // Keep accepting newer complete player documents on the first online visit.
 const controller=new AbortController()
 const timeout=setTimeout(()=>controller.abort(),3500)
 try{
  const live=await fetch(request,{signal:controller.signal})
  if(live.status===200 && live.headers.get('Content-Type')?.includes('text/html')){
   const html=await live.clone().text()
   if(html.includes('id="play"') && html.includes('navigator.serviceWorker.register(') &&
      html.trimEnd().endsWith('</body></html>'))return live
  }
 }catch{}finally{clearTimeout(timeout)}
 // The browser can report online behind a captive portal or during DNS loss.
 return new Response((await cached.text()).replace('<html lang="ru">','<html lang="ru" data-offline>'),
  {headers:{'Content-Type':'text/html; charset=utf-8'}})
}
// The shell and optional media have separate lifetimes. Resolve only
// dependencies listed by the current build, including versioned tables.
const library='sona-media:'+base
const studio=absolute('studio/')
let index
async function playback(request,url){
 try{
  if(!index)index=await (await caches.match(absolute('offline.json'),{cacheName:version})).json()
  const file=decodeURIComponent(url.slice(studio.length))
  const key=index[file]?.[1]
  if(key){
   const saved=await caches.match(url+'?rev='+key,{cacheName:library})
   if(saved)return saved
   // Older browsers can use the MP3 copy of the same clip.
   if(file.endsWith('.opus')){
    const other=file.replace('long/','compat/').replace('.opus','.mp3')
    const mp3=index[other]&&await caches.match(studio+other+'?rev='+index[other][1],{cacheName:library})
    if(mp3)return mp3
   }
  }
 }catch{}
 return fetch(request)
}
self.addEventListener('fetch',event=>{
 const request=event.request
 if(request.method!=='GET')return
 const url=new URL(request.url)
 url.search=url.hash=''
 const key=pages.get(url.href)
 if(request.mode==='navigate'&&key)event.respondWith(navigate(request,key))
 else if(url.href.startsWith(studio)&&request.cache!=='no-store'&&!request.headers.has('Range')){
  event.respondWith(playback(request,url.href))
 }
 else if(shell.has(url.href)&&!key)event.respondWith(
  caches.match(url.href,{cacheName:version}).then(hit=>hit||fetch(request)))
})
