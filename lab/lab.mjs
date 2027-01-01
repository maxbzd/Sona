import {timeline,locate,differences,names} from './plan.mjs'
import {Deck} from './deck.mjs?v=4'
const $=id=>document.getElementById(id)
const play=$('play'),seek=$('seek'),canvas=document.querySelector('canvas')
const fmt=t=>new Date(Math.floor(t)*1000).toISOString().slice(11,19)
const buttons=id=>[...$(id).querySelectorAll('button')]
const select=(id,value)=>buttons(id).forEach(b=>b.setAttribute('aria-pressed',b.value===String(value)))
const reduced=matchMedia('(prefers-reduced-motion: reduce)')
function reveal(element,start=.42,y=3){
  if(reduced.matches||document.hidden||!element.animate)return
  // Rapid selections should replace a transition rather than queue them.
  element.getAnimations().forEach(a=>{if(a.id==='reveal')a.cancel()})
  element.animate([{opacity:start,translate:'0 '+y+'px'},{opacity:1,translate:'0 0'}],
    {id:'reveal',duration:225,easing:'cubic-bezier(.18,.8,.24,1)'})
}
const random=()=>crypto.getRandomValues(new Uint32Array(1))[0]
const storeKey='sona.lab.v2'
let trials=[],trial,data,chart='map',timer,scrub,firstHeard,active,mark,targets,pausedError=''
const deck=new Deck(status=>{
  pausedError=status
  play.setAttribute('aria-busy',String(!!deck.run&&!deck.run.ready))
  play.classList.toggle('on',!!deck.run)
  play.setAttribute('aria-label',deck.run?'Пауза':'Слушать')
  tick()
})
function save(){
  try{
    localStorage.setItem(storeKey,JSON.stringify(trials))
    $('storageWarning').hidden=true
  }catch{$('storageWarning').hidden=false}
}
function validNote(n,duration){
  return n&&Number.isFinite(n.time)&&n.time>=0&&n.time<=duration&&
    [0,1].includes(n.side)&&typeof n.text==='string'&&n.text.trim()
}
function readTrials(){
  try{
    const saved=JSON.parse(localStorage.getItem(storeKey))
    if(!Array.isArray(saved))return []
    const lengths=buttons('duration').map(b=>+b.value)
    return saved.filter(t=>t&&Number.isInteger(t.mode)&&names[t.mode]&&lengths.includes(t.duration)&&
      Number.isInteger(t.seed)&&t.seed>=0&&t.seed<=0xffffffff&&[0,1].includes(t.guided)).map(t=>({
        mode:t.mode,duration:t.duration,seed:t.seed,guided:t.guided,date:t.date,
        notes:Array.isArray(t.notes)?t.notes.filter(n=>validNote(n,t.duration)):[],
        heard:[0,1].map(i=>t.heard?.[i]===true),
        answer:[0,1,2].includes(t.answer)?t.answer:undefined
      }))
  }catch{return []}
}
// A draft belongs to one pair in this tab. Keep the original time and side
// even if the user seeks or switches to another comparison before saving.
const drafts=new WeakMap()
const draftKey=()=>[storeKey,'draft',trial.mode,trial.duration,trial.seed,trial.date].join('.')
function keepDraft(){
  const draft=mark&&{...mark,text:$('note').value}
  drafts.set(trial,draft)
  try{
    if(draft)sessionStorage.setItem(draftKey(),JSON.stringify(draft))
    else sessionStorage.removeItem(draftKey())
  }catch{}
}
function restoreDraft(){
  let draft=drafts.get(trial)
  if(draft===undefined){
    try{draft=JSON.parse(sessionStorage.getItem(draftKey()))}catch{}
  }
  mark=validNote(draft,trial.duration)?{time:draft.time,side:draft.side}:null
  $('note').value=mark?draft.text:''
}
const wave=new Float32Array(4096),freq=new Float32Array(2048),bands=new Float32Array(48)
let accent, lastCheck
const history=[],clamp=n=>Math.min(1,Math.max(0,n))
function sample(){
  deck.meter.getFloatTimeDomainData(wave)
  deck.meter.getFloatFrequencyData(freq)
  const level=10*Math.log10(1e-12+wave.reduce((s,x)=>s+x*x,0)/wave.length)
  bands.fill(0)
  let sum=0,peak=0,hz=0
  for(let i=2;i<freq.length;i++){
    const value=10**(freq[i]/10)
    sum+=value
    if(value>peak){peak=value;hz=Math.round(i*ctx.sampleRate/4096)}
    bands[Math.min(47,Math.floor(Math.log2(i/2)*4.8))]+=value
  }
  let density=0
  for(const b of bands){
    const p=b/sum
    if(p>0)density-=p*Math.log(p)/Math.log(48)
  }
  // Only compare consecutive half-second windows heard without seeking or switching.
  const t=deck.time,side=deck.side
  if(history.length>=10 && (!lastCheck||t-lastCheck>.45) && deck.volume){
    lastCheck=t
    const previous=history.slice(-10)
    const mean=a=>10*Math.log10(a.reduce((s,v)=>s+10**(v.level/10),0)/a.length)
    const left=mean(previous.slice(0,5)),right=mean(previous.slice(-5))
    const delta=Math.abs(right-left)
    if(previous[0].side===side&&previous.every(v=>v.audible)&&t-previous[0].t<1.35&&
        Math.min(left,right)>-60 && delta>Math.max(6,accent?.delta??0)){
      accent={time:t-.5,side,delta}
      $('accent').parentElement.hidden=false
      $('accent').textContent='AB'[side]+' · '+fmt(accent.time)+' · '+delta.toFixed(1)+' дБ'
    }
  }
  history.push({level,density,hz,t,side,audible:!!deck.volume})
  if(history.length>150)history.shift()
}
function tick(){
  clearTimeout(timer)
  if(!trial)return
  const t=scrub??deck.time
  if(scrub==null)seek.value=t
  const ts=fmt(t)
  $('position').textContent=ts
  $('stamp').textContent=(mark?fmt(mark.time):ts)+' · '+('AB'[mark?.side??deck.side])
  seek.setAttribute('aria-valuetext',ts)
  $('needle').style.left=(100*t/deck.duration)+'%'
  const ids=deck.plans.map(p=>locate(p,t))
  const different=deck.plans[0][ids[0]].id!==deck.plans[1][ids[1]].id
  const status=pausedError||(different?'Разные фрагменты':'Общий фрагмент')
  if($('status').textContent!==status)$('status').textContent=status
  if(deck.run){
    if(deck.run.ready&&scrub==null){
      sample()
      if(!different||active!==deck.side||!deck.volume||history.at(-1).level < -85){
        firstHeard=t
        active=deck.side
      }else if(t-firstHeard>=1&&!trial.heard[deck.side]){
        trial.heard[deck.side]=true
        save();vote()
      }
    }else active=null
    timer=setTimeout(tick,100)
  }else active=null
  const end=history.at(-1)
  $('measure').textContent=chart==='map'?'Фрагмент '+(ids[deck.side]+1)+' из '+deck.plans[deck.side].length:
    !end?'Запустите звук':chart==='level'?end.level.toFixed(1)+' dBFS':chart==='bands'?'Пик · '+end.hz+' Гц':Math.round(end.density*100)+' %'
  if(chart!=='map')draw()
}
function draw(){
  if(!trial)return
  const w=canvas.clientWidth,h=canvas.clientHeight,d=Math.min(2,devicePixelRatio)
  if(canvas.width!==Math.floor(w*d)||canvas.height!==Math.floor(h*d)){
    canvas.width=w*d;canvas.height=h*d
  }
  const c=canvas.getContext('2d')
  c.setTransform(d,0,0,d,0,0)
  c.clearRect(0,0,w,h)
  const line=(x,y,end,bottom,color,width=1)=>{
    c.strokeStyle=color;c.lineWidth=width
    c.beginPath();c.moveTo(x,y);c.lineTo(end,bottom);c.stroke()
  }
  for(let i=0;i<=12;i++){
    const x=Math.round(w*i/12)+.5
    line(x,0,x,h,i%3?'#101010':'#202020')
    line(x,h-5,x,h,'#777')
  }
  if(chart==='map'){
    const plan=deck.plans[deck.side],bank=data.texture.banks[deck.mode]
    const step=w<480?2.5:3.5
    const energy=plan.map(c=>bank[c.item.file]?.[18]??0)
    const lo=Math.min(...energy),span=Math.max(.01,Math.max(...energy)-lo)
    const mid=h*.52
    for(let x=1;x<w;x+=step){
      const t=x*deck.duration/w,i=locate(plan,t),clip=plan[i]
      const a=(energy[i]-lo)/span
      const phase=(t-clip.start)/clip.step
      const y=h*(.05+.36*a)*(.73+.27*Math.sin(phase*Math.PI))
      line(x,mid-y,x,mid+y,'#555',1.6)
      line(x,mid-y*.78,x,mid+y*.78,'#eee',1.4)
    }
    for(const n of trial.notes){
      const x=n.time*w/deck.duration
      line(x,0,x,h,'#999');line(x,4,x+6,4,'white',6)
    }
  }else if(chart==='bands'){
    for(let i=0;i<bands.length;i++){
      const x=(i+.5)*w/bands.length
      const y=clamp((10*Math.log10(bands[i]+1e-12)+92)/82)
      line(x,h*.9,x,h*(.9-.82*y),'#ccc',w/80)
    }
  }else{
    history.forEach((v,i)=>{
      const ratio=chart==='density'?v.density:clamp((v.level+75)/70)
      const x=(150-history.length+i)*w/150
      line(x,h*.94,x,h*(.94-.87*ratio),'#ddd',Math.max(1,w/240))
    })
  }
}
function seekTo(t){
  t=Math.max(0,Math.min(deck.duration-1,t))
  scrub=null;lastCheck=0;history.length=0;bands.fill(0)
  if(deck.run)deck.start(t)
  else{deck.position=t;tick()}
}
function focusSide(i){
  if(i!==deck.side){history.length=0;bands.fill(0)}
  deck.choose(i)
  select('tracks',i)
  draw();tick()
}
function vote(){
  const done=trial.answer!=null,ok=trial.heard.every(Boolean)
  $('answers').hidden=done||!targets.length
  $('next').hidden=!done&&targets.length>0
  for(const b of buttons('answers'))b.disabled=!ok
  $('question').textContent=done?['Вы выбрали A','Вы выбрали B','Разницы не заметили'][trial.answer]:'Какой вариант приятнее?'
  const remaining=trial.heard[0]?'B':trial.heard[1]?'A':null
  $('answer').textContent=done?['A — адаптивный  ·  B — обычный','A — обычный  ·  B — адаптивный'][trial.guided]:
    !targets.length?'Планы совпали. Попробуйте другую пару.':ok?'Выбор откроет названия версий.':
    remaining?'Теперь послушайте вариант '+remaining+' в месте, где записи различаются.':'Перейдите к различию и послушайте по секунде A и B.'
}
function notes(added){
  $('count').textContent=trial.notes.length||''
  const ul=document.querySelector('ul')
  const ordered=[...trial.notes].sort((a,b)=>a.time-b.time)
  const retained=new Set(ordered)
  for(const li of [...ul.children])if(!retained.has(li.note))li.remove()
  for(const [i,n] of ordered.entries()){
    // Existing rows keep focus and never replay an entrance animation.
    if(ul.children[i]?.note===n)continue
    const li=document.createElement('li'),text=document.createElement('span')
    li.note=n
    const at=document.createElement('button'),del=document.createElement('button')
    at.textContent=fmt(n.time)+' · '+'AB'[n.side]
    at.onclick=()=>{focusSide(n.side);seekTo(n.time)}
    text.textContent=n.text
    del.textContent='×';del.setAttribute('aria-label','Удалить заметку')
    del.onclick=()=>{
      const next=li.nextElementSibling||li.previousElementSibling
      const restore=del.matches(':focus-visible')
      trial.notes.splice(trial.notes.indexOf(n),1)
      save();notes();draw()
      if(next)reveal(next,.82,-4)
      if(restore)(next?.firstElementChild||$('note')).focus({preventScroll:true})
    }
    li.append(at,text,del)
    ul.insertBefore(li,ul.children[i]||null)
    if(n===added)reveal(li,.16,5)
  }
}
function change(mode,duration,fresh=false,prior){
  deck.stop()
  let pair=prior||!fresh&&trials.findLast(r=>r.mode===mode&&r.duration===duration)
  const existing=!!pair
  if(!pair){
    pair={mode,duration,seed:random(),guided:random()%2,notes:[],heard:[false,false],date:new Date().toISOString()}
    trials.push(pair)
  }
  let plans
  for(let i=0;i<12;i++){
    if(i)pair.seed=random()
    plans=[0,1].map(side=>timeline(data,mode,duration,pair.seed,side===pair.guided))
    targets=differences(plans,duration)
    if(targets.length || existing)break
  }
  trial=pair
  accent=null;lastCheck=0
  $('accent').parentElement.hidden=true
  scrub=null;pausedError='';history.length=0;bands.fill(0)
  const pairs=trials.filter(r=>r.mode===mode&&r.duration===duration)
  $('past').parentElement.hidden=pairs.length<2
  $('past').replaceChildren(...pairs.map((r,i)=>new Option('Пара '+(i+1)+' · '+new Date(r.date).toLocaleString('ru'),i,false,r===trial)))
  $('past').onchange=()=>change(mode,duration,false,pairs[+$('past').value])
  Object.assign(deck,{mode,duration,position:0,plans})
  $('mode').value=mode
  $('length').textContent=fmt(duration)
  seek.max=duration
  restoreDraft()
  select('duration',duration)
  focusSide(0);notes();vote();draw();save()
  $('jump').disabled=!targets.length
  chartMode('map')
}
function chartMode(value){
  if(value!==chart)reveal(canvas,.52,0)
  chart=value;select('charts',chart)
  $('needle').hidden=seek.hidden=chart!=='map'
  $('hover').hidden=true
  $('hint').textContent={map:'Карта активности. Нажмите на график или перейдите к различию.',level:'Средний уровень сигнала за последние 15 секунд прослушивания.',density:'Распределение энергии по спектру за последние 15 секунд.',bands:'Спектр в реальном времени · от 23 Гц до 24 кГц.'}[chart]
  draw();tick()
}
async function init(){
  $('retry').hidden=true
  $('status').textContent='Подготовка графиков…'
  const request=new AbortController(),{signal}=request
  const timeout=setTimeout(()=>request.abort(),25000)
  let texture
  try{
    const metadata=fetch('../studio/texture.json?v=1',{signal}).then(r=>{
      if(!r.ok)throw Error('Не удалось загрузить карту активности')
      return r.json()
    })
    ;[texture]=await Promise.all([metadata,loadFocus(signal),...Object.values(extended).map(list=>loadMode(list,signal))])
    signal.throwIfAborted()
    if(!texture?.banks)throw Error('Нет карты активности')
  }finally{clearTimeout(timeout);request.abort()}
  data={texture,short:groups,bank:deepBank,openings:focusOpenings,errors:joinErrors,
    matches:focusMatches,banks:extended,Plan:Object.assign(FocusPlan,{FlowPlan,SleepPlan,pickClip})}
  trials=readTrials()
  $('mode').replaceChildren()
  names.forEach((name,i)=>{if(name)$('mode').add(new Option(name,i))})
  change(0,1800)
  document.querySelectorAll('main [inert]').forEach(node=>node.inert=false)
  play.disabled=false
  play.onclick=()=>{
    if(deck.run)deck.stop()
    else{history.length=0;bands.fill(0);lastCheck=0;deck.start()}
  }
  $('mode').onchange=e=>change(+e.target.value,deck.duration)
  for(const b of buttons('duration'))b.onclick=()=>{if(+b.value!==deck.duration)change(deck.mode,+b.value)}
  for(const b of buttons('charts'))b.onclick=()=>chartMode(b.value)
  for(const b of buttons('tracks'))b.onclick=()=>focusSide(+b.value)
  for(const b of buttons('answers'))b.onclick=()=>{
    if(trial.answer!=null||!trial.heard.every(Boolean))return
    trial.answer=+b.value
    save();vote()
  }
  $('next').onclick=()=>change(deck.mode,deck.duration,true)
  $('back').onclick=()=>seekTo(deck.time-15)
  $('forward').onclick=()=>seekTo(deck.time+15)
  $('accent').onclick=()=>{
    focusSide(accent.side)
    seekTo(accent.time-2)
  }
  $('jump').onclick=()=>{
    const target=targets.find(i=>i>deck.time+3)??targets[0]
    if(target!=null)seekTo(Math.max(0,target-1))
  }
  seek.oninput=()=>{scrub=+seek.value;tick()}
  seek.onchange=()=>seekTo(+seek.value)
  // A transparent range still reserves space for its thumb. A few pixels
  // here can shift the position by minutes on an eight-hour recording.
  let dragging=null
  function point(e){
    const {left,width}=seek.getBoundingClientRect()
    const x=clamp((e.clientX-left)/width)*width
    const second=Math.min(deck.duration-1,Math.round(x/width*deck.duration))
    const hover=$('hover')
    hover.hidden=false
    hover.style.left=Math.min(width-42,Math.max(42,x))+'px'
    hover.textContent=fmt(second)
    return second
  }
  seek.onpointerdown=e=>{
    if(e.button!==0||!e.isPrimary||dragging!=null)return
    e.preventDefault()
    seek.focus({preventScroll:true})
    seek.setPointerCapture(e.pointerId)
    dragging=e.pointerId
    scrub=point(e);tick()
  }
  seek.onpointermove=e=>{
    if(e.pointerId===dragging){scrub=point(e);tick()}
    else if(dragging==null&&e.pointerType==='mouse')point(e)
  }
  seek.onpointerup=e=>{
    if(e.pointerId!==dragging)return
    dragging=null
    seekTo(point(e))
    if(e.pointerType!=='mouse')$('hover').hidden=true
  }
  seek.onlostpointercapture=e=>{
    if(e.pointerId!==dragging)return
    dragging=null;scrub=null;$('hover').hidden=true;tick()
  }
  seek.onpointerleave=()=>{if(dragging==null)$('hover').hidden=true}
  let vol=45
  $('volume').oninput=()=>{
    const v=+$('volume').value
    if(v)vol=v
    $('volume').style.setProperty('--v',v+'%')
    deck.setVolume(v/100)
    $('mute').setAttribute('aria-pressed',!v)
    $('mute').setAttribute('aria-label',v?'Выключить звук':'Включить звук')
  }
  $('mute').onclick=()=>{$('volume').value=deck.volume?0:vol;$('volume').oninput()}
  const note=$('note')
  note.oninput=()=>{
    if(!note.value.trim())mark=null
    else if(!mark)mark={time:Math.floor(deck.time),side:deck.side}
    keepDraft();tick()
  }
  document.querySelector('form').onsubmit=e=>{
    e.preventDefault()
    if(!mark||!note.value.trim())return
    const added={...mark,text:note.value.trim()}
    trial.notes.push(added)
    mark=null;note.value='';keepDraft();tick()
    save();notes(added);draw()
  }
  $('export').onclick=()=>{
    const results=trials.map(({guided,...r})=>({...r,name:names[r.mode],adaptive:r.answer==null?null:'AB'[guided]}))
    const a=document.createElement('a')
    a.href=URL.createObjectURL(new Blob([JSON.stringify({version:2,results},null,2)],{type:'application/json'}))
    a.download='sona-lab.json';a.click()
    setTimeout(()=>URL.revokeObjectURL(a.href),1500)
  }
  new ResizeObserver(draw).observe(canvas)
  window.addEventListener('pagehide',()=>deck.stop())
}
async function start(){
  try{await init()}
  catch(e){
    console.error(e)
    $('status').textContent='Данные недоступны'
    $('retry').hidden=false
  }
}
clearTimeout(labBoot)
if(typeof groups==='undefined'||typeof extended==='undefined'||typeof loadFocus!=='function'){
  labLoadError()
}else{
  $('retry').onclick=start
  start()
}
