"""The download page has no player, analytics or third-party requests."""
from functools import partial
from http.server import SimpleHTTPRequestHandler, ThreadingHTTPServer
import os
from pathlib import Path
import shutil
from threading import Thread
from urllib.parse import urlsplit

from playwright.sync_api import sync_playwright

ROOT = Path(__file__).resolve().parents[1]
PUBLIC = os.environ.get('SONA_TEST_URL')
RELEASE = 'https://github.com/maxbzd/Sona/releases/latest/download/'
INSTALLERS = {'windows': 'SonaSetup.exe', 'mac': 'Sona-macOS.dmg'}


def check_platform(page, system):
    page.wait_for_selector('html[data-os="' + system + '"]')
    current = page.locator('nav a[aria-current="true"]')
    assert current.count() == 1 and current.get_attribute('href') == '#' + system
    get = page.locator('a.get:visible')
    assert get.count() == 1
    assert get.get_attribute('href') == RELEASE + INSTALLERS[system]
    assert 'Sona' in page.locator('h1').inner_text()
    assert page.locator('a[href$=".zip"]').is_visible() == (system == 'windows')
    assert page.locator('a[href$="SHA256-Mac.txt"]').is_visible() == (system == 'mac')


def check_view(page, system, view):
    selector = f'.shot img[src="{system}-{view}.png"]'
    page.wait_for_function("""s => {
        const img=document.querySelector(s)
        return img && img.complete && img.naturalWidth>0 && img.getBoundingClientRect().width>0
    }""", arg=selector)
    assert page.locator('button[aria-pressed="true"]').get_attribute('data-screen') == view
    assert page.locator('figcaption').inner_text().strip()
    assert page.evaluate("""s=>{
        const r=document.querySelector(s).getBoundingClientRect()
        return Math.abs(r.left+r.width/2-document.querySelector('.stage').getBoundingClientRect().x
            -document.querySelector('.stage').offsetWidth/2)<2 &&
            r.left>=-1 && r.right<=innerWidth+1 && document.documentElement.scrollWidth<=innerWidth
    }""", selector), [system, view, page.viewport_size]


class Silent(SimpleHTTPRequestHandler):
    def log_message(self, *args):
        pass


