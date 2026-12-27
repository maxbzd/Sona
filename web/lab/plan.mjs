import {Guide} from '../studio/adaptive.mjs?v=2'

export const names = ['Фокус','Поток','Глубокий фокус','Учёба','8D Одиссея','Орбита',
  'Покой','Восстановление','Спячка','Игра форм',null,null,'Сон','Дождь за окном','Вечерний покой','Колыбельная']

// Empty, separate history on both sides. Never write a lab vote into player preferences.
export function timeline(data,mode,duration,seed,guided) {
  const {Plan,bank,openings,errors,matches,banks,short,texture}=data
  let state=seed
  const random=()=>((state=(Math.imul(state,1664525)+1013904223)>>>0)/4294967296)
  const items=mode===0 ? bank : banks[mode] || short[mode].takes
  const profile={duration,energy:0,contour:true,recent:[],prefer:[],avoid:[]}
  const guide=guided ? new Guide(texture,mode,items,profile) : null
  const list=[]
  let time=0,last,get
  function add(item,step,overlap,offset,join) {
    if(!item || !(step>0))throw Error('Некорректный план')
    const clip={item,start:time,step,end:time+step+overlap,offset,rate:item.speed??1,
      enter:last?.overlap||0,overlap,join,id:items.indexOf(item)}
    list.push(clip)
    last=clip
    time+=step
  }
  if(mode===0) {
    const opening=1+seed%openings.length
    const entry=openings[opening-1]
    const lead=entry.span-6-(opening===matches.opening?matches.advance:0)
    add(entry,lead,6,entry.offset)
    const plan=new Plan(seed,bank,errors,opening,guided?6:5,lead,matches,guide)
    get=()=>{
      const item=plan.next(),to=bank.indexOf(item)
      const from=last.id===-1?plan.entry:last.id
      add(item,50,6,item.phase,{from,to,error:plan.transitionError(from,to),
        curve:from===bank.length+matches.opening?matches.row[to].curve:null})
    }
  }else if(banks[mode]) {
    const planner=mode===12?Plan.SleepPlan:Plan.FlowPlan
    const plan=new planner(items,[],random,undefined,guide)
    const overlap=({7:10,8:14,9:5.304})[items[0].channel]??8
    get=()=>{
      const item=plan.next()
      const [error,curve]=last?.item.joins[items.indexOf(item)]||[]
      add(item,item.step,overlap,item.offset??.15,last?{error,curve}:null)
    }
  }else{
    let pool=[],recent=[]
    get=()=>{
      if(last&&!pool.length)pool=items.filter(t=>t!==last.item)
      const item=last?Plan.pickClip(items,pool,last.item,guide,recent,last.start,random):
        items[Math.floor(random()*items.length)]
      if(last)pool.splice(pool.indexOf(item),1)
      recent=[...recent.slice(-2),items.indexOf(item)]
      const length=item.seconds,fade=Math.min(2.25,.18*length)
      add(item,length-fade,fade,0)
    }
  }
  while(time<duration)get()
  return list
}
export function locate(plan,t){
  let a=0,b=plan.length
  while(a+1<b){
    const i=(a+b)>>1
    if(plan[i].start<=t)a=i
    else b=i
  }
  return a
}
export function differences(plans,duration){
  const times=new Set(plans.flatMap(p=>p.map(c=>c.start)))
  return [...times].sort((a,b)=>a-b).filter(t=>t<duration-3 &&
    plans[0][locate(plans[0],t)].id!==plans[1][locate(plans[1],t)].id)
}
