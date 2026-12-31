"""Copies docs/ into a checkout of the wiki. Usage: python build.py <docs> <wiki> <raw wiki URL>

A wiki has no folders for pages and links them without ".md", so pages are put side by side, spaces in their names become
dashes, and links are rewritten. In docs/ they stay as they work in the repository. Everything else in the wiki is removed."""
import os, re, shutil, sys
from urllib.parse import unquote

docs, wiki, raw = sys.argv[1:]


def page(path):
    return os.path.splitext(os.path.basename(path))[0].replace(' ', '-')


def rewrite(text, folder):
    def target(link):
        if re.match(r'[a-z]+:|#', link):
            return link
        path, hash_, anchor = link.partition('#')
        full = os.path.normpath(os.path.join(folder, unquote(path)))
        if not os.path.exists(os.path.join(docs, full)):
            sys.exit(f'Broken link in {folder or "."}: {link}')
        if full.endswith('.md'):
            return page(full) + hash_ + anchor
        return f'{raw}/{full}'

    text = re.sub(r'(\]\()([^)\s]+)(\))', lambda m: m[1] + target(m[2]) + m[3], text)
    return re.sub(r'(src=")([^"]+)(")', lambda m: m[1] + target(m[2]) + m[3], text)


for name in os.listdir(wiki):
    if name != '.git':
        path = os.path.join(wiki, name)
        shutil.rmtree(path) if os.path.isdir(path) else os.remove(path)

pages = {}
for root, _, files in os.walk(docs):
    for name in files:
        source = os.path.join(root, name)
        relative = os.path.relpath(source, docs)
        if name.endswith('.md'):
            if page(name).lower() in pages:
                sys.exit(f'Two pages named {page(name)}: {pages[page(name).lower()]} and {relative}')
            pages[page(name).lower()] = relative
            with open(source, encoding='utf-8') as file:
                text = rewrite(file.read(), os.path.dirname(relative))
            with open(os.path.join(wiki, page(name) + '.md'), 'w', encoding='utf-8') as file:
                file.write(text)
        else:
            os.makedirs(os.path.dirname(os.path.join(wiki, relative)), exist_ok=True)
            shutil.copyfile(source, os.path.join(wiki, relative))
