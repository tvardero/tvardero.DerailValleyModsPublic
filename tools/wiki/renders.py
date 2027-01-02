"""Renders the models the mod loads, for the wiki pages. Usage: python renders.py
Needs `pip install bpy pillow`. Reads the .ussm files and puts signals together as Rendering/Styles.cs does, so run it again
when a model or the way they are put together changes. Weathering and glare are left out."""
import math, os, struct, tempfile
import bpy
from mathutils import Vector
from PIL import Image, ImageDraw, ImageFont

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..')
ASSETS = os.path.join(ROOT, 'src', 'tvardero.USSignals', 'Assets')
OUT = os.path.join(ROOT, 'docs', 'images')
NAMES = dict(G='Green', Y='Yellow', R='Red', L='Lunar')
# As LampColours and ModelLibrary have them: lit, then unlit.
LIT = dict(G=(0, 1, .68), Y=(1, .67, 0), R=(1, .2, .16), L=(.75, .88, 1))
UNLIT = dict(G=(0, .19, .1), Y=(.26, .13, 0), R=(.21, .004, .004), L=(.05, .06, .07))
GLASS = dict(G=(0, .2, .11), Y=(.35, .18, 0), R=(.28, .005, .005), L=(.1, .15, .35))
PAINT = dict(SignalArmRed=(.55, .015, .01), SignWhite=(.8, .8, .78), SignYellow=(.85, .55, 0))
BACKGROUND = (188, 198, 208)


def read(name):
    with open(os.path.join(ASSETS, 'Models', name + '.ussm'), 'rb') as f:
        def unpack(form):
            return struct.unpack('<' + form, f.read(struct.calcsize('<' + form)))

        def text():
            return f.read(unpack('B')[0]).decode()

        assert f.read(4) == b'USSM' and unpack('i')[0] == 1
        parts = []
        for _ in range(unpack('i')[0]):
            part, material = text(), text()
            vertices = [unpack('8f') for _ in range(unpack('i')[0])]
            count = unpack('i')[0]
            parts.append((part, material, vertices, unpack(f'{count}H')))
        mounts = {}
        for _ in range(unpack('i')[0]):
            name = text()
            mounts[name] = Vector(unpack('3f'))
    return parts, mounts


def linear(c):
    return tuple((v / 12.92 if v <= .04045 else ((v + .055) / 1.055) ** 2.4) for v in c)


def material(key, colour=None, glow=None, texture=None):
    m = bpy.data.materials.get(key)
    if m:
        return m
    m = bpy.data.materials.new(key)
    m.use_nodes = True
    bsdf = next(n for n in m.node_tree.nodes if n.type == 'BSDF_PRINCIPLED')
    bsdf.inputs['Roughness'].default_value = .5
    if texture:
        node = m.node_tree.nodes.new('ShaderNodeTexImage')
        node.image = bpy.data.images.load(os.path.join(ASSETS, 'Textures', texture + '_Albedo.png'), check_existing=True)
        m.node_tree.links.new(node.outputs[0], bsdf.inputs['Base Color'])
    else:
        bsdf.inputs['Base Color'].default_value = (*linear(colour), 1)
    if glow:
        bsdf.inputs['Base Color'].default_value = (0, 0, 0, 1)
        bsdf.inputs['Emission Color'].default_value = (*linear(glow), 1)
        bsdf.inputs['Emission Strength'].default_value = 1.6
    return m


def blender(v):
    """Unity (Y up, lit face +Z) to Blender (Z up, lit face -Y), the reverse of tools/models/export.py."""
    return Vector((-v[0], -v[2], v[1]))


def spawn(name, at=Vector((0, 0, 0)), lamps=None, turn=None, paint=None):
    """Puts a model at a place, in Unity coordinates. lamps maps a mesh or a material to (colour letter, whether lit). turn is the angle and
    pivot of a semaphore arm, and paint repaints the arm. Returns the model's mounts, moved with it."""
    parts, mounts = read(name)
    lamps = lamps or {}
    for part, kind, vertices, triangles in parts:
        if '_LOD' in part:
            if not part.endswith('_LOD0'):
                continue
            part = part[:-5]
        points = []
        for v in vertices:
            p = Vector(v[:3])
            if turn and part == 'Arm':
                angle, pivot = turn
                a = math.radians(-angle)
                d = p - pivot
                p = pivot + Vector((d.x * math.cos(a) - d.y * math.sin(a), d.x * math.sin(a) + d.y * math.cos(a), d.z))
            points.append(blender(p + at))
        faces = [tuple(reversed(triangles[i:i + 3])) for i in range(0, len(triangles), 3)]
        mesh = bpy.data.meshes.new(part)
        mesh.from_pydata(points, [], faces)
        uv = mesh.uv_layers.new()
        for loop in mesh.loops:
            uv.data[loop.index].uv = vertices[loop.vertex_index][6:8]

        if part in lamps or kind in lamps:
            colour, lit = lamps.get(part) or lamps[kind]
            used = material(f'lamp_{colour}_{lit}', UNLIT[colour], LIT[colour] if lit else None)
        elif kind.startswith('SignalLens'):
            colour = next((k for k, n in NAMES.items() if kind.endswith(n)), 'L')
            used = material(f'lamp_{colour}_False', UNLIT[colour])
        elif kind.startswith('SignalGlass_'):
            colour = next(k for k, n in NAMES.items() if kind.endswith(n))
            used = material(f'glass_{colour}', GLASS[colour])
        elif part == 'Arm' and paint and kind in paint:
            other = paint[kind]
            used = material(other, PAINT[other]) if other in PAINT else material(other, texture=other)
        elif kind in PAINT:
            used = material(kind, PAINT[kind])
        else:
            used = material(kind, texture=kind)
        mesh.materials.append(used)
        bpy.context.scene.collection.objects.link(bpy.data.objects.new(part, mesh))
    return {k: v + at for k, v in mounts.items()}


