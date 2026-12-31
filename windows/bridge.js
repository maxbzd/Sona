// Fixed commands on the top-level Sona player. No filesystem or execution bridge.
(()=>{
  const mac=window.__sonaDesktop==='macos'&&window.webkit?.messageHandlers?.sona
  if (window.top!==window || location.origin!=='https://maxbzd.github.io' ||
      location.pathname!=='/Sona/' || (!mac&&!window.chrome?.webview) || !window.sonaStage?.left) return false
  const host=mac||window.chrome.webview
  const root=document.documentElement
  const sendToPage=handler=>{
    if(mac)window.__sonaCommand=data=>handler({data})
    else host.addEventListener('message',handler)
  }
  const id=name=>document.getElementById(name)
  const style=document.createElement('style')
  style.textContent=`
    html:not([data-mini]) #miniWindow{display:grid}
    html[data-frame]:not([data-mini]) :is(.logo,.tools){display:none!important}
    html[data-hostfull] #miniWindow{display:none!important}
    html[data-mac] #full{display:grid}
    html[data-mac][data-mini] header{left:18px!important}
    html[data-mini] :is(.logo,#current,#ribbon,#progress,#quickTimer,#afterSession,#allModes,#full,#cinema,#saveSounds,#exitHint){display:none!important}
    html[data-mini] header,html[data-mini] footer,html[data-mini] .tools,html[data-mini] .volume,html[data-mini] .transport{opacity:1!important;pointer-events:auto!important;transform:none!important;visibility:visible!important}
    html[data-mini] header{position:fixed!important;inset:9px 10px auto 18px!important;display:flex!important;align-items:center!important;gap:8px!important;z-index:4;isolation:isolate}
    html[data-mini] header:before{content:"";position:absolute;z-index:-1;inset:-9px -10px -10px -18px;background:linear-gradient(#000c,#0009 55%,transparent);pointer-events:none}
    #miniCaption,#miniPin,#miniReturn{display:none}
    html[data-mini] #miniCaption{padding:0;height:44px;border-radius:10px;opacity:1;color:white}
    #miniCaption:disabled{cursor:default}
    #miniCaption:enabled span+span:after{content:"";display:inline-block;vertical-align:3px;margin-left:8px;width:5px;height:5px;rotate:45deg;border:solid currentColor;border-width:0 1px 1px 0}
    html[data-mini] #miniCaption:enabled:is(:hover,:focus-visible) span+span{color:white}
    html[data-mini] .complete #miniReturn{display:grid;place-items:center;color:#ccc;border-radius:50%}
    html[data-mini] .complete #miniReturn:hover{color:white;background:#ffffff12}
    html[data-mini] #miniReturn svg{width:20px;height:20px;transition:translate .18s}
    html[data-mini] #miniReturn:active svg{translate:-2px 0}
    html[data-mini] :is(#problem,#toast){inset:55px auto auto 50%!important;transform:translateX(-50%)!important;max-width:calc(100% - 28px);font-size:12px;line-height:1.4;white-space:normal;text-align:center;padding:6px 12px;gap:8px}
    html[data-mini] :is(#problem,#toast) button{white-space:nowrap}
    html[data-mini] #miniCaption{display:block;flex:1;min-width:0;text-align:left;font:550 14px/1.4 Manrope,sans-serif;letter-spacing:-.02em}
    #miniCaption span{display:block;white-space:nowrap;overflow:hidden;text-overflow:ellipsis}
    #miniCaption span+span{font-size:12px;font-weight:450;color:#bbb;font-variant-numeric:tabular-nums;letter-spacing:0;margin-top:2px;transition:color .16s}
    #miniCaption span+span:after{transition:translate .18s}
    #miniCaption:is(:hover,:focus-visible) span+span:after{translate:0 1.5px}
    html[data-mini] .tools{display:flex!important;position:static!important;margin:0!important}
    html[data-mini] .tools{gap:0!important}
    html[data-mini] :is(#miniWindow,#miniPin){display:grid!important;width:42px;height:42px}
    html[data-mini] #miniPin svg{width:18px;fill:transparent;rotate:36deg;transition:rotate .32s,fill .22s,scale .18s}
    html[data-mini] #miniPin[aria-pressed=true] svg{fill:#fff3;rotate:0deg}
    html[data-mini] .volume{position:absolute!important;inset:0 10px!important;width:calc(100% - 20px)!important;margin:0!important;display:flex;justify-content:space-between;pointer-events:none!important}
    html[data-mini] .volume button{width:42px;height:44px;margin:0!important;pointer-events:auto}
    html[data-mini] #mute{margin-left:auto!important}
    html[data-mini] #next:after{display:none}
    html[data-mini] #vol{position:absolute;display:block;bottom:43px;right:0;width:42px;height:108px;padding:12px 0;background:black;border:1px solid #ffffff36;border-radius:21px;writing-mode:vertical-lr;direction:rtl;opacity:0;transition:opacity .16s,translate .22s cubic-bezier(.18,.8,.24,1);translate:0 4px;pointer-events:none}
    html[data-mini] #vol::-webkit-slider-runnable-track{width:2px;height:100%;background:linear-gradient(to top,white var(--v),#555 var(--v))}
    html[data-mini] #vol::-webkit-slider-thumb{margin:0 0 0 -4px}
    html[data-mini] .volume:has(#mute:hover,#vol:hover,#vol:focus-visible,#vol:active) #vol{opacity:1;translate:0;pointer-events:auto}
    html[data-mini] #volumePct{display:block;position:absolute;bottom:160px;right:0!important;translate:0;width:42px;text-align:center;background:black;border-radius:8px;line-height:20px}
    html[data-mini] .transport{z-index:4}
    html[data-mini] .transport button:not(#play){width:42px}
    @media(prefers-reduced-motion:reduce){html[data-mini] :is(#miniPin svg,#miniReturn svg,#miniCaption span,#miniCaption span+span:after,#vol){transition:none;translate:none}}
    html[data-mini] footer{position:fixed!important;inset:auto 0 14px!important;width:100%!important;padding:0!important;display:flex!important;justify-content:center!important}
    html[data-mini] .transport{display:flex!important;gap:10px!important;position:static!important}
    html[data-mini] #play{width:44px!important;height:44px!important}
    html[data-mini] #stageBounds{inset:56px 20px 68px!important}
  `
  document.head.append(style)
  // Mirror the player's text, including the frozen time on pause. Never run
  // a second timer or keep refreshing the hidden compact view.
  const caption=document.createElement('button'),title=document.createElement('span'),detail=document.createElement('span')
  caption.id='miniCaption'
  caption.disabled=true
  caption.onclick=()=>host.postMessage('details')
  const leave=document.createElement('button')
  leave.id='miniReturn'
  leave.setAttribute('aria-label','К режимам')
  leave.innerHTML='<svg aria-hidden="true" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.5" stroke-linecap="round" stroke-linejoin="round"><path d="m10 5-6 6 6 6M4 11h10a6 6 0 0 1 6 6v2"/></svg>'
  leave.onclick=()=>{
    id('backModes').click()
    id('play').focus({preventScroll:true})
  }
  id('next').before(leave)
  caption.append(title,detail)
  document.querySelector('header').prepend(caption)
  const button=id('miniWindow'),compact=()=>document.documentElement.hasAttribute('data-mini')
  const pin=document.createElement('button')
  pin.id='miniPin'
  pin.setAttribute('aria-label','Поверх других окон')
  pin.setAttribute('aria-pressed','true')
  pin.innerHTML='<svg viewBox="0 0 24 24" stroke="currentColor" stroke-linecap="round" stroke-linejoin="round"><path d="M6.5 3h11M8 3l-.6 8-3 3v1h15.2v-1l-3-3L16 3ZM12 15v7"/></svg>'
  pin.onclick=()=>host.postMessage('pin')
  button.before(pin)
  const vol=id('vol'),mute=id('mute')
  vol.setAttribute('aria-orientation','horizontal')
  document.querySelector('.volume').addEventListener('wheel',e=>{
    if(e.ctrlKey||e.metaKey||!e.deltaY||!e.target.closest('#vol,#mute'))return
    e.preventDefault()
    const value=Number(vol.value)
    vol.value=String(value-Math.sign(e.deltaY)*Math.min(4,Math.ceil(Math.abs(e.deltaY)*(e.deltaMode?1:1/30))))
    if(value!==Number(vol.value))vol.dispatchEvent(new Event('input',{bubbles:true}))
  },{passive:false})
  const stages=document.querySelector('#progress .stages')
  const update=()=>{
    const name=id('modeTitle').textContent,clock=id('remain').textContent
    const phase=document.body.classList.contains('inSession')&&/\d:\d/.test(clock)?stages.textContent.split(' · ')[0]:''
    const status=id('play').classList.contains('pending')?'Подготовка звука…':
      !id('progress').hidden?(phase?phase+' · ':'')+clock:
      id('play').dataset.icon==='pause'?'Играет':'На паузе'
    if(title.textContent!==name)title.textContent=name
    if(detail.textContent!==status)detail.textContent=status
    const disabled=id('progress').hidden
    if(caption.disabled!==disabled)caption.disabled=disabled
    const label=[name,status,!disabled&&(document.body.classList.contains('inSession')?'Управление сеансом':'Изменить таймер')].filter(Boolean).join(' · ')
    if(caption.getAttribute('aria-label')!==label)caption.setAttribute('aria-label',label)
  }
  const changes=new MutationObserver(update)
  function showCompact(value){
    document.documentElement.toggleAttribute('data-mini',value)
    vol.setAttribute('aria-orientation',value?'vertical':'horizontal')
    button.setAttribute('aria-label',value?'Развернуть':'Мини-плеер')
    if(window.sonaStage){
      window.sonaStage.hideIdle=()=>!compact()
      button.innerHTML=window.sonaStage.icon(value?'expandWindow':'mini')
    }
    if(typeof resetIdle==='function')resetIdle()
    changes.disconnect()
    if(value){
      for(const node of [id('modeTitle'),id('remain'),stages])
        changes.observe(node,{childList:true,subtree:true,characterData:true})
      changes.observe(id('progress'),{attributes:true,attributeFilter:['hidden']})
      changes.observe(id('play'),{attributes:true,attributeFilter:['class','data-icon']})
      update()
    }
    window.dispatchEvent(new Event('resize'))
  }
  if(mac)root.dataset.mac=''
  const modal=()=>!!document.querySelector('dialog[open]')
  const toggle=()=>{if(!modal())host.postMessage('mini')}
  const desktop=mac||window.__sonaDesktop==='windows'
  // Keep the first frame beneath the native cover until the handoff. Starting
  // a fresh animation after the cover was removed showed the whole UI for
  // one frame and then made it black again. macOS fades its own NSView.
  let pendingReveal
  if(!mac&&desktop&&!document.hidden&&!matchMedia('(prefers-reduced-motion: reduce)').matches){
    pendingReveal=document.body.animate([{opacity:0},{opacity:1}],{duration:240,easing:'ease-out'})
    pendingReveal.pause()
    pendingReveal.currentTime=0
  }
  if(desktop)id('full').onclick=()=>host.postMessage('fullscreen')
  document.addEventListener('click',e=>{
    if(e.target.closest('#miniWindow')){e.preventDefault();e.stopImmediatePropagation();toggle()}
  },true)
  window.addEventListener('keydown',e=>{
    if(e.key==='Escape'&&root.hasAttribute('data-hostfull')&&!modal()&&!document.body.classList.contains('cinema')){
      e.preventDefault();e.stopImmediatePropagation();host.postMessage('leaveFull');return
    }
    // Hiding the UI in the small window would make its only return button inert.
    if(compact()&&e.code==='KeyH'&&!e.ctrlKey&&!e.altKey&&!e.metaKey){
      e.preventDefault();e.stopImmediatePropagation();return
    }
    if(e.code==='KeyP'&&!e.repeat&&!e.ctrlKey&&!e.altKey&&!e.metaKey&&!document.querySelector('dialog[open]')&&!e.target.matches('input,textarea')){
      e.preventDefault();e.stopImmediatePropagation();toggle()
    }
  },true)
  sendToPage(({data})=>{
    if(data==='reveal'){
      if(pendingReveal){
        if(document.hidden)pendingReveal.cancel()
        else pendingReveal.play()
        pendingReveal=null
      }
      return
    }
    // Apply wheel deltas at the shared input. Several events may arrive
    // before a native panel has received its first volume acknowledgement.
    if(typeof data==='string' && /^(?:volume:(?:100|[1-9]?\d)|volumeBy:-?(?:[1-9]|1[0-2]))$/.test(data)){
      const percent=data.startsWith('volumeBy:')
        ? Math.max(0,Math.min(100,vol.valueAsNumber+Number(data.slice(9))))
        : Number(data.slice(7))
      if(vol.valueAsNumber!==percent){
        vol.value=String(percent)
        vol.dispatchEvent(new Event('input',{bubbles:true}))
      }
      return
    }
    if(['framed','window','full'].includes(data)){
      const full=data==='full'
      root.toggleAttribute('data-hostfull',full)
      root.toggleAttribute('data-frame',data==='framed')
      id('full').setAttribute('aria-label',full?'Свернуть':'На весь экран')
      id('full').innerHTML=window.sonaStage.icon(full?'contract':'full')
      return
    }
    if(data==='downloads'||data==='cinema'){
      if(!modal()&&!compact())id(data==='downloads'?'saveSounds':'cinema')?.click()
      return
    }
    if(data==='mini'||data==='normal'){
      if(data==='mini'){
        // Keep any in-progress edits even on a tray click racing a modal.
        if(modal()){host.postMessage('restoreWindow');return}
        if(!id('restore').hidden)id('restore').click()
      }
      showCompact(data==='mini')
    }else if(data==='details'){
      // Respect unsaved edits in an already open editor.
      if(compact()||document.querySelector('dialog[open]'))return
      if(document.body.classList.contains('cinema'))id('restore').click()
      resetIdle()
      const progress=id('progress')
      ;(progress.hidden?id('quickTimer'):progress).click()
    }else if(data==='pinned'||data==='unpinned'){
      pin.setAttribute('aria-pressed',String(data==='pinned'))
    }else if(['play','previousMode','followingMode','mute'].includes(data)){
      const b=id(data)
      if(!b.hidden&&!b.disabled)b.click()
    }
  })
  let locked,editor,cinema
  function syncModes(){
    const classes=document.body.classList
    const next=classes.contains('inSession')||classes.contains('cinema')
    if(next!==locked)host.postMessage(next?'locked':'modes')
    locked=next
    const editing=modal(),quiet=classes.contains('cinema')
    if(editor!==editing)host.postMessage(editing?'dialog':'clear')
    if(quiet!==cinema)host.postMessage(quiet?'quiet':'controls')
    editor=editing
    cinema=quiet
  }
  new MutationObserver(syncModes).observe(document.body,{attributes:true,attributeFilter:['class']})
  new MutationObserver(syncModes).observe(document.body,{attributes:true,subtree:true,attributeFilter:['open']})
  syncModes()
  const sent=new Map()
  function post(key,value){
    if(sent.get(key)===value)return
    sent.set(key,value)
    host.postMessage(value)
  }
  const sync=()=>{
    const play=id('play')
    // Post the frozen clock before announcing pause to the shell.
    const bar=id('progress')
    if(bar.hidden)post('clock','clock:none')
    else if(document.body.classList.contains('complete'))post('clock','clock:done')
    else{
      // Sequence progress spans the whole plan. The time shown is for this step.
      const left=window.sonaStage.left(),elapsed=window.sonaStage.elapsed()
      const fraction=document.body.classList.contains('inSession')
        ? parseFloat(bar.style.getPropertyValue('--position'))/100 : elapsed/(elapsed+left)
      const progress=Math.max(0,Math.min(1000,Math.round(1000*fraction)||0))
      post('clock','clock:'+Math.max(0,Math.ceil(left-1e-7))+':'+progress)
    }
    post('audio',play.dataset.icon==='pause'||play.classList.contains('pending')?'playing':'paused')
    post('volume',mute.dataset.icon==='muted'?'muted':'audible')
    post('level','volume:'+vol.value)
    const save=id('saveSounds')
    post('offline',save?.dataset.state==='busy'?'busy':'idle')
    if(save)post('saved',save.dataset.state==='saved'?'saved':'downloads')
    post('track','track:'+id('modeTitle').textContent.slice(0,43))
  }
  const observer=new MutationObserver(sync)
  observer.observe(id('play'),{attributes:true,attributeFilter:['data-icon','class']})
  observer.observe(mute,{attributes:true,attributeFilter:['data-icon']})
  // value is a property, not an attribute. The accessible percent label
  // also changes on mode recall, unmute and an external volume action.
  if(id('volumePct'))observer.observe(id('volumePct'),{childList:true})
  observer.observe(id('modeTitle'),{childList:true,subtree:true,characterData:true})
  observer.observe(id('remain'),{childList:true,subtree:true,characterData:true})
  observer.observe(id('progress'),{attributes:true,attributeFilter:['hidden']})
  if(id('saveSounds'))observer.observe(id('saveSounds'),{attributes:true,attributeFilter:['data-state']})
  sync()
  if(desktop){
    // Also support an older shell in the offline cache during an update.
    let notified=false,watchCover
    function finish(){
      if(notified)return
      notified=true
      watchCover?.disconnect()
      document.removeEventListener('visibilitychange',hidden)
      host.postMessage('painted')
    }
    // A user can minimise the window between either paint or while an
    // older cached intro waits for rAF. Hidden documents may get no frames.
    function hidden(){if(document.hidden)finish()}
    function painted(){
      if(notified)return
      const cover=id('launch')
      if(document.hidden){finish();return}
      if(cover){
        watchCover=new MutationObserver(()=>{
          if(!cover.isConnected){watchCover.disconnect();painted()}
        })
        watchCover.observe(cover.parentNode,{childList:true})
        return
      }
      requestAnimationFrame(()=>requestAnimationFrame(finish))
    }
    document.addEventListener('visibilitychange',hidden)
    if(document.hidden)finish()
    else (document.fonts?.ready||Promise.resolve()).then(painted)
  }
  return true
})()
