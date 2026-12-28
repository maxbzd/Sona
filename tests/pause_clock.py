"""Exercise the countdown across the asynchronous audio fade, including in the mini player."""
import shutil
import sys
from playwright.sync_api import sync_playwright

url = sys.argv[1] if len(sys.argv) > 1 else 'http://localhost:3000/design/'
with sync_playwright() as pw:
    browser = pw.chromium.launch(executable_path=shutil.which('chromium') or shutil.which('google-chrome'),
                                 args=['--no-sandbox', '--mute-audio'])
    page = browser.new_page(reduced_motion='reduce', service_workers='block')
    page.route('**/*.mp3*', lambda r: r.abort())
    page.route('**/*.opus*', lambda r: r.abort())
    page.set_default_timeout(12000)
    errors = []
    page.on('pageerror', lambda e: errors.append(str(e)))
    page.goto(url + '?mode=33')
    page.wait_for_selector('#launch', state='detached')
    page.click('#play')
    page.wait_for_function('playing && !!unit && !loading')
    page.evaluate('resetClock(2)')
    with page.context.expect_page() as popup:
        page.click('#miniWindow')
    mini = popup.value
    mini.wait_for_selector('canvas')
    for control in (page.locator('#play'), mini.locator('button:last-child')):
        control.click()
        seconds = page.evaluate('room.left()')
        page.wait_for_function('ctx.state==="suspended"')
        assert page.evaluate('!playing && !stopCue && armed && limit===2')
        assert page.evaluate('room.left()') == seconds
        control.click()
        page.wait_for_function('playing && !armed && !!stopCue')
        assert seconds - 1 < page.evaluate('room.left()') <= seconds

    # Resuming inside the last six seconds must preserve the fade level.
    page.evaluate('resetClock(1,false,57)')
    page.wait_for_function('cutoff.gain.value <= .5 && cutoff.gain.value > 0')
    page.click('#play')
    page.wait_for_function('ctx.state==="suspended"')
    page.click('#play')
    page.wait_for_function('playing && !armed && ctx.state==="running"')
    page.wait_for_timeout(80)
    assert page.evaluate('room.left()>0 && Math.abs(cutoff.gain.value-room.left()/6)<.01')

    # A real Web Audio cue, scheduled closer than the deferred suspend.
    page.evaluate('resetClock(1,false,59.88); $("#play").click()')
    page.wait_for_function('ctx.state==="suspended"')
    page.wait_for_timeout(300)
    assert page.evaluate('!playing && room.left()>0 && room.left()<.13')
    assert mini.inner_text('small') == 'Пауза · 0:01'
    mini.click('button:last-child')
    page.wait_for_function('!limit && !playing && !stopCue')
    mini.close()
    print('Main and mini pause, subsecond stop and resume passed')

    page.click('#play')
    page.wait_for_function('playing && ctx.state==="running"')
    page.evaluate('resetClock(1)')
    page.click('#progress')
    page.fill('.timeInput input', '37')
    page.evaluate('resetClock(1,false,59.75)')
    page.wait_for_function('!limit && !playing')
    assert page.inner_text('#panel') == 'Время вышло'
    assert page.inner_text('#content .primary') == 'Установить таймер'
    assert page.inner_text('.clearTimer') == 'Закрыть'
    assert page.input_value('.timeInput input') == '37'
    page.click('#content .primary')
    assert page.evaluate('!playing && armed && room.left()===2220')
    page.reload()
    page.wait_for_selector('#launch', state='detached')
    assert page.evaluate('!playing && armed && room.left()===2220')
    assert not errors, errors
    browser.close()
    print('Open timer expiry, uncommitted input and new paused countdown passed')
