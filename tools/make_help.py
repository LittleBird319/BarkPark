#!/usr/bin/env python3
"""Makes help/Bark Park Help.html from the key list in src/Strings.cs and from README.md.
Run it after changing either, then commit the result. (pip install markdown)"""
import html, re, sys, os
import markdown

root = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
strings = open(os.path.join(root, 'src', 'Strings.cs'), encoding='utf-8').read()
readme = open(os.path.join(root, 'README.md'), encoding='utf-8').read()

def cs_string(name):
    m = re.search(r'public const string ' + name + r' =\s*((?:"(?:[^"\\]|\\.)*"\s*\+?\s*)+);', strings)
    parts = re.findall(r'"((?:[^"\\]|\\.)*)"', m.group(1))
    return ''.join(p.encode().decode('unicode_escape') for p in parts)

def slug(s):
    return re.sub(r'[^a-z0-9]+', '-', s.lower()).strip('-')

def md(text):
    return markdown.markdown(text, extensions=['sane_lists'])

def between(start, end=None):
    i = readme.index(start) + len(start)
    j = readme.index(end, i) if end else len(readme)
    return readme[i:j].strip()

# ---- keys, grouped: each blank-line-separated block is a heading line, then one key per line ----
keys_html = []
toc_keys = []
for block in cs_string('Keys').replace('\r', '').split('\n\n'):
    lines = [l for l in block.split('\n') if l.strip()]
    if not lines: continue
    if len(lines) == 1:
        keys_html.append('<p>%s</p>' % html.escape(lines[0])); continue
    title = re.sub(r'\s*\(.*\)$', '', lines[0]) if ':' not in lines[0][:60] else 'Other'
    body = lines[1:] if ':' not in lines[0][:60] else lines
    sid = 'keys-' + slug(title)
    toc_keys.append((sid, title))
    items = []
    for l in body:
        k, sep, rest = l.partition(': ')
        items.append('<li><kbd>%s</kbd>: %s</li>' % (html.escape(k), html.escape(rest)) if sep and len(k) < 40 else '<li>%s</li>' % html.escape(l))
    keys_html.append('<h3 id="%s">%s</h3>\n<ul>\n%s\n</ul>' % (sid, html.escape(title), '\n'.join(items)))

# ---- the Telegram guide: its ### headings become h3 ----
tg = between('## Telegram guide', '## Version ')
tg_sections = re.split(r'^### ', tg, flags=re.M)
tg_intro = md(tg_sections[0])
tg_html = [tg_intro]
for s in tg_sections[1:]:
    title, _, body = s.partition('\n')
    tg_html.append('<h3 id="telegram-%s">%s</h3>\n%s' % (slug(title), html.escape(title), md(body)))

# ---- what's new: one h3 per version ----
new = readme[readme.index('## Version '):readme.index('## Building')]
versions = re.split(r'^## ', new, flags=re.M)[1:]
new_html = []
for v in versions:
    title, _, body = v.partition('\n')
    new_html.append('<h3 id="%s">%s</h3>\n%s' % (slug(title), html.escape(title), md(body)))

download = md(between('## Download', '## Telegram guide'))
any_program = md(open(os.path.join(root, 'tools', 'any-program.md'), encoding='utf-8').read())

page = '''<!DOCTYPE html>
<html lang="en">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>Bark Park help</title>
<style>
body { font-family: Segoe UI, Arial, sans-serif; line-height: 1.5; max-width: 52em; margin: 1em auto; padding: 0 1em; color: #1b1b1b; background: #fff; }
h1, h2, h3 { line-height: 1.25; }
h2 { border-bottom: 2px solid #b36b00; padding-bottom: .2em; margin-top: 2em; }
kbd { font-family: Consolas, monospace; background: #f1e7d6; border: 1px solid #c9b38a; border-radius: 3px; padding: 0 .3em; }
a { color: #0b4fa8; }
nav ul { columns: 2; }
@media (prefers-color-scheme: dark) { body { background: #111; color: #eee; } a { color: #8ab4ff; } kbd { background: #2b2417; border-color: #6b5a39; } }
@media (forced-colors: active) { h2 { border-bottom-color: CanvasText; } }
</style>
</head>
<body>
<header>
<h1>Bark Park help</h1>
<p>Bark Park is a Mastodon and Telegram client for Windows, made to work for everyone. In a screen reader, press H to move from heading to heading, or choose a section from the list below.</p>
</header>
<nav aria-label="Contents">
<h2 id="contents">Contents</h2>
<ul>
<li><a href="#getting-started">Getting started</a></li>
<li><a href="#keys">Keyboard keys</a>
<ul>
%(toc_keys)s
</ul></li>
<li><a href="#any-program">The hidden window and keys that work in any program</a></li>
<li><a href="#telegram">Telegram guide</a></li>
<li><a href="#whats-new">What's new</a></li>
</ul>
</nav>
<main>
<h2 id="getting-started">Getting started</h2>
%(download)s
<p>Press Control+N to sign in to Mastodon, or open the Telegram menu to sign in to Telegram. Press F1 any time to open this help.</p>
<h2 id="keys">Keyboard keys</h2>
%(keys)s
<h2 id="any-program">The hidden window and keys that work in any program</h2>
%(any)s
<h2 id="telegram">Telegram guide</h2>
%(tg)s
<h2 id="whats-new">What's new</h2>
%(new)s
</main>
</body>
</html>
''' % dict(
    toc_keys='\n'.join('<li><a href="#%s">%s</a></li>' % (a, html.escape(b)) for a, b in toc_keys),
    download=download, keys='\n'.join(keys_html), any=any_program, tg='\n'.join(tg_html), new='\n'.join(new_html))

os.makedirs(os.path.join(root, 'help'), exist_ok=True)
open(os.path.join(root, 'help', 'Bark Park Help.html'), 'w', encoding='utf-8').write(page)
print('wrote help/Bark Park Help.html', len(page), 'bytes')
