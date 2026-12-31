"""Keep player sources readable on disk, compact in a browser or desktop bundle."""
from pathlib import Path

DESIGN = Path(__file__).resolve().parents[1] / 'web' / 'design'


def browser_source(path: Path) -> str:
    text = path.read_text(encoding='utf-8')
    if path.suffix != '.js' or path.parent != DESIGN:
        return text

    # Do not attempt to parse JS. Skip entire files that can contain multi-line
    # strings, template literals, block comments or licence directives. Keep
    # every line break for ASI, native stack traces and source breakpoints.
    if any(mark in text for mark in ('`', '/*', '\\\n', '\\\u2028', '\\\u2029',
                                     '//!', '//#', '//@', '@license', 'Copyright')):
        return text
    lines = (line.lstrip(' \t') for line in text.split('\n'))
    return '\n'.join('' if line.startswith('//') else line for line in lines)
