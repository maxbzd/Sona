"""Exercise the lifetime of local decoded clips, including cancellation during a fade."""
from playwright.sync_api import sync_playwright
from shutil import which

with sync_playwright() as pw:
    b = pw.chromium.launch(executable_path=which('chromium'), args=['--mute-audio'])
    p = b.new_page(reduced_motion='reduce', service_workers='block')
    p.set_default_timeout(14000)
    errors = []
    p.on('pageerror', lambda e: errors.append(str(e)))
    ev, wait = p.evaluate, p.wait_for_function
    p.goto('http://localhost:3000/design/?mode=10')
    p.wait_for_selector('#launch', state='detached')
    p.click('#play')
    wait('playing && unit?.scene===4 && !loading')
    # An unchecked layer must not start if its decode finishes late.
    ev("""async () => {
        const fetchLayer=sample
        let release
        sample=async (...args)=>{
            await new Promise(resolve=>release=resolve)
            return fetchLayer(...args)
        }
        nature[3]=.5
        const pending=beds(unit)
        nature[3]=0
        await beds(unit)
        release()
        await pending
        sample=fetchLayer
    }""")
    assert ev('!unit.layers[3] && !unit.loading.size')
    ev('async()=>{nature.fill(.35);await beds(unit)}')
    assert ev('unit.layers.filter(Boolean).length===9')
    ev("""async()=>{
        window.firstLayer=unit.layers[0].source
        window.origin=unit.origins[0]
        nature.fill(0)
        await beds(unit)
    }""")
    p.wait_for_timeout(300)
    ev("async()=>{nature[0]=.3;await beds(unit)}")
    assert ev('firstLayer===unit.layers[0].source && !unit.layers[0].until')
    wait('unit.layers.filter(Boolean).length===1')
    assert ev('unit.layers[0].source===firstLayer && unit.sources.includes(firstLayer)')
    assert ev('!elements.slice(1).some(t=>cache.has(t.file+"loop"))')
    ev("async()=>{nature[0]=0;await beds(unit)}")
    wait('!unit.layers.some(Boolean)')
    assert ev('!unit.sources.includes(firstLayer) && unit.sources.length===2')
    ev("async()=>{nature[0]=.3;await beds(unit)}")
    assert ev('unit.layers[0].source!==firstLayer && unit.origins[0]===origin')
    ev('delete window.firstLayer')
    print('Late decode, fade reversal, nine released layers and original loop phase passed')

    ev("selectMode(33);$('#play').click()")
    wait("!playing && !tails.size && ctx.state==='suspended'")
    assert ev('!cache.size && unit?.index===33')
    ev("focusProfile='recording';selectMode(0)")
    wait('unit?.original && !loading')
    assert ev('!originalBuffer && unit.sources[0].buffer.duration>360')
    ev("window.graph=unit;$('#play').click()")
    wait("ctx.state==='suspended'")
    ev("$('#play').click()")
    wait("playing && ctx.state==='running'")
    assert ev('unit===graph && unit.sources[0].buffer.duration>360')
    ev('delete window.graph;selectMode(33)')
    wait('!loading && unit.index===33 && !tails.size')
    assert ev('!originalBuffer && !cache.size')
    assert not errors, errors
    print('Suspended crossfade, current playhead and reference release passed')
    b.close()