# ---- signals ------------------------------------------------------------
# heads: from the top, the colours a head has lamps for (in the order G Y R L) and the one that is lit, or None.

def mast_places(mounts, count):
    return [mounts['Mount_' + p] for p in {1: ['Top'], 2: ['Top', 'Bottom'], 3: ['Top', 'Middle', 'Bottom']}[count]]


def plate(mounts, distant):
    if distant:
        spawn('Marker_D', mounts['Mount_Marker'])


def multi(at, heads, dwarf=False, distant=False):
    if dwarf and len(heads) > 2:
        spawn('Base_Dwarf', at)
        top = .1016
        for i in range(len(heads) - 1, -1, -1):
            colours, lit = heads[i]
            gap = .127 if i < len(heads) - 1 else 0
            if gap:
                spawn('DwarfStem', at + Vector((0, top, 0)))
            half = len(colours) * .254 / 2
            spawn(f'DwarfHead_{len(colours)}', at + Vector((0, top + gap + half, 0)),
                  {f'Lens_Top_{NAMES[c]}': (c, c == lit) for c in colours})
            top += gap + 2 * half
    elif dwarf:
        spawn(f'Dwarf{len(heads)}_' + '_'.join(str(len(c)) for c, _ in heads), at,
              {f'Lens_{row}_{NAMES[c]}': (c, c == lit) for row, (colours, lit) in zip(('Top', 'Bottom'), heads) for c in colours})
    else:
        mounts = spawn(f'Mast_{len(heads)}Head', at)
        for place, (colours, lit) in zip(mast_places(mounts, len(heads)), heads):
            spawn(f'Head_{len(colours)}Light', place, {f'Lens_{n + 1}': (c, c == lit) for n, c in enumerate(colours)})
        plate(mounts, distant)


def searchlight(at, heads, dwarf=False):
    if dwarf:
        spawn(f'Searchlight_Dwarf{len(heads)}', at, {f'Lens_{i + 1}': (lit, True) for i, (_, lit) in enumerate(heads)})
        return
    mounts = spawn(f'Mast_{len(heads)}Head', at)
    for place, (_, lit) in zip(mast_places(mounts, len(heads)), heads):
        spawn('Searchlight_Head', place, {'Lens_1': (lit, True)})


ARM = dict(R=0, Y=45, G=90, L=-45)


def semaphore(at, heads, dwarf=False, distant=False):
    plain = [colours == 'R' for colours, _ in heads]
    if dwarf:
        suffix = '_' + ''.join('R' if p else 'A' for p in plain) if any(plain) else ''
        body = f'Semaphore_Dwarf{len(heads)}{suffix}'
        lamps = {f'Lens_{i + 1}': (lit, True) for i, (_, lit) in enumerate(heads)}
        mounts = spawn(body, at, lamps)
        places = ['Mount_Pivot'] if len(heads) == 1 else ['Mount_Pivot_Top', 'Mount_Pivot_Bottom']
        for place, (colours, lit), lamp in zip(places, heads, plain):
            if not lamp:
                roundels = ''.join(c for c in 'GYRL' if c == 'R' or c in colours)
                pivot = mounts[place]
                glass = {f'SignalGlass_{NAMES[lit]}': (lit, True)}
                spawn(f'Semaphore_DwarfArm_{roundels}', pivot, glass, (ARM[lit], Vector((0, 0, 0))))
        return
    mounts = spawn(f'SemaphoreMast_{len(heads)}Head', at)
    for place, (colours, lit), lamp in zip(mast_places(mounts, len(heads)), heads, plain):
        if lamp:
            spawn('Semaphore_Lamp', place, {'Lens_1': ('R', True)})
            continue
        pivot = read(f'Semaphore_Square_{colours}')[1]['Mount_Pivot']
        yellow = dict(SignalArmRed='SignYellow', SignWhite='SignalBlack') if distant else None  # as Rendering/Styles.cs
        spawn(f'Semaphore_Square_{colours}', place, {f'SignalGlass_{NAMES[lit]}': (lit, True)}, (ARM[lit], pivot), yellow)
    plate(mounts, distant)


