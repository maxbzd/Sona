'use strict'
// Mirror the current drawing and the original controls. No second audio graph.
const miniPlayer=(()=>{
 let win,draw,refs,opening=false
 function volume(){
  if(!refs||win.closed)return
  const {sound,slider,pct}=refs
  const icon=level?'volume':'muted'
  if(sound.dataset.icon!==icon){
   updateIcon(sound,icon)
   sound.setAttribute('aria-label',level?'Выключить звук':'Включить звук')
  }
  const v=Math.round(level*100)
  if(slider.valueAsNumber!==v)slider.value=v
  if(pct.textContent!==v+'%')pct.textContent=v+'%'
  slider.style.setProperty('--v',v+'%')
 }
 function update(){
  if(!win||win.closed||!refs)return
  const {name,time,button}=refs
  const full=$('#modeTitle').textContent
  const w=win.innerWidth,compact=w<330
  const running=sequences.active&&!sequences.done
  const step=running?sequences.stepLabel(compact):''
  const tone=mainIndex()===solfeggio.id&&w<330
  const title=tone?(w<205?'':'Тоны · ')+record.t.label:full
  const caption=compact&&running&&sequences.focus?title+' · '+step:title
  if(name.textContent!==caption)name.textContent=caption
  const pending=$('#play').classList.contains('pending')
  const left=room.left()
  const clock=limit?format(Math.ceil(left-1e-7)):''
  const bar=button.parentNode
  bar.toggleAttribute('data-clock',!!limit)
  if(limit)bar.style.setProperty('--elapsed',Math.max(0,100*(1-left/(limit*60)))+'%')
  const problem=$('#problem'),failed=!playing&&!problem.hidden&&!problem.hasAttribute('data-local')
  let status
  if(failed)status=compact?'Нет звука':'Звук не загрузился'
  else if(pending)status=w<225?'Загрузка…':'Подготовка звука…'
  else if(sequences.done)status=compact?'Завершено':sequences.focus?'Все циклы завершены':'Последовательность завершена'
  else if(finished)status='Сеанс завершён'
  else if(!limit)status=playing?'Играет':'На паузе'
  else{
   const showStep=running&&(!compact||!sequences.focus)
   const pause=!playing&&(!showStep||w>=237)
   status=[pause&&'Пауза',showStep&&step,clock].filter(Boolean).join(' · ')
  }
  if(time.textContent!==status)time.textContent=status
  const label=failed?'Повторить загрузку':$('#play').getAttribute('aria-label')
  if(button.getAttribute('aria-label')!==label)button.setAttribute('aria-label',label)
  if(refs.pendingAudio!==pending){refs.pendingAudio=pending;button.setAttribute('aria-busy',String(pending))}
  if(refs.playing!==playing){
   refs.playing=playing
   button.classList.toggle('playing',playing)
  }
 }
 // Use one animation clock. The auxiliary window owns it only when the
 // main tab is hidden. A paused or reduced-motion scene needs no loop.
 function wake(){
  if(!refs||win.closed||refs.pending)return
  const view=refs
  view.pending=true
  win.requestAnimationFrame(()=>{
   view.pending=false
   if(view===refs&&document.hidden)render(performance.now())
  })
 }
 function density(radius){
  if(refs)return Math.max(.1,Math.min(refs.w/3.7,refs.h/2.5)/radius)
 }
 // Fit the whole moving track in the window. The main view's idle zoom
 // and vertical shift should not push the ends of a path out of the crop.
 function extent(id){
  const span=width/r
  switch(id){
   case 3:return [4.3,2.97+.32*immersion]
   case 7:return [Math.min(2.52,.36*span)*2.4*(1+.085*immersion),3]
   case 8:return [3.5,3.25+(height*.84/r-3.25)*immersion]
   case 9:return [6.3*Math.min(span*.45/2.89,1+.18*immersion),2.9]
   case 12:return [4.6,height*(.65+.06*immersion)/r]
   case 28:return [3.7,2.98]
   case 33:return [2*(Math.min(2.4,.424*span)+.44),2.55]
   default:return [3.7,2.5]
  }
 }
 function attach(mid){
  if(!refs||win.closed)return false
  const {c,w,h}=refs
  if(!w||!h)return false
  // A resize clears the canvas. Commit its new size in the paint itself.
  if(c.width!==w)c.width=w
  if(c.height!==h)c.height=h
  const [span,rise]=extent(identity),z=sceneScale(identity)
  const scale=Math.min(w/h/span,1/rise)/z
  if(refs.mode!==identity){
   refs.mode=identity
   refs.start=refs.scale??scale
  }
  const u=still?1:Math.min(1,handoff/.88)
  refs.scale=refs.start+(scale-refs.start)*u*u*(3-2*u)
  const k=refs.scale*h/r
  draw.fillStyle='#000'
  draw.fillRect(0,0,w,h)
  pen.attach(draw,k/dpr,w/2-cx*k,h/2-(cy+mid)*k,refs.ratio)
  return true
 }
 async function open(){
  if(win&&!win.closed){win.focus();return}
  if(opening)return
  if('documentPictureInPicture' in window){
   opening=true
   try{win=await window.documentPictureInPicture.requestWindow({width:344,height:274})}catch{}finally{opening=false}
  }
  if(!win||win.closed){
   win=window.open('','sonaMini','popup,width=344,height=274')
   if(!win){toast('Разрешите всплывающие окна для мини-плеера');return}
  }
  const doc=win.document
  doc.title='Sona'
  doc.documentElement.lang='ru'
  const style=doc.createElement('style')
  style.textContent=`
   *{box-sizing:border-box}body{margin:0;color:white;background:black;display:flex;flex-direction:column;align-items:center;height:100dvh;font:14px system-ui}
   canvas{width:100%;min-height:0;flex:1}
   section{--edge:14px;--gap:5px;--size:40px;display:flex;align-items:center;width:100%;gap:var(--gap);padding:9px var(--edge) 13px;position:relative}
   section[data-clock]::before{content:"";position:absolute;inset:0 var(--edge) auto;height:1px;background:linear-gradient(90deg,#ddd var(--elapsed),#303030 var(--elapsed))}
   div{flex:1;min-width:0;letter-spacing:-.015em}
   strong,small{display:block;white-space:nowrap;overflow:hidden;text-overflow:ellipsis}
   strong{font-weight:540}small{font-size:12px;color:#bbb;margin-top:3px;font-variant-numeric:tabular-nums}
   button{flex:none;display:grid;place-items:center;cursor:pointer;border:0;background:transparent;color:#ccc;width:var(--size);height:var(--size);border-radius:50%;padding:0}
   button:hover{background:#1c1c1c;color:white}
   button:active{background:#2b2b2b}
   #toggle{background:white;color:black}
   #toggle:hover{background:#f4f4f4;box-shadow:0 0 0 1px #f4f4f4}
   #toggle:active{background:#d7d7d7;box-shadow:none}
   #toggle:before,#toggle:after{content:"";grid-area:1/1;display:block;width:40%;height:40%;background:black}
   #toggle:before{clip-path:polygon(19% 5%,58% 26%,58% 74%,19% 95%)}
   #toggle:after{clip-path:polygon(54% 24%,99% 49%,99% 51%,54% 76%)}
   #toggle.playing:before{clip-path:polygon(14% 9%,39% 9%,39% 91%,14% 91%)}
   #toggle.playing:after{clip-path:polygon(61% 9%,86% 9%,86% 91%,61% 91%)}
   #toggle[aria-busy=true]:before{clip-path:polygon(17% 19%,51% 19%,51% 81%,17% 81%)}
   #toggle[aria-busy=true]:after{clip-path:polygon(49% 19%,83% 19%,83% 81%,49% 81%)}
   #toggle:active:before,#toggle:active:after{scale:.92}
   svg{width:18px;height:18px}
   button:active svg{scale:.92}button:focus-visible,input:focus-visible{outline:1px solid white;outline-offset:2px}
   label{position:absolute;right:calc(var(--edge) + var(--gap) + var(--size));bottom:calc(12px + var(--size));width:var(--size);height:clamp(74px,100dvh - 66px,128px);padding:7px 0 10px;background:#000;border:1px solid #ffffff36;border-radius:20px;display:flex;flex-direction:column;align-items:center;gap:5px;opacity:0;translate:0 4px;pointer-events:none}
   output{font:500 11px system-ui;font-variant-numeric:tabular-nums;color:#ccc}
   input{appearance:none;writing-mode:vertical-lr;direction:rtl;cursor:pointer;flex:1;min-height:0;width:100%;padding:0;margin:0;background:none;outline-offset:0;touch-action:none}
   input::-webkit-slider-runnable-track{width:2px;background:linear-gradient(to top,white var(--v),#555 var(--v))}
   input::-webkit-slider-thumb{appearance:none;margin-left:-4px;background:white;width:10px;height:10px;border-radius:50%}
   input::-moz-range-track{width:2px;height:100%;background:linear-gradient(to top,white var(--v),#555 var(--v))}
   input::-moz-range-thumb{border:0;width:10px;height:10px;background:white}
   #sound:hover+label,label:hover,label:has(input:focus-visible,input:active){opacity:1;translate:0;pointer-events:auto}
   @media(max-width:329px),(max-height:200px){section{--edge:9px;--size:36px;--gap:4px;padding-block:5px 9px}body{font-size:13px}label{bottom:calc(8px + var(--size))}}
   @media(max-width:279px){section{--edge:7px;--gap:2px;--size:32px}small{font-size:11px}svg{width:16px;height:16px}}
   @media(max-width:214px){section{--edge:6px;--size:30px}body{font-size:12px}}
   @media(prefers-reduced-motion:no-preference){
    button{transition:background-color .18s,color .18s,box-shadow .18s}
    button svg{transition:scale .16s}
    #toggle:before,#toggle:after{transition:clip-path .26s cubic-bezier(.22,.72,.28,1),scale .16s}
    label{transition:opacity .15s,translate .21s cubic-bezier(.18,.8,.24,1)}
    input::-webkit-slider-thumb{transition:scale .16s}
    input:is(:hover,:focus-visible)::-webkit-slider-thumb{scale:1.18}
    input:active::-webkit-slider-thumb{scale:1.32}
   }
   @media(prefers-reduced-motion:reduce){label{translate:none}button:active svg,#toggle:active:before,#toggle:active:after{scale:1}}
  `
  doc.head.append(style)
  doc.body.innerHTML='<canvas aria-hidden="true"></canvas><section><div><strong></strong><small></small></div><button aria-label="К плееру">'+room.icon('expandWindow')+'</button><button id="sound"></button><label><output aria-hidden="true"></output><input type="range" aria-label="Громкость" aria-orientation="vertical"></label><button id="toggle"></button></section>'
  const get=s=>doc.querySelector(s)
  const slider=get('input'),sound=get('#sound')
  refs={c:get('canvas'),name:get('strong'),time:get('small'),button:get('#toggle'),sound,slider,pct:get('output')}
  get('button').onclick=()=>{window.focus();win.close()}
  refs.button.onclick=()=>$('#play').click()
  sound.onclick=()=>setVolume(level?0:previous)
  slider.oninput=()=>setVolume(slider.valueAsNumber/100)
  get('section').addEventListener('wheel',e=>{
   if(e.ctrlKey||e.metaKey||!e.deltaY||!e.target.closest('#sound,label'))return
   e.preventDefault()
   const step=Math.min(4,Math.ceil(Math.abs(e.deltaY)*(e.deltaMode?1:1/30)))
   const v=Math.min(100,Math.max(0,slider.valueAsNumber-Math.sign(e.deltaY)*step))
   if(v!==slider.valueAsNumber)setVolume(v/100)
  },{passive:false})
  volume()
  doc.onkeydown=e=>{if(e.code==='Space'&&!e.target.matches('button,input')){e.preventDefault();if(!e.repeat)refs.button.click()}}
  draw=refs.c.getContext('2d',{alpha:false})
  const current=win
  const fit=()=>{
   if(current!==win)return
   update()
   const c=refs.c,d=win.devicePixelRatio
   const w=Math.round(c.clientWidth*d),h=Math.round(c.clientHeight*d)
   if(refs.w===w&&refs.h===h)return
   refs.w=w;refs.h=h;refs.ratio=d
   if(document.hidden)invalidateSize()
   else{frame=-1;requestPaint()}
  }
  const observer=new win.ResizeObserver(fit)
  observer.observe(refs.c)
  win.addEventListener('resize',fit)
  win.addEventListener('pagehide',()=>{
   observer.disconnect()
   current.removeEventListener('resize',fit)
   if(win===current){
    refs=null;draw=null;win=null
    trimSurface()
    // The opener may have become idle while the compact view had focus.
    resetIdle()
   }
  },{once:true})
  update();fit()
 }
 window.addEventListener('pagehide',()=>win?.close())
 return {open,update,volume,wake,density,attach,get opened(){return !!refs}}
})()
