// Fixed commands on the top-level Sona player. No filesystem or execution bridge.
(()=>{
  if (window.top!==window || location.origin!=='https://maxbzd.github.io' ||
      location.pathname!=='/Sona/' || !window.chrome?.webview) return
  const host=window.chrome.webview
  const id=name=>document.getElementById(name)
  const style=document.createElement('style')
  style.textContent=`
    html[data-mini] :is(#current,#ribbon,#progress,#quickTimer,#afterSession,#allModes,.volume,#full,#cinema,#saveSounds,#exitHint){display:none!important}
    html[data-mini] header,html[data-mini] footer,html[data-mini] .transport{opacity:1!important;pointer-events:auto!important;transform:none!important;visibility:visible!important}
    html[data-mini] header{inset:6px 10px auto!important;display:flex!important;justify-content:space-between!important}
    html[data-mini] .logo{font-size:11px!important}
    html[data-mini] .tools{display:flex!important}
    html[data-mini] #miniWindow{display:grid!important}
    html[data-mini] footer{position:fixed!important;inset:auto 0 10px!important;display:flex!important;justify-content:center!important}
    html[data-mini] .transport{display:flex!important;gap:10px!important;position:static!important}
    html[data-mini] #play{width:44px!important;height:44px!important}
    html[data-mini] #stageBounds{inset:20px 20px 62px!important}
  `
  document.head.append(style)
  const toggle=()=>host.postMessage('mini')
  document.addEventListener('click',e=>{
    if(e.target.closest('#miniWindow')){e.preventDefault();e.stopImmediatePropagation();toggle()}
  },true)
  window.addEventListener('keydown',e=>{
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
      document.documentElement.toggleAttribute('data-mini',data==='mini')
      id('miniWindow').setAttribute('aria-label',data==='mini'?'Развернуть':'Мини-плеер')
      window.dispatchEvent(new Event('resize'))
    }else if(['play','previousMode','followingMode','mute'].includes(data)){
      const b=id(data)
      if(!b.hidden&&!b.disabled)b.click()
    }
  })
  const sync=()=>host.postMessage(id('play').dataset.icon==='pause'?'playing':'paused')
  new MutationObserver(sync).observe(id('play'),{attributes:true,attributeFilter:['data-icon']})
  sync()
})()
