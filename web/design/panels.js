'use strict'
// Only animate the frame. An inverse scale keeps the new text and line art
// at their final size while the sheet changes shape. The actual dialog and
// its accessible controls are ready synchronously, even on rapid Back taps.
const panelMotion=(()=>{
 const active=new WeakMap(),pending=new WeakSet()
 const ease='cubic-bezier(.18,.8,.24,1)'
 function stop(node){
  const list=active.get(node)
  if(list)for(const animation of list)animation.cancel()
  active.delete(node)
 }
 function run(node,frames,duration=260){
  if(still||document.hidden||!node.isConnected)return
  stop(node)
  active.set(node,[node.animate(frames,{duration,easing:ease})])
 }
 function change(box){
  if(!box.open||still||document.hidden||pending.has(box))return
  const before=box.getBoundingClientRect()
  if(!before.height||!before.width)return
  stop(box)
  pending.add(box)
  queueMicrotask(()=>{
   pending.delete(box)
   if(!box.open||still||document.hidden)return
   const after=box.getBoundingClientRect()
   if(!after.width||!after.height)return
   const [header,body]=box.children
   const u=after.width/box.offsetWidth
   const dy=(before.y-after.y+(before.height-after.height)*.5)/u
   const sx=before.width/after.width,sy=before.height/after.height
   const timing={duration:300,easing:ease}
   const shell=[],ink=[],bar=[]
   // Sample the reciprocal, not just its endpoints. The latter stretches
   // glyphs mid-transition, especially on tall phone sheets.
   for(let k=0;k<=16;k++){
    const t=k/16,w=sx+(1-sx)*t,h=sy+(1-sy)*t
    shell.push({transform:'translateY('+(1-t)*dy+'px) scale('+w+','+h+')'})
    const transform='scale('+1/w+','+1/h+')'
    ink.push({transform,opacity:.12+.88*t*t})
    bar.push({transform,opacity:.72+.28*t})
   }
   const motion=[box.animate(shell,timing),header.animate(bar,timing),body.animate(ink,timing)]
   active.set(box,motion)
   motion[0].onfinish=()=>{if(active.get(box)===motion)active.delete(box)}
  })
 }
 function shift(rows,draw,target){
  if(still||!rows.childElementCount){draw();return}
  const old=new Map([...rows.children].map(row=>[row.step,row.getBoundingClientRect()]))
  draw()
  const positions=[...rows.children].map(row=>[row,row.getBoundingClientRect()])
  for(const [row,rect] of positions){
   const prev=old.get(row.step)
   if(!prev)run(row,[{opacity:0,translate:'0 7px'},{opacity:1,translate:'0 0'}])
   else if(rect.height&&Math.abs(prev.top-rect.top)>1){
    const distance=(prev.top-rect.top)*row.offsetHeight/rect.height
    const front=row.step===target
    // Two rows cross for a few frames. Give the moving one an opaque
    // backing so neither title nor timer ever prints over its neighbour.
    const layer=front?{backgroundColor:'#000',zIndex:1}:{}
    run(row,[{...layer,translate:'0 '+distance+'px'},{...layer,translate:'0 0'}],285)
   }
  }
 }
 // On engines without a discrete top-layer exit, keep the actual sheet
 // in the same position for the fade. No copy of its controls or canvases.
 function retainForExit(box){
  let release
  function reset(){
   clearTimeout(release)
   box.inert=false
   if(!box.open)delete box.dataset.present
  }
  box.addEventListener('beforetoggle',event=>{
   if(event.newState==='open')reset()
  })
  const state=new MutationObserver(()=>{
   if(box.open){
    reset()
    box.dataset.present=''
   }else if(still||document.hidden)reset()
   else{
    box.inert=true
    release=setTimeout(reset,190)
   }
  })
  state.observe(box,{attributes:true,attributeFilter:['open']})
 }
 for(const box of document.querySelectorAll('dialog')){
  if(!CSS.supports('(transition-behavior:allow-discrete) and (overlay:auto)'))retainForExit(box)
  // Releasing a press or a slider drag outside a sheet can send a click
  // to the dialog itself. Only a gesture started on the backdrop dismisses.
  function outside(event){
   if(event.target!==box)return false
   const {left,top,right,bottom}=box.getBoundingClientRect()
   return event.clientX<left||event.clientX>right||event.clientY<top||event.clientY>bottom
  }
  let backdrop=false
  box.addEventListener('pointerdown',event=>{
   backdrop=event.isPrimary&&event.button===0&&outside(event)
  },true)
  box.addEventListener('pointercancel',()=>{backdrop=false})
  box.onclick=event=>{
   const dismiss=backdrop&&outside(event)
   backdrop=false
   if(dismiss)box.close()
  }
  box.addEventListener('close',()=>{
   backdrop=false
   if(!box.open)stop(box)
  })
 }
 return {change,shift,run,stop}
})()
