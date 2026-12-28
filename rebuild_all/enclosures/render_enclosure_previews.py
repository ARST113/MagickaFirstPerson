"""Blender 4.5 first-person preview renders: original level vs level + FPS enclosure.

blender.exe -b <materialized scene.blend> --python render_enclosure_previews.py -- \
    <generated.obj> <out_dir> <tag> <x> <y> <z> [<x> <y> <z> ...]

Coordinates are XNA world positions of eye points (Y up). The materialized
scene was imported with forward_axis=Y/up_axis=Z, i.e. raw XNA XYZ, so Blender
+Y is up here. Materials are shown flat (diffuse texture as emission) on a
black world: exactly the colour the game shows where nothing is drawn, so
"black void" is visible as black in the pictures.
"""
import math
import sys
from pathlib import Path

import bpy
from mathutils import Matrix, Vector

argv = sys.argv[sys.argv.index('--') + 1:]
gen_obj, out_dir, tag = Path(argv[0]), Path(argv[1]), argv[2]
coords = [float(v) for v in argv[3:]]
eyes = [Vector(coords[i:i + 3]) for i in range(0, len(coords), 3)]
out_dir.mkdir(parents=True, exist_ok=True)

original_objects = [o for o in bpy.data.objects if o.type == 'MESH']


def flat_material(material):
    """Diffuse image -> emission, so lighting cannot hide or fake geometry."""
    if material is None or not material.use_nodes:
        return
    nt = material.node_tree
    image = next((n for n in nt.nodes if n.type == 'TEX_IMAGE' and n.image), None)
    out = next((n for n in nt.nodes if n.type == 'OUTPUT_MATERIAL'), None)
    if out is None:
        return
    emit = nt.nodes.new('ShaderNodeEmission')
    emit.inputs['Strength'].default_value = 1.0
    if image is not None:
        nt.links.new(image.outputs['Color'], emit.inputs['Color'])
    else:
        emit.inputs['Color'].default_value = (0.5, 0.5, 0.5, 1)
    nt.links.new(emit.outputs['Emission'], out.inputs['Surface'])
    material.use_backface_culling = False


for m in bpy.data.materials:
    flat_material(m)

before = set(bpy.data.objects)
bpy.ops.wm.obj_import(filepath=str(gen_obj), forward_axis='Y', up_axis='Z',
                      use_split_objects=True, use_split_groups=False, validate_meshes=False)
generated = [o for o in bpy.data.objects if o not in before and o.type == 'MESH']
relinked = missing = 0
for o in generated:
    for slot in o.material_slots:
        if slot.material is None:
            continue
        base = slot.material.name.split('.')[0]          # xnb_root_0049.001 -> xnb_root_0049
        original = bpy.data.materials.get(base)
        if original is not None and original is not slot.material:
            slot.material = original
            relinked += 1
        elif original is None:
            missing += 1
print('generated objects=%d relinked slots=%d missing=%d' % (len(generated), relinked, missing))

scene = bpy.context.scene
scene.render.engine = 'BLENDER_EEVEE_NEXT' if 'BLENDER_EEVEE_NEXT' in \
    [e.identifier for e in bpy.types.RenderSettings.bl_rna.properties['engine'].enum_items] else 'BLENDER_EEVEE'
scene.render.resolution_x, scene.render.resolution_y = 640, 360
scene.render.film_transparent = False
world = scene.world or bpy.data.worlds.new('World')
scene.world = world
world.use_nodes = True
bg = world.node_tree.nodes.get('Background')
bg.inputs['Color'].default_value = (0, 0, 0, 1)
bg.inputs['Strength'].default_value = 0.0
try:
    scene.view_settings.view_transform = 'Standard'
except Exception:
    pass

cam_data = bpy.data.cameras.new('fps')
cam_data.angle = math.radians(78) * 16 / 9 / (16 / 9)   # game fov_degrees=78 (vertical in XNA)
cam_data.sensor_fit = 'VERTICAL'
cam_data.clip_start, cam_data.clip_end = 0.15, 500
cam = bpy.data.objects.new('fps', cam_data)
scene.collection.objects.link(cam)
scene.camera = cam


def look(eye, yaw_deg, pitch_deg):
    """Blender camera looks down -Z with +Y up: build its basis in XNA space (Y up)."""
    yaw, pitch = math.radians(yaw_deg), math.radians(pitch_deg)
    forward = Vector((math.sin(yaw) * math.cos(pitch), math.sin(pitch), math.cos(yaw) * math.cos(pitch)))
    up_hint = Vector((0, 1, 0)) if abs(forward.y) < 0.99 else Vector((0, 0, 1))
    right = forward.cross(up_hint).normalized()
    up = right.cross(forward).normalized()
    rot = Matrix((right, up, -forward)).transposed()
    cam.matrix_world = Matrix.Translation(eye) @ rot.to_4x4()


views = [(0, 10), (90, 10), (180, 10), (270, 10), (0, 85)]
for i, eye in enumerate(eyes):
    for yaw, pitch in views:
        look(eye, yaw, pitch)
        for show_generated, label in ((False, 'before'), (True, 'after')):
            for o in generated:
                o.hide_render = not show_generated
            scene.render.filepath = str(out_dir / ('%s_p%d_y%03d_p%02d_%s.png' % (tag, i, yaw, pitch, label)))
            bpy.ops.render.render(write_still=True)
print('rendered', len(eyes) * len(views) * 2)
