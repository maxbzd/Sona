"""Exercise both decks using independent test signals and a loopback-only player."""
from functools import partial
from http.server import SimpleHTTPRequestHandler, ThreadingHTTPServer
from threading import Thread
from pathlib import Path
import json
import os
import shutil

from playwright.sync_api import sync_playwright

root = Path(__file__).resolve().parents[1]
with ThreadingHTTPServer(('127.0.0.1',0),partial(SimpleHTTPRequestHandler,directory=root/'web')) as server, sync_playwright() as pw:
    Thread(target=server.serve_forever,daemon=True).start()
    browser=pw.chromium.launch(executable_path=shutil.which('google-chrome') or shutil.which('chromium'),
        args=['--no-sandbox','--mute-audio','--disable-gpu'])
    context=browser.new_context(reduced_motion='reduce')
    page=context.new_page()
    errors=[]
    page.on('pageerror',lambda e:errors.append(e.stack))
    page.on('console',lambda m:print(m.text[:350]) if m.type=='error' else None)
    page.set_default_timeout(15000)
    base=f'http://127.0.0.1:{server.server_port}'
    deployed=os.environ.get('SONA_TEST_URL')
    if deployed:
        base=deployed.rstrip('/')
    page.route('**/*.mp3*',lambda r:r.abort())
    page.route('**/*.opus*',lambda r:r.abort())
    page.goto(base+'/lab/')
    page.wait_for_selector('#play:enabled')
    # Preserve scheduling, correction curves and stereo routing, replacing only I/O.
    page.evaluate("""()=>{
      const signal=()=>{
        const b=ctx.createBuffer(2,48000*6,48000)
        for (let n=0;n<2;n++)b.getChannelData(n).fill(.18)
        return b
      }
      readDeep=async()=>signal()
      soundBytes=async()=>new ArrayBuffer(1)
      const start=AudioBufferSourceNode.prototype.start
      AudioBufferSourceNode.prototype.start=function(t,offset,duration){
        if(![t,offset,duration].every(Number.isFinite)||offset<0||duration<=0)throw Error('bad scheduling')
        this.loop=true
        start.call(this,t,0,duration)
      }
      const get=soundBytes
      soundBytes=async path=>{
        const b=await get()
        b.seconds=groups.flatMap(g=>g.takes).find(t=>path.endsWith(t.file)).seconds
        return b
      }
      AudioContext.prototype.decodeAudioData=async bytes=>{
        const b=signal()
        Object.defineProperty(b,'duration',{value:bytes.seconds})
        return b
      }
    }""")
    page.click('#jump')
    page.click('#play')
    page.wait_for_function("JSON.parse(localStorage['sona.lab.v2'])[0].heard[0]")
    a=page.input_value('#seek')
    page.click('#tracks button[value="1"]')
    page.wait_for_selector('#answers button:enabled')
    assert int(page.input_value('#seek'))>=int(a)
    page.click('#duration button[value="1800"]')
    assert page.get_attribute('#play','aria-label')=='Пауза'
    assert page.get_attribute('#tracks button[value="1"]','aria-pressed')=='true'
    page.click('#play')
    page.wait_for_function("ctx.state==='suspended'")
    assert 'dBFS' in page.inner_text('#measure') or 'Фрагмент' in page.inner_text('#measure')
    if not deployed:
        # Use the local oscillator. Both tabs must keep position when yielding.
        other=context.new_page()
        other.on('pageerror',lambda e:errors.append(e.stack))
        other.goto(base+'/design/?mode=33')
        other.wait_for_selector('#launch',state='detached')
        other.click('#play')
        other.wait_for_function('playing&&!loading&&!!unit')
        page.click('#play')
        other.wait_for_function('!playing')
        page.wait_for_function("ctx.state==='running'")
        page.click('#forward')
        page.click('#back')
        other.click('#play')
        page.wait_for_function("ctx.state==='suspended'")
        assert page.get_attribute('#play','aria-label')=='Слушать'
        assert int(page.input_value('#seek'))>=int(a)-1
        assert other.evaluate('playing')
        other.close()
        print('Exclusive playback in both directions, including interrupted seeks')
    page.fill('#note','test <b>one</b>')
    page.click('form button')
    assert page.inner_text('li span')=='test <b>one</b>'
    with page.expect_download() as result:
        page.click('#export')
    assert json.loads(result.value.path().read_text())['results'][0]['adaptive'] is None
    page.click('#answers button[value="2"]')
    page.click('#next')
    page.select_option('#past','0')
    assert page.locator('li').count()==1
    page.click('li button:first-child')
    for w,h in [(320,740),(390,840),(1366,768),(2560,1440),(3840,2160)]:
        page.set_viewport_size(dict(width=w,height=h))
        assert page.evaluate('document.documentElement.scrollWidth<=innerWidth'),w
        page.screenshot(path=f'lab-{w}.png')
    page.set_viewport_size(dict(width=1366,height=768))
    for index in page.locator('#mode option').evaluate_all('list=>list.map(o=>o.value)'):
        page.select_option('#mode',index)
        page.click('#duration button[value="28800"]')
        page.evaluate("()=>{let s=document.getElementById('seek');s.value=28124;s.onchange()}")
        page.click('#play')
        page.wait_for_function("document.querySelector('#status').textContent.includes('фрагмент')")
        page.wait_for_timeout(240)
        page.click('#charts button[value=level]')
        page.wait_for_function("document.querySelector('#measure').textContent.includes('dBFS')")
        assert float(page.inner_text('#measure').split()[0])>-95,index
        page.click('#charts button[value=bands]')
        page.click('#charts button[value=density]')
        page.click('#mute')
        page.click('#mute')
        page.click('#play')
        print('8 hour seek OK',index,flush=True)
    # The hover readout and the selected second must agree even near the ends.
    page.click('#charts button[value=map]')
    box=page.locator('#seek').bounding_box()
    for delta in (12,box['width']-17):
        x,y=round(box['x']+delta),round(box['y']+12)
        page.mouse.move(x,y)
        page.mouse.click(x,y)
        assert page.inner_text('#hover')==page.inner_text('#position')
        assert abs(int(page.input_value('#seek'))-(x-box['x'])*28800/box['width'])<=1
    page.reload()
    page.wait_for_selector('#play:enabled')
    assert not errors, errors
    if not deployed:
        page.close()
        page=browser.new_page(viewport=dict(width=380,height=310))
        page.on('pageerror',lambda e:errors.append(e.stack))
        page.goto(base+'/design/')
        page.wait_for_selector('#launch',state='detached')
        page.evaluate("""()=>{
          window.messages=[]
          window.chrome.webview=new EventTarget()
          window.chrome.webview.postMessage=data=>messages.push(data)
          window.send=data=>window.chrome.webview.dispatchEvent(new MessageEvent('message',{data}))
        }""")
        js=(root/'windows/bridge.js').read_text()
        page.evaluate(js.replace('https://maxbzd.github.io',base).replace('/Sona/','/design/'))
        page.evaluate("send('mini')")
        page.wait_for_selector('#miniWindow',state='visible')
        page.click('#miniWindow')
        assert page.evaluate("messages.includes('mini')")
        page.evaluate("send('followingMode')")
        assert page.evaluate("mainIndex()===1 && !playing")
        page.evaluate("send('normal')")
        assert page.evaluate("!document.documentElement.hasAttribute('data-mini')")
        assert not errors, errors
        print('Windows bridge commands passed')
    browser.close()
    server.shutdown()
