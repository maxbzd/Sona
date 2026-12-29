// Pages only. Share one user-initiated transfer across same-origin player tabs.
;(()=>{
 if(!window.caches||!crypto.subtle)return
 const base=new URL('./',document.querySelector('link[rel=manifest]').href).href
 const name='sona-media:'+base
 const platform=navigator.userAgentData?.platform||navigator.platform
 const mac=/^Mac/i.test(platform)&&!(navigator.maxTouchPoints>1)
 const native=window.__sonaDesktop||window.chrome?.webview||window.webkit?.messageHandlers?.sona
 const desktop=!native&&(mac||/^Win/i.test(platform))
 const toggle=document.createElement('button')
 toggle.id='saveSounds'
 toggle.setAttribute('aria-label',desktop?'Скачать Sona и звуки для офлайн-прослушивания':'Звуки без интернета')
 toggle.setAttribute('aria-haspopup','dialog')
 toggle.innerHTML='<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-linejoin="round" stroke-linecap="round" aria-hidden="true"><path d="M3 15v2.5A2.5 2.5 0 0 0 5.5 20h13a2.5 2.5 0 0 0 2.5-2.5V15"/><path class="arrow" d="M12 3v12m-5-5 5 5 5-5"/><path class="check" d="m6 10 4 4 8-9"/></svg>'
 $('.tools').prepend(toggle)
 const mb=n=>Math.ceil(n/1e6)+' МБ'
 let generation=0,files,total=0,done=0,active=false,controller,other=false,confirm=false,message='',panel,channel
 try{channel=new BroadcastChannel(name)}catch{}
 const busy=()=>active||other
 const ready=()=>total>0&&done===total
 function update(){
  const full=ready(),running=busy()
  if(window.sonaSaved!==full){window.sonaSaved=full;room.connection()}
  toggle.dataset.state=full?'saved':running?'busy':done?'partial':''
  if(!panel?.isConnected)return
  const links=panel.querySelector('.desktopLinks')
  if(links)links.hidden=confirm||!navigator.onLine
  const ratio=total?done/total:0
  const find=s=>panel.querySelector(s)
  const primary=find('.primary'),secondary=find('.removeSounds')
  const title=confirm?'Удалить звуки?':full?'Все звуки сохранены':running?'Сохраняем звуки':done?'Загрузка на паузе':'17 режимов и 17 сценариев'
  const caption=confirm?'Таймеры и настройки останутся. Для прослушивания записей снова понадобится интернет.':
   message||(full?'Теперь можно слушать без сети на этом устройстве.':
   running?'Можно закрыть это окно. Оставьте Sona открытой до конца загрузки.':
   done?'Уже сохранённые файлы не придётся загружать заново.':
   desktop?'Сохраните звуки в этом браузере, чтобы слушать Sona без интернета.':
   'Сохраните звуки на этом устройстве, чтобы слушать Sona без подключения к сети.')
  const label=(node,text)=>{if(node.textContent!==text)node.textContent=text}
  label(find('h3'),title)
  label(find('p'),caption)
  find('.soundBars').setAttribute('aria-valuenow',full?100:Math.floor(ratio*100))
  find('.soundBars').style.setProperty('--filled',ratio*100+'%')
  find('.soundBytes').textContent=!total?'':full?mb(total)+' на устройстве':done||running?mb(done)+' из '+mb(total):mb(total)
  label(primary,confirm?'Удалить с устройства':full?'Готово':other?'Идёт загрузка в другой вкладке':active?'Приостановить':!files?'Повторить':done?'Продолжить загрузку':'Сохранить звуки')
  primary.disabled=other
  secondary.hidden=!done||running
  label(secondary,confirm?'Отмена':'Удалить с устройства')
 }
 function render(){
  dlg.dataset.panel='offline'
  $('#panel').textContent=desktop?'Загрузки':'Без интернета'
  panel=document.createElement('div')
  panel.className='soundPack'
  let bars=''
  for(let i=-24;i<=24;i++){
   const height=4+Math.pow(Math.cos(i*.319),2)*58*Math.exp(-i*i/250)+10*Math.cos(i*.6)**2
   bars+='<rect x="'+(i*6+144)+'" y="'+(40-height/2)+'" width="2.2" height="'+height+'" rx="1.1"/>'
  }
  panel.innerHTML='<div class="soundBars" role="progressbar" aria-label="Звуки на устройстве"><svg viewBox="0 0 291 80"><defs><g id="fileWave">'+bars+'</g><clipPath id="fileReveal"><rect width="291" height="80"/></clipPath></defs><use href="#fileWave" fill="#626262"/><use href="#fileWave" fill="white" clip-path="url(#fileReveal)"/></svg></div><h3 role="status"></h3><p></p><div class="soundBytes"></div><button class="primary"></button><button class="removeSounds" hidden></button>'
  if(desktop){
   const link=document.createElement('a')
   link.className=mac?'getApp getMac':'getApp getWindows'
   link.href='https://github.com/maxbzd/Sona/releases/latest/download/'+(mac?'Sona-macOS.dmg':'SonaSetup.exe')
   link.target='_blank'
   link.rel='noopener noreferrer'
   const icon=mac?
    '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.5" stroke-linejoin="round" aria-hidden="true"><rect x="3" y="4" width="18" height="13" rx="1.6"/><path d="M3 17 1 19q0 1 2 1h18q2 0 2-1l-2-2"/></svg>':
    '<svg viewBox="0 0 24 24" fill="currentColor" aria-hidden="true"><path d="M2 2h9v9H2zm11 0h9v9h-9zM2 13h9v9H2zm11 0h9v9h-9z"/></svg>'
   const info=mac?
    'Скачать Sona для Mac<small>macOS 13+ · DMG · ≈ 1,6 МБ<span class="processors">Apple Silicon и Intel</span></small>':
    'Скачать Sona для Windows<small>Windows 10 / 11 · x64 · EXE · ≈ 2,8 МБ</small>'
   link.innerHTML=icon+'<span>'+info+'</span><svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.5" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M5 19h14M12 3v11m-5-5 5 5 5-5"/></svg>'
   const links=document.createElement('div')
   links.className='desktopLinks'
   const guide=document.createElement('a')
   guide.className='appGuide'
   guide.href=base+'desktop/'+(mac?'#mac':'#windows')
   guide.target='_blank'
   guide.rel='noopener noreferrer'
   guide.innerHTML='Установка и другие версии<svg viewBox="0 0 16 16" width="13" height="13" fill="none" stroke="currentColor" stroke-width="1.4" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M3 13 13 3M4 3h9v9"/></svg>'
   links.append(link,guide)
   panel.append(links)
  }
  content.append(panel)
  panel.querySelector('.primary').onclick=()=>{
   if(active)controller?.abort()
   else if(confirm)run(true)
   else if(ready())room.close()
   else run(false)
  }
  panel.querySelector('.removeSounds').onclick=()=>{
   confirm=!confirm
   update()
   panel.querySelector(confirm?'.removeSounds':'.primary').focus()
  }
  update()
 }
 async function inventory(){
  if(files)return
  if(!navigator.serviceWorker.controller)throw Error()
  const path=base+'offline.json'
  const res=await fetch(path)
  if(!res.ok)throw Error()
  const opus=!!document.createElement('audio').canPlayType('audio/ogg; codecs="opus"')
  const entries=Object.entries(await res.json())
  files=entries.filter(([path])=>opus?!path.startsWith('compat/'):!path.endsWith('.opus')).map(([path,[bytes,hash]])=>{
   const url=new URL(path,base+'studio/').href
   if(!url.startsWith(base+'studio/'))throw Error()
   return {bytes,hash,url,key:url+'?rev='+hash}
  })
  total=files.reduce((sum,v)=>sum+v.bytes,0)
 }
 async function inspect(){
  await inventory()
  const cache=await caches.has(name)?await caches.open(name):null
  const keys=new Set(cache?(await cache.keys()).map(r=>r.url):[])
  const missing=files.filter(file=>!keys.has(file.key))
  return {missing,stored:total-missing.reduce((sum,v)=>sum+v.bytes,0)}
 }
 async function refresh(){
  if(busy())return
  const id=++generation
  try{
   const {stored}=await inspect()
   if(id!==generation)return
   done=stored
   message=''
  }catch{
   if(id!==generation)return
   message='Не удалось проверить файлы. Проверьте подключение и доступ к хранилищу.'
  }
  update()
 }
 function send(){
  channel?.postMessage({active,done,total})
 }
 async function save(cache,file,signal){
  // Only resources from the published application bundle. Never save a
  // partial response, fallback HTML, or bytes from a different release.
  if(AbortSignal.any&&AbortSignal.timeout)signal=AbortSignal.any([signal,AbortSignal.timeout(90000)])
  const res=await fetch(file.url,{signal,cache:'no-store',mode:'same-origin',redirect:'error'})
  if(!res.ok)throw Error()
  const bytes=await res.arrayBuffer()
  if(bytes.byteLength!==file.bytes)throw Error()
  const hash=new Uint8Array(await crypto.subtle.digest('SHA-256',bytes))
  if(Array.from(hash,n=>n.toString(16).padStart(2,'0')).join('')!==file.hash)throw Error()
  signal.throwIfAborted()
  await cache.put(file.key,new Response(bytes,{headers:{
   'Content-Type':res.headers.get('Content-Type')||'application/octet-stream',
   'Content-Length':String(file.bytes)
  }}))
  done+=file.bytes
  update()
  send()
 }
 async function transfer(remove){
  generation++
  active=true
  confirm=false
  controller=new AbortController()
  const {signal}=controller
  message=''
  update()
  send()
  try{
   if(remove){
    await caches.delete(name)
    done=0
    return
   }
   const {missing,stored}=await inspect()
   done=stored
   const cache=await caches.open(name)
   const valid=new Set(files.map(file=>file.key))
   for(const key of await cache.keys())if(!valid.has(key.url))await cache.delete(key)
   const estimate=await navigator.storage?.estimate?.().catch(()=>null)
   if(estimate?.quota-estimate?.usage<total-done)throw new DOMException('Storage','QuotaExceededError')
   let error
   async function worker(){
    try{
     while(missing.length&&!signal.aborted)await save(cache,missing.shift(),signal)
    }catch(e){
     if(!signal.aborted){error=e;controller.abort()}
    }
   }
   await Promise.all([worker(),worker(),worker()])
   if(error)throw error
   const result=await inspect()
   done=result.stored
   if(!signal.aborted&&result.missing.length)throw Error()
  }catch(e){
   message=e.name==='QuotaExceededError'?'На устройстве не хватает места. Освободите место и продолжите загрузку.':
    remove?'Не удалось удалить звуки. Попробуйте ещё раз.':'Не удалось сохранить все файлы. Проверьте подключение и попробуйте ещё раз.'
  }finally{
   active=false
   controller=null
   update()
   send()
  }
 }
 async function run(remove){
  if(busy())return
  if(!navigator.locks)return transfer(remove)
  await navigator.locks.request(name,{ifAvailable:true},lock=>{
   if(lock)return transfer(remove)
   watch()
   message='Загрузка уже идёт в другой вкладке.'
   update()
  })
 }
 // A queued lock also resolves if the writing tab crashes or is closed
 // before its last progress event. Recount what actually reached disk.
 function watch(){
  if(other||!navigator.locks)return
  other=true
  navigator.locks.request(name,{mode:'shared'},()=>{
   other=false
   refresh()
  })
 }
 if(channel)channel.onmessage=({data})=>{
  if(active)return
  generation++
  confirm=false
  if(!data.active){other=false;refresh();return}
  watch()
  other=true
  message=''
  done=data.done;total=data.total
  update()
 }
 toggle.onclick=()=>{
  confirm=false
  room.open(render)
  refresh()
 }
 addEventListener('pagehide',()=>{
  if(active){controller?.abort();channel?.postMessage({active:false})}
 })
 navigator.serviceWorker.addEventListener('controllerchange',()=>{
  if(!busy()&&panel?.isConnected)refresh()
 })
 addEventListener('offline',()=>{controller?.abort();update()})
 addEventListener('online',update)
 addEventListener('pageshow',()=>{if(!busy()&&files)refresh()})
 navigator.serviceWorker.ready.then(async()=>{
  if(await caches.has(name))await refresh()
 }).catch(()=>{})
})()
