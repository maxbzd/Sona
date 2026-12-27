"""Check timer defaults, live countdowns and the browser's media transport."""
import sys
from playwright.sync_api import sync_playwright

url = sys.argv[1] if len(sys.argv) > 1 else 'http://localhost:3000/design/'
with sync_playwright() as pw:
    browser = pw.chromium.launch(executable_path='/usr/bin/chromium',
                                 args=['--no-sandbox', '--mute-audio'])
    page = browser.new_page(reduced_motion='reduce')
    page.add_init_script("""(()=>{
      window.handlers = {}
      const install=navigator.mediaSession.setActionHandler.bind(navigator.mediaSession)
      navigator.mediaSession.setActionHandler=(key,fn)=>{install(key,fn);handlers[key]=fn}
    })()""")
    errors = []
    page.on('pageerror', lambda err: errors.append(str(err)))
    page.goto(url + '?mode=0')
    page.wait_for_selector('#launch', state='detached')

    def set_timer(expected, value):
        page.click('#quickTimer')
        assert page.input_value('.timeInput input') == str(expected)
        page.fill('.timeInput input', str(value))
        page.click('#content .primary')
        assert page.evaluate('limit') == value

    def clear_timer():
        page.click('#progress')
        page.click('.clearTimer')
        assert not page.evaluate('limit')

    set_timer(30, 25)
    page.evaluate('handlers.nexttrack()')
    assert page.evaluate('mainIndex()===1 && limit===25 && !playing')
    clear_timer()
    set_timer(30, 42)
    clear_timer()
    page.evaluate('handlers.previoustrack()')
    assert page.evaluate('mainIndex()===0 && !playing')
    page.reload()
    page.wait_for_selector('#launch', state='detached')
    set_timer(25, 50)
    clear_timer()
    page.click('#followingMode')
    set_timer(42, 45)
    clear_timer()
    page.evaluate("localStorage.setItem('sona.timerMinutes.0','999')")
    page.click('#previousMode')
    set_timer(30, 12)
    clear_timer()
    page.evaluate('begin(16, 5)')
    page.wait_for_function("timed() && handlers.nexttrack===null && handlers.previoustrack===null")
    assert not errors, errors
    browser.close()
print('Independent mode timers, saved defaults and media actions passed')
