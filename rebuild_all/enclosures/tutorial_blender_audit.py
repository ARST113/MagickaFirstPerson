"""Headless Blender audit of the tutorial scenes (wc_s1..wc_s3) for FPS black void.

blender.exe -b <materialized scene.blend> --python tutorial_blender_audit.py -- \
    <generated.obj> <out_dir> <scene> <eyes.json>

Eye points: the scene's own start/move/exit locators (source_eye_xyz from the
locator preflight) plus 20 seeded samples on upward floor faces at 1.6 m.
From each eye 216 rays (36 azimuths x 6 elevations 0..85 deg, 150 units) are
cast against (a) the original visible level and (b) original + generated
enclosure. A ray that hits nothing is black clear colour in game.
Writes <scene>_audit.json and first-person PNGs (flat textures, black world).
"""
import json
import math
import random
import sys
from pathlib import Path

import bpy
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

argv = sys.argv[sys.argv.index('--') + 1:]
gen_obj, out_dir, scene_name, eyes_json = Path(argv[0]), Path(argv[1]).resolve(), argv[2], Path(argv[3])
out_dir.mkdir(parents=True, exist_ok=True)
locators = json.loads(eyes_json.read_text())[scene_name]


def visible_mesh_objects():
    return [o for o in bpy.data.objects if o.type == 'MESH' and 'HIDDEN' not in o.name.upper()]


def bvh_of(objects):
    verts, polys = [], []
    deps = bpy.context.evaluated_depsgraph_get()
    for o in objects:
        mesh = o.evaluated_get(deps).to_mesh()
        mw = o.matrix_world
        base = len(verts)
        verts.extend(mw @ v.co for v in mesh.vertices)
        polys.extend([base + i for i in p.vertices] for p in mesh.polygons)
        o.evaluated_get(deps).to_mesh_clear()
    return BVHTree.FromPolygons(verts, polys, all_triangles=False, epsilon=0.0), verts, polys


original = visible_mesh_objects()
hidden = [o for o in bpy.data.objects if o.type == 'MESH' and o not in original]
for o in hidden:
    o.hide_render = True
bvh_orig, overts, opolys = bvh_of(original)

before = set(bpy.data.objects)
bpy.ops.wm.obj_import(filepath=str(gen_obj), forward_axis='Y', up_axis='Z',
                      use_split_objects=True, use_split_groups=False, validate_meshes=False)
generated = [o for o in bpy.data.objects if o not in before and o.type == 'MESH']
for o in generated:
    for slot in o.material_slots:
        if slot.material is not None:
            base = bpy.data.materials.get(slot.material.name.split('.')[0])
            if base is not None:
                slot.material = base
bvh_gen, _, _ = bvh_of(generated)

# Floor samples: seeded, area-weighted, upward-facing original faces.
rng = random.Random(1703)
ups = []
for p in opolys:
    a, b, c = overts[p[0]], overts[p[1]], overts[p[2]]
    n = (b - a).cross(c - a)
    area = n.length / 2
    if area > 0.2 and n.normalized().y > 0.85:
        ups.append((area, a, b, c))
eyes = [(name, Vector(xyz)) for name, xyz in locators]
if ups:
    total = sum(u[0] for u in ups)
    for i in range(20):
        r = rng.random() * total
        for area, a, b, c in ups:
            r -= area
            if r <= 0:
                break
        s, t = rng.random(), rng.random()
        if s + t > 1:
            s, t = 1 - s, 1 - t
        eyes.append(('floor%02d' % i, a + (b - a) * s + (c - a) * t + Vector((0, 1.6, 0))))

elevations = [0, 10, 25, 45, 65, 85]
rays = []
for el in elevations:
    for k in range(36):
        az = math.radians(k * 10)
        e = math.radians(el)
        rays.append((el, k * 10, Vector((math.cos(e) * math.sin(az), math.sin(e), math.cos(e) * math.cos(az)))))


