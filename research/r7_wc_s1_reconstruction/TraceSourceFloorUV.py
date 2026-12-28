"""Source-pinned UV audit for the four native start-eye root119 furniture hits.

The native shader pass/sampler addressing/filtering still needs proof, so
texture fetch here is an independent decoded-PNG nearest/wrapped diagnostic.
Never use a texel result alone to approve render/depth opacity or collision.
"""
import hashlib
import json
import math
from pathlib import Path

import bpy
from mathutils import Vector

HERE = Path(__file__).resolve().parent
MOD = HERE.parent.parent
GAME = MOD.parent
SCENE = MOD / 'rebuild_all/materialized/scenes/WizardCastle/wc_s1.blend'
PREFLIGHT = MOD / 'rebuild_all/enclosures/auto_eye_clearance_preflight/results_final/WizardCastle/wc_s1.json'
PNG = MOD / 'rebuild_all/textures/png/Object/Structure/table_chair00_0.png'
PNG_SHA = 'd98c90d7ea5a4838c096077e68d64b16493e29bf7b636a27ebfbd2150da5511b'
SCENE_SHA = 'd340ff350b4de201220fc431313fa5b19c114328d20c132b531559934f4796a0'
XNB_SHA = '68e8024872ecec93353e63788ba239cd3f54e565de5a3151ec34f0ede76e3d50'


def digest(p):
    return hashlib.sha256(p.read_bytes()).hexdigest()


def barycentric3d(p, a, b, c):
    v0 = b - a
    v1 = c - a
    v2 = p - a
    d00, d01 = v0.dot(v0), v0.dot(v1)
    d11, d20, d21 = v1.dot(v1), v2.dot(v0), v2.dot(v1)
    den = d00 * d11 - d01 * d01
    if abs(den) < 1e-15:
        return None
    w1 = (d11 * d20 - d01 * d21) / den
    w2 = (d00 * d21 - d01 * d20) / den
    return 1 - w1 - w2, w1, w2


def main():
    assert digest(PNG) == PNG_SHA
    assert digest(SCENE) == SCENE_SHA
    assert digest(GAME / 'Content/Levels/WizardCastle/wc_s1.xnb') == XNB_SHA
    pre = json.loads(PREFLIGHT.read_text(encoding='utf8'))
    assert pre['original_xnb_sha256'] == XNB_SHA
    starts = [x for x in pre['source_locator_evidence'] if x['locator'].startswith('start')]
    assert len(starts) == 4 and all(s['source_floor_root'] == 119 for s in starts)
    bpy.ops.wm.open_mainfile(filepath=str(SCENE), load_ui=False, use_scripts=False)
    matching = [o for o in bpy.data.objects if o.type == 'MESH' and o.name.startswith('root_0119_')]
    assert len(matching) == 1
    ob = matching[0]
    mesh = ob.data
    uv0 = mesh.uv_layers.active
    assert uv0 and len(mesh.polygons) == 960
    source_image = bpy.data.images.load(str(PNG), check_existing=True)
    width, height = source_image.size
    assert width == 256 and height == 256
    texels = tuple(source_image.pixels)
    report = []
    for start in starts:
        faceidx = start['source_floor_triangle']
        assert 0 <= faceidx < len(mesh.polygons)
        face = mesh.polygons[faceidx]
        assert len(face.vertices) == 3
        pts = [ob.matrix_world @ mesh.vertices[i].co for i in face.vertices]
        point = Vector((start['source_eye_xyz'][0], start['source_original_floor_y'], start['source_eye_xyz'][2]))
        bary = barycentric3d(point, *pts)
        if bary is None:
            report.append({'locator': start['locator'], 'status': 'FAIL_CLOSED_DEGENERATE_NATIVE_FACE'})
            continue
        plane = abs((point - pts[0]).dot((pts[1] - pts[0]).cross(pts[2] - pts[0]).normalized()))
        UV = [uv0.data[li].uv for li in face.loop_indices]
        u = sum(UV[i].x * bary[i] for i in range(3))
        v = sum(UV[i].y * bary[i] for i in range(3))
        # Model samples both V flips because original native samplers' texture
        # V-direction and addressing state have NOT been resolved here.
        samples = {}
        for flip in (False, True):
            xx = min(width - 1, int((u % 1.0) * width))
            vv = (1.0 - v if flip else v) % 1.0
            yy = min(height - 1, int(vv * height))
            alpha = texels[4 * (yy * width + xx) + 3]
            samples['nearest_wrap_vflip_' + str(flip)] = {'x': xx, 'y': yy, 'alpha_byte_approx': round(alpha * 255)}
        report.append({'locator': start['locator'], 'source_original_floor_face': faceidx,
                       'source_hit_xyz': list(point), 'source_face_vertices_xyz': [list(a) for a in pts],
                       'source_original_root': 119, 'source_diffuse0': 'table_chair00_0',
                       'barycentric': list(bary), 'plane_distance': plane,
                       'barycentric_inside_triangle': min(bary) >= -1e-4,
                       'uv0': [u, v], 'uv0_original_loop': [list(v) for v in UV],
                       'decoded_alpha_possible_nearest_samples': samples,
                       'shader_and_texture_sampler_unverified': True})
    result = {'status': 'ORIGINAL_FLOOR_UV_SOURCE_TRACED_BUT_NATIVE_PASSES_UNVERIFIED',
              'source_xnb_sha256': XNB_SHA, 'original_blender_sha256': SCENE_SHA,
              'original_png_sha256': PNG_SHA,
              'root119_material': 'Object/Structure/table_chair00_0.xnb',
              'source_faces': report,
              'not_proven': ['Native render/depth shader technique-to-program pass binding',
                             'Native texture-addressing/UV filtering and anisotropy',
                             'Collision-ground support and actual runtime camera pose']}
    (HERE / 'floor_uv_alpha_diagnostic.json').write_text(json.dumps(result, ensure_ascii=False, indent=2), encoding='utf8')
    for r in report:
        print('SOURCE_START_UV', r['locator'], 'floor_face', r['source_original_floor_face'],
              'inside', r['barycentric_inside_triangle'], 'plane', round(r['plane_distance'], 7),
              'UV', [round(u, 4) for u in r['uv0']], 'alpha', r['decoded_alpha_possible_nearest_samples'])


if __name__ == '__main__':
    main()
