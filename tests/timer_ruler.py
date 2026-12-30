"""The number on the timer must survive an interrupted ruler animation."""
import shutil
import sys

from playwright.sync_api import sync_playwright

url = sys.argv[1] if len(sys.argv) > 1 else 'http://localhost:3000/design/'
with sync_playwright() as pw:
    browser = pw.chromium.launch(executable_path=shutil.which('google-chrome') or shutil.which('chromium'),
                                 args=['--no-sandbox', '--mute-audio', '--disable-gpu'])
    page = browser.new_page(service_workers='block', has_touch=True)
    errors = []
    page.on('pageerror', lambda e: errors.append(str(e)))
    for pattern in ('**/*.opus*', '**/*.mp3*'):
        page.route(pattern, lambda r: r.abort())
    page.goto(url + '?mode=33')
    page.wait_for_selector('#launch', state='detached')
    ruler = page.locator('.scale')

    def minutes():
        value = int(ruler.get_attribute('aria-valuenow'))
        assert page.input_value('.timeInput input') == str(value)
        return value

    # Freeze the entrance close to its first frame, even on a busy display.
    page.add_style_tag(content="""
        .timerMode[open] .scale{animation-play-state:paused!important;animation-delay:-50ms!important}
        .ticks{transition-duration:30s!important;transition-delay:2s!important}
        .scale.dragging .ticks{transition:none!important}
    """)
    for width, height, divisions in [(3840, 2160, 50), (1440, 900, 50), (400, 740, 50), (390, 844, 32)]:
        page.set_viewport_size(dict(width=width, height=height))
        page.click('#quickTimer')
        ruler.wait_for(state='visible')
        page.locator('.timerMode[open]').evaluate('e=>e.getAnimations().forEach(a=>a.finish())')
        box = ruler.bounding_box()
        # Animate only the reveal, never the width of a minute.
        ruler.evaluate('e=>e.getAnimations().forEach(a=>a.finish())')
        settled = ruler.bounding_box()
        assert abs(settled['width'] - box['width']) < 1, (box, settled)
        step = settled['width'] / divisions
        x = settled['x'] + settled['width'] / 2
        y = settled['y'] + settled['height'] / 2
        original = minutes()
        assert original == 30
        page.mouse.click(x + 5 * step, y)
        assert minutes() == original + 5
        # The marker is deliberately behind the selected time at pointerdown.
        assert page.locator('.ticks').evaluate('e=>e.getAnimations().length>0')
        page.mouse.move(x, y)
        page.mouse.down()
        page.mouse.move(x + 5 * step, y)
        page.mouse.up()
        assert minutes() == original
        page.touchscreen.tap(x - 3 * step, y)
        assert minutes() == original - 3
        page.click('.times button[value="90"]')
        page.mouse.move(x, y)
        page.mouse.down()
        page.mouse.move(x - 2 * step, y)
        page.mouse.up()
        assert minutes() == 92
        assert not page.locator('.scale.dragging').count()
        page.keyboard.press('Escape')
        ruler.wait_for(state='hidden')
        print(width, 'fixed hit area, interrupted click, touch and preset drag passed', flush=True)
    assert not errors, errors
    browser.close()
