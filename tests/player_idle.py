"""Check the real player with local synthesis, including deliberately late audio resumes."""
import shutil
import sys
from playwright.sync_api import sync_playwright

url = sys.argv[1] if len(sys.argv) > 1 else 'http://localhost:3000/design/'
with sync_playwright() as pw:
    browser = pw.chromium.launch(executable_path=shutil.which('chromium'), args=['--mute-audio'])
    page = browser.new_page(reduced_motion='reduce', service_workers='block')
    page.set_default_timeout(9000)
    errors = []
    page.on('pageerror', lambda e: errors.append(str(e)))
    page.route('**/*.mp3*', lambda r: r.abort())
    page.route('**/*.opus*', lambda r: r.abort())
    page.goto(url + '?mode=33')
    page.wait_for_selector('#launch', state='detached')
    ev = page.evaluate
    wait = page.wait_for_function
    assert ev('!ticker && !playing')
    page.click('#allModes')
    page.click('#sequences')
    page.click('.makeSequence')
    name = page.locator('.sequenceEditor input[type=text]')
    name.press_sequentially('Morning calm plan')
    assert name.input_value() == 'Morning calm plan'
    assert not ev('playing') and len(page.context.pages) == 1
    page.click('#dismiss')

    # The first device response arrives after the second transport request.
    ev("""() => {
        const resume=continuity.resume
        continuity.resume=()=>new Promise(done=>{
            continuity.resume=resume
            window.late=()=>done(false)
        })
    }""")
    page.click('#play')
    wait('playing && !!window.late')
    page.click('#play')
    page.click('#play')
    wait('playing && !!unit && !loading')
    ev('late()')
    assert ev("playing && !ticker && $('#problem').hidden")
    print('Text entry and delayed device response passed')

    # A drag should only touch volume controls, even while a clock is running.
    ev('resetClock(5)')
    wait('!!ticker && !armed')
    mutations = ev("""async () => {
        const nodes=[]
        const observer=new MutationObserver(items=>nodes.push(...items.map(m=>m.target.id)))
        for(const el of [$('#play'),$('#modeTitle'),$('#progress'),$('#modes')])
            observer.observe(el,{attributes:true,childList:true,subtree:true})
        const bar=$('#vol')
        for(let i=100;i>=0;i--){
            bar.value=i
            bar.dispatchEvent(new Event('input',{bubbles:true}))
        }
        await Promise.resolve()
        observer.disconnect()
        return nodes
    }""")
    assert mutations == [], mutations[:8]
    assert ev("!level && $('#mute').dataset.icon==='muted' && $('#volumePct').textContent==='0%'")
    page.click('#mute')
    assert ev("level===.01 && $('#vol').value==='1' && $('#mute').dataset.icon==='volume'")
    wait('room.left()<299')
    page.click('#play')
    wait("!ticker && !playing && ctx.state==='suspended'")
    frozen = ev('[room.left(),$("#remain").textContent]')
    page.wait_for_timeout(1120)
    assert ev('[room.left(),$("#remain").textContent]') == frozen
    page.click('#play')
    wait('!!ticker && playing && !armed')
    ev('resetClock(1,false,59.69)')
    wait('!limit && !playing && !ticker')
    assert not errors, errors
    print('101 volume inputs, no transport mutations, pause, resume and deadline passed')
    browser.close()
