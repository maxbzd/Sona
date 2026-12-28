// Fixed commands on the top-level Sona player. No filesystem or execution bridge.
(()=>{
  if (window.top!==window || location.origin!=='https://maxbzd.github.io' ||
      location.pathname!=='/Sona/' || !window.chrome?.webview) return
  const host=window.chrome.webview
  const id=name=>document.getElementById(name)
  const style=document.createElement('style')
  style.textContent=`
    html[data-mini] :is(.logo,#current,#ribbon,#progress,#quickTimer,#afterSession,#allModes,.volume,#full,#cinema,#saveSounds,#exitHint){display:none!important}
    html[data-mini] header,html[data-mini] footer,html[data-mini] .tools,html[data-mini] .transport{opacity:1!important;pointer-events:auto!important;transform:none!important;visibility:visible!important}
    html[data-mini] header{position:fixed!important;inset:5px 8px auto 16px!important;display:flex!important;align-items:center!important;gap:8px!important;z-index:4}
    #miniCaption{display:none}
    html[data-mini] #miniCaption{display:block;flex:1;min-width:0;text-align:left;font:550 14px/1.4 Manrope,sans-serif;letter-spacing:-.02em}
    #miniCaption span{display:block;white-space:nowrap;overflow:hidden;text-overflow:ellipsis}
    #miniCaption span+span{font-size:12px;font-weight:450;color:#bbb;font-variant-numeric:tabular-nums;letter-spacing:0;margin-top:2px}
    html[data-mini] .tools{display:flex!important;position:static!important;margin:0!important}
    html[data-mini] #miniWindow{display:grid!important}
    html[data-mini] footer{position:fixed!important;inset:auto 0 10px!important;display:flex!important;justify-content:center!important}
    html[data-mini] .transport{display:flex!important;gap:10px!important;position:static!important}
    html[data-mini] #play{width:44px!important;height:44px!important}
    html[data-mini] #stageBounds{inset:46px 20px 62px!important}
  `
  document.head.append(style)
  // Mirror the player's text, including the frozen time on pause. Never run
  // a second timer or keep refreshing the hidden compact view.
  const caption=document.createElement('div'),title=document.createElement('span'),detail=document.createElement('span')
  caption.id='miniCaption'
  caption.append(title,detail)
  document.querySelector('header').prepend(caption)
  const button=id('miniWindow'),compact=()=>document.documentElement.hasAttribute('data-mini')
  const stages=document.querySelector('#progress .stages')
  const update=()=>{
    const name=id('modeTitle').textContent,clock=id('remain').textContent
    const phase=document.body.classList.contains('inSession')&&/\d:\d/.test(clock)?stages.textContent.split(' · ')[0]:''
    const status=id('play').classList.contains('pending')?'Подготовка звука…':
      !id('progress').hidden?(phase?phase+' · ':'')+clock:
      id('play').dataset.icon==='pause'?'Играет':'На паузе'
    if(title.textContent!==name)title.textContent=name
    if(detail.textContent!==status)detail.textContent=status
  }
  const changes=new MutationObserver(update)
  function showCompact(value){
    document.documentElement.toggleAttribute('data-mini',value)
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
  const toggle=()=>host.postMessage('mini')
  document.addEventListener('click',e=>{
    if(e.target.closest('#miniWindow')){e.preventDefault();e.stopImmediatePropagation();toggle()}
  },true)
  window.addEventListener('keydown',e=>{
    // Hiding the UI in the small window would make its only return button inert.
    if(compact()&&e.code==='KeyH'&&!e.ctrlKey&&!e.altKey&&!e.metaKey){
      e.preventDefault();e.stopImmediatePropagation();return
    }
    if(e.code==='KeyP'&&!e.repeat&&!e.ctrlKey&&!e.altKey&&!e.metaKey&&!document.querySelector('dialog[open]')&&!e.target.matches('input,textarea')){
      e.preventDefault();e.stopImmediatePropagation();toggle()
    }
  },true)
  host.addEventListener('message',({data})=>{
    if(data==='mini'||data==='normal'){
      if(data==='mini'){
        for(const d of document.querySelectorAll('dialog[open]'))d.close()
        if(!id('restore').hidden)id('restore').click()
      }
      showCompact(data==='mini')
    }else if(['play','previousMode','followingMode','mute'].includes(data)){
      const b=id(data)
      if(!b.hidden&&!b.disabled)b.click()
    }
  })
  let locked
  function syncModes(){
    const classes=document.body.classList
    const next=classes.contains('inSession')||classes.contains('cinema')
    if(next!==locked)host.postMessage(next?'locked':'modes')
    locked=next
  }
  new MutationObserver(syncModes).observe(document.body,{attributes:true,attributeFilter:['class']})
  syncModes()
  const sync=()=>host.postMessage(id('play').dataset.icon==='pause'?'playing':'paused')
  new MutationObserver(sync).observe(id('play'),{attributes:true,attributeFilter:['data-icon']})
  sync()
})()