def cpl(at, pairs, lit, markers, on, dwarf=False, distant=False):
    """markers: what is built above and below, such as ('M', 'M'). on: what is lit, such as {'TM'}."""
    main = {f'Lens_{c}{n}': (c, c == lit) for c in pairs for n in (1, 2)}
    colour = dict(L='L', M='L', R='Y')
    if dwarf:
        top, bottom = markers
        lamps = dict(main)
        for row, places in (('T', top), ('B', bottom)):
            for p in places:
                lamps[f'Lens_{row}{"LMR".index(p) + 1}'] = (colour[p], row + p in on)
        spawn(f'CPL_Dwarf_{pairs}_{top or "0"}_{bottom or "0"}', at, lamps)
        return
    mounts = spawn('CPL_Mast', at)
    spawn(f'CPL_Head_{pairs}', mounts['Mount_Top'], main)
    for row, mount, places in (('T', 'Mount_Bar_Top', markers[0]), ('B', 'Mount_Bar_Bottom', markers[1])):
        if places:
            spawn(f'CPL_SpeedBar_{places}', mounts[mount],
                  {f'Lens_{"LMR".index(p) + 1}': (colour[p], row + p in on) for p in places})
    if distant:
        spawn('Marker_D', mounts['Mount_Bar_Bottom'] + Vector((0, -.45, 0)))


def prr(at, heads, coloured, dwarf=False, distant=False):
    """heads: from the top, the colours a head can show (without off) and the one shown, or None."""
    def places(head, colour):
        if colour == 'R' and head > 0:
            return []
        if colour == 'D':
            return ['BR' if dwarf else 'C']
        if dwarf:
            return dict(G=['BR', 'UR'], Y=['BL', 'UR'], L=['UL', 'BR'], R=['BL', 'BR'])[colour]
        pair = [colour + '1', colour + '2']
        return pair if coloured else pair + ['C']

    if dwarf:
        body = spawn(f'PRR_Dwarf{len(heads)}', at)
    else:
        mounts = spawn(f'Mast_{len(heads)}Head', at)
        spots = mast_places(mounts, len(heads))
    for i, (colours, shown) in enumerate(heads):
        if dwarf:
            prefix, base, have = ('Mount_Top_' if i == 0 else 'Mount_Bottom_'), Vector((0, 0, 0)), body
        else:
            base = spots[i]
            have = spawn('PRR_Head_Top' if i == 0 else 'PRR_Head_Dot' if colours == 'D' else 'PRR_Head_Bottom', base)
            prefix, base = 'Mount_', Vector((0, 0, 0))
        on = places(i, shown) if shown else []
        used = list(dict.fromkeys(p for c in colours for p in places(i, c)))
        for mount, where in have.items():
            if mount.startswith(prefix) and mount[len(prefix):] not in used:
                spawn('PRR_Cover_Dwarf' if dwarf else 'PRR_Cover_Mast', base + where)
        for place in used:
            if dwarf:
                tint, glow = 'L', 'R' if coloured and shown == 'R' else 'L'
            else:
                tint = 'Y' if not coloured else dict(G='G', Y='Y', R='R').get(place[0], 'L')
                glow = tint
            lamp = {'Lens_1': (glow if place in on else tint, place in on)}
            spawn('PRR_Lamp_Dwarf' if dwarf else 'PRR_Lamp_Mast', base + have[prefix + place], lamp)
    if not dwarf:
        plate(mounts, distant)


# ---- pictures -----------------------------------------------------------

