"""Exercise every directed mode change in Chromium, including interrupted draws."""
import shutil
import sys

from playwright.sync_api import sync_playwright

url = sys.argv[1] if len(sys.argv) > 1 else 'http://localhost:3000/design/'
with sync_playwright() as pw:
    browser = pw.chromium.launch(executable_path=shutil.which('google-chrome') or shutil.which('chromium'),
                                 args=['--no-sandbox', '--mute-audio', '--disable-gpu'])
    page = browser.new_page(viewport={'width': 960, 'height': 640})
    errors = []
    page.on('pageerror', lambda error: errors.append(str(error)))
    page.goto(url)
    page.wait_for_selector('#launch', state='detached')
    page.wait_for_function('identity===0 && !playing')
    result = page.evaluate("""()=>{
      // Step the actual renderer while keeping the audio transport paused.
      cancelAnimationFrame(scheduledFrame)
      window.requestAnimationFrame=()=>0
      const modes=horizonModes, seen=new Set()
      let time=last, lines=0
      const check=(ok,why)=>{if(!ok)throw Error(why+' at '+identity)}
      const trace=weave.trace
      weave.trace=(first,n,fn)=>{
        if(weave.taking){
          lines+=n
          trace(first,n,(i,u)=>{
            const [x,y]=fn(i,u)
            check(Number.isFinite(x)&&Number.isFinite(y),'invalid path')
            return [x,y]
          })
        }
      }
      function step(ms=125){
        last=time;cadence=debt=0
        render(time+=ms,true)
        check(weights.every(w=>w>=0&&w<=1),'bad opacity')
      }
      function choose(id){
        document.querySelector('#modes [data-index="'+id+'"]').click()
        check(mainIndex()===id,'button did not select '+id)
        check(!document.querySelector('.launch'),'detached icon over scene')
      }
      let entrances=0
      function go(id){
        const pair=identity+'>'+id
        choose(id)
        lines=0
        step(45)
        // Only related silhouettes should borrow strokes. The old universal
        // bridge forced every other drawing to its final frame immediately.
        const native=lines===0
        check(weave.active&&(native||lines===16),'partial contours '+pair+' '+lines)
        if(native)entrances++
        let before=phases[id]
        for(let i=0;i<6;i++){
          step()
          if(native)check(phases[id]>=before&&phases[id]<2,'skipped entrance '+pair)
          before=phases[id]
        }
        if(native)check(before>.25&&lines===0,'missing native movement '+pair)
        check(weave.active,'ended too soon')
        for(let i=0;i<9;i++)step()
        check(!weave.active&&phases[id]===2&&weights[id]===1&&weights.filter(Boolean).length===1,'did not settle')
        seen.add(pair)
      }
      // Walk out and back for each unordered pair. The last trip advances
      // the origin, so each directed edge is included exactly once.
      for(let i=0;i<modes.length-1;i++){
        for(let j=i+2;j<modes.length;j++){go(modes[j]);go(modes[i])}
        go(modes[i+1])
      }
      for(let i=modes.length-2;i>=0;i--)go(modes[i])
      check(entrances===244,'unexpected number of native transitions '+entrances)
      // Compare integrated light, not individual antialiased pixels. A
      // long wave used to double in brightness as it picked up the tones.
      const probe=document.createElement('canvas')
      probe.width=192;probe.height=96
      const ctx=probe.getContext('2d',{willReadFrequently:true})
      ctx.imageSmoothingQuality='medium'
      function light(){
        ctx.drawImage(canvas,0,0,960,480,0,0,192,96)
        const rgba=ctx.getImageData(0,0,192,96).data
        let sum=0
        for(let k=0;k<rgba.length;k+=4)sum+=rgba[k]
        return sum
      }
      for(const id of [1,33,1,6,1,12,13,12,0,3,1,3,0,11,0,2,33,2,0]){
        const pair=identity+'>'+id, samples=[light()]
        choose(id)
        do{
          step(1000/60)
          samples.push(light())
          check(samples.length<110,'stalled '+pair)
        }while(weave.active)
        const a=samples[0],b=samples.at(-1)
        const narrow=['2>33','33>2','1>3','3>1'].includes(pair)
        check(Math.min(...samples)>(narrow?.695:.55)*Math.min(a,b),'blackout '+pair)
        if(pair==='12>13'||pair==='13>12'){
          const jumps=samples.slice(1).map((v,i)=>Math.abs(v-samples[i]))
          check(Math.max(...jumps)<.09*Math.max(a,b),'abrupt splash '+pair)
        }
        check(Math.max(...samples)<1.65*Math.max(a,b),'flash '+pair)
      }
      // Interrupt a morph at the midpoint, when the original pictures have
      // both faded. Its last strokes must survive until the new mode appears.
      choose(1)
      for(let i=0;i<6;i++)step()
      const mid=light(),samples=[]
      choose(6)
      do{step(1000/60);samples.push(light())}while(weave.active)
      check(Math.min(...samples)>.4*Math.min(mid,samples.at(-1)),'blank on interruption')
      choose(8)
      for(let i=0;i<5;i++)step()
      const partial=phases[8]
      choose(10);step(55)
      const retreat=phases[8]
      choose(8);step(40)
      check(partial<2&&phases[8]>=retreat&&phases[8]<2,'restarted interrupted crystal')
      for(const i of [1,6,12,13,12,0,1,0,1,6,33]){
        choose(i)
        step(45);step();step()
        check(weave.active,'interrupted transition')
      }
      // A burst of clicks used to leave only an almost invisible grid.
      for(const i of [2,6,3,7,15,11,10,2,4,8,14,12,13,12,6,3]){
        choose(i)
        step(108);step(108)
        check(Math.max(...weights)>.35&&light()>1100,'lost all layers on burst')
      }
      // Late frames shouldn't turn a 1.5 s transition into a ten-second wait.
      choose(0)
      for(let n=0;n<10;n++)render(time+=190,true)
      check(!weave.active,'slow display stalled')
      choose(33);step(75)
      still=true;step()
      check(!weave.active&&weights[33]===1,'motion preference ignored')
      selectMode(12,false);step()
      check(!weave.active&&weights[12]===1,'reduced motion')
      // Exercise each timed illustration through the normal renderer. A blank
      // interval can hide between two individually good endpoint screenshots.
      const scenarios=Object.keys(sessionArt).map(Number)
      function pick(id){
        selectMode(id,false)
        if(record)record.minutes=lengths[id-16]
        check(mainIndex()===id,'missing scenario '+id)
      }
      let timedPairs=0
      function transition(from,to){
        still=true
        pick(from);step(16)
        still=false
        focusTime=clocks[from]=6;step(16)
        const samples=[light()], pair=from+'>'+to
        pick(to)
        for(let k=0;k<40;k++){step(50);samples.push(light())}
        check(!weave.active&&weights[to]===1&&weights.filter(Boolean).length===1,'lingering scene '+pair)
        const a=samples[0],b=samples.at(-1)
        const dark=Math.min(a,b),bright=Math.max(a,b)
        check(dark>500&&Math.min(...samples)>.55*dark,'missing light '+pair)
        check(Math.max(...samples)<1.55*bright,'flashing scene '+pair)
        const jump=Math.max(...samples.slice(1).map((v,i)=>Math.abs(v-samples[i])))
        check(jump<.22*bright,'stepped movement '+pair)
        timedPairs++
      }
      for(const [index,id] of scenarios.entries()){
        transition(0,id)
        transition(id,0)
        transition(scenarios.at(index-1),id)
      }
      transition(6,18);transition(18,6)
      for(const id of [16,19,28,21,22,32,6,18,32,28]){
        pick(id);step(102);step(108)
        check(weave.active&&light()>1100,'lost scene during quick switch')
      }
      still=true;step()
      check(!weave.active&&weights[28]===1&&weights.filter(Boolean).length===1,'stale scenario')
      return [seen.size,modes.length,timedPairs]
    }""")
    assert result == [272, 17, 53], result
    assert not errors, errors
    print('272 mode and 53 timed transitions, light levels, rapid retargeting and reduced motion passed')
    browser.close()
