"""Exports the models the mod loads at runtime. Usage: python export.py
Needs `pip install bpy numpy pillow`. Format is read by Rendering/ModelFile.cs."""
import os, struct, subprocess, sys, tempfile

HERE = os.path.dirname(os.path.abspath(__file__))
ASSETS = os.path.join(HERE, '..', '..', 'src', 'tvardero.USSignals', 'Assets')
work = tempfile.mkdtemp()
subprocess.run([sys.executable, os.path.join(HERE, 'textures.py'), work + '/Textures'], check=True)
sys.path.insert(0, HERE)
sys.argv = [sys.argv[0], work]  # build.py takes its output directory from argv at import
import bpy
import build
from mathutils import Vector


def unity(v):  # Blender (Z up, lit face -Y) to Unity (Y up, lit face +Z)
    return (-v.x, v.z, -v.y)


def text(f, s):
    b = s.encode()
    f.write(struct.pack('<B', len(b)) + b)


def mesh_data(o):
    me = o.data
    me.calc_loop_triangles()
    world = o.matrix_world
    normal_matrix = world.to_3x3().inverted_safe().transposed()
    uvs = me.uv_layers[0].data
    by_material = {}
    for tri in me.loop_triangles:
        verts, index = by_material.setdefault(me.materials[tri.material_index].name, ({}, []))
        corners = []
        for loop in tri.loops:
            key = (unity(world @ me.vertices[me.loops[loop].vertex_index].co),
                   unity((normal_matrix @ Vector(me.corner_normals[loop].vector)).normalized()),
                   tuple(uvs[loop].uv))
            corners.append(verts.setdefault(key, len(verts)))
        index.extend(reversed(corners))  # Unity front faces are clockwise
    return by_material


def aspects(colours):
    """The arm positions for the roundel colours of one semaphore arm."""
    return tuple(a for a, c in build.ROUNDEL_COL.items() if c in colours)


def export(name, build_model, *args, without=None, scale=1):
    """Writes one model, leaving out the objects whose names start with `without`. Models of dwarfs are also written as
    Tunnel_ ones, the copies that tunnel masts are built of, without what anchors a dwarf to the ground."""
    build.TUNNEL = name.startswith('Tunnel_')
    build.reset()
    build_model(*args)
    bpy.context.view_layer.update()
    meshes, mounts = [], []
    for o in bpy.context.scene.collection.all_objects:
        if without and o.name.startswith(without):
            continue
        if o.type == 'MESH':
            for material, (verts, index) in mesh_data(o).items():
                meshes.append((o.name, material, list(verts), index))
        elif o.type == 'EMPTY' and o.name.startswith('Mount_'):
            mounts.append((o.name, unity(o.location)))
    if scale != 1:
        meshes = [(n, m, [(tuple(c * scale for c in p), normal, uv) for p, normal, uv in v], i) for n, m, v, i in meshes]
        mounts = [(n, tuple(c * scale for c in p)) for n, p in mounts]
    if build.TUNNEL:
        meshes = [m for m in meshes if m[1] not in ('SignalConcrete', 'SignalBolt')]
    write(name, meshes, mounts)
    if name.startswith(('Dwarf', 'Searchlight_Dwarf', 'Semaphore_Dwarf')):
        export('Tunnel_' + name, build_model, *args, without=without, scale=scale)


def write(name, meshes, mounts):
    with open(os.path.join(ASSETS, 'Models', name + '.ussm'), 'wb') as f:
        f.write(b'USSM' + struct.pack('<ii', 1, len(meshes)))
        for mesh_name, material, verts, index in meshes:
            assert len(verts) < 65536
            text(f, mesh_name)
            text(f, material)
            f.write(struct.pack('<i', len(verts)))
            for position, normal, uv in verts:
                f.write(struct.pack('<8f', *position, *normal, *uv))
            f.write(struct.pack('<i', len(index)) + struct.pack(f'<{len(index)}H', *index))
        f.write(struct.pack('<i', len(mounts)))
        for mount_name, position in mounts:
            text(f, mount_name)
            f.write(struct.pack('<3f', *position))
    print(name, [(m[0], m[1], len(m[2])) for m in meshes], mounts)


