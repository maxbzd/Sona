"""Test the packed Pages app at a repository prefix, including offline navigation."""
from functools import partial
from http.server import SimpleHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path
import sys
from threading import Thread

from playwright.sync_api import sync_playwright

site = Path(sys.argv[1]).resolve()
assert (site / 'sw.js').is_file(), 'Pass a directory created by tools/build_pages.py'
assert site.name == 'Sona', 'Use the public Sona/ prefix for this test'


window_requests = []


class Handler(SimpleHTTPRequestHandler):
    def do_GET(self):
        if self.headers.get("X-Sona-Window") == "1" and self.path == "/Sona/":
            window_requests.append(self.path)
        super().do_GET()

    def log_message(self, *args):
        pass


with ThreadingHTTPServer(('127.0.0.1', 0), partial(Handler, directory=site.parent)) as server:
    Thread(target=server.serve_forever, daemon=True).start()
    base = f'http://127.0.0.1:{server.server_port}/Sona/'
    with sync_playwright() as pw:
        browser = pw.chromium.launch(executable_path='/usr/bin/chromium',
                                     args=['--no-sandbox', '--mute-audio'])
        context = browser.new_context(viewport=dict(width=1440, height=900))
        page = context.new_page()
        page.set_default_timeout(12000)
        errors = []
        page.on('pageerror', lambda error: errors.append(str(error)))
        page.goto(base + 'design/')
        page.wait_for_function('navigator.serviceWorker.controller !== null')
        assert page.evaluate('navigator.serviceWorker.controller.scriptURL') == base + 'sw.js'
        manifest = page.evaluate("document.querySelector('link[rel=manifest]').href")
        assert manifest == base + 'manifest.webmanifest'
        data = context.request.get(manifest).json()
        assert data['scope'] == './' and data['display'] == 'standalone'
        for icon in data['icons']:
            assert page.evaluate("""async url=>{
                const img=new Image();img.src=url;await img.decode()
                return img.naturalWidth+'x'+img.naturalHeight
            }""", base + icon['src']) == icon['sizes']
        assert page.evaluate("""async()=> (await caches.keys()).length===1 &&
          (await (await caches.open((await caches.keys())[0])).keys())
           .every(r=>!r.url.includes('/studio/'))""")
        # Windows installer stays separate from the opt-in sound pack.
        page.add_init_script("Object.defineProperty(navigator, 'userAgentData', {value:{platform:'Windows'}})")
        page.reload()
        page.wait_for_selector('#launch', state='detached')
        page.click('#saveSounds')
        setup=page.locator('.getWindows')
        guide=page.locator('.appGuide')
        assert guide.is_visible() and guide.get_attribute('href') == base+'desktop/#windows'
        assert setup.is_visible() and setup.get_attribute('href') == 'https://github.com/maxbzd/Sona/releases/latest/download/SonaSetup.exe'
        for width,height in [(340,288),(920,515),(3840,2160)]:
            page.set_viewport_size(dict(width=width,height=height))
            page.wait_for_timeout(150)
            area=setup.bounding_box()
            assert 0<=area['x'] and area['x']+area['width']<=width
            assert 0<=area['y'] and area['y']+area['height']<=height
        page.set_viewport_size(dict(width=1440,height=900))
        context.set_offline(True)
        setup.wait_for(state='hidden')
        assert not guide.is_visible()
        context.set_offline(False)
        setup.wait_for(state='visible')
        assert guide.is_visible()
        page.keyboard.press('Escape')
        page.add_init_script("window.chrome.webview={}")
        page.reload()
        page.wait_for_selector('#launch', state='detached')
        page.click('#saveSounds')
        assert not page.locator('.getWindows').count()
        print('Windows download, offline visibility and desktop shell exclusion passed')
        page.close()
        page = context.new_page()
        page.on('pageerror',lambda error:errors.append(str(error)))
        page.add_init_script("""
            Object.defineProperty(navigator,'userAgentData',{value:undefined})
            Object.defineProperty(navigator,'platform',{value:'MacIntel'})
        """)
        page.goto(base)
        page.wait_for_selector('#launch', state='detached')
        page.click('#saveSounds')
        setup=page.locator('.getMac')
        guide=page.locator('.appGuide')
        assert guide.is_visible() and guide.get_attribute('href') == base+'desktop/#mac'
        assert not page.locator('.getWindows').count()
        assert setup.is_visible() and setup.get_attribute('href') == 'https://github.com/maxbzd/Sona/releases/latest/download/Sona-macOS.dmg'
        for width,height in [(340,288),(920,515),(3840,2160)]:
            page.set_viewport_size(dict(width=width,height=height))
            page.wait_for_timeout(200)
            area=setup.bounding_box()
            assert 0<=area['x'] and area['x']+area['width']<=width,area
            assert 0<=area['y'] and area['y']+area['height']<=height,area
        page.set_viewport_size(dict(width=1440,height=900))
        context.set_offline(True)
        setup.wait_for(state='hidden')
        assert not guide.is_visible()
        context.set_offline(False)
        setup.wait_for(state='visible')
        assert guide.is_visible()
        page.keyboard.press('Escape')
        page.add_init_script("Object.defineProperty(navigator,'maxTouchPoints',{value:5})")
        page.reload()
        page.wait_for_selector('#launch',state='detached')
        page.click('#saveSounds')
        assert not page.locator('.getApp,.appGuide').count(), 'iPads should not see a DMG link'
        page.close()
        # The embedded player and subsequent desktop navigations use the
        # exact same scope. The installed shell must not wait on a GET.
        page = context.new_page()
        page.on('pageerror',lambda error:errors.append(str(error)))
        page.add_init_script("""
            Object.defineProperty(navigator, 'userAgentData', {value:{platform:'macOS'}})
            window.__sonaDesktop='macos'
        """)
        page.set_extra_http_headers({'X-Sona-Window':'1'})
        response=page.goto(base)
        assert response.from_service_worker and not window_requests,window_requests
        page.wait_for_selector('#launch',state='detached')
        page.click('#saveSounds')
        assert not page.locator('.getApp,.appGuide').count()
        print('Universal DMG, offline visibility, iPad exclusion and local desktop launch passed')
        # Close the online document. No in-memory player state can help offline.
        page.close()
        context.set_offline(True)
        for route in ['', 'design/?mode=6', '?mode=33']:
            page = context.new_page()
            page.on('pageerror', lambda error: errors.append(str(error)))
            response = page.goto(base + route)
            assert response.from_service_worker
            page.wait_for_selector('#launch', state='detached')
            assert page.evaluate('!playing && !window.bootFailed')
            if page.evaluate('mainIndex()!==solfeggio.id'):
                page.click('#problem[data-local] button')
            page.wait_for_function('mainIndex()===solfeggio.id && !playing')
            assert not page.is_visible('#problem')
            page.click('#play')
            page.wait_for_function('playing && !loading && unit.sources.length>0 && f1>0')
            pitches = set()
            for _ in range(9 if not route else 1):
                pitches.add(page.evaluate('unit.current.hz'))
                page.click('#next')
                page.wait_for_function('!loading && unit.current===record.t')
            if not route:
                assert pitches == {174, 285, 396, 417, 528, 639, 741, 852, 963}
            page.click('#play')
            page.wait_for_function('!playing')
            page.click('#quickTimer')
            page.keyboard.press('Escape')
            page.close()
        context.set_offline(False)
        page = context.new_page()
        page.goto(base + '?mode=0')
        page.wait_for_selector('#launch', state='detached')
        assert page.evaluate("mainIndex()===0 && !playing && $('#problem').hidden")
        context.set_offline(True)
        page.wait_for_selector('#problem[data-local]')
        context.set_offline(False)
        page.wait_for_selector('#problem', state='hidden')
        assert page.evaluate("mainIndex()===0 && !playing && !document.documentElement.hasAttribute('data-offline')")
        assert not errors, errors
        browser.close()
    server.shutdown()
print('Manifest, icons, both offline routes, local tones, pause and network recovery passed')
