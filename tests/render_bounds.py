"""Compare the live canvas with a complete repaint across desktop layouts."""
import shutil
import sys

from playwright.sync_api import sync_playwright

url = sys.argv[1] if len(sys.argv)>1 else 'http://localhost:3000/design/'
with sync_playwright() as pw:
    browser = pw.chromium.launch(executable_path=shutil.which('chromium') or shutil.which('google-chrome'),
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
              const ref=pixels()
              let bright=0
              for(let n=0;n<ref.length;n++){
                if((ref[n]&255)>40)bright++
                if(first[n]!==ref[n])throw Error('Stale pixel '+n+' in '+id+' frame '+i)
              }
              if(!bright)throw Error('Empty canvas')
              count++
            }
          }
          return count
        }""")
        assert checks==21,checks
        print(width, checks, 'pixel-identical frames', flush=True)
    browser.close()