for n in (1, 2, 3):
    export(f'Mast_{n}Head', build.build_mast, n)

# The D plate, which marks a distant signal below its head.
export('Marker_D', build.build_marker_plate, 'D')

# Signs beside the track (Rendering/SignView.cs). Their origin is the foot of the post, the front towards +Z. The yard limit
# sign is lettered on both sides.
export('Sign_YardLimit', build.build_yardlimit)
export('Sign_EndOfTrack', build.build_endoftrack)

# A signal is built with only the colours it can ever show (Rendering/Styles.cs). Sets of colours, from the top of a head.
SETS = ('GR', 'YR', 'RL', 'GYR', 'GRL', 'YRL', 'GYRL')  # every set with red, which arms rest at. An arm with red alone is a plain lamp
# A distant never shows red, so its semaphore arm and B&O head have none.
DISTANT_SETS = ('G', 'Y', 'L', 'GY', 'GL', 'YL', 'GYL')
# The mod colours the lenses of a multi-chamber head itself, so one model per number of chambers is enough.
COLOURS = {1: 'R', 2: 'YR', 3: 'GYR', 4: 'GYRL'}

# Multi-chamber colour light.
for n, colours in COLOURS.items():
    export(f'Head_{n}Light', build.build_head, colours)
    export(f'Dwarf1_{n}', build.build_dwarf, [colours])
for top in (1, 2, 3, 4):
    for bottom in (1, 2, 3, 4):
        export(f'Dwarf2_{top}_{bottom}', build.build_dwarf, [COLOURS[top], COLOURS[bottom]])

# Searchlight.
export('Searchlight_Head', build.build_searchlight)
for n in (1, 2, 3):
    export(f'Searchlight_Dwarf{n}', build.build_searchlight_dwarf, n)

# Multi-chamber dwarfs of three heads are stacked by the mod.
for n, colours in enumerate(('R', 'YR', 'GYR', 'GYRL'), 1):
    export(f'DwarfHead_{n}', build.build_dwarf_head, colours)
export('DwarfStem', build.build_dwarf_stem)
export('Base_Dwarf', build.build_dwarf_base)
# PRR tunnel heads are the mast's, made small.
PRR_TUNNEL = .6  # as Rendering/Styles.cs has it
export('Tunnel_PRR_Head_Top', build.build_prr_head, False, scale=PRR_TUNNEL)
export('Tunnel_PRR_Head_Bottom', build.build_prr_head, True, scale=PRR_TUNNEL)
export('Tunnel_PRR_Head_Dot', build.build_prr_dot, scale=PRR_TUNNEL)
export('Tunnel_PRR_Lamp_Dwarf', build.build_prr_lamp, 'Mast', scale=PRR_TUNNEL)
export('Tunnel_PRR_Cover_Dwarf', build.build_prr_cover, 'Mast', scale=PRR_TUNNEL)
for kinds in ('AAA', 'AAR', 'ARA', 'ARR', 'RAA', 'RAR', 'RRA', 'RRR'):  # A an arm, R a plain red lamp, from the top
    plain = tuple(i for i, head in enumerate(kinds) if head == 'R')
    export('Semaphore_Dwarf3' + (f'_{kinds}' if plain else ''), build.build_semaphore_dwarf, '3', 3, plain, without='Arm')

# Tunnel wall bracket.
for name, piece in (('Beam', build.wall_beam), ('Plate', build.wall_plate), ('Gusset', build.wall_gusset),
                    ('Shelf', build.wall_shelf), ('Strap', build.wall_strap), ('Pipe', build.wall_pipe),
                    ('PlateClamp', build.wall_plate_clamp)):
    export(f'Wall_{name}', build.piece(piece))
export('Wall_Bolt', build.wall_bolt)

