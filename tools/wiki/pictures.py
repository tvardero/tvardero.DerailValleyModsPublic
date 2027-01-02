"""Draws the signal pictures of the wiki pages, as the mod's tooltips show them. Usage: python pictures.py
Needs `pip install pillow`.

A page asks for a picture by its name, such as images/lights_mast_FY_R.png, and it is put together from the layers in the
mod's Assets/Icons as Hud/HudIcons.cs does. Heads are named from the top:
    lights_<mast|dwarf>_<heads>                 multi-chamber and searchlight
    semaphore_<mast|dwarf>_<heads>              semaphore
    prr_<position|colour>_<mast|dwarf>_<heads>  PRR; one head is the pot on a dwarf
    bno_<mast|dwarf>_<light>_<lit markers or 0>[_top]   B&O; "_top" has marker lamps above the head only
A PRR lower head that is only a lamp is DOT when lit and ODOT when dark. A trailing _D adds the plate of a distant, _N the number plate
of an intermediate signal. Pictures no page asks for any more are removed; those not named like this are
left alone."""
import glob, os, re
from PIL import Image

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..')
ICONS = os.path.join(ROOT, 'src', 'tvardero.USSignals', 'Assets', 'Icons')
OUT = os.path.join(ROOT, 'docs', 'images')
PREFIXES = ('lights_', 'semaphore_', 'prr_', 'bno_')


def load(name):
    return Image.open(os.path.join(ICONS, name + '.png')).convert('RGBA')


def layered(base, layers):
    """The layers go on the base with their top edges in line."""
    image = load(base)
    for name in layers:
        layer = load(name)
        whole = Image.new('RGBA', image.size)
        whole.paste(layer, (0, 0))
        image = Image.alpha_composite(image, whole)
    return image


def with_plate(image, layer):
    """As HudIcons.WithPlate: the plate right below the lowest head, on a post made longer where there is no room."""
    cut, lowest = 19, 15
    plate = load(layer)
    plate_rows = plate.height - 1
    width, height = image.size
    flipped = image.transpose(Image.FLIP_TOP_BOTTOM)   # rows are counted from the bottom, as in the mod
    pixels = flipped.load()
    opaque = [sum(pixels[x, y][3] > 128 for x in range(width)) for y in range(height)]

    head = cut + 2
    while head < height - 1 and opaque[head] <= 28:
        head += 1
    while head > cut + 2 and opaque[head - 1] > 20:
        head -= 1

    lift = max(0, lowest + plate_rows - head)
    post = min((y for y in range(cut + 2, height)
                if pixels[width // 2, y][3] > 128 and pixels[width // 2, y][0] < 60 and opaque[y] >= 12),
               key=lambda y: sum(pixels[x, y][3] for x in range(width)))
    taller = Image.new('RGBA', (width, height + lift))
    taller.paste(flipped.crop((0, 0, width, cut)), (0, 0))
    for y in range(lift):
        taller.paste(flipped.crop((0, post, width, post + 1)), (0, cut + y))
    taller.paste(flipped.crop((0, cut, width, height)), (0, cut + lift))
    result = taller.transpose(Image.FLIP_TOP_BOTTOM)

    whole = Image.new('RGBA', result.size)
    whole.paste(plate, (0, result.height - (head + lift - plate_rows) - plate.height))
    return Image.alpha_composite(result, whole)


def lights(kind, heads):
    return layered(f'lights_{kind}_base_{len(heads)}', [f'lights_{kind}_{i}_{h}' for i, h in enumerate(heads) if h != 'O'])


def semaphore(kind, heads):
    arms = [f'semaphore_{kind}_arm_{i}_{h.removeprefix("F")}' for i, h in enumerate(heads)]
    lamps = [f'semaphore_{kind}_lamp_{i}_{h}' for i, h in enumerate(heads)]
    return layered(f'semaphore_{kind}_base_{len(heads)}', arms + lamps)


def prr(form, kind, heads):
    model = ('prr_pot' if len(heads) == 1 else 'prr_dwarf') if kind == 'dwarf' else 'prr_mast'
    places = ['top', 'bottom']
    # DOT is the dot lit on a lower head that is only a lamp, ODOT that lamp dark.
    dot = '_dot' if heads[-1] in ('DOT', 'ODOT') else ''
    heads = [dict(DOT='D', ODOT='O').get(h, h) for h in heads]
    return layered(f'{model}_base_{len(heads)}{dot}', [f'{model}_{form}_{places[i]}_{h}' for i, h in enumerate(heads)
                   if h != 'O' and (i == 0 or h.removeprefix('F') != 'R')])


def bno(kind, light, markers, top=False):
    layers = [f'cpl_{kind}_pair_{light.removeprefix("F")}']
    if markers != '0':
        layers.append(f'cpl_{kind}_lamp_{markers}')
    return layered(f'cpl_{kind}_base_LM_{"0" if top else "LM"}', layers)


def picture(name):
    parts = name.split('_')
    plate = dict(D='plate_d', N='plate_number').get(parts[-1])
    if plate:
        parts = parts[:-1]
    style, rest = parts[0], parts[1:]
    if style == 'lights':
        image = lights(rest[0], rest[1:])
    elif style == 'semaphore':
        image = semaphore(rest[0], rest[1:])
    elif style == 'prr':
        image = prr(rest[0], rest[1], rest[2:])
    else:
        image = bno(rest[0], rest[1], rest[2], rest[3:] == ['top'])
    return with_plate(image, plate) if plate else image


def main():
    wanted = set()
    for page in glob.glob(os.path.join(ROOT, 'docs', '*.md')):
        with open(page, encoding='utf-8') as file:
            wanted.update(re.findall(r'images/([A-Za-z0-9_]+)\.png', file.read()))
    wanted = {name for name in wanted if name.startswith(PREFIXES)}

    for name in sorted(wanted):
        picture(name).save(os.path.join(OUT, name + '.png'), optimize=True)
    for path in glob.glob(os.path.join(OUT, '*.png')):
        name = os.path.splitext(os.path.basename(path))[0]
        if name.startswith(PREFIXES) and name not in wanted:
            os.remove(path)
    print(len(wanted), 'pictures')


main()