with ThreadingHTTPServer(('127.0.0.1', 0), partial(Silent, directory=ROOT / 'web')) as server, sync_playwright() as pw:
    Thread(target=server.serve_forever,daemon=True).start()
    base = (PUBLIC or f'http://127.0.0.1:{server.server_port}').rstrip('/') + '/'
    browser = pw.chromium.launch(executable_path=shutil.which('google-chrome') or shutil.which('chromium'),
                                 args=['--no-sandbox', '--disable-gpu'])
    page = browser.new_page(reduced_motion='reduce')
    page.set_default_timeout(12_000)
    errors = []
    page.on('pageerror', lambda e: errors.append(e.stack))
    clips = []
    page.on('request', lambda req: clips.append(req.url) if req.url.endswith('installer.mp4') else None)
    def check_origin(req):
        # A clip decoded from memory still has the origin of its page.
        dest = urlsplit(req.url.removeprefix('blob:'))
        if (dest.scheme, dest.netloc) != (urlsplit(base).scheme, urlsplit(base).netloc):
            errors.append(req.url)
    page.on('request', check_origin)
    page.add_init_script("Object.defineProperty(navigator,'userAgentData',{value:{platform:'macOS'}})")
    response = page.goto(base + 'desktop/')
    assert response.ok, response.status
    check_platform(page, 'mac')
    assert page.locator('.open').evaluate('a=>a.href') == base
    assert page.locator('a[href$=".zip"]').get_attribute('href') == RELEASE + 'Sona-Portable-x64.zip'
    assert page.evaluate("document.fonts.ready.then(()=>document.fonts.check('16px Manrope'))")
    for width, height in [(320, 600), (390, 844), (768, 1024), (815, 780), (1366, 768), (3840, 2160)]:
        page.set_viewport_size({'width': width, 'height': height})
        for system in INSTALLERS:
            page.click('[data-choice="' + system + '"]')
            check_platform(page, system)
            for view in ('main', 'mini', 'quick', 'widget'):
                page.click(f'button[data-screen="{view}"]')
                check_view(page, system, view)
    page.emulate_media(reduced_motion='no-preference')
    page.set_viewport_size({'width': 1250, 'height': 750})
    page.evaluate("""()=>{
      for(let i=0;i<4;i++)for(const b of document.querySelectorAll('[data-screen]'))b.click()
      document.querySelector('[data-screen=mini]').click()
    }""")
    check_view(page, 'mac', 'mini')
    page.wait_for_function("document.getAnimations().every(a=>a.playState!=='running')")
    assert page.locator('.shot img').count() == 1
    page.goto(base + 'desktop/#windows')
    page.reload()
    check_platform(page, 'windows')
    check_view(page, 'windows', 'main')
    assert not clips, ('installer requested before opening', clips)
    assert page.locator('a.watch').evaluate('a=>a.href') == base + 'desktop/installer.mp4'
    if page.locator('a.watch').get_attribute('aria-haspopup') == 'dialog':
        for width,height in ((390,844),(600,340),(1366,768)):
            page.set_viewport_size(dict(width=width,height=height))
            page.click('.watch')
            page.wait_for_function("document.querySelector('video').currentTime>.15")
            assert page.locator('video').evaluate('v=>v.muted && v.videoWidth===1088 && Math.abs(v.duration-6)<.1')
            box=page.locator('.tour').bounding_box()
            assert box['x']>=0 and box['y']>=0 and box['x']+box['width']<=width and box['y']+box['height']<=height
            movie=page.locator('video').bounding_box()
            controls=page.locator('.filmBar').bounding_box()
            assert controls['y'] > movie['y'] + movie['height'], (width,movie,controls)
            assert controls['y'] + controls['height'] <= height, (height,controls)
            page.click('.playClip')
            page.wait_for_selector('.playClip[data-state=play]')
            page.locator('.filmBar input').fill('3')
            page.wait_for_function("Math.abs(document.querySelector('video').currentTime-3)<.1")
            page.click('.playClip')
            page.wait_for_function("document.querySelector('video').currentTime>3.1")
            if width==390:
                page.wait_for_selector('.playClip[data-state=repeat]')
                page.click('.playClip')
                page.wait_for_function("document.querySelector('video').currentTime<2")
                page.click('.closeTour')
            else:
                page.keyboard.press('Escape')
            page.wait_for_function("!document.querySelector('video').hasAttribute('src') && document.activeElement.matches('.watch')")
        assert clips
        # On a failed download no closed video must keep playing. Keep
        # the close button fixed on the same pixel through error and retry.
        page.set_viewport_size(dict(width=390,height=844))
        page.route('**/installer.mp4', lambda r: r.fulfill(status=503, body=''), times=1)
        page.click('.watch')
        page.wait_for_selector('.retryClip:visible')
        page.locator('.tour').evaluate('d=>d.getAnimations().forEach(a=>a.finish())')
        target=page.locator('.closeTour').bounding_box()
        page.evaluate("""()=>{
          Object.defineProperty(document,'hidden',{value:true, configurable:true})
          document.dispatchEvent(new Event('visibilitychange'))
        }""")
        page.click('.retryClip')
        page.wait_for_function("document.querySelector('video').readyState>=2")
        assert page.locator('video').evaluate("v=>v.paused && v.currentTime===0")
        after=page.locator('.closeTour').bounding_box()
        assert max(abs(after[x]-target[x]) for x in ('x','y'))<1, (target,after)
        page.evaluate("""()=>{
          delete document.hidden
          document.dispatchEvent(new Event('visibilitychange'))
        }""")
        page.click('.playClip')
        page.wait_for_function("document.querySelector('video').currentTime>.1")
        page.locator('.filmBar input').fill('5')
        page.wait_for_selector('.playClip[data-state=repeat]')
        page.locator('.filmBar input').fill('2')
        page.wait_for_selector('.playClip[data-state=play]')
        assert page.locator('.playClip').get_attribute('aria-label') == 'Смотреть'
        page.keyboard.press('Escape')
        page.wait_for_function("!document.querySelector('video').hasAttribute('src')")
        print('Installer retry, stable close target, hidden-tab load and seek from end passed')
        print('Installer video, click-only loading, seek, replay, close, focus return and landscape passed')
    assert not errors, errors
    plain = browser.new_page(java_script_enabled=False)
    plain.goto(base + 'desktop/')
    for file in INSTALLERS.values():
        assert plain.locator('a[href$="' + file + '"]:visible').count() == 1
    browser.close()
    print('Download links, platform override, 48 gallery views, rapid switching and script-free fallback passed')
