'use strict'
// Mirror the current drawing and the original controls. No second audio graph.
const miniPlayer=(()=>{
 let win,draw,refs,opening=false
 function update(){
  if(!win||win.closed||!refs)return
  const {name,time,button}=refs
  const full=$('#modeTitle').textContent
  const w=win.innerWidth,compact=w<290
  const running=sequences.active&&!sequences.done
  const step=running?sequences.stepLabel(compact):''
  const tone=mainIndex()===solfeggio.id&&w<330
  const title=tone?(w<205?'':'Тоны · ')+record.t.label:full
  const caption=compact&&running&&sequences.focus?title+' · '+step:title
  if(name.textContent!==caption)name.textContent=caption
  const pending=$('#play').classList.contains('pending')
  const clock=limit?format(Math.ceil(room.left()-1e-7)):''
  let status
  if(pending)status=w<225?'Загрузка…':'Подготовка звука…'
  else if(sequences.done)status=compact?'Завершено':sequences.focus?'Все циклы завершены':'Последовательность завершена'
  else if(finished)status='Сеанс завершён'
  else if(!limit)status=playing?'Играет':'На паузе'
  else{
   const showStep=running&&(!compact||!sequences.focus)
   const pause=!playing&&(!showStep||w>=237)
   status=[pause&&'Пауза',showStep&&step,clock].filter(Boolean).join(' · ')
  }
  if(time.textContent!==status)time.textContent=status
  const label=$('#play').getAttribute('aria-label')
  if(button.getAttribute('aria-label')!==label)button.setAttribute('aria-label',label)
  if(refs.pendingAudio!==pending){refs.pendingAudio=pending;button.setAttribute('aria-busy',String(pending))}
  if(refs.playing!==playing){
   refs.playing=playing
   button.innerHTML=room.icon(playing?'pause':'play')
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
  style.textContent='*{box-sizing:border-box}body{margin:0;color:white;background:black;display:flex;flex-direction:column;align-items:center;height:100dvh;font:14px system-ui}canvas{width:100%;min-height:0;flex:1}section{display:flex;align-items:center;width:100%;gap:10px;padding:8px 16px 14px}div{flex:1;min-width:0}strong,small{display:block;white-space:nowrap;overflow:hidden;text-overflow:ellipsis}strong{font-weight:500}small{color:#bbb;margin-top:3px;font-variant-numeric:tabular-nums}button{flex:none;display:grid;place-items:center;cursor:pointer;background:none;border:0;color:#ccc;width:36px;height:36px;border-radius:50%}button:last-child{background:#fff;color:#000}svg{width:18px;height:18px}button:hover{opacity:.75}button[aria-busy=true]{background:#ccc}@media(max-width:329px),(max-height:200px){section{padding:5px 10px 9px;gap:4px}body{font-size:13px}}button:active svg{scale:.9}button:focus-visible{outline:1px solid white;outline-offset:3px}@media(prefers-reduced-motion:no-preference){button{transition:opacity .2s}button svg{transition:scale .15s}}'
  doc.head.append(style)
  doc.body.innerHTML='<canvas></canvas><section><div><strong></strong><small></small></div><button aria-label="К плееру">'+room.icon('expandWindow')+'</button><button></button></section>'
  const get=s=>doc.querySelector(s)
  refs={c:get('canvas'),name:get('strong'),time:get('small'),button:get('button:last-child')}
  get('button').onclick=()=>{window.focus();win.close()}
  refs.button.onclick=()=>$('#play').click()
  doc.onkeydown=e=>{if(e.code==='Space'&&e.target.tagName!=='BUTTON'){e.preventDefault();if(!e.repeat)refs.button.click()}}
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
   if(win===current){refs=null;draw=null;win=null;trimSurface()}
  },{once:true})
  update();fit()
 }
 window.addEventListener('pagehide',()=>win?.close())
 return {open,update,wake,density,attach,get opened(){return !!refs}}
})()
