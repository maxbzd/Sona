"""Compare the live canvas with a complete repaint across desktop layouts."""
import shutil
import sys

from playwright.sync_api import sync_playwright

url = sys.argv[1] if len(sys.argv)>1 else 'http://localhost:3000/design/'
with sync_playwright() as pw:
    browser = pw.chromium.launch(executable_path=shutil.which('google-chrome') or shutil.which('chromium'),
                                 args=['--mute-audio', '--no-sandbox', '--disable-gpu'])
    page = browser.new_page()
    page.goto(url)
    page.wait_for_selector('#launch', state='detached')
    for width, height in [(1920,1080), (3440,1440), (3840,2160)]:
        page.set_viewport_size(dict(width=width, height=height))
        checks = page.evaluate("""()=>{
          // Force the same geometry twice, with no intervening audio tick.
          cancelAnimationFrame(scheduledFrame)
          window.requestAnimationFrame=()=>0
          const pixels=()=>new Uint32Array(pen.getImageData(0,0,canvas.width,canvas.height).data.buffer)
          const paint=()=>{frame=-1;render(last+16,true)}
          size()
          still=true
          let count=0
          const compare=(first,label)=>{
            const ref=pixels()
            let bright=0
            for(let n=0;n<ref.length;n++){
              if((ref[n]&255)>40)bright++
              if(first[n]!==ref[n])throw Error('Stale pixel '+n+' in '+label)
            }
            if(!bright)throw Error('Empty canvas')
            count++
          }
          for(const id of [1,2,33]){
            selectMode(id,false)
            for(let i=0;i<=10;i++){
              document.body.classList.toggle('cinema',i%2===1)
              clocks[id]=i*3.14132
              paint()
              if(i%3===0)continue
              if(!bandSize)throw Error('Bounded erase disabled')
              const first=pixels()
              bandSize=0
              paint()
              compare(first,id+' frame '+i)
            }
          }
          // A changing foreground may reuse the stationary grid. The first
          // paint after a pointer, zoom or canvas change must replace it.
          selectMode(0,false)
          const clip=pen.clip
          let clips
          pen.clip=(...args)=>{clips++;clip(...args)}
          try{
            for(let i=0;i<6;i++){
              document.body.classList.toggle('cinema',i%2===1)
              tx=i%3*.16;ty=-tx
              playing=i>1
              unit=playing?{serial:revision}:null
              if(i===5)size()
              clips=0;focusTime=i;paint()
              if(clips!==1)throw Error('Grid not invalidated at '+i)
              clips=0;focusTime=i*7.9+2;paint()
              if(clips!==2)throw Error('Missing foreground clip at '+i)
              const first=pixels()
              focusGrid=null
              paint()
              compare(first,'Focus '+i)
            }
          }finally{
            playing=false;unit=null;tx=ty=0
            pen.clip=clip
            document.body.classList.remove('cinema')
          }
          return count
        }""")
        assert checks==27,checks
        print(width, checks, 'pixel-identical frames', flush=True)
    browser.close()