# Colour position light (B&O). Pairs that can never light get a metal cover.
export('CPL_Mast', build.build_cpl_mast)
for lamps in ('M', 'LM', 'MR', 'LMR'):  # the game only uses M until speed signalling
    export(f'CPL_SpeedBar_{lamps}', build.build_cpl_bar, lamps)
for pairs in ('GYRL', 'YRL', 'GYR', 'YR'):
    export(f'CPL_Head_{pairs}', build.build_cpl, pairs)
    # The marker lamps above and below, as Rendering/Styles.cs picks them.
    for top, bottom in (('M', ''), ('', 'M'), ('M', 'M'), ('LM', ''), ('', 'LM'), ('LM', 'M'), ('M', 'LM'), ('LM', 'LM'),
                        ('LMR', 'LMR')):
        name = f'CPL_Dwarf_{pairs}_{top or "0"}_{bottom or "0"}'
        export(name, build.build_cpl_dwarf, pairs, top, bottom)
        export('Tunnel_' + name, build.build_cpl_dwarf, pairs, top, bottom, True)
# A distant has no red pair. Only tunnel ones are built of dwarf units, and they come with the pairs of Rendering/Styles.cs.
for pairs in ('GY', 'GYL'):
    for top, bottom in (('M', ''), ('', 'M'), ('M', 'M'), ('LM', ''), ('', 'LM'), ('LM', 'M'), ('M', 'LM'), ('LM', 'LM'),
                        ('LMR', 'LMR')):
        export(f'Tunnel_CPL_Dwarf_{pairs}_{top or "0"}_{bottom or "0"}', build.build_cpl_dwarf, pairs, top, bottom, True)

# PRR position light: blank heads and dwarfs with places for lamps (Rendering/Styles.cs puts them on).
export('PRR_Head_Top', build.build_prr_head, False)
export('PRR_Head_Bottom', build.build_prr_head, True)
export('PRR_Head_Dot', build.build_prr_dot)
export('PRR_Lamp_Mast', build.build_prr_lamp, 'Mast')
export('PRR_Lamp_Dwarf', build.build_prr_lamp, 'Dwarf')
export('PRR_Cover_Mast', build.build_prr_cover, 'Mast')
export('PRR_Cover_Dwarf', build.build_prr_cover, 'Dwarf')
export('PRR_Dwarf1', build.build_prr_dwarf1)
export('PRR_Dwarf2', build.build_prr_dwarf2)

# Upper quadrant semaphore. Dwarf arms are separate models, so that each pair of arms needs no model of its own.
export('SemaphoreMast_3Head', build.build_semaphore_mast, 3)
for n in (1, 2):
    export(f'SemaphoreMast_{n}Head', build.build_semaphore_mast, n)
    export(f'Semaphore_Dwarf{n}', build.build_semaphore_dwarf, '3', n, without='Arm')
# A head that would only ever show red is a lamp. Dwarfs are named by their heads from the top: A an arm, R a lamp.
export('Semaphore_Lamp', build.build_semaphore_lamp)
for heads in ('R', 'AR', 'RA', 'RR'):
    plain = tuple(i for i, head in enumerate(heads) if head == 'R')
    export(f'Semaphore_Dwarf{len(heads)}_{heads}', build.build_semaphore_dwarf, '3', len(heads), plain, without='Arm')


def dwarf_arm(colours):
    build.PIVOT = (0, 0, 0)  # the mod puts it on the post's Mount_Pivot
    build.build_arm('Square', aspects(colours), build.SEMA_DWARF, .72)


for colours in DISTANT_SETS:
    export(f'Semaphore_Square_{colours}', build.build_semaphore, 'Square', aspects(colours))
    export(f'Tunnel_Semaphore_DwarfArm_{colours}', dwarf_arm, colours)  # no distant stands on the ground as a dwarf
    export(f'CPL_Head_{colours}', build.build_cpl, colours)
for colours in SETS:
    export(f'Semaphore_Square_{colours}', build.build_semaphore, 'Square', aspects(colours))
    export(f'Semaphore_DwarfArm_{colours}', dwarf_arm, colours)
