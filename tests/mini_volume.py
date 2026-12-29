"""Exercise the real compact controls in both document PiP and the popup fallback."""
import shutil
import sys
from playwright.sync_api import sync_playwright

url = sys.argv[1] if len(sys.argv) > 1 else 'http://localhost:3000/design/'
with sync_playwright() as pw:
    b = pw.chromium.launch(executable_path=shutil.which('chromium'), args=['--mute-audio'])
    p = b.new_page(service_workers='block')
    errors = []
    p.on('pageerror', lambda e: errors.append(str(e)))
    p.goto(url+'?mode=33')
    p.wait_for_selector('#launch', state='detached')
    p.click('#play')
    p.wait_for_function('!!unit && !loading')
    p.evaluate('window.initialGraph=unit;resetClock(25)')
    for popup in [False, True]:
        if popup:
            p.evaluate('delete window.documentPictureInPicture')
        with p.context.expect_page() as opened:
            p.click('#miniWindow')
        m = opened.value
        m.set_default_timeout(5000)
        m.on('pageerror', lambda e: errors.append(str(e)))
        m.wait_for_selector('#sound')
        for width, height in [(344, 274), (220, 154), (190, 154), (320, 236), (470, 300)]:
            m.set_viewport_size(dict(width=width, height=height))
            m.wait_for_function('''w=>document.querySelector('canvas').width===w''',arg=width)
            assert m.evaluate("""() => {
                const controls = [...document.querySelectorAll('button')]
                const boxes = controls.map(e=>e.getBoundingClientRect())
                return boxes.every((b,i)=>b.bottom<=innerHeight && b.right<=innerWidth &&
                    b.width>=30 && (!i||boxes[i-1].right<b.left)) &&
                    document.querySelector('small').scrollWidth<=document.querySelector('small').clientWidth &&
                    document.body.scrollWidth<=innerWidth
            }"""), (width, height)
            p.evaluate('setVolume(.7)')
            m.wait_for_function("document.querySelector('input').value==='70'")
            sound = m.locator('#sound')
            sound.hover()
            m.mouse.wheel(0, 120)
            p.wait_for_function("level===.66 && $('#vol').value==='66'")
            m.wait_for_function("getComputedStyle(document.querySelector('label')).opacity==='1'")
            bar = m.locator('input').bounding_box()
            assert 0 < bar['y'] < height and bar['height'] >= 42, bar
            x = bar['x'] + bar['width']/2
            m.mouse.move(x, bar['y'] + bar['height']*.25, steps=10)
            m.mouse.down()
            m.mouse.move(x, bar['y'] + bar['height']*.75, steps=5)
            m.mouse.up()
            level = p.evaluate('level')
            assert .1 <= level < .36, (width, level)
            sound.click()
            p.wait_for_function("level===0 && $('#mute').dataset.icon==='muted'")
            p.evaluate("$('#mute').click()")
            m.wait_for_function("document.querySelector('#sound').dataset.icon==='volume'")
            assert p.evaluate('level') == level
            assert p.evaluate('unit===initialGraph && playing && limit===25')
        m.focus('#sound')
        m.keyboard.press('Tab')
        assert m.evaluate("document.activeElement.tagName==='INPUT'")
        m.keyboard.press('End')
        p.wait_for_function('level===1')
        m.keyboard.press('ArrowDown')
        p.wait_for_function('level===.99')
        p.evaluate("document.body.classList.add('listening')")
        m.close()
        p.wait_for_function("!miniPlayer.opened && !document.body.classList.contains('listening')")
        print('Popup' if popup else 'PiP', '5 sizes, wheel, drag, mute, keyboard and original graph passed')
    assert not errors, errors
    b.close()
