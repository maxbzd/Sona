"""Exercise failed navigations and interrupted upgrades without any audio downloads."""
from http.server import SimpleHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path
import shutil
import sys
from tempfile import TemporaryDirectory
from threading import Event, Thread
from urllib.parse import urlsplit

from playwright.sync_api import sync_playwright

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / 'tools'))
from build_pages import build_shell


class Delivery(SimpleHTTPRequestHandler):
    def log_message(self, *args):
        pass

    def end_headers(self):
        self.send_header('Cache-Control', 'no-store')
        super().end_headers()

    def do_GET(self):
        path = urlsplit(self.path).path
        if path.startswith('/Sona/studio/'):
            unexpected.append(path)
            self.send_error(410)
            return
        self.directory = str(server.root)
        if path == '/Sona/offline.json' and server.stale:
            # A real but mismatched catalog from a CDN edge, with HTTP 200.
            self.directory = str(previous)
        if path not in ('/Sona/', '/Sona/design/') or not server.fault:
            return super().do_GET()
        if server.fault == 'missing':
            self.send_error(404)
            return
        data = Path(self.translate_path(path), 'index.html').read_bytes()
        if server.fault == 'maintenance':
            data = b'<!doctype html><html><body>Maintenance</body></html>'
        if server.fault == 'truncated':
            data = data[:data.index(b'id="play"') + 100]
        self.send_response(200)
        self.send_header('Content-Type', 'text/html; charset=utf-8')
        self.send_header('Content-Length', str(len(data)))
        self.end_headers()
        if server.fault == 'stall':
            self.wfile.write(data[:50])
            self.wfile.flush()
            # Deliver only headers and an HTML prefix until the browser returns.
            release.wait(18)
            return
        self.wfile.write(data)


update = """async () => {
    const r=await navigator.serviceWorker.getRegistration()
    await r.update()
    const next=r.installing||r.waiting
    if(!next)return
    await new Promise(resolve=>{
        next.onstatechange=()=>{
            if(['activated','redundant'].includes(next.state))resolve()
        }
        next.onstatechange()
    })
}"""
shells = "caches.keys().then(keys=>keys.filter(k=>k.startsWith('sona-shell:')))"
unexpected = []
release = Event()
with TemporaryDirectory() as root, ThreadingHTTPServer(('127.0.0.1', 0), Delivery) as server:
    previous, current = Path(root, 'old'), Path(root, 'new')
    # Same sizes, different hashes. This also runs in a sparse web checkout.
    build_shell(previous / 'Sona', b'{} ')
    build_shell(current / 'Sona', b'{}\n')
    server.root, server.stale, server.fault = previous, False, None
    Thread(target=server.serve_forever, daemon=True).start()
    base = f'http://127.0.0.1:{server.server_port}/Sona/'
    with sync_playwright() as pw:
        browser = pw.chromium.launch(executable_path=shutil.which('google-chrome') or shutil.which('chromium'),
                                     args=['--no-sandbox', '--mute-audio'])
        context = browser.new_context(reduced_motion='reduce')
        context.on('weberror', lambda event: unexpected.append(str(event.error)))
        page = context.new_page()
        page.set_default_timeout(14000)
        page.goto(base + '?mode=33')
        page.wait_for_function('navigator.serviceWorker.controller && !!window.sonaStage')
        old, = page.evaluate(shells)
        page.evaluate('setVolume(.37);resetClock(25)')
        for route, failure in [('', 'missing'), ('design/', 'maintenance'),
                               ('', 'truncated'), ('design/', 'stall'), ('', None)]:
            server.fault = failure
            try:
                response = page.goto(base + route + '?mode=33', wait_until='domcontentloaded')
                assert response.from_service_worker and response.status == 200, failure
                page.wait_for_function('!!window.sonaStage && !document.querySelector("#launch")')
                assert page.evaluate("document.documentElement.hasAttribute('data-offline')") == bool(failure)
                assert page.evaluate('[mainIndex(),playing,level,room.left()]') == [33, False, .37, 1500]
            finally:
                if failure == 'stall':
                    release.set()
        print('404, maintenance page, truncated player, stalled body and return to network passed')
        server.root, server.stale = current, True
        page.evaluate(update)
        assert page.evaluate(shells) == [old], 'Mixed deployment replaced the working shell'
        context.set_offline(True)
        assert page.reload().from_service_worker
        page.wait_for_function('!!window.sonaStage')
        assert page.evaluate('[level,room.left()]') == [.37, 1500]
        server.stale = False
        context.set_offline(False)
        page.evaluate(update)
        new, = page.evaluate(shells)
        assert new != old and new[-20:] in (current / 'Sona/sw.js').read_text()
        context.set_offline(True)
        assert page.reload().from_service_worker
        page.wait_for_function('!!window.sonaStage')
        assert page.evaluate("fetch('./offline.json').then(r=>r.text())") == '{}\n'
        assert page.evaluate('[mainIndex(),playing,level,room.left()]') == [33, False, .37, 1500]
        assert not unexpected, unexpected
        browser.close()
    server.shutdown()
print('Old cache survived a stale catalog, new version opened offline with volume and timer intact')
