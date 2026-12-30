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
    if not deployed:
        page.route('**/lab/deck.mjs*',lambda r:r.abort(),times=1)
        page.goto(base+'/lab/')
        page.wait_for_selector('#retry')
        page.route('**/texture.json*',lambda r:r.fulfill(status=503),times=1)
        with page.expect_navigation():
            page.click('#retry')
        page.click('#retry')
    else:
        page.goto(base+'/lab/')
    page.wait_for_selector('#play:enabled')
    assert page.locator('#mode option').count()==14
    # An unanswered request on one side must not leave the pair stuck forever.
    if not deployed:
        page.evaluate('''()=>{
          window.normal={readDeep,soundBytes,setTimeout}
          readDeep=soundBytes=()=>new Promise(()=>{})
          window.setTimeout=(fn,delay,...args)=>normal.setTimeout.call(window,fn,delay===25000?350:delay,...args)
        }''')
        page.click('#play')
        page.wait_for_function("document.querySelector('#status').textContent.includes('Повторите')")
        assert page.get_attribute('#play','aria-busy')=='false'
        page.evaluate('()=>{window.setTimeout=normal.setTimeout;readDeep=normal.readDeep;soundBytes=normal.soundBytes}')
        print('Recovered from unavailable metadata and stalled audio')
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
    page.fill('#note','черновик B')
    stamp=page.inner_text('#stamp')
    page.click('#duration button[value="7200"]')
    assert not page.input_value('#note')
    page.click('#duration button[value="1800"]')
    assert page.input_value('#note')=='черновик B' and page.inner_text('#stamp')==stamp
    with page.expect_download() as result:
        page.click('#export')
    report=result.value.path().read_text()
    assert 'черновик' not in report and json.loads(report)['results'][0]['adaptive'] is None
    page.click('#answers button[value="2"]')
    page.click('#next')
    assert not page.input_value('#note')
    page.select_option('#past','0')
    assert page.input_value('#note')=='черновик B' and page.inner_text('#stamp')==stamp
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
    # A single malformed note must not discard the rest of a comparison.
    page.evaluate('''()=>{
      const a=JSON.parse(localStorage['sona.lab.v2'])
      a[0].notes.push(null,{time:'bad',side:0,text:'bad'})
      a.push({mode:0,duration:1800,seed:1,guided:1,heard:[],notes:[null]})
      a.push({mode:0,duration:1800,seed:-1,guided:1,heard:[],notes:[]})
      localStorage['sona.lab.v2']=JSON.stringify(a)
    }''')
    page.reload()
    page.wait_for_selector('#play:enabled')
    assert page.locator('#answers button:enabled').count()==0
    page.set_viewport_size(dict(width=320,height=740))
    page.select_option('#mode','2')
    assert page.evaluate('''()=>document.documentElement.scrollWidth<=320&&
      [...document.querySelectorAll('#answers button,#mode')].every(e=>e.scrollWidth<=e.clientWidth+1)''')
    page.select_option('#mode','0')
    page.select_option('#past','0')
    assert page.inner_text('li span')=='test <b>one</b>'
    assert page.input_value('#note')=='черновик B' and page.inner_text('#stamp')==stamp
    page.click('form button')
    page.select_option('#past','1')
    page.select_option('#past','0')
    assert page.locator('li').count()==2 and not page.input_value('#note')
    print('Draft isolation, report, recovery and narrow layout passed')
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
        assert page.evaluate(js.replace('https://maxbzd.github.io',base).replace('/Sona/','/design/')) is True
        page.evaluate("send('mini')")
        page.wait_for_selector('#miniWindow',state='visible')
        page.click('#miniWindow')
        assert page.evaluate("messages.includes('mini')")
        page.click('#miniPin')
        assert page.evaluate("messages.includes('pin')")
        page.evaluate("send('unpinned')")
        assert page.get_attribute('#miniPin','aria-pressed')=='false'
        assert page.get_attribute('#vol','aria-orientation')=='vertical'
        page.hover('#mute')
        page.mouse.wheel(0,120)
        page.wait_for_function("level===.96")
        scale=page.locator('#vol')
        scale.click(position={'x':20,'y':76})
        assert .1<page.evaluate('level')<.5
        page.click('#mute')
        page.wait_for_function("level===0 && messages.includes('muted')")
        page.evaluate("send('mute')")
        page.wait_for_function("level>0 && messages.filter(m=>m==='muted'||m==='audible').at(-1)==='audible'")
        assert page.evaluate("messages.filter(m=>m.startsWith('volume:')).at(-1)==='volume:'+document.querySelector('#vol').value")
        for width,height in [(324,280),(380,310),(620,360)]:
            page.set_viewport_size(dict(width=width,height=height))
            assert page.evaluate('''()=>{
              const boxes=['next','previousMode','play','followingMode','mute'].map(id=>document.getElementById(id).getBoundingClientRect())
              return boxes.every((r,i)=>r.width>=40&&r.left>=0&&r.right<=innerWidth&&
                r.bottom<=innerHeight&&(!i||r.left>=boxes[i-1].right))
            }''')
        page.set_viewport_size(dict(width=380,height=310))
        page.evaluate("send('followingMode')")
        assert page.evaluate("mainIndex()===1 && !playing")
        page.keyboard.press('h')
        assert page.evaluate("!document.querySelector('header').inert")
        page.evaluate("resetClock(25,true);document.body.classList.add('listening')")
        page.wait_for_function("document.querySelector('#miniCaption').innerText.includes('25:00')")
        assert 'Поток' in page.inner_text('#miniCaption')
        assert page.evaluate('''()=>{
          const tools=getComputedStyle(document.querySelector('.tools'))
          return tools.opacity==='1'&&tools.pointerEvents!=='none'
        }''')
        page.evaluate("document.body.classList.add('inSession')")
        page.wait_for_function("messages.at(-1)==='locked'")
        page.evaluate("document.body.classList.remove('inSession')")
        page.wait_for_function("messages.at(-1)==='modes'")
        assert page.evaluate("messages.includes('clock:1500:0')")
        page.click('#miniCaption')
        assert page.evaluate("messages.at(-1)==='details'")
        page.set_viewport_size(dict(width=1000,height=740))
        page.evaluate("send('normal');send('details')")
        page.wait_for_selector('dialog[open] .timeInput')
        page.fill('.timeInput input','16')
        page.evaluate("send('details')")
        assert page.input_value('.timeInput input')=='16'
        page.click('#close')
        assert not page.is_visible('#miniCaption') and not page.is_visible('#miniPin')
        assert page.get_attribute('#vol','aria-orientation')=='horizontal'
        assert page.evaluate("!document.documentElement.hasAttribute('data-mini')")
        assert not errors, errors
        # Drive a paused session without needing any recordings on the CI runner.
        page.set_viewport_size(dict(width=324,height=280))
        page.evaluate('''()=>{
          send('mini')
          resetClock(0)
          record={i:16,g:groups[16],t:groups[16].takes[0],session:true,minutes:50}
          resetClock(50,true,158)
          change()
          toast('Новая вариация звука')
        }''')
        page.wait_for_function("messages.includes('clock:2842:53')")
        assert '47:22' in page.inner_text('#miniCaption')
        assert page.evaluate('''()=> {
          const box=s=>document.querySelector(s).getBoundingClientRect()
          return box('#toast').top>=box('header').bottom && box('#toast').bottom<box('#play').top
        }''')
        page.evaluate('finishClock()')
        page.wait_for_function("messages.includes('clock:done')")
        page.click('#miniReturn')
        page.wait_for_function("!timed() && mainIndex()===1 && !playing && !limit")
        assert page.evaluate("messages.filter(m=>m.startsWith('clock:')).at(-1)==='clock:none'")
        assert not errors, errors
        print('Windows bridge, timer hand-off, draft isolation and compact session return passed')
        # A minimised host may stop scheduling frames before the two-frame
        # handoff completes. Simulate that race without accessing the network.
        for platform in ('windows','macos'):
            page.close()
            page=browser.new_page(viewport=dict(width=840,height=600),reduced_motion='no-preference')
            page.on('pageerror',lambda e:errors.append(e.stack))
            page.add_init_script("window.__sonaDesktop="+json.dumps(platform))
            page.goto(base+'/design/')
            page.wait_for_selector('#launch',state='detached')
            page.evaluate("""async ()=>{
              await document.fonts.ready
              window.messages=[]
              const host=new EventTarget()
              host.postMessage=value=>messages.push(value)
              if(window.__sonaDesktop==='macos'){
                window.webkit={messageHandlers:{sona:host}}
                window.send=value=>window.__sonaCommand(value)
              }else{
                window.chrome.webview=host
                window.send=data=>host.dispatchEvent(new MessageEvent('message',{data}))
              }
              window.originalFrame=window.requestAnimationFrame
              window.held=[]
              window.requestAnimationFrame=fn=>held.push(fn)
            }""")
            assert page.evaluate(js.replace('https://maxbzd.github.io',base).replace('/Sona/','/design/')) is True
            page.wait_for_function("held.length>0",polling=30)
            assert page.evaluate("!messages.includes('painted')")
            page.evaluate("""()=>{
              Object.defineProperty(document,'hidden',{configurable:true,value:true})
              document.dispatchEvent(new Event('visibilitychange'))
              send('reveal')
              delete document.hidden
              window.requestAnimationFrame=originalFrame
              for(const fn of held)originalFrame(fn)
              document.dispatchEvent(new Event('visibilitychange'))
            }""")
            page.wait_for_function("messages.includes('painted') && Number(getComputedStyle(document.body).opacity)===1")
            page.wait_for_timeout(150)
            assert page.evaluate("messages.filter(m=>m==='painted').length===1")
            page.evaluate("send('volume:42')")
            page.wait_for_function("level===.42 && messages.includes('volume:42')")
            page.evaluate("for(const n of ['101','0.3','-1','','000','NaN','1e2','1xx'])send('volume:'+n)")
            assert page.evaluate("level===.42 && !playing")
            page.evaluate("send('volumeBy:4');send('volumeBy:4');send('volumeBy:-1')")
            page.wait_for_function("level===.49 && messages.includes('volume:49')")
            page.evaluate("for(const n of ['0','01','13','-15','NaN','0.5','1e2',''])send('volumeBy:'+n)")
            assert page.evaluate("level===.49 && !playing")
            page.evaluate("send('volume:99');send('volumeBy:4')")
            assert page.evaluate("level===1 && !playing")
            page.evaluate("send('volume:2');send('volumeBy:-4')")
            assert page.evaluate("level===0 && !playing")
            assert not errors,errors
            print(platform,'hidden first paint, one reveal and bounded volume events passed')
    browser.close()
    server.shutdown()
