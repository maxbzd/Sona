"""Verify desktop scale, menu hit targets and the single mini-player render loop."""
import sys

from playwright.sync_api import sync_playwright

url = sys.argv[1] if len(sys.argv)>1 else 'http://localhost:3000/design/'
with sync_playwright() as pw:
    browser = pw.chromium.launch(executable_path='/usr/bin/chromium',
                                 args=['--no-sandbox','--mute-audio','--disable-gpu'])
    page = browser.new_page(viewport=dict(width=1440,height=900))
    errors=[]
    page.on('pageerror',lambda error:errors.append(str(error)))
    page.goto(url+'?mode=6')
    page.wait_for_selector('#launch',state='detached')
    page.evaluate('document.fonts.ready')
    for width,height in [(1440,900),(2560,1440),(3440,1440),(3840,2160)]:
        page.set_viewport_size(dict(width=width,height=height))
        page.wait_for_function('width===innerWidth&&height===innerHeight&&!resizePending')
        geometry=page.evaluate("""()=>{
          const box=s=>document.querySelector(s).getBoundingClientRect()
          const [title,timer,icons,play]=['#current','#quickTimer','#ribbon','#play'].map(box)
          return [title.bottom<timer.top && timer.bottom<icons.top && icons.bottom<play.top,
                  icons.left>=0&&icons.right<=innerWidth&&$('#modes').scrollWidth<=$('#modes').clientWidth,
                  play.width,Math.abs(play.x+play.width/2-innerWidth/2)]
        }""")
        assert all(geometry[:2]) and geometry[2]>=height*.045 and geometry[3]<1,(width,geometry)
        page.hover('#modes [data-index="12"]')
        page.wait_for_function("document.querySelector('#modeHint').textContent==='Сон'")
        assert page.evaluate("""()=>{
          const mid=el=>{const b=el.getBoundingClientRect();return b.left+b.width/2}
          return Math.abs(mid($('#modeHint'))-mid($('#modes [data-index="12"]')))<2
        }"""),width
        print(width,height,geometry,flush=True)
    page.click('#quickTimer')
    page.wait_for_function('covered&&!resizePending&&canvas.width<=1024')
    page.wait_for_timeout(550)
    scale=page.locator('.scale').bounding_box()
    x,y=scale['x']+scale['width']/2,scale['y']+scale['height']/2
    value=lambda:int(page.locator('.scale').get_attribute('aria-valuenow'))
    start=value()
    page.mouse.click(x+scale['width']/10,y)
    assert value()==start+5,(start,value())
    page.wait_for_timeout(450)
    page.mouse.move(x,y)
    page.mouse.down()
    page.mouse.move(x+scale['width']/10,y)
    page.mouse.up()
    assert value()==start,(start,value())
    page.keyboard.press('Escape')
    page.wait_for_function('!covered&&canvas.width===innerWidth')
    print('4K ruler click, drag and resolution restoration passed',flush=True)
    with page.context.expect_page() as opened:
        page.click('#miniWindow')
    mini=opened.value
    mini.set_viewport_size(dict(width=344,height=274))
    mini.wait_for_selector('canvas')
    mini.wait_for_function("document.querySelector('canvas').width===344")
    # Track actual paints in the small window, irrespective of the drawing backend.
    mini.evaluate("""()=>{
      const c=document.querySelector('canvas').getContext('2d'), fill=c.fillRect.bind(c)
      window.paints=0
      c.fillRect=(...a)=>{if(a[2]===c.canvas.width && a[3]===c.canvas.height)paints++;fill(...a)}
    }""")
    page.evaluate("""()=>{
      Object.defineProperty(document,'hidden',{configurable:true,value:true})
      document.dispatchEvent(new Event('visibilitychange'))
    }""")
    mini.click('button:last-child')
    page.wait_for_function('playing && energy>.8 && canvas.width<innerWidth/2')
    mini.wait_for_function('paints>5')
    mini.click('button:last-child')
    page.wait_for_function('energy===0 && scheduledFrame===null')
    mini.wait_for_timeout(500)
    count=mini.evaluate('paints')
    mini.wait_for_timeout(700)
    assert mini.evaluate('paints')==count
    mini.set_viewport_size(dict(width=430,height=310))
    mini.wait_for_function('n=>paints>n',arg=count)
    page.evaluate("delete document.hidden;document.dispatchEvent(new Event('visibilitychange'))")
    page.wait_for_function('canvas.width===innerWidth&&!resizePending')
    # Keep both endpoints in frame, with no holes in the fine standing waves.
    page.evaluate('selectMode(33,false)')
    page.wait_for_function('identity===33 && !weave.active && scheduledFrame===null')
    def wave_bounds():
        return mini.evaluate("""()=>{
          const el=document.querySelector('canvas'), {width:w,height:h}=el
          const rgba=el.getContext('2d').getImageData(0,0,w,h).data
          const columns=[]
          for(let x=0;x<w;x++)for(let y=0;y<h;y++){
            if(rgba[(y*w+x)*4]>10){columns.push(x);break}
          }
          return [columns[0],w-1-columns.at(-1),columns.length/w]
        }""")
    bounds=wave_bounds()
    assert min(bounds[:2])>0 and bounds[2]>.81,bounds
    page.evaluate("""Object.defineProperty(document,'hidden',{configurable:true,value:true})
                   document.dispatchEvent(new Event('visibilitychange'))""")
    page.wait_for_function('canvas.width<innerWidth/2&&!resizePending')
    hidden=wave_bounds()
    assert abs(hidden[2]-bounds[2])<.03,(bounds,hidden)
    page.evaluate("delete document.hidden;document.dispatchEvent(new Event('visibilitychange'))")
    page.wait_for_function('canvas.width===innerWidth&&!resizePending')
    # Very short windows must not change canvas height with the label.
    mini.set_viewport_size(dict(width=220,height=154))
    mini.wait_for_function("document.querySelector('canvas').width===220")
    mini.wait_for_function("document.querySelector('strong').textContent.includes('528')")
    height=mini.locator('canvas').bounding_box()['height']
    assert height>=100, height
    page.evaluate('selectMode(0,false)')
    mini.wait_for_function("document.querySelector('strong').textContent==='Фокус'")
    assert mini.locator('canvas').bounding_box()['height']==height
    # A hidden tab must keep painting its mirror. Reclaim the large backing
    # store only after the last visible surface has gone away.
    page.evaluate("""Object.defineProperty(document,'hidden',{configurable:true,value:true})
                   document.dispatchEvent(new Event('visibilitychange'))""")
    page.wait_for_timeout(2800)
    assert page.evaluate('canvas.width>0 && canvas.width<innerWidth')
    mini.close()
    page.wait_for_function('!canvas.width && !canvas.height')
    page.evaluate("delete document.hidden;document.dispatchEvent(new Event('visibilitychange'))")
    page.wait_for_function('canvas.width===innerWidth&&!resizePending&&scheduledFrame===null')
    assert page.evaluate("""()=>{
      const c=canvas.getContext('2d'),x=canvas.width/2,y=Math.round(cy*dpr)
      return c.getImageData(x-200,y-200,400,400).data.some((v,i)=>i%4===0 && v>24)
    }""")
    print('Hidden canvas release and full-size repaint passed')
    assert not errors,errors
    print('Background mirror, paused draw count, resize and foreground recovery passed')
    browser.close()
