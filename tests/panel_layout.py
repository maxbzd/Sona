"""Check the live sheet between frames, then press real controls at narrow widths."""
import shutil
import sys

from playwright.sync_api import sync_playwright

url = sys.argv[1] if len(sys.argv) > 1 else 'http://localhost:3000/design/'
with sync_playwright() as pw:
    browser = pw.chromium.launch(executable_path=shutil.which('google-chrome') or shutil.which('chromium'),
                                 args=['--no-sandbox', '--mute-audio', '--disable-gpu'])
    page = browser.new_page(service_workers='block')
    errors = []
    page.on('pageerror', lambda exc: errors.append(str(exc)))
    page.goto(url)
    page.wait_for_selector('#launch', state='detached')
    page.evaluate('document.fonts.ready')

    # Use the browser's own animation timelines, including the two nested
    # transforms. Geometry at rest alone cannot detect stretched lettering.
    def check_motion(size):
        page.set_viewport_size(size)
        page.locator('#allModes').click()
        page.wait_for_function('document.querySelector("#collection").open')
        page.evaluate("""async()=>{
          const box=document.querySelector('#collection')
          const btn=s=>document.querySelector(s).click()
          const check=(ok,why)=>{if(!ok)throw Error(why+' at '+innerWidth+'x'+innerHeight)}
          const visible=()=>box.getBoundingClientRect()
          function settle(){
            for(const a of box.getAnimations({subtree:true})){
              if(a.effect.getComputedTiming().endTime<1200)a.finish()
            }
          }
          settle()
          check(getComputedStyle(box).backgroundColor==='rgb(0, 0, 0)','sheet background')
          async function navigate(button,interrupt=false){
            const before=visible()
            btn(button)
            await Promise.resolve()
            const moving=box.getAnimations({subtree:true}).filter(a=>
              a.effect.getTiming().duration===300&&a.effect.getKeyframes().length>2)
            check(moving.length===3,'frame and content motion '+button)
            for(const a of moving)a.pause()
            const header=box.firstElementChild,body=box.lastElementChild
            let last=0
            for(const time of [0,32,67,110,161,225,289,300]){
              for(const a of moving)a.currentTime=time
              const frame=visible()
              if(!time)check(Math.abs(before.top-frame.top)<1.1&&Math.abs(before.width-frame.width)<1.1,
                             'jump on '+button)
              for(const el of [header,body]){
                const r=el.getBoundingClientRect()
                check(Math.abs(r.width/el.offsetWidth-1)<.012&&Math.abs(r.height/el.offsetHeight-1)<.012,
                      'distorted text '+button+' '+time)
              }
              const opacity=Number(getComputedStyle(body).opacity)
              check(opacity>=last-.001,'flashing text')
              last=opacity
              if(interrupt&&time===67)return
            }
            settle()
          }
          await navigate('.sessions [data-index="18"]')
          await navigate('#collection .return',true)
          await navigate('#sequences')
          await navigate('.sequenceGrid button')
          settle()
          const rows=document.querySelector('.sequenceRows')
          const previous=rows.firstElementChild.step
          btn('.sequenceRows .stepDown')
          const moved=rows.children[1]
          check(previous===moved.step&&moved.contains(document.activeElement),'active row lost')
          const ink=moved.getAnimations().find(a=>a.effect.getTiming().duration===285)
          check(ink,'no row transition')
          ink.pause();ink.currentTime=45
          check(getComputedStyle(moved).backgroundColor==='rgb(0, 0, 0)','overlapping labels')
          settle()
          btn('#dismiss')
          check(!box.open&&getComputedStyle(box).pointerEvents==='none','ghost dialog')
        }""")
        page.wait_for_function('!document.getElementById("collection").getClientRects().length')

    def check_reach(size):
        page.set_viewport_size(size)
        page.locator('#allModes').click()
        page.locator('#sequences').click()
        assert not page.locator('#collection').evaluate("""box=>box.getAnimations().some(a=>
          a.playState==='running'&&a.effect.getComputedTiming().endTime>1)"""), size
        for selector in ['.makeSequence', '.sequenceActions .primary']:
            if 'primary' in selector:
                page.locator('.sequenceGrid button').first.click()
            button = page.locator(selector)
            button.hover()
            # Keep the label visible against a white button on hover AND press.
            page.mouse.down()
            for state in ('pressed', 'hover'):
                assert button.evaluate("""b=>{
                    const c=getComputedStyle(b)
                    const shade=s=>Number(s.match(/[0-9.]+/)[0])
                    return b.matches(':hover')&&shade(c.color)<50&&shade(c.backgroundColor)>200
                  }"""), (size, selector, state)
                if state == 'pressed':
                    # Release off the button without starting audio.
                    page.mouse.move(1, 1)
                    page.mouse.up()
                    assert page.locator('#collection').is_visible(), 'cancelled press dismissed the editor'
                    button.hover()
        page.evaluate("""()=>{
          const add=document.querySelector('.addStep')
          for(let i=0;i<16&&!add.hidden;i++)add.click()
        }""")
        assert page.locator('.sequenceRows>div').count() == 16
        last = page.locator('.sequenceRows .pickStep').last
        last.click()
        page.locator('.sequencePicker button').last.click()
        last.click()
        assert page.locator('.sequencePicker button').last.evaluate("""b=>{
          const r=b.getBoundingClientRect()
          return b.getAttribute('aria-pressed')==='true'&&b===document.activeElement&&
            b.contains(document.elementFromPoint(r.x+r.width/2,r.y+r.height/2))
        }"""), size
        page.locator('#collection .return').click()
        assert last.evaluate("""b=>{
          const row=b.parentElement.getBoundingClientRect()
          const box=b.closest('dialog')
          return b===document.activeElement&&box.scrollWidth<=box.clientWidth+1&&
            row.bottom+6<=box.querySelector('.sequenceActions').getBoundingClientRect().top
        }"""), size
        page.mouse.click(1, 1)
        assert not page.locator('#collection').is_visible(), 'backdrop did not dismiss'
        page.locator('#quickTimer').click()
        page.locator('#content .primary').hover()
        page.mouse.down()
        page.mouse.move(2, 2)
        page.mouse.up()
        assert page.locator('dialog[open]').count() == 1, 'cancelled press dismissed the timer'
        page.mouse.click(2, 2)
        assert not page.locator('dialog[open]').count(), 'timer backdrop did not dismiss'

    for reduced in [False, True]:
        page.emulate_media(reduced_motion='reduce' if reduced else 'no-preference')
        page.wait_for_function('expected=>still===expected', arg=reduced)
        for width, height in [(1440,900), (852,393), (390,844), (320,568)]:
            (check_reach if reduced else check_motion)(dict(width=width, height=height))
    assert not errors, errors
    print('Panel motion, interruption, press contrast and 16 steps passed at four sizes')
    browser.close()
