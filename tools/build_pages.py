"""Build the public Sona player from the tracked web distribution only."""
import argparse
import base64
import gzip
import hashlib
import json
from pathlib import Path
import shutil
import subprocess
import sys

ROOT = Path(__file__).resolve().parents[1]
WEB = ROOT / 'web'


def installable(html, prefix):
    # Only the packed Pages build has a worker. Developer checkouts and
    # other projects on the same origin must not inherit its cache.
    links = (f'<link rel="manifest" href="{prefix}manifest.webmanifest">\n'
             f'<link rel="apple-touch-icon" href="{prefix}sona-192.png">\n')
    app = WEB / 'design/app'
    controls = (app / 'storage.js').read_text(encoding='utf-8')
    style = (app / 'storage.css').read_text(encoding='utf-8')
    links += f'<style>{style}</style>'
    register = f"""<script>
if ('serviceWorker' in navigator && isSecureContext && !window.bootFailed) {{
 navigator.serviceWorker.register('{prefix}sw.js', {{updateViaCache:'none'}})
  .catch(error=>console.warn('Офлайн-режим недоступен',error))
 {controls}
}}
</script>"""
    return html.replace('<title>', links + '<title>', 1).replace('</body></html>', register + '</body></html>')


def offline_index():
    # Index only playback dependencies from the public distribution.
    # Per-file versions let a UI update retain already verified audio.
    files = {}
    names = subprocess.check_output(['git', 'ls-files', '-z', 'web/studio'], cwd=ROOT)
    for name in names.decode().rstrip('\0').split('\0'):
        source = ROOT / name
        path = source.relative_to(WEB / 'studio')
        if 'scenario-bank' in path.parts or source.is_symlink():
            continue
        if (path.suffix not in {'.mp3', '.opus', '.bin', '.mjs', '.json'}
                and not (path.parts[0] == 'long' and path.suffix == '.js')):
            continue
        body = source.read_bytes()
        files[path.as_posix()] = [len(body), hashlib.sha256(body).hexdigest()]
    return json.dumps(files, separators=(',', ':')).encode()


def player_document():
    subprocess.run([sys.executable, ROOT / 'tools/pack-player.py'], check=True)
    return (WEB / 'design/start.html').read_text(encoding='utf-8')


def at_root(bundle):
    # Identical bytes in the app and on Pages. Never package audio in an app.
    root = bundle.replace('../studio/', './studio/').replace('../design/', './design/')
    return installable(root, './').encode('utf-8')


def build_shell(out, inventory=None):
    bundle = player_document()
    (out / 'design').mkdir(parents=True, exist_ok=True)
    (out / '.nojekyll').touch()
    (out / 'desktop').mkdir(exist_ok=True)
    shots = [f'{system}-{view}.png' for system in ('windows', 'mac')
             for view in ('main', 'mini', 'quick', 'widget')]
    for file in ['index.html', 'desktop.css', 'desktop.js', 'installer.mp4', *shots]:
        source = WEB / 'desktop' / file
        if source.is_symlink() or not source.is_file():
            raise RuntimeError(f'Invalid desktop asset: {file}')
        shutil.copyfile(source, out / 'desktop' / file)
    (out / 'lab').mkdir(exist_ok=True)
    for file in ['index.html', 'style.css', 'plan.mjs', 'deck.mjs', 'lab.mjs']:
        shutil.copyfile(WEB / 'lab' / file, out / 'lab' / file)
    (out / 'design/index.html').write_text(installable(bundle, '../'), encoding='utf-8')
    (out / 'index.html').write_bytes(at_root(bundle))
    app = WEB / 'design/app'
    assets = ['manifest.webmanifest', 'sona-192.png', 'sona-512.png', 'sona-mask.png']
    for filename in assets:
        shutil.copyfile(app / filename, out / filename)
    icon = WEB / 'design/sona.svg'
    if icon.is_symlink() or not icon.is_file():
        raise RuntimeError(f'Invalid public asset: {icon}')
    if icon.read_bytes().startswith(b'version https://git-lfs'):
        raise RuntimeError(f'Unresolved LFS pointer: {icon}')
    shutil.copyfile(icon, out / 'design/sona.svg')
    (out / 'offline.json').write_bytes(offline_index() if inventory is None else inventory)

    # Bind the worker to one complete set of shell resources. An HTTP 200
    # during a partial deploy can be an error document or a previous revision.
    shell = {'': out / 'index.html', 'design/': out / 'design/index.html'}
    shell.update({name: out / name for name in ['design/sona.svg', 'offline.json', *assets]})
    integrity = {name: 'sha256-' + base64.b64encode(hashlib.sha256(path.read_bytes()).digest()).decode('ascii')
                 for name, path in shell.items()}
    worker = (app / 'sw.js').read_text(encoding='utf-8')
    worker = worker.replace('__SHELL_FILES__', json.dumps(integrity, separators=(',', ':')))
    version = hashlib.sha256(worker.encode()).hexdigest()[:20]
    (out / 'sw.js').write_text(worker.replace('__BUILD__', version), encoding='utf-8')


def build(out):
    if out.exists() and any(out.iterdir()):
        raise SystemExit('Choose a new or empty output directory')
    subprocess.run(['git', 'ls-files', '--error-unmatch', 'web/design/sona.svg'], cwd=ROOT,
                   check=True, stdout=subprocess.DEVNULL)
    build_shell(out)
    tracked = subprocess.check_output(
        ['git', 'ls-files', '-z', 'web/studio'], cwd=ROOT)
    for name in tracked.decode().rstrip('\0').split('\0'):
        source = ROOT / name
        relative = source.relative_to(WEB)
        public = source.suffix in {
            '.mp3', '.opus', '.bin', '.js', '.mjs', '.css', '.json', '.woff2', '.svg'
        } or source.name == 'Manrope-OFL.txt'
        if not public or 'scenario-bank' in relative.parts:
            continue
        if source.is_symlink() or not source.is_file():
            raise RuntimeError(f'Invalid public asset: {name}')
        with source.open('rb') as stream:
            if stream.read(64).startswith(b'version https://git-lfs'):
                raise RuntimeError(f'Unresolved LFS pointer: {name}')
        dest = out / relative
        dest.parent.mkdir(parents=True, exist_ok=True)
        shutil.copyfile(source, dest)
    for path in ['design/sona.svg', 'studio/intro.mp3', 'studio/long/data/focus.bin',
                 'studio/audio/Focus-Timer-01.mp3', 'studio/Manrope-OFL.txt']:
        if not (out / path).stat().st_size:
            raise RuntimeError(f'Empty asset: {path}')
    size = sum(f.stat().st_size for f in out.rglob('*') if f.is_file())
    if size >= 1024**3:
        raise RuntimeError('Pages site exceeds 1 GiB')
    print(f'Sona: {size / 1024**2:.1f} MiB in {out}')


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('output', type=Path)
    parser.add_argument('--desktop-entry', action='store_true', help='Pack just the root HTML for first launch')
    args = parser.parse_args()
    target = args.output.resolve()
    if args.desktop_entry:
        if target.name not in ('player.html', 'player.html.gz'):
            parser.error('Expected player.html or player.html.gz')
        document = at_root(player_document())
        target.parent.mkdir(exist_ok=True, parents=True)
        target.write_bytes(gzip.compress(document, mtime=0) if target.suffix == '.gz' else document)
        print(f'Desktop entry: {target.stat().st_size:,} bytes, HTML SHA-256 {hashlib.sha256(document).hexdigest()}')
    else:
        build(target)