def hit(bvh, origin, d):
    loc, normal, index, dist = bvh.ray_cast(origin, d, 150.0)
    return loc is not None


report = {'scene': scene_name, 'eyes': []}
for name, eye in eyes:
    miss_before = miss_after = 0
    worst = {}
    for el, az, d in rays:
        o = hit(bvh_orig, eye, d)
        g = hit(bvh_gen, eye, d)
        miss_before += not o
        if not (o or g):
            miss_after += 1
            worst[el] = worst.get(el, 0) + 1
    report['eyes'].append({'name': name, 'eye': [round(v, 3) for v in eye],
                           'rays': len(rays), 'void_before': miss_before, 'void_after': miss_after,
                           'void_after_by_elevation': worst})
    print('%-8s void %3d -> %3d of %d  %s' % (name, miss_before, miss_after, len(rays), worst))

tb = sum(e['void_before'] for e in report['eyes'])
ta = sum(e['void_after'] for e in report['eyes'])
n = sum(e['rays'] for e in report['eyes'])
report['summary'] = {'void_before_pct': round(100.0 * tb / n, 1), 'void_after_pct': round(100.0 * ta / n, 1)}
print('SUMMARY %s void %.1f%% -> %.1f%%' % (scene_name, 100.0 * tb / n, 100.0 * ta / n))
(out_dir / ('%s_audit.json' % scene_name)).write_text(json.dumps(report, indent=1))

# First-person renders from the locators only (after), flat textures, black world.
for m in bpy.data.materials:
    if not m.use_nodes:
        continue
    nt = m.node_tree
    img = next((x for x in nt.nodes if x.type == 'TEX_IMAGE' and x.image), None)
    outn = next((x for x in nt.nodes if x.type == 'OUTPUT_MATERIAL'), None)
    if outn is None:
        continue
    em = nt.nodes.new('ShaderNodeEmission')
    if img is not None:
        nt.links.new(img.outputs['Color'], em.inputs['Color'])
    nt.links.new(em.outputs['Emission'], outn.inputs['Surface'])
scene = bpy.context.scene
engines = [e.identifier for e in bpy.types.RenderSettings.bl_rna.properties['engine'].enum_items]
scene.render.engine = 'BLENDER_EEVEE_NEXT' if 'BLENDER_EEVEE_NEXT' in engines else 'BLENDER_EEVEE'
scene.render.resolution_x, scene.render.resolution_y = 480, 270
world = scene.world or bpy.data.worlds.new('World')
scene.world = world
world.use_nodes = True
world.node_tree.nodes['Background'].inputs['Strength'].default_value = 0.0
try:
    scene.view_settings.view_transform = 'Standard'
except Exception:
    pass
cam_data = bpy.data.cameras.new('fps')
cam_data.sensor_fit = 'VERTICAL'
cam_data.angle = math.radians(78)
cam_data.clip_start, cam_data.clip_end = 0.15, 500
cam = bpy.data.objects.new('fps', cam_data)
scene.collection.objects.link(cam)
scene.camera = cam


def look(eye, yaw, pitch):
    y, p = math.radians(yaw), math.radians(pitch)
    f = Vector((math.sin(y) * math.cos(p), math.sin(p), math.cos(y) * math.cos(p)))
    right = f.cross(Vector((0, 1, 0))).normalized()
    up = right.cross(f).normalized()
    cam.matrix_world = Matrix.Translation(eye) @ Matrix((right, up, -f)).transposed().to_4x4()


for name, eye in eyes[:len(locators)]:
    for yaw in (0, 90, 180, 270):
        for show, label in ((False, 'before'), (True, 'after')):
            for o in generated:
                o.hide_render = not show
            look(eye, yaw, 20)
            scene.render.filepath = str(out_dir / ('%s_%s_y%03d_%s.png' % (scene_name, name, yaw, label)))
            bpy.ops.render.render(write_still=True)
print('DONE', scene_name)
