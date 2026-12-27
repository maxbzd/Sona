"""Compare local stereo decodes to Sona's actual output graph. Return numbers only."""
import argparse
import json
from pathlib import Path
import sys
from threading import Thread
from playwright.sync_api import sync_playwright

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / 'tools'))
from serve_player import server

parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument('--long', action='store_true', help='Also check both codecs of long recordings')
parser.add_argument('--json', type=Path, help='Write per-file measurements')
args = parser.parse_args()

# Keep the comparison independent of the gain implementation. Never retain PCM
# outside the browser. For repaired intros, account for the ±3 ms edits separately.
measure = """async ([file,long])=>{
  const sr=48000
  const item=long?window.bank.get(file):groups.flatMap(g=>g.takes).find(t=>t.file===file)
  const path=long?file:'audio/'+file
  const buf=await fetch('/studio/'+path).then(r=>r.arrayBuffer())
  const raw=await decoder.decodeAudioData(buf)
  if(long)completeTake(item,raw)
  if(raw.numberOfChannels!==2)throw Error(file+' channels')
  ctx=null
  window.AudioContext=function(){return new OfflineAudioContext(2,raw.length,sr)}
  init()
  master.gain.value=1
  const src=ctx.createBufferSource()
  const gain=ctx.createGain()
  const trim=item.gain??1
  if(long){
    src.buffer=raw
    gain.gain.value=trim
  }else{
    src.buffer=await sample(item,false)
    if(src.buffer.length!==raw.length)throw Error(file+' length')
  }
  src.connect(gain)
  routeMix(gain,1)
  src.start()
  const rendered=await ctx.startRendering()
  const repairs=(scenarioClicks[file]||[]).map(t=>Math.round(t*sr)).sort((a,b)=>a-b)
  let peak=0,err=0,hits=0,invalid=0,edits=0
  const channels=[]
  for(let ch=0;ch<2;ch++){
    const a=raw.getChannelData(ch),b=rendered.getChannelData(ch)
    let x2=0,y2=0,spot=0
    for(let k=0;k<a.length;k++){
      const x=a[k]*trim,y=b[k]
      if(!Number.isFinite(y))invalid++
      x2+=x*x;y2+=y*y
      peak=Math.max(peak,Math.abs(y))
      if(Math.abs(x)>.82){hits++;continue}
      const delta=Math.abs(x-y)
      if(spot<repairs.length){
        while(spot<repairs.length&&k>repairs[spot]+144)spot++
        if(spot<repairs.length&&k>=repairs[spot]-144){
          if(delta>1e-6)edits++
          continue
        }
      }
      err=Math.max(err,delta)
    }
    channels.push(10*Math.log10(y2/x2))
  }
  cache.clear()
  return {file,duration:raw.duration,offset:long?null:raw.duration-item.seconds,
          peak,err,hits,invalid,edits,channels}
}"""
rows = []
with server(0, quiet=True) as httpd, sync_playwright() as pw:
    Thread(target=httpd.serve_forever, daemon=True).start()
    browser = pw.chromium.launch(executable_path='/usr/bin/chromium',
                                 args=['--no-sandbox', '--mute-audio', '--disable-gpu'])
    page = browser.new_page(reduced_motion='reduce')
    page.goto(f'http://127.0.0.1:{httpd.server_port}/studio/')
    short = page.evaluate("""()=>{
        window.decoder=new OfflineAudioContext(2,1,48000)
        return groups.flatMap(g=>g.takes.map(t=>t.file))
    }""")
    batches = [('catalog', short)]
    if args.long:
        paths = page.evaluate("""async ()=>{
          await loadFocus()
          window.bank=new Map([['intro.mp3',referenceEntry]])
          for(const t of [...deepBank,...focusOpenings,...Object.values(extended).flat()]){
            bank.set('long/'+t.file,t)
            bank.set('compat/'+t.file.replace('.opus','.mp3'),t)
          }
          return [...bank.keys()]
        }""")
        batches.append(('long', paths))
    for name, paths in batches:
        subset = []
        for i, file in enumerate(paths):
            row = page.evaluate(measure, [file, name=='long'])
            subset.append(row)
            if (i+1)%25 == 0:
                print(name, i+1, '/', len(paths), flush=True)
        rows.extend(subset)
        print(name, len(subset), 'max residual', max(r['err'] for r in subset),
              'peak', max(r['peak'] for r in subset), 'knee samples', sum(r['hits'] for r in subset),
              'edited files', sum(r['edits'] > 0 for r in subset), flush=True)
        if args.json:
            args.json.write_text(json.dumps(rows, indent=2))
    browser.close()
    httpd.shutdown()
for r in rows:
    assert r['invalid']==0 and 0<r['peak']<1 and r['err']<1e-6, r
    assert all(v is not None and abs(v)<.01 for v in r['channels']), r
