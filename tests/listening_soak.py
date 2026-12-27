"""Real-time foreground playback probe. Run separately from the short UI tests."""
import argparse
from contextlib import ExitStack
import csv
from pathlib import Path
import shutil
from threading import Thread
import sys
import time
from playwright.sync_api import sync_playwright

parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument('--minutes', type=float, default=180)
parser.add_argument('--interval', type=float, default=30, help='Seconds between samples')
parser.add_argument('--width', type=int, default=1366)
parser.add_argument('--height', type=int, default=768)
parser.add_argument('--url', help='Use an existing server instead of starting a local one')
parser.add_argument('--report', type=Path, help='Write a fresh CSV file, preserving earlier results')
args = parser.parse_args()
if min(args.width, args.height) <= 0:
    parser.error('Viewport dimensions must be positive')
if args.minutes <= 0 or args.interval <= 0:
    parser.error('Duration and sampling interval must be positive')

with ExitStack() as resources, sync_playwright() as pw:
    report = resources.enter_context(args.report.open('x', newline='')) if args.report else sys.stdout
    if not args.url:
        sys.path.insert(0, str(Path(__file__).resolve().parents[1] / 'tools'))
        from serve_player import server
        httpd = resources.enter_context(server(0, quiet=True))
        Thread(target=httpd.serve_forever, daemon=True).start()
        resources.callback(httpd.shutdown)
        args.url = f'http://127.0.0.1:{httpd.server_port}/design/?mode=0'
    browser = pw.chromium.launch(executable_path=shutil.which('chromium'), args=['--mute-audio'])
    page = browser.new_page(viewport={'width': args.width, 'height': args.height})
    errors = []
    page.on('pageerror', lambda error: errors.append(str(error)))
    page.goto(args.url)
    page.click('#play')
    page.wait_for_function('playing && !!unit && !loading')
    # Count completed scene draws, not browser callbacks or compositor refreshes.
    # Keep only the counters for the current sample even in overnight runs.
    page.evaluate('''() => {
        const draw = window.sonaStage.draw
        let count = 0, gap = 0, late = 0, stalled = 0, last = performance.now(), start = last
        window.sonaStage.draw = function (...args) {
            draw.apply(this, args)
            const now = performance.now()
            if (now - last > 50) late++
            if (now - last > 100) stalled++
            gap = Math.max(gap, now - last)
            last = now
            count++
        }
        window.readDrawStats = () => {
            const now = performance.now()
            const sample = [count * 1000 / (now - start), Math.max(gap, now - last), late, stalled]
            start = now
            count = gap = late = stalled = 0
            return sample
        }
    }''')
    app = browser.new_browser_cdp_session()
    tab = page.context.new_cdp_session(page)
    tab.send('Performance.enable')

    def cpu_times():
        processes = app.send('SystemInfo.getProcessInfo')['processInfo']
        return {p['id']: (p['type'], p['cpuTime']) for p in processes}

    # CDP reports process CPU seconds. GPU process CPU is not hardware GPU load.
    writer = csv.writer(report)
    writer.writerow(['wall_s', 'audio_s', 'cpu_cores', 'gpu_process_cpu_cores',
                     'js_heap_mib', 'dom_nodes', 'sources', 'cached_clips',
                     'scene_fps', 'longest_draw_gap_ms', 'gaps_over_50ms', 'gaps_over_100ms',
                     'audio_lag_s'])
    report.flush()
    prev = cpu_times()
    start = last = time.monotonic()
    audio = audio_start = page.evaluate('ctx.currentTime')
    while last < start + args.minutes * 60:
        page.wait_for_timeout(min(args.interval, start + args.minutes * 60 - last) * 1000)
        data = page.evaluate('''() => [ctx.currentTime, ctx.state, playing,
            unit?.sources.length, cache.size, ...window.readDrawStats()]''')
        now = time.monotonic()
        current = cpu_times()
        delta = [(kind, (t - prev[pid][1]) / (now - last))
                 for pid, (kind, t) in current.items() if pid in prev]
        metrics = {m['name']: m['value'] for m in tab.send('Performance.getMetrics')['metrics']}
        writer.writerow([round(now-start, 2), round(data[0], 2),
                         round(sum(c for _, c in delta), 3),
                         round(sum(c for kind, c in delta if kind == 'GPU'), 3),
                         round(metrics['JSHeapUsedSize']/2**20, 2), metrics['Nodes'], *data[3:5],
                         round(data[5], 2), round(data[6], 2), *data[7:],
                         round((now-start) - (data[0]-audio_start), 3)])
        report.flush()
        assert not errors, errors
        assert data[1] == 'running' and data[2] and data[3], data
        assert now - last < 1 or data[0] > audio, 'Audio clock stopped'
        last, audio, prev = now, data[0], current
    browser.close()
