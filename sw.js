// This worker is scoped to one Pages project. Keep the two standalone
// documents separate because their relative resource paths differ.
const base=self.registration.scope
const prefix='sona-shell:'+base+':'
const version=prefix+'3d2c3f4ec4c23bac0568'
const absolute=path=>new URL(path,base).href
const pages=new Map(['','design/'].flatMap(path=>[
 [absolute(path),absolute(path)], [absolute(path+'index.html'),absolute(path)]
]))
const files=['manifest.webmanifest','sona-192.png','sona-512.png','sona-mask.png','design/sona.svg'].map(absolute)
self.addEventListener('install',event=>event.waitUntil((async()=>{
 const cache=await caches.open(version)
 await cache.addAll([...new Set(pages.values()),...files].map(url=>new Request(url,{cache:'reload'})))
 await self.skipWaiting()
})()))
self.addEventListener('activate',event=>event.waitUntil((async()=>{
 for(const key of await caches.keys())if(key.startsWith(prefix)&&key!==version)await caches.delete(key)
 await self.clients.claim()
})()))
async function navigate(request,key){
 // Always try the current release first. Never delay a cold offline start
 // indefinitely on a network which is connected but unresponsive.
 let timeout
 try{
  const response=await Promise.race([fetch(request),new Promise(resolve=>{
   timeout=setTimeout(resolve,3500)
  })])
  if(response&&response.status<500)return response
 }catch{}finally{clearTimeout(timeout)}
 const cached=await caches.match(key,{cacheName:version})
 if(!cached)return fetch(request)
 // The browser can report online behind a captive portal or during DNS loss.
 return new Response((await cached.text()).replace('<html lang="ru">','<html lang="ru" data-offline>'),
  {headers:{'Content-Type':'text/html; charset=utf-8'}})
}
self.addEventListener('fetch',event=>{
 const request=event.request
 if(request.method!=='GET')return
 const url=new URL(request.url)
 url.search=url.hash=''
 const key=pages.get(url.href)
 if(request.mode==='navigate'&&key)event.respondWith(navigate(request,key))
 else if(files.includes(url.href))event.respondWith(
  caches.match(url.href,{cacheName:version}).then(hit=>hit||fetch(request)))
})
