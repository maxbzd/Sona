"""Guard cold page size and check lazy tables on the actual player."""
import argparse
import io
import shutil
import sys
import wave
from pathlib import Path
from threading import Thread
from urllib.parse import urlsplit

from playwright.sync_api import sync_playwright

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / 'tools'))
from serve_player import server

parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument('speed', type=int, nargs='?', default=0, help='initial network speed in kbit/s')
parser.add_argument('--silence', action='store_true', help='supply a local stereo signal for sparse CI checkouts')
args = parser.parse_args()
speed = args.speed


def silence():
    # All 18 takes in mode 12, including their overlaps, fit in two minutes.
    with io.BytesIO() as data:
        with wave.open(data, 'wb') as wav:
            wav.setparams((2, 2, 8000, 0, 'NONE', 'not compressed'))
            wav.writeframes(bytes(120 * 8000 * 4))
        return data.getvalue()



with server(0, quiet=True) as httpd, sync_playwright() as pw:
    Thread(target=httpd.serve_forever, daemon=True).start()
    base = f'http://127.0.0.1:{httpd.server_port}'
    browser = pw.chromium.launch(executable_path=shutil.which('google-chrome') or shutil.which('chromium'),
                                 args=['--no-sandbox', '--mute-audio', '--disable-gpu'])
    for route, legacy in [('design', False), ('studio', True)]:
        page = browser.new_page(reduced_motion='reduce')
        errors, paths = [], []
        page.on('pageerror', lambda error: errors.append(str(error)))
        page.on('request', lambda req: paths.append(urlsplit(req.url).path))
        if legacy:
            page.add_init_script('window.DecompressionStream=undefined')
        session = page.context.new_cdp_session(page)
        session.send('Network.enable')
        if speed:
            session.send('Network.emulateNetworkConditions', dict(
                offline=False, latency=100, downloadThroughput=speed*125, uploadThroughput=125000))
        page.goto(f'{base}/{route}/?mode=12', timeout=180000)
        if route == 'studio':  # Only Horizon handles ?mode= in the URL.
            page.evaluate('selectMode(12,false)')
        page.wait_for_function('mainIndex()===12 && !playing && !!document.querySelector("#play svg")')
        stats = page.evaluate("""()=>({
          ready:Math.round(performance.getEntriesByType('navigation')[0].domContentLoadedEventEnd),
          bytes:performance.getEntriesByType('resource').reduce((s,r)=>s+r.transferSize,0)+performance.getEntriesByType('navigation')[0].transferSize,
          decoded:performance.getEntriesByType('resource').reduce((s,r)=>s+r.decodedBodySize,0)
        })""")
        print(route, speed, stats, flush=True)
        assert 0 < stats['bytes'] < 300000
        assert stats['decoded'] < (300000 if legacy else 500000)
        assert not any(path.endswith(('.mp3','.opus','.bin')) for path in paths)
        assert [path for path in paths if '/long/' in path] == ['/studio/long/data/catalog.js']
        if speed:
            session.send('Network.emulateNetworkConditions', dict(
                offline=False, latency=0, downloadThroughput=-1, uploadThroughput=-1))
        if args.silence:
            # Intercept only the requested takes, after measuring the unmodified
            # cold page. Keep the real fetch, decode, scheduler and table loads.
            signal = silence()
            page.route('**/long/m8-*.opus', lambda req: req.fulfill(body=signal, content_type='audio/wav'))
        page.click('#play')
        page.wait_for_function('playing && !loading && unit?.current && unit.sources.filter(s=>s.buffer).length===2')
        assert page.evaluate('extended[12][0].joins.length===18 && !extended[6][0].joins && !deepBank.length')
        assert [path for path in paths if path.endswith('.bin')] == (
            [] if legacy else ['/studio/long/data/mode-12.bin'])
        page.evaluate('''async ()=>{
          await loadFocus(undefined,true)
          await loadCurves(0)
          await loadCurves(74)
        }''')
        assert page.evaluate("""deepBank.length===76 && focusBranches.length===7 &&
           ['0-', '74-'].every(prefix=>Object.keys(joins).some(k=>k.startsWith(prefix)))""")
        assert not errors, errors
        page.close()
    browser.close()
    httpd.shutdown()