def render(file, items, spacing, low, high, height=900, azimuth=18, columns_label=True):
    """items: a label and a function that builds the signal at a place. The view is from the driver's side."""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    turn = math.radians(azimuth)
    right = Vector((math.cos(turn), math.sin(turn), 0))
    for i, (_, build) in enumerate(items):
        x = (i - (len(items) - 1) / 2) * spacing / math.cos(turn)
        build(Vector((-x, 0, 0)))

    tall = high - low
    wide = spacing * len(items)
    width = round(height * wide / tall)
    camera = bpy.data.cameras.new('camera')
    camera.type = 'ORTHO'
    camera.ortho_scale = max(wide, tall)
    eye = bpy.data.objects.new('camera', camera)
    forward = Vector((-math.sin(turn), math.cos(turn), 0))
    eye.location = Vector((0, 0, (low + high) / 2)) - forward * 30
    eye.rotation_euler = (math.pi / 2, 0, turn)
    scene.collection.objects.link(eye)
    scene.camera = eye
    for energy, angles in ((3.5, (50, 0, 35)), (1.2, (65, 0, -60))):
        sun = bpy.data.lights.new('sun', 'SUN')
        sun.energy = energy
        light = bpy.data.objects.new('sun', sun)
        light.rotation_euler = [math.radians(a) for a in angles]
        scene.collection.objects.link(light)
    world = bpy.data.worlds.new('world')
    world.use_nodes = True
    world.node_tree.nodes['Background'].inputs[0].default_value = (.6, .65, .72, 1)
    world.node_tree.nodes['Background'].inputs[1].default_value = .6
    scene.world = world

    # Nothing below the ground is seen: the foundations reach 2 m down.
    ground = bpy.data.meshes.new('ground')
    far = 60
    ground.from_pydata([(-far, -far, 0), (far, -far, 0), (far, far, 0), (-far, far, 0)], [], [(0, 1, 2, 3)])
    ground.materials.append(material('ground', (.43, .40, .36)))
    scene.collection.objects.link(bpy.data.objects.new('ground', ground))

    scene.render.engine = 'CYCLES'
    scene.cycles.samples = 24
    scene.cycles.use_denoising = True
    scene.render.resolution_x, scene.render.resolution_y = width, height
    scene.render.film_transparent = True
    scene.view_settings.view_transform = 'Standard'
    path = os.path.join(tempfile.mkdtemp(), 'render.png')
    scene.render.filepath = path
    bpy.ops.render.render(write_still=True)

    image = Image.open(path).convert('RGBA')
    sheet = Image.new('RGBA', (width, height + 44), BACKGROUND + (255,))
    sheet.alpha_composite(image)
    draw = ImageDraw.Draw(sheet)
    font = ImageFont.load_default(size=20)
    for i, (label, _) in enumerate(items):
        draw.text(((i + .5) * width / len(items), height + 22), label, fill=(20, 20, 24), font=font, anchor='mm')
    sheet.convert('RGB').quantize(255).save(os.path.join(OUT, file + '.png'), optimize=True)
    print(file, sheet.size)


def styles(file, dwarf):
    """One two headed signal in each style, showing approach diverging."""
    render(file, [
        ('Multi-chamber', lambda at: multi(at, [('YR', 'Y'), ('GR', 'G')], dwarf)),
        ('Searchlight', lambda at: searchlight(at, [('YR', 'Y'), ('GR', 'G')], dwarf)),
        ('B&O', lambda at: cpl(at, 'GYR', 'G', ('LM', ''), {'TL'}, dwarf)),
        ('Semaphore', lambda at: semaphore(at, [('YR', 'Y'), ('GR', 'G')], dwarf)),
        ('PRR position', lambda at: prr(at, [('RY', 'Y'), ('G', 'G')], False, dwarf)),
        ('PRR colour position', lambda at: prr(at, [('RY', 'Y'), ('G', 'G')], True, dwarf)),
    ], *((1.25, -.05, 2.75, 600) if dwarf else (2.0, -.05, 10.2, 1100)))


def main():
    os.makedirs(OUT, exist_ok=True)
    styles('render_masts', False)
    styles('render_dwarfs', True)
    render('render_dwarf_heads', [
        ('One head', lambda at: multi(at, [('GYRL', 'R')], True)),
        ('Two heads', lambda at: multi(at, [('GYR', 'G'), ('GRL', 'R')], True)),
        ('Three heads', lambda at: multi(at, [('GYR', 'G'), ('GYR', 'R'), ('RL', 'R')], True)),
    ], 1.2, -.05, 2.75, 560)
    render('render_distants', [
        ('Multi-chamber', lambda at: multi(at, [('GY', 'Y')], distant=True)),
        ('B&O', lambda at: cpl(at, 'GY', 'Y', ('LM', ''), {'TM'}, distant=True)),
        ('Semaphore', lambda at: semaphore(at, [('GY', 'Y')], distant=True)),
        ('PRR position', lambda at: prr(at, [('GY', 'Y')], False, distant=True)),
    ], 1.8, -.05, 9.0, 1000)
    render('render_semaphore_lamp', [
        ('Both heads can clear', lambda at: semaphore(at, [('GYR', 'G'), ('GR', 'R')])),
        ('Lower head only red', lambda at: semaphore(at, [('GYR', 'G'), ('R', 'R')])),
    ], 2.4, -.05, 10.2, 1000)
    render('render_signs', [
        ('Yard limit', lambda at: spawn('Sign_YardLimit', at)),
        ('Track end', lambda at: spawn('Sign_EndOfTrack', at)),
    ], 1.5, -.05, 1.9, 480)


main()
