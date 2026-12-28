import {locate} from './plan.mjs'
const shape=t=>Math.sin(Math.PI*.5*t)
function automate(param,at,from,span,position,fn){
  if(!span||position>=from+span)return
  const time=Math.max(position,from)
  param.setValueAtTime(fn((time-from)/span),at+time-position)
  for(let i=1;i<=96;i++){
    const next=from+span*i/96
    if(next>time)param.linearRampToValueAtTime(fn(i/96),at+next-position)
  }
}
function correction(c,t){
  const curve=c?.join?.curve
  if(!curve)return 1
  const x=t*(curve.length-1),i=Math.floor(x)
  return curve[i]+((curve[i+1]??curve[i])-curve[i])*(x-i)
}
async function curves(c,signal){
  if(c?.join?.from!=null&&!c.join.curve){
    await loadCurves(c.join.from,signal)
    c.join.curve=joins[c.join.from+'-'+c.join.to]
    if(!c.join.curve)throw Error('Нет кривой перехода')
  }
}
async function load(c,signal){
  if(c.item.file.endsWith('.opus'))return readDeep(c.item,signal)
  const buffer=await ctx.decodeAudioData(await soundBytes('audio/'+c.item.file,signal))
  if(buffer.numberOfChannels!==2||Math.abs(buffer.duration-c.item.seconds)>.15)throw Error('Неполная запись')
  return buffer
}
function schedule(run,side,index,buffer){
  const plan=run.plans[side],c=plan[index],next=plan[index+1]
  const position=Math.max(run.start,c.start),at=run.base+position
  const source=ctx.createBufferSource(),env=ctx.createGain(),trim=ctx.createGain()
  source.buffer=buffer
  source.playbackRate.value=c.rate
  trim.gain.value=c.item.gain
  source.connect(trim).connect(env).connect(run.bus[side])
  const enter=c.enter || (run.mode===0 ? (c.item.file.startsWith('focus-first-')?1:6) :
    c.item.file.endsWith('.opus') ? (run.mode===12&&c.item.start===0?1:c.overlap/2):0)
  automate(env.gain,at,c.start,enter,position,t=>shape(t)*correction(c,t))
  automate(env.gain,at,c.start+c.step,c.overlap,position,t=>shape(1-t)*correction(next,t))
  source.start(at,c.offset+(position-c.start)*c.rate,(c.end-position)*c.rate)
  run.nodes.add(source)
  source.onended=()=>{source.disconnect();run.nodes.delete(source)}
}
export class Deck {
  constructor(notify){
    this.notify=notify
    this.owner=playbackOwner(()=>this.stop())
    const reconcile=()=>this.owner.check()
    for(const event of ['pageshow','focus'])addEventListener(event,reconcile)
    document.addEventListener('visibilitychange',()=>{if(!document.hidden)reconcile()})
    this.side=0
    this.volume=.45
    this.position=0
  }
  get time(){
    return this.run?.ready ? Math.min(this.duration,Math.max(this.run.start,ctx.currentTime-this.run.base)) : this.position
  }
  setVolume(value){
    this.volume=value
    this.output?.gain.setTargetAtTime(value,ctx.currentTime,.015)
  }
  choose(side){
    this.side=side
    if(this.run?.ready)this.run.bus.forEach((b,i)=>b.gain.setTargetAtTime(+(i===side),ctx.currentTime,.012))
  }
  stop(){
    this.position=this.time
    const run=this.run
    this.run=null
    if(!run)return
    clearTimeout(run.timeout)
    run.request.abort()
    if(run.ready){
      const g=run.mix.gain,now=ctx.currentTime,v=g.value
      g.cancelScheduledValues(now)
      g.setValueAtTime(v,now)
      g.setTargetAtTime(0,now,.006)
      for(const s of run.nodes)s.stop(now+.045)
    }
    // Disconnect even a partially constructed graph after a failed load.
    // A new run can reuse the context before the previous fade has ended.
    setTimeout(()=>{
      run.mix?.disconnect()
      if(!this.run&&ctx?.state==='running')ctx.suspend().catch(()=>{})
    },100)
    this.notify('')
  }
  async start(position=this.position){
    if(!this.run)this.owner.claim()
    else{
      this.owner.check()
      if(!this.run)return
      this.stop()
    }
    position=this.position=position>=this.duration?0:Math.max(0,position)
    const run=this.run={mode:this.mode,plans:this.plans,request:new AbortController(),nodes:new Set(),start:position}
    const signal=run.request.signal
    const fail=error=>{
      if(signal.aborted)return
      console.error(error)
      this.stop()
      this.notify('Не удалось загрузить звук. Повторите запуск.')
    }
    this.notify('Загрузка пары…')
    try{
      if(!ctx){
        ctx=new AudioContext({sampleRate:48000})
        this.output=ctx.createGain()
        this.output.gain.value=this.volume
        this.output.connect(ctx.destination)
        this.meter=ctx.createAnalyser()
        this.meter.fftSize=4096
        this.meter.smoothingTimeConstant=.5
        this.meter.connect(this.output)
      }
      let timeout
      try{
        await Promise.race([ctx.resume(),new Promise((_,reject)=>{
          timeout=setTimeout(()=>reject(Error('Устройство не отвечает')),4500)
        })])
      }finally{clearTimeout(timeout)}
      if(signal.aborted){
        if(!this.run&&ctx.state==='running')ctx.suspend().catch(()=>{})
        return
      }
      run.mix=ctx.createGain()
      run.mix.connect(this.meter)
      const pending=new Map()
      const clip=async(plan,i)=>{
        const c=plan[i],name=c.item.file
        if(!pending.has(name))pending.set(name,load(c,signal))
        const [buffer]=await Promise.all([pending.get(name),curves(c,signal),curves(plan[i+1],signal)])
        return buffer
      }
      const indices=run.plans.map(plan=>locate(plan,position))
      // A server can leave either version hanging, even after sending headers.
      // Keep the play button usable and abort both sides as one unit.
      run.timeout=setTimeout(()=>fail(Error('Истекло время загрузки пары')),25000)
      const initial=[]
      await Promise.all(run.plans.flatMap((plan,side)=>{
        const i=indices[side],ids=[i]
        if(i>0&&plan[i-1].end>position)ids.unshift(i-1)
        return ids.map(async id=>initial.push([side,id,await clip(plan,id)]))
      }))
      if(signal.aborted)return
      clearTimeout(run.timeout)
      pending.clear()
      run.bus=run.plans.map((_,i)=>{
        const b=ctx.createGain()
        b.gain.value=+(i===this.side)
        b.connect(run.mix)
        return b
      })
      const at=ctx.currentTime+.055
      run.base=at-position
      const end=run.base+this.duration
      run.mix.gain.setValueAtTime(0,at)
      run.mix.gain.linearRampToValueAtTime(1,at+Math.min(.035,(end-at)/3))
      run.mix.gain.setValueAtTime(1,Math.max((at+end)/2,end-.25))
      run.mix.gain.linearRampToValueAtTime(0,end)
      run.ready=true
      for(const entry of initial)schedule(run,...entry)
      const cue=(time,fn)=>{
        const timer=ctx.createConstantSource()
        timer.offset.value=0
        timer.connect(run.mix)
        timer.start()
        timer.stop(time)
        run.nodes.add(timer)
        timer.onended=()=>{
          timer.disconnect()
          run.nodes.delete(timer)
          if(!signal.aborted)fn()
        }
      }
      cue(end,()=>this.stop())
      // Audio-clock events also run in background tabs.
      const ahead=async(side,id)=>{
        const c=run.plans[side][id]
        if(!c)return
        const when=run.base+c.start
        let ready=false
        cue(when,()=>{
          if(!ready)this.start(c.start)
          else ahead(side,id+1)
        })
        try{
          const buffer=await clip(run.plans[side],id)
          pending.delete(c.item.file)
          if(signal.aborted||ctx.currentTime>when)return
          schedule(run,side,id,buffer)
          ready=true
        }catch(e){fail(e)}
      }
      indices.forEach((i,side)=>ahead(side,i+1))
      this.notify('')
    }catch(e){fail(e)}
  }
}
