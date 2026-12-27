"""Exercise optional offline playback against a local build, including cold starts."""
from functools import partial
from http.server import SimpleHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path
import sys
from threading import Event, Thread
from urllib.parse import urlsplit

from playwright.sync_api import sync_playwright

site = Path(sys.argv[1]).resolve()
assert site.name == 'Sona' and (site / 'offline.json').is_file()
compat = '--mp3' in sys.argv
requests = []
corrupt = Event()
hold = Event()
hold.set()


class Handler(SimpleHTTPRequestHandler):
    def log_message(self, *args):
        pass

    def do_GET(self):
        path = urlsplit(self.path).path
        if path.startswith('/Sona/studio/'):
            requests.append(path)
            if len(requests) == 10:
                # Same byte count, wrong contents. A length check alone would pass.
                corrupt.set()
                data = Path(self.translate_path(path)).read_bytes()
                self.send_response(200)
                self.send_header('Content-Length', str(len(data)))
                self.end_headers()
                self.wfile.write(bytes([data[0] ^ 1]) + data[1:])
                return
            hold.wait(timeout=15)
        try:
            super().do_GET()
        except (BrokenPipeError, ConnectionResetError):
            pass  # The pause action cancels in-flight transfers.


with ThreadingHTTPServer(('127.0.0.1', 0), partial(Handler, directory=site.parent)) as server:
    Thread(target=server.serve_forever, daemon=True).start()
    base = f'http://127.0.0.1:{server.server_port}/Sona/'
    with sync_playwright() as pw:
        browser = pw.chromium.launch(executable_path='/usr/bin/chromium',
                                     args=['--no-sandbox', '--disable-gpu', '--mute-audio'])
        context = browser.new_context(reduced_motion='reduce')
        if compat:
            context.add_init_script('''(()=>{
                const play=HTMLMediaElement.prototype.canPlayType
                HTMLMediaElement.prototype.canPlayType=function(type){
                    return type.includes('opus')?'':play.call(this,type)
                }
            })()''')
        errors = []
        context.on('weberror', lambda event: errors.append(str(event.error)))

        def open_player(route=''):
            page = context.new_page()
            page.set_default_timeout(16000)
            page.goto(base + route)
            page.wait_for_function('navigator.serviceWorker.controller !== null')
            page.wait_for_selector('#launch', state='detached')
            return page

        page = open_player()
        peer = open_player('design/')
        page.click('#saveSounds')
        page.wait_for_selector('.soundBytes:not(:empty)')
        assert not requests
        primary = '.soundPack .primary'
        page.click(primary)
        page.wait_for_selector('#saveSounds[data-state=partial]')
        assert corrupt.is_set() and 'Не удалось' in page.inner_text('.soundPack p')
        saved = page.evaluate("""async base=>(await (await caches.open('sona-media:'+base))
            .keys()).map(r=>new URL(r.url).pathname)""", base)
        assert saved and requests[9] not in saved
        hold.clear()
        page.click(primary)
        peer.wait_for_selector('#saveSounds[data-state=busy]')
        peer.click('#saveSounds')
        peer.wait_for_selector(primary + ':disabled')
        page.click(primary)
        page.wait_for_selector('#saveSounds[data-state=partial]')
        peer.wait_for_selector('#saveSounds[data-state=partial]')
        hold.set()
        peer.close()
        page.reload()
        page.wait_for_selector('#saveSounds[data-state=partial]')
        page.click('#saveSounds')
        page.click(primary)
        page.keyboard.press('Escape')
        page.wait_for_selector('#saveSounds[data-state=saved]', timeout=150000)
        assert all(requests.count(path) == 1 for path in saved)
        assert any('/compat/' in path for path in requests) == compat
        assert any(path.endswith('.opus') for path in requests) != compat
        print('Integrity check, pause across tabs, reload and resume passed')
        page.close()
        server.shutdown()
        server.server_close()
        context.set_offline(True)
        page = open_player('design/?mode=0')
        page.wait_for_function("window.sonaSaved && $('#problem').hidden")
        page.click('#play')
        modes = page.evaluate('horizonModes')
        assert len(set(modes)) == 17
        for index in modes + list(range(16, 33)):
            if index:
                page.evaluate('i=>i>=16&&i<=32?begin(i,5):selectMode(i,true)', index)
            page.wait_for_function("""id=>mainIndex()===id && playing && !loading &&
                unit?.serial===revision && unit.sources.length>0""", arg=index)
        print('All 17 modes and 17 scenarios started with HTTP server stopped')
        page.click('#play')
        page.close()
        page = open_player('?mode=0')
        page.wait_for_selector('#saveSounds[data-state=saved]')
        page.click('#saveSounds')
        page.click('.removeSounds')
        page.click('.removeSounds')
        assert page.evaluate('window.sonaSaved')
        page.click('.removeSounds')
        page.click(primary)
        page.wait_for_function('window.sonaSaved===false')
        assert not page.evaluate("base=>caches.has('sona-media:'+base)", base)
        page.keyboard.press('Escape')
        page.reload()
        page.wait_for_selector('#problem[data-local]')
        assert not errors, errors
        browser.close()
print('Removal kept the offline shell available')
