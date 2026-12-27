"""Exercise actual build() routing with independent channels and a delayed local load."""
import math
import sys

from playwright.sync_api import sync_playwright


# Assign one constant input per channel. Sum of squares then measures the
# envelopes independently of musical dynamics, phase and correlation.
POWER = """async ([sr,targets])=>{
  window.AudioContext=function(){return new OfflineAudioContext(4,4*sr,sr)}
  init()
  master.gain.value=1
  level=1
  let channel=0
  function input(){
    const buffer=ctx.createBuffer(4,4*sr,sr)
    buffer.getChannelData(channel++).fill(.2)
    return buffer
  }
  function probe(u){
    const source=ctx.createBufferSource()
    source.buffer=input()
    source.connect(u.bus)
    source.start()
    u.sources.push(source)
  }
  groups[11].sound=groups[33].sound=probe
  sessionSound=probe
  prepareLandscape=async()=>({
    first:{gain:1,offset:0,step:72},take:{buffer:input()},
    history:[],historyKey:'probe',played:{hear(){}},plan:{next(){return {}}}
  })
  readDeep=()=>new Promise(()=>{}) // No download for the next long clip.
  await build()
  playing=true
  const stops=targets.map((_,i)=>ctx.suspend(1.2+i*.16))
  const output=ctx.startRendering()
  let start
  for(const [i,target] of targets.entries()){
    await stops[i]
    start??=Math.round(ctx.currentTime*sr)
    const g=groups[target]
    if(target===16){
      record={i:target,g,session:true,minutes:1}
      resetClock(1,true)
    }else record={i:target,g,t:g.takes[0],direct:true}
    await build()
    if(unit.index!==target||!playing)throw Error('Playback stopped')
    await ctx.resume()
  }
  const pcm=await output
  const channels=Array.from({length:4},(_,i)=>pcm.getChannelData(i))
  let lo=1,hi=0,jump=0
  for(let n=start;n<start+2*sr;n++){
    let sum=0
    for(const x of channels){
      sum+=x[n]**2
      jump=Math.max(jump,Math.abs(x[n]-x[n-1]))
    }
    lo=Math.min(lo,sum/.04)
    hi=Math.max(hi,sum/.04)
  }
  return [10*Math.log10(lo),10*Math.log10(hi),jump,channels[targets.length][start+2*sr]]
}"""


def delayed_load(page):
    page.evaluate("""()=>{
      localStorage.setItem('sona.volume.11','1')
      setVolume(.1)
      const get=fetch
      window.fetch=(url,...args)=>url.includes('audio/')
        ?new Promise(ok=>window.release=()=>ok(get(url,...args))):get(url,...args)
    }""")
    page.click('#play')
    page.wait_for_function('!loading && playing && unit?.index===33')
    page.evaluate("""()=>{
      const out=ctx.createAnalyser()
      cutoff.connect(out)
      function rms(node){
        const v=new Float32Array(node.fftSize)
        node.getFloatTimeDomainData(v)
        return Math.sqrt(v.reduce((s,a)=>s+a*a,0)/v.length)
      }
      window.ratio=()=>rms(out)/rms(analysis)
    }""")
    page.wait_for_function('Math.abs(ratio()-.1)<.001')
    page.evaluate('selectMode(11)')
    page.wait_for_function('window.release && loading && level===1 && unit.index===33')
    page.wait_for_timeout(1200)
    ratio = page.evaluate('ratio()')
    print('Gain while waiting', ratio)
    assert abs(ratio - .1) < .001
    page.click('#mute')
    page.wait_for_function('ratio()<.0001')
    page.click('#mute')
    page.wait_for_function('Math.abs(ratio()-.1)<.001')
    page.evaluate('release()')
    page.wait_for_function('unit.index===11 && !loading && tails.size===0')
    page.wait_for_function('Math.abs(ratio()-1)<.001')
    page.evaluate('selectMode(33)')
    page.wait_for_function('unit.index===33 && !loading && tails.size===0')
    page.wait_for_function('Math.abs(ratio()-.1)<.001')
    page.click('#play')
    page.wait_for_function("ctx.state==='suspended'")
    page.evaluate('selectMode(11,false)')
    assert page.evaluate('!unit && !tails.size && !playing')


url = sys.argv[1] if len(sys.argv) > 1 else 'http://localhost:3000/design/'
with sync_playwright() as pw:
    browser = pw.chromium.launch(executable_path='/usr/bin/chromium',
                                 args=['--no-sandbox', '--disable-gpu', '--mute-audio'])
    page = browser.new_page(reduced_motion='reduce')
    errors = []
    page.on('pageerror', lambda e: errors.append(e.stack))
    for rate in (48000, 44100):
        for route in ([33], [6], [16], [6, 33, 11]):
            page.goto(url+'?mode=11')
            lo, hi, step, end = page.evaluate(POWER, [rate, route])
            print(rate, route, 'min/max dB', lo, hi, 'peak step', step, 'end', end, flush=True)
            # A work session deliberately starts at 78% gain.
            floor = 20*math.log10(.78) if route == [16] else 0
            assert lo >= floor-.02 and hi <= .01 and step < .0002
            assert .16 < end < .17 if route == [16] else abs(end-.2)<.0001
    page.goto(url+'?mode=33')
    page.wait_for_selector('#launch', state='detached')
    # A 100% -> 1% change on pause must already apply on the first resumed frame.
    peak, end = page.evaluate("""async ()=>{
      ctx=new OfflineAudioContext(2,48000,48000)
      master=ctx.createGain()
      master.connect(ctx.destination)
      const source=ctx.createConstantSource()
      unit={volume:ctx.createGain(),index:33}
      source.connect(unit.volume).connect(master)
      source.start()
      master.gain.setValueAtTime(0,.25)
      const stop=ctx.suspend(.5),out=ctx.startRendering()
      await stop
      const n=Math.round(ctx.currentTime*48000)
      setVolume(.01)
      ramp(master.gain,1,.09)
      await ctx.resume()
      const y=(await out).getChannelData(0)
      return [Math.max(...y.slice(n)),y.at(-1)]
    }""")
    print('Resume at 1%, peak', peak)
    assert .0099 < end <= peak < .01001
    page.reload()
    page.wait_for_selector('#launch', state='detached')
    delayed_load(page)
    assert not errors, errors
    browser.close()
