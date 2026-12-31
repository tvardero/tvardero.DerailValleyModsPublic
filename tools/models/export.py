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


def export(name, build_model, *args):
    build.reset()
    build_model(*args)
    bpy.context.view_layer.update()
    meshes, mounts = [], []
    for o in bpy.context.scene.collection.all_objects:
        if o.type == 'MESH':
            for material, (verts, index) in mesh_data(o).items():
                meshes.append((o.name, material, list(verts), index))
        elif o.type == 'EMPTY' and o.name.startswith('Mount_'):
            mounts.append((o.name, unity(o.location)))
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


for n in (1, 2):
    export(f'Mast_{n}Head', build.build_mast, n)

# Multi-chamber colour light.
export('Head_3Light', build.build_head, 'GYR')
export('Head_4Light', build.build_head, 'GYRL')  # bottom head with lunar
export('Dwarf2_GYR_GYR', build.build_dwarf, ['GYR', 'GYR'])
export('Dwarf2_GYR_GYRL', build.build_dwarf, ['GYR', 'GYRL'])

# Searchlight.
export('Searchlight_Head', build.build_searchlight)
export('Searchlight_Dwarf2', build.build_searchlight_dwarf, 2)

# Colour position light (B&O).
export('CPL_Mast', build.build_cpl_mast)
export('CPL_Head_GYRL', build.build_cpl, 'GYRL')
export('CPL_Head_GYR', build.build_cpl, 'GYR')
for lamps in ('M', 'LM', 'MR', 'LMR'):  # the game only uses M until speed signalling
    export(f'CPL_SpeedBar_{lamps}', build.build_cpl_bar, lamps)
export('CPL_Dwarf_GYRL_M_M', build.build_cpl_dwarf, 'GYRL', 'M', 'M')
export('CPL_Dwarf_GYR_M_M', build.build_cpl_dwarf, 'GYR', 'M', 'M')

# Upper quadrant semaphore.
for n in (1, 2):
    export(f'SemaphoreMast_{n}Head', build.build_semaphore_mast, n)
for n in ('3', '4'):
    export(f'Semaphore_Square_{n}Aspect', build.build_semaphore, 'Square', n)
for n in ('3', '4'):
    export(f'Semaphore_Dwarf2_{n}Aspect', build.build_semaphore_dwarf, n, 2)
