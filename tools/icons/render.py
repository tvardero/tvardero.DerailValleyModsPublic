"""Draws the hover images DV Signals shows for a pointed at signal. Usage: python render.py
Needs `pip install pillow`. Flat drawings in the manner of rulebook aspect charts: a thin black mast with coloured circles,
rays around a flashing lamp. Every head state is drawn on every head, so a rulebook change needs no new images. Run again when
a style, a colour or the look of a signal changes. Names are read by Hud/HudIcons.cs.
A flashing lamp is one lit frame with rays."""
import math, os
from itertools import product
from PIL import Image, ImageChops, ImageDraw, ImageFilter

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', 'src', 'tvardero.USSignals', 'Assets', 'Icons')
S = 4                                    # drawn this much larger, then scaled down for smooth edges
W = 128
BLACK, WHITE, GREY, RED = (16, 16, 18), (245, 245, 240), (95, 98, 104), (215, 30, 25)
COLOURS = {'R': (250, 20, 10), 'Y': (255, 196, 20), 'G': (40, 215, 130), 'L': (236, 246, 255), 'O': (70, 74, 80)}
STATES = ['R', 'Y', 'G', 'L', 'O', 'FR', 'FY', 'FG', 'FL']   # O is off


class Icon:
    def __init__(self, height):
        self.height = height
        self.image = Image.new('RGBA', (W * S, height * S))
        self.draw = ImageDraw.Draw(self.image)

    def line(self, a, b, width, colour):
        self.draw.line([(a[0] * S, a[1] * S), (b[0] * S, b[1] * S)], colour, round(width * S))

    def polygon(self, points, colour):
        self.draw.polygon([(x * S, y * S) for x, y in points], colour)

    def circle(self, x, y, r, fill, outline=None, width=0):
        self.draw.ellipse([(x - r) * S, (y - r) * S, (x + r) * S, (y + r) * S], fill, outline, round(width * S))

    def lamp(self, x, y, r, state):
        if state.startswith('F'):        # rays to both sides
            for angle in (-35, 0, 35, 145, 180, 215):
                dx, dy = math.cos(math.radians(angle)), math.sin(math.radians(angle))
                self.line((x + dx * (r + 4), y + dy * (r + 4)), (x + dx * (r + 17), y + dy * (r + 17)), 5, BLACK)
        self.circle(x, y, r, COLOURS[state[-1]], BLACK, 5)

    def mast(self, x, top, dwarf):
        bottom = self.height - 6
        half = 20 if dwarf else 24
        self.line((x, top), (x, bottom - 8), 9, BLACK)
        self.polygon([(x - half, bottom), (x - 5, bottom - 20), (x + 5, bottom - 20), (x + half, bottom)], BLACK)

    def save(self, name, rim=True):
        """Without a rim the picture is a layer to put on another one."""
        image = self.image.resize((W, self.height), Image.LANCZOS)
        if not rim:
            image.save(os.path.join(OUT, name + '.png'), optimize=True)
            return
        # A white rim, so that the black drawing also shows against a dark background.
        rim = image.getchannel('A').filter(ImageFilter.MaxFilter(7)).filter(ImageFilter.GaussianBlur(.6))
        under = Image.new('RGBA', image.size, WHITE + (0,))
        under.putalpha(rim.point(lambda a: a * 230 // 255))
        Image.alpha_composite(under, image).quantize(128, Image.Quantize.FASTOCTREE).save(os.path.join(OUT, name + '.png'), optimize=True)


def height(dwarf, heads=2):
    return 160 if dwarf else 300 if heads == 3 else 256


def lights(dwarf, heads):
    """Multi-chamber and searchlight signals: one circle per head."""
    icon = Icon(height(dwarf, len(heads)))
    r, top, pitch = (23, 36, 58) if dwarf else (26, 36, 62)
    icon.mast(64, top, dwarf)
    for i, state in enumerate(heads):
        icon.lamp(64, top + i * pitch, r, state)
    return icon


def semaphore(dwarf, heads):
    """Arm to the driver's right: level for red, half raised for yellow, upright for green, dropped for lunar."""
    icon = Icon(196 if dwarf else height(False, len(heads)))   # room above for an upright arm
    post, top, pitch, length = (48, 54, 84, 40) if dwarf else (46, 72, 84 if len(heads) == 3 else 108, 60)
    icon.mast(post, top - 17, dwarf)                  # ends just above the top arm, as on the model
    for i, state in enumerate(heads):
        y = top + i * pitch
        angle = math.radians(dict(R=0, Y=45, G=90, L=-45, O=0)[state[-1]])
        u, v = (math.cos(angle), -math.sin(angle)), (math.sin(angle), math.cos(angle))

        def at(along, across):
            return post + u[0] * along + v[0] * across, y + u[1] * along + v[1] * across

        def strip(a, b, half, colour):
            icon.polygon([at(a, -half), at(b, -half), at(b, half), at(a, half)], colour)

        strip(-4, length + 3, 13, BLACK)
        strip(3, length, 10, RED)
        strip(length * .6, length * .76, 10, WHITE)
        icon.lamp(post - 14, y + 14, 14, state)
        icon.circle(post, y, 5, GREY, BLACK, 2)
    return icon


def colour_position(dwarf):
    """B&O pictures come in layers, which Hud/HudIcons.cs puts together: the signal with the marker lamps it has above and
    below, dark, then one picture for each thing that can be lit. Yields the name and picture of each."""
    kind = 'cpl_dwarf' if dwarf else 'cpl_mast'
    centre, target, row, step = (74, 36, 56, 34) if dwarf else (96, 50, 74, 36)
    rows = dict(T=centre - row, B=centre + row)
    places = dict(L=64 - step, M=64, R=64 + step)

    def lamp(icon, x, y, r, colour):
        icon.circle(x, y, r, COLOURS[colour] if colour else (70, 74, 80))

    def pair(icon, degrees, colour):
        x = target * .68 * math.cos(math.radians(degrees))
        y = target * .68 * math.sin(math.radians(degrees))
        for side in (1, -1):
            lamp(icon, 64 + side * x, centre - side * y, target * .2, colour)

    pairs = (('G', 90), ('Y', 45), ('R', 0), ('L', 135))
    for top, bottom in product(('', 'M', 'LM', 'MR', 'LMR'), repeat=2):
        icon = Icon(height(dwarf))
        icon.mast(64, rows['T'], dwarf)
        icon.circle(64, centre, target, BLACK)
        for _, degrees in pairs:
            pair(icon, degrees, None)
        for y, lamps in ((rows['T'], top), (rows['B'], bottom)):
            at = [places[p] for p in lamps]
            if at:
                icon.line((min(at + [64]), y), (max(at + [64]), y), 7, BLACK)
            for x in at:
                icon.circle(x, y, 14, BLACK)
                lamp(icon, x, y, 9, None)
        yield f'{kind}_base_{top or "0"}_{bottom or "0"}', icon, True

    for colour, degrees in pairs:
        icon = Icon(height(dwarf))
        pair(icon, degrees, colour)
        yield f'{kind}_pair_{colour}', icon, False

    for (tag, y), (place, x) in product(rows.items(), places.items()):
        icon = Icon(height(dwarf))
        lamp(icon, x, y, 9, 'Y' if place == 'R' else 'L')
        yield f'{kind}_lamp_{tag}{place}', icon, False


# The outline of the pot, as in tools/models/build.py: fractions of its width from the left and height from the top.
POT = ((1, .08), (.95, .02), (.81, 0), (.55, .03), (.36, .13), (.21, .32), (.10, .55), (.02, .77), (0, .90), (.05, 1),
       (.97, 1), (1, .93))


def position_light(dwarf, pot=False, three=False):
    """PRR pictures come in layers too: the dark signal with one or two heads, then each head lit in each way, so that a
    PRR rulebook can give any head any light. The one head dwarf, the pot, has a shape of its own."""
    kind = 'prr_pot' if pot else 'prr_dwarf' if dwarf else 'prr_mast3' if three else 'prr_mast'
    # The pot sits low, on its short foot.
    centres = (114,) if pot else (40, 92) if dwarf else (50, 128, 206) if three else (50, 128)
    tags = ('top',) if pot else ('top', 'middle', 'bottom') if three else ('top', 'bottom')
    size = 300 if three else height(dwarf)

    def places(lower, colour, coloured):
        if lower and colour == 'R':
            return [(0, 0)]
        if dwarf:                      # corners of a square, x right and y up
            upper_left = (-.4, .4) if pot else (-1, 1)
            return dict(R=[(-1, -1), (1, -1)], G=[(1, -1), (1, 1)], Y=[(-1, -1), (1, 1)], L=[upper_left, (1, -1)])[colour]
        a = math.radians(dict(R=0, Y=45, G=90, L=135)[colour])
        pair = [(math.cos(a), math.sin(a)), (-math.cos(a), -math.sin(a))]
        return pair if coloured else pair + [(0, 0)]

    for heads in (1,) if pot else (2,) if dwarf else (3,) if three else (1, 2):
        icon = Icon(size)
        icon.mast(64, centres[0], dwarf)
        for y in centres[:heads]:
            if pot:                    # the foot reaches the ground, in place of the post
                icon = Icon(size)
                icon.polygon([(64 - 24 + u * 44, y - 22 + v * 42) for u, v in POT], BLACK)
                icon.polygon([(46, y + 19), (81, y + 19), (84, y + 40), (43, y + 40)], BLACK)
            elif dwarf:                # one backboard behind both sets of lamps
                icon.polygon([(40, centres[0] - 24), (88, centres[0] - 24), (88, y + 24), (40, y + 24)], BLACK)
            else:
                icon.circle(64, y, 38, BLACK)
        yield f'{kind}_base_{heads}', icon, True

    for (at, tag), coloured, state in product(enumerate(tags), (False, True), STATES):
        if state == 'O':
            continue
        icon = Icon(size)
        colour = state[-1]
        if dwarf:
            fill = COLOURS['R' if coloured and colour == 'R' and not pot else 'L']
        else:
            fill = COLOURS[colour] if coloured else COLOURS['Y']
        spread = 11 if dwarf else 21
        y = centres[at]
        for dx, dy in places(at > 0, colour, coloured):
            icon.circle(64 + dx * spread, y - dy * spread, 7 if dwarf else 9, fill)
        if state.startswith('F'):
            for side in (-1, 1):
                for dy in (-10, 0, 10):
                    edge = 30 if dwarf else 42
                    icon.line((64 + side * edge, y + dy), (64 + side * (edge + 16), y + dy * 1.7), 4, BLACK)
        yield f"{kind}_{'colour' if coloured else 'position'}_{tag}_{state}", icon, False


def plate_d():
    """The D plate of a distant, which Hud/HudIcons.cs puts on the mast of its picture."""
    icon = Icon(48)
    icon.circle(64, 24, 21, COLOURS['Y'], BLACK, 4)
    icon.polygon([(57, 13), (65, 13), (71, 17), (74, 24), (71, 31), (65, 35), (57, 35)], BLACK)
    icon.polygon([(62, 18), (65, 18), (68, 20), (69, 24), (68, 28), (65, 30), (62, 30)], COLOURS['Y'])
    return icon


def main():
    os.makedirs(OUT, exist_ok=True)
    for f in os.listdir(OUT):
        if f.endswith('.png'):
            os.remove(os.path.join(OUT, f))

    plate_d().save('plate_d')

    for style, paint in (('lights', lights), ('semaphore', semaphore)):
        for kind, count in (('mast', 1), ('mast', 2), ('mast', 3), ('dwarf', 1), ('dwarf', 2)):
            for heads in product(STATES, repeat=count):
                paint(kind == 'dwarf', heads).save('_'.join((style, kind) + heads))

    for dwarf in (False, True):
        for name, icon, rim in (*colour_position(dwarf), *position_light(dwarf), *(position_light(True, True) if dwarf else position_light(False, three=True))):
            icon.save(name, rim)


main()
