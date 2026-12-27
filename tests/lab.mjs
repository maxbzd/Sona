import assert from 'node:assert/strict'
import fs from 'node:fs'
import Plan from '../web/studio/deep.js'
import {timeline,differences,names} from '../web/lab/plan.mjs'
const read=name=>JSON.parse(fs.readFileSync('web/'+name,'utf8').split('=').at(-1))
const data={Plan,texture:read('studio/texture.json'),short:read('studio/library.js')}
for(const k of ['bank','errors','matches','openings','extended'])data[k==='extended'?'banks':k]=read('studio/long/'+k+'.js')
const runs=Number(process.argv[2]||10)
let total=0
for(const [mode,name] of names.entries()){
  if(!name)continue
  const seen=new Set()
  let checks=0,max=0,min=Infinity,diverged=0
  for(const duration of [1800,7200,14400,28800]){
    for(let n=0;n<runs;n++){
      const seed=(n+1)*3494347+duration
      const plans=[false,true].map(guided=>timeline(data,mode,duration,seed,guided))
      if(differences(plans,duration).length)diverged++
      for(const plan of plans){
        const last=new Map()
        let prev
        for(const [i,c] of plan.entries()){
          assert(c.end>c.start && c.start<duration)
          if(i){
            assert(Math.abs(prev.end-c.enter-c.start)<1e-6)
            assert.notEqual(prev.id,c.id)
            if(c.join){
              const e=c.join.error
              assert(e<=({0:1.5,6:.9,12:1}[mode]??1.3),JSON.stringify({mode,seed,i,e}))
              max=Math.max(e,max)
            }
            seen.add(prev.id+'-'+c.id)
            if(last.has(c.id))min=Math.min(min,i-last.get(c.id))
            checks++
          }
          last.set(c.id,i)
          prev=c
        }
        assert(prev.end>duration)
      }
    }
  }
  if(mode===0)assert(min>30)
  assert(diverged>0)
  total+=checks
  console.log(JSON.stringify({mode,name,checks,distinct:seen.size,minRepeat:min,maxJoin:max,diverged}))
}
console.log('Planned joins checked',total)
