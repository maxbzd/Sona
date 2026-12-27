"""Measure gain discontinuities at an exact audio frame without saving any sound."""
import math
import sys
from playwright.sync_api import sync_playwright

url = sys.argv[1] if len(sys.argv) > 1 else 'http://localhost:3000/design/'
with sync_playwright() as pw:
    browser = pw.chromium.launch(executable_path='/usr/bin/chromium',
                                 args=['--no-sandbox', '--disable-gpu', '--mute-audio'])
    page = browser.new_page(reduced_motion='reduce')
    page.goto(url)
    errors = []
    page.on('pageerror', lambda e: errors.append(e.stack))
    for rate in (44100, 48000):
        # Constant input isolates the envelope from the slope of a waveform.
        result = page.evaluate("""async sr=>{
          const out={}
          for(const action of ['cancel','extend','resume','switch','blend']){
            ctx=new OfflineAudioContext(2,sr*4,sr)
            const source=ctx.createConstantSource()
            source.offset.value=.5;source.start()
            cutoff=ctx.createGain()
            const u={bus:ctx.createGain(),sources:[source]}
            source.connect(u.bus).connect(cutoff).connect(ctx.destination)
            limit=1;record={i:16,g:groups[16],session:true,minutes:1}
            if(action==='cancel'||action==='extend'){
              cutoff.gain.setValueAtTime(1,0)
              cutoff.gain.linearRampToValueAtTime(0,3)
            }else sessionEnvelope(u,action==='resume'?57:0)
            const frame=128*Math.floor(2*sr/128)
            const stop=ctx.suspend(frame/sr)
            const output=ctx.startRendering()
            await stop
            const at=Math.round(ctx.currentTime*sr)
            if(action==='cancel')clearCue()
            if(action==='extend'){
              playing=true
              resetClock(1)
              playing=false
            }
            if(action==='switch'||action==='blend')retire(u,0,action==='blend'?1.24:0)
            await ctx.resume()
            const pcm=(await output).getChannelData(0)
            out[action]=[pcm[at-1],pcm[at],pcm[at+sr]]
            clearCue(false)
          }
          return out
        }""", rate)
        for action, (before, after, settled) in result.items():
            print(rate, action, 'step', abs(before-after), 'settled', settled)
            assert abs(before-after) < .0001 and before > .1
            if action in ('cancel', 'extend'):
                assert abs(before-1/6) < .001 and abs(settled-.5) < .0001
            elif action == 'resume':
                assert abs(settled-.41) < .0001
            elif action == 'blend':
                assert abs(settled - before * math.cos(math.pi / (2 * 1.24))) < .0003
            else:
                assert 0 < settled < .1
    page.reload()
    page.wait_for_selector('#launch', state='detached')
    # Only the newest pause may stop the audio clock after its gain fades.
    assert page.evaluate("""()=>{
        const schedule=window.setTimeout, cancel=window.clearTimeout
        const waiting=new Set()
        let suspended=0
        try{
          ctx=new OfflineAudioContext(2,1,48000)
          ctx.suspend=()=>suspended++
          master=ctx.createGain()
          window.setTimeout=(fn,t,...args)=>{
            if(t!==180)return schedule(fn,t,...args)
            waiting.add(fn)
            return fn
          }
          window.clearTimeout=id=>{if(!waiting.delete(id))cancel(id)}
          playing=true;pause()
          playing=true;pause()
          for(const fn of waiting)fn()
          return suspended===1
        }finally{
          window.setTimeout=schedule;window.clearTimeout=cancel
        }
    }""")
    assert not errors, errors
    browser.close()
