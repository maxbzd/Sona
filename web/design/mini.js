'use strict'
// Mirror the current drawing and the original controls. No second audio graph.
const miniPlayer=(()=>{
 let win,draw,refs
 function update(){
  if(!win||win.closed||!refs)return
  const {name,time,button}=refs
  const full=$('#modeTitle').textContent
  const title=win.innerWidth<330&&mainIndex()===solfeggio.id?'Тоны · '+record.t.label:full
  if(name.textContent!==title)name.textContent=title
  const phase=sequences.focus&&playing?sequences.cycleLabel()+' · ':playing?'':'Пауза · '
  const pending=$('#play').classList.contains('pending')
  const status=pending?'Подготовка звука…':sequences.done?(sequences.focus?'Все циклы завершены':'Последовательность завершена'):finished?'Сеанс завершён':limit?phase+format(Math.ceil(room.left()-1e-7)):playing?'Играет':'На паузе'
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
  if(refs)return Math.max(.1,1.5*Math.min(refs.c.width/3.7,refs.c.height/2.5)/radius)
 }
 function mirror(){
  if(!refs||win.closed||!r)return
  const {width:w,height:h}=refs.c
  if(!w||!h)return
  const mid=cy+(height*.5-cy)*immersion*immersion*(3-2*immersion)
  const k=Math.min(w/(r*3.7),h/(r*2.5))
  draw.fillStyle='#000'
  draw.fillRect(0,0,w,h)
  draw.drawImage(canvas,w/2-cx*k,h/2-mid*k,width*k,height*k)
 }
 async function open(){
  if(win&&!win.closed){win.focus();return}
  if('documentPictureInPicture' in window){
   try{win=await window.documentPictureInPicture.requestWindow({width:344,height:274})}catch{}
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
  draw=refs.c.getContext('2d')
  const current=win
  const fit=()=>{
   if(current!==win)return
   update()
   const c=refs.c,d=win.devicePixelRatio
   const w=Math.round(c.clientWidth*d),h=Math.round(c.clientHeight*d)
   if(c.width===w&&c.height===h)return
   c.width=w;c.height=h
   mirror()
   if(document.hidden)invalidateSize()
  }
  const observer=new win.ResizeObserver(fit)
  observer.observe(refs.c)
  win.addEventListener('resize',fit)
  win.addEventListener('pagehide',()=>{
   observer.disconnect()
   current.removeEventListener('resize',fit)
   if(win===current){refs=null;draw=null;win=null}
  },{once:true})
  update();fit()
 }
 window.addEventListener('pagehide',()=>win?.close())
 return {open,update,mirror,wake,density}
})()
