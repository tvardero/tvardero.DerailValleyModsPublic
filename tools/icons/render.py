"""Draws the hover images DV Signals shows for a pointed at signal. Usage: python render.py
Needs `pip install pillow`. Flat drawings in the manner of rulebook aspect charts: a thin black mast with coloured circles,
rays around a flashing lamp. The pictures come in layers, which Hud/HudIcons.cs puts together with their top edges in line:
the signal as built, then one picture for each thing on it, so that a rulebook can give any head any light. Run again when
a style, a colour or the look of a signal changes. Names are read by Hud/HudIcons.cs.
A flashing lamp is one lit frame with rays."""
import math, os
from itertools import product
from PIL import Image, ImageChops, ImageDraw, ImageFilter

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', 'src', 'tvardero.USSignals', 'Assets', 'Icons')
S = 4                                    # drawn this much larger, then scaled down for smooth edges
W = 128
BLACK, WHITE, RED = (16, 16, 18), (245, 245, 240), (215, 30, 25)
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

    def rays(self, x, y, r):
        """The mark of a flashing lamp, to both sides of it."""
        for angle in (-35, 0, 35, 145, 180, 215):
            dx, dy = math.cos(math.radians(angle)), math.sin(math.radians(angle))
            self.line((x + dx * (r + 4), y + dy * (r + 4)), (x + dx * (r + 17), y + dy * (r + 17)), 5, BLACK)

    def lamp(self, x, y, r, state):
        if state.startswith('F'):
            self.rays(x, y, r)
        self.circle(x, y, r, COLOURS[state[-1]], BLACK, 5)

    def ground(self, x, bottom, dwarf):
        """The flat line a signal stands on, as on rulebook charts."""
        half = 20 if dwarf else 24
        self.polygon([(x - half, bottom - 8), (x + half, bottom - 8), (x + half, bottom), (x - half, bottom)], BLACK)

    def mast(self, x, top, dwarf):
        """A dwarf has no pole to speak of: its height puts the ground right below the lowest thing on it."""
        bottom = self.height - 6
        self.line((x, top), (x, bottom - 6), 9, BLACK)
        self.ground(x, bottom, dwarf)

    def save(self, name, rim=True, under=None):
        """Without a rim the picture is a layer to put on another one. A layer with a rim of its own is told what it goes on,
        so that the rim does not run across that."""
        image = self.image.resize((W, self.height), Image.LANCZOS)
        if not rim:
            image.save(os.path.join(OUT, name + '.png'), optimize=True)
            return
        # A white rim, so that the black drawing also shows against a dark background.
        rim = image.getchannel('A').filter(ImageFilter.MaxFilter(7)).filter(ImageFilter.GaussianBlur(.6))
        rim = rim.point(lambda a: a * 230 // 255)
        if under:
            covered = under.image.resize((W, under.height), Image.LANCZOS).getchannel('A')
            whole = Image.new('L', image.size)
            whole.paste(covered, (0, 0))
            rim = ImageChops.multiply(rim, ImageChops.invert(whole))
        behind = Image.new('RGBA', image.size, WHITE + (0,))
        behind.putalpha(rim)
        Image.alpha_composite(behind, image).quantize(128, Image.Quantize.FASTOCTREE).save(os.path.join(OUT, name + '.png'), optimize=True)


def lights():
    """Multi-chamber and searchlight signals: one circle per head, each touching the next. Yields the name and picture of each layer, and how to save
    it."""
    for kind, count in (('mast', 1), ('mast', 2), ('mast', 3), ('dwarf', 1), ('dwarf', 2), ('dwarf', 3)):
        dwarf = kind == 'dwarf'
        r, top, pitch = (23, 36, 43) if dwarf else (26, 36, 49)
        lowest = top + (count - 1) * pitch
        icon = Icon(lowest + r + 18 if dwarf else 256)
        icon.mast(64, top, dwarf)
        for i in range(count):
            icon.lamp(64, top + i * pitch, r, 'O')
        yield f'lights_{kind}_base_{count}', icon, {}

    for kind, count in (('mast', 3), ('dwarf', 3)):
        r, top, pitch = (23, 36, 43) if kind == 'dwarf' else (26, 36, 49)
        for i, state in product(range(count), STATES):
            if state == 'O':
                continue
            y = top + i * pitch
            icon = Icon(300)
            if state.startswith('F'):   # only the rays have a rim: the lamp is within the one below
                icon.rays(64, y, r)
                rim = icon.image.getchannel('A').filter(ImageFilter.MaxFilter(6 * S + 1))
                behind = Image.new('RGBA', icon.image.size, WHITE + (0,))
                behind.putalpha(rim.point(lambda a: a * 230 // 255))
                icon.image = Image.alpha_composite(behind, icon.image)
                icon.draw = ImageDraw.Draw(icon.image)
            icon.circle(64, y, r, COLOURS[state[-1]], BLACK, 5)
            yield f'lights_{kind}_{i}_{state}', icon, dict(rim=False)


def semaphore():
    """As on rulebook charts: the round lamps of the other styles on the mast, and behind each a red arm to the driver's right,
    level for red, half raised for yellow, upright for green, dropped for lunar. The arms and the lamps are layers of their own,
    so that no arm lies over a lamp."""
    length = 44
    for kind, count_most in (('mast', 3), ('dwarf', 3)):
        dwarf = kind == 'dwarf'
        # The radius of a lamp, which is also the width of an arm, and where the heads are.
        r, top, pitch = (23, 60, 58) if dwarf else (26, 60, 71)

        def mast(count):
            lowest = top + (count - 1) * pitch
            # A dwarf stands right below its lowest lamp; the room under its foot is for a dropped arm.
            icon = Icon(lowest + 52 if dwarf else 256)
            bottom = lowest + r + 11 if dwarf else icon.height - 6
            icon.line((64, top), (64, bottom - 6), 9, BLACK)
            icon.ground(64, bottom, dwarf)
            for i in range(count):
                icon.lamp(64, top + i * pitch, r, 'O')
            return icon

        for count in range(1, count_most + 1):
            yield f'semaphore_{kind}_base_{count}', mast(count), {}

        for i, state in product(range(count_most), STATES):
            y = top + i * pitch
            if not state.startswith('F'):
                angle = math.radians(dict(R=0, Y=45, G=90, L=-45, O=0)[state])
                u, v = (math.cos(angle), -math.sin(angle)), (math.sin(angle), math.cos(angle))
                icon = Icon(300)

                def strip(a, b, near, far, colour):
                    icon.polygon([(64 + u[0] * along + v[0] * across, y + u[1] * along + v[1] * across)
                                  for along, across in ((a, near), (b, near), (b, far), (a, far))], colour)

                # The arm hangs to one side of its pivot, which is at the middle of the lamp, clear of the mast.
                strip(0, length + 3, 3, r, BLACK)
                strip(0, length, 6, r - 3, RED)
                strip(length * .68, length * .82, 6, r - 3, WHITE)
                yield f'semaphore_{kind}_arm_{i}_{state}', icon, {}
                if not dwarf:   # distants stand on masts only
                    icon = Icon(300)
                    strip(0, length + 3, 3, r, BLACK)
                    strip(0, length, 6, r - 3, COLOURS['Y'])
                    strip(length * .68, length * .82, 6, r - 3, BLACK)
                    yield f'semaphore_{kind}_distant_{i}_{state}', icon, {}

            icon = Icon(300)
            if state.startswith('F'):   # only the rays have a rim: the lamp is within the one below
                icon.rays(64, y, r)
                rim = icon.image.getchannel('A').filter(ImageFilter.MaxFilter(6 * S + 1))
                behind = Image.new('RGBA', icon.image.size, WHITE + (0,))
                behind.putalpha(rim.point(lambda a: a * 230 // 255))
                icon.image = Image.alpha_composite(behind, icon.image)
                icon.draw = ImageDraw.Draw(icon.image)
            icon.circle(64, y, r, COLOURS[state[-1]], BLACK, 5)
            yield f'semaphore_{kind}_lamp_{i}_{state}', icon, dict(rim=False)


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

    def base_height(bottom):
        if not dwarf:
            return 256
        return (rows['B'] + 14 if bottom else centre + target) + 18

    pairs = (('G', 90), ('Y', 45), ('R', 0), ('L', 135))
    for top, bottom in product(('', 'M', 'LM', 'MR', 'LMR'), repeat=2):
        icon = Icon(base_height(bottom))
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
        icon = Icon(base_height('M'))
        pair(icon, degrees, colour)
        yield f'{kind}_pair_{colour}', icon, False

    for (tag, y), (place, x) in product(rows.items(), places.items()):
        icon = Icon(base_height('M'))
        lamp(icon, x, y, 9, 'Y' if place == 'R' else 'L')
        yield f'{kind}_lamp_{tag}{place}', icon, False


# The outline of the pot, as in tools/models/build.py: fractions of its width from the left and height from the top.
POT = ((1, .08), (.95, .02), (.81, 0), (.55, .03), (.36, .13), (.21, .32), (.10, .55), (.02, .77), (0, .90), (.05, 1),
       (.97, 1), (1, .93))


def position_light(dwarf, pot=False, three=False):
    """PRR pictures come in layers too: the dark signal with one or two heads, then each head lit in each way, so that a
    PRR rulebook can give any head any light. The one head dwarf, the pot, has a shape of its own."""
    kind = 'prr_pot' if pot else 'prr_dwarf' if dwarf else 'prr_mast3' if three else 'prr_mast'
    # The pot sits right above the ground.
    centres = (30,) if pot else (40, 92) if dwarf else (50, 128, 206) if three else (50, 128)
    tags = ('top',) if pot else ('top', 'middle', 'bottom') if three else ('top', 'bottom')
    size = 68 if pot else centres[1] + 24 + 18 if dwarf else 300 if three else 256

    def places(lower, colour, coloured):
        if dwarf:                      # corners of a square, x right and y up
            upper_left = (-.4, .4)   # the slope of the pot's casing; two head dwarfs have the same shape
            if colour == 'D':
                return [(1, -1)]
            return dict(R=[(-1, -1), (1, -1)], G=[(1, -1), (1, 1)], Y=[(-1, -1), (1, 1)], L=[upper_left, (1, -1)])[colour]
        if colour == 'D':              # the centre lamp alone
            return [(0, 0)]
        a = math.radians(dict(R=0, Y=45, G=90, L=135)[colour])
        pair = [(math.cos(a), math.sin(a)), (-math.cos(a), -math.sin(a))]
        return pair if coloured else pair + [(0, 0)]

    for heads in (1,) if pot else (2,) if dwarf else (3,) if three else (1, 2):
        icon = Icon(size)
        icon.mast(64, centres[0], dwarf)
        for y in centres[:heads]:
            if pot:                    # a shape of its own, on the shortest of poles
                icon = Icon(size)
                icon.polygon([(64 - 24 + u * 44, y - 22 + v * 42) for u, v in POT], BLACK)
                icon.line((64, y + 19), (64, size - 12), 9, BLACK)
                icon.ground(64, size - 6, dwarf)
            elif dwarf:                # one backboard behind both sets of lamps
                icon.polygon([(40, centres[0] - 24), (88, centres[0] - 24), (88, y + 24), (40, y + 24)], BLACK)
            else:
                icon.circle(64, y, 38, BLACK)
        yield f'{kind}_base_{heads}', icon, True
        if not dwarf and heads > 1:    # the lowest head as a single lamp, for the dot
            icon = Icon(size)
            icon.mast(64, centres[0], dwarf)
            for y in centres[:heads - 1]:
                icon.circle(64, y, 38, BLACK)
            icon.circle(64, centres[heads - 1], 15, BLACK)
            yield f'{kind}_base_{heads}_dot', icon, True

    for (at, tag), coloured, state in product(enumerate(tags), (False, True), STATES + ['D', 'FD']):
        if state == 'O' or (at > 0 and state[-1] == 'R'):   # a lower head does not show red
            continue
        icon = Icon(size)
        colour = state[-1]
        shade = 'L' if colour == 'D' else colour   # the dot has no colour of its own
        if dwarf:
            fill = COLOURS['R' if coloured and colour == 'R' else 'L']
        else:
            fill = COLOURS[shade] if coloured else COLOURS['Y']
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


def plate_number():
    """The number plate of an intermediate signal, blank, which Hud/HudIcons.cs puts on the mast of its picture."""
    icon = Icon(36)
    icon.polygon([(40, 3), (88, 3), (88, 33), (40, 33)], BLACK)
    icon.polygon([(44, 7), (84, 7), (84, 29), (44, 29)], WHITE)
    return icon


def main():
    os.makedirs(OUT, exist_ok=True)
    for f in os.listdir(OUT):
        if f.endswith('.png'):
            os.remove(os.path.join(OUT, f))

    plate_d().save('plate_d')
    plate_number().save('plate_number')

    for name, icon, how in (*lights(), *semaphore()):
        icon.save(name, **how)

    for dwarf in (False, True):
        for name, icon, rim in (*colour_position(dwarf), *position_light(dwarf), *(position_light(True, True) if dwarf else position_light(False, three=True))):
            icon.save(name, rim)


main()
