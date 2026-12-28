"""Offline-only XNB/source-Blender geometry and aperture audit for wc_s1.

Invoked by Blender 4.x --background --factory-startup --python-exit-code 1.
No original file, source .blend, binary MENC or stage gets changed.
Only writes research/r7_wc_s1_reconstruction/source_aperture_audit.json.
The result is GEOMETRY ONLY; source pixels, shader passes and colliders are
independent requirements and must not be inferred from ray intersection.
"""
import collections
import hashlib
import json
import math
from pathlib import Path

import bpy
from mathutils import Vector
from mathutils.bvhtree import BVHTree

HERE = Path(__file__).resolve().parent
MOD = HERE.parent.parent
GAME = MOD.parent
SOURCE_BLEND = MOD / 'rebuild_all/materialized/scenes/WizardCastle/wc_s1.blend'
SOURCE_XNB = GAME / 'Content/Levels/WizardCastle/wc_s1.xnb'
SOURCE_OBJ = MOD / 'rebuild_all/exports/wc_s1.obj'
SOURCE_MATERIALS = MOD / 'rebuild_all/materialized/reports/WizardCastle/wc_s1.materials.json'
PREFLIGHT = MOD / 'rebuild_all/enclosures/auto_eye_clearance_preflight/results_final/WizardCastle/wc_s1.json'
OLD_ROOF = MOD / 'rebuild_all/enclosures/manual_review_wc_s1/wc_s1_local_ceiling_review.bin'
EXPECTED = {
    'xnb': '68e8024872ecec93353e63788ba239cd3f54e565de5a3151ec34f0ede76e3d50',
    'obj': 'd986382011f91d8bd6164fdd9997319453c38f1c1b2e300006a146bb1b744683',
    'blend': 'd340ff350b4de201220fc431313fa5b19c114328d20c132b531559934f4796a0',
    'old_roof': '97598601d508d55f05ccf4d995f43cc4da3e3cfe4935b936a2f16e6b16192d17',
}


def sha(path):
    h = hashlib.sha256()
    with path.open('rb') as source:
        for block in iter(lambda: source.read(1024 * 1024), b''):
            h.update(block)
    return h.hexdigest()


def assert_sha(path, expected):
    actual = sha(path)
    assert actual == expected, ('SOURCE_HASH_MISMATCH', str(path), actual, expected)


def bvh_for(objects):
    vertices, faces, owners = [], [], []
    for ob in objects:
        transform = ob.matrix_world
        start = len(vertices)
        vertices.extend(transform @ v.co for v in ob.data.vertices)
        for poly in ob.data.polygons:
            if len(poly.vertices) < 3:
                continue
            faces.append(tuple(start + i for i in poly.vertices))
            owners.append({'root': ob.name, 'face': poly.index})
    assert faces
    return BVHTree.FromPolygons(vertices, faces, all_triangles=False), owners, len(faces)


def root_id(obj):
    name = obj.name
    if name.startswith('root_') and len(name) > 9:
        try:
            return int(name[5:9])
        except ValueError:
            pass
    return None


def load_old_roof():
    import struct
    raw = OLD_ROOF.read_bytes()
    magic, version, pathlen, groups = struct.unpack_from('<4siii', raw)
    assert magic == b'MENC' and version == 1 and groups == 1
    embedded_path = raw[16:16 + pathlen].decode('utf8')
    embedded_hash = raw[16 + pathlen:48 + pathlen].hex()
    assert embedded_path == 'Content/Levels/WizardCastle/wc_s1.xnb'
    assert embedded_hash == EXPECTED['xnb']
    offset = 48 + pathlen
    donor, count = struct.unpack_from('<ii', raw, offset)
    offset += 8
    assert donor == 44 and count == 6 and len(raw) == offset + count * 60
    data = struct.unpack_from('<' + 'f' * (count * 15), raw, offset)
    p = [Vector((data[i * 15], data[i * 15 + 1], data[i * 15 + 2])) for i in range(count)]
    edge_counts = collections.Counter()
    edges = {}
    for i in (0, 3):
        for a, b in ((p[i], p[i + 1]), (p[i + 1], p[i + 2]), (p[i + 2], p[i])):
            key = tuple(sorted([tuple(round(v, 4) for v in a), tuple(round(v, 4) for v in b)]))
            edge_counts[key] += 1
            edges[key] = [a, b]
    return [edges[k] for k, n in edge_counts.items() if n == 1]


def main():
    for key, file in [('xnb', SOURCE_XNB), ('obj', SOURCE_OBJ), ('blend', SOURCE_BLEND), ('old_roof', OLD_ROOF)]:
        assert_sha(file, EXPECTED[key])
    data = json.loads(PREFLIGHT.read_text(encoding='utf8'))
    materials = json.loads(SOURCE_MATERIALS.read_text(encoding='utf8'))
    material_by_root = {m['root_id']: m for m in materials['materials']}
    assert data['original_xnb_sha256'] == EXPECTED['xnb']
    marker = data['original_xnb_affine_marker_inventory']
    assert len(marker) == 9 and len({r['name'] for r in marker}) == 9
    source_eyes = data['source_locator_evidence']
    assert len(source_eyes) == 9 and {e['locator'] for e in source_eyes} == {m['name'] for m in marker}
    evidence = {e['locator']: e for e in source_eyes}
    for m in marker:
        assert all(abs(a - b) < 1e-6 for a, b in zip(evidence[m['name']]['marker_xyz'], m['source_original_xyz']))

    bpy.ops.wm.open_mainfile(filepath=str(SOURCE_BLEND), load_ui=False, use_scripts=False)
    imported = [obj for obj in bpy.data.objects if obj.type == 'MESH' and not obj.hide_render]
    # Blender's OBJ importer does not preserve native XNB root.Visible.
    # Original inventory proves root69 Visible=false; exclude explicitly.
    original = [obj for obj in imported if root_id(obj) != 69]
    assert all(root_id(ob) != 69 for ob in original)
    tree, owner, count = bvh_for(original)
    assert count > 45000

    # Separate restricted wall topology to test whether an authored roof's
    # boundary actually touches existing stone walls and cornices.
    wall_roots = {49, 50, 51, 52, 53, 54, 55, 56, 57}
    wall = [ob for ob in original if root_id(ob) in wall_roots]
    assert wall
    wall_tree, wall_owner, wall_count = bvh_for(wall)
    # Inspect native architectural ground separately from furniture/dressing:
    # the previous preflight chose root119 (table/chair prop) as the "floor"
    # for four spawn markers. Such a root is not collision-ground evidence.
    floor_root_range = set(range(80, 92))
    architectural_floors = [ob for ob in original if root_id(ob) in floor_root_range]
    assert architectural_floors
    floor_tree, floor_owner, floor_face_count = bvh_for(architectural_floors)
    samples = []
    total = collections.Counter()
    for m in marker:
        # Consume the actual native-XNB preflight eye as computed from each
        # locator's original floor Y; the marker Y+1.55 is NOT the eye Y.
        source = Vector(m['source_original_xyz'])
        source_eye = evidence[m['name']]
        eye = Vector(source_eye['source_eye_xyz'])
        assert abs(eye.y - (source_eye['source_original_floor_y'] + 1.6)) < 1e-5
        mat = material_by_root[source_eye['source_floor_root']]
        ground = floor_tree.ray_cast(source + Vector((0, .25, 0)), Vector((0, -1, 0)), 30)
        architectural_ground = None if ground[0] is None else {
            'y': float(ground[0].y), 'root': floor_owner[ground[2]]['root'],
            'distance_down_from_marker_plus_0p25': float(ground[3]),
            'geometric_only_collision_unverified': True,
        }
        sector = collections.Counter()
        misses = []
        hit_roots = collections.Counter()
        for pitch in (0, 10, 25, 45, 65, 85):
            for yaw in range(0, 360, 10):
                ya = math.radians(yaw)
                pi = math.radians(pitch)
                direction = Vector((math.sin(ya) * math.cos(pi), math.sin(pi), math.cos(ya) * math.cos(pi)))
                hit, normal, face_index, distance = tree.ray_cast(eye, direction, 150)
                if hit is None:
                    sector[str(pitch)] += 1
                    total['miss'] += 1
                    if len(misses) < 12:
                        misses.append([yaw, pitch])
                else:
                    total['hit'] += 1
                    hit_roots[owner[face_index]['root']] += 1
        samples.append({
            'locator': m['name'], 'original_affine_XYZ': list(source), 'source_floor_y': source_eye['source_original_floor_y'],
            'source_floor_root': source_eye['source_floor_root'], 'source_floor_triangle': source_eye['source_floor_triangle'],
            'source_floor_diffuse0': mat.get('diffuse0', {}).get('relative_from_levels_textures'),
            'architectural_roots_80_to_91_downward_geometry_probe': architectural_ground,
            'eye_XYZ_floor_plus_1p6': list(eye),
            'rays_tested': 6 * 36, 'geometry_miss_total': sum(sector.values()),
            'geometry_miss_by_pitch': dict(sector), 'first_miss_angles': misses,
            'source_hit_root_top10': hit_roots.most_common(10),
            'native_opacity_at_eye': 'FAIL_CLOSED_UNVERIFIED',
        })

    edges = load_old_roof()
    edge_data = []
    wall_near_all = []
    allnear = []
    for edge_id, (a, b) in enumerate(edges):
        probe = []
        for index in range(9):
            p = a.lerp(b, index / 8)
            nearest_any = tree.find_nearest(p, 10)
            nearest_wall = wall_tree.find_nearest(p, 10)
            val_any = round(nearest_any[3], 5) if nearest_any[0] is not None else None
            val_wall = round(nearest_wall[3], 5) if nearest_wall[0] is not None else None
            probe.append({'t': index / 8, 'XYZ': list(p), 'nearest_original_triangle_distance': val_any,
                          'nearest_native_stone_wall_distance': val_wall,
                          'nearest_native_wall_root': wall_owner[nearest_wall[2]]['root'] if nearest_wall[0] is not None else None})
            allnear.append(val_any)
            wall_near_all.append(val_wall)
        edge_data.append({'edge': edge_id, 'endpoints_xyz': [list(a), list(b)], 'samples': probe})

    report = {
        'status': 'SOURCE_GEOMETRY_PROBED_NATIVE_MATERIAL_AND_DEPTH_UNVERIFIED',
        'geometry_claim_only': True,
        'source_SHA256': EXPECTED,
        'source_XNB_markers': len(marker),
        'visible_root_mesh_count': len(original), 'visible_faces': count,
        'native_xnb_hidden_root69_excluded_from_render_geometry': True,
        'blender_imported_root69_present_but_not_renderable': any(root_id(ob) == 69 for ob in imported),
        'native_stone_wall_roots': sorted(wall_roots), 'stone_wall_faces': wall_count,
        'architectural_floor_root_range': sorted(floor_root_range), 'architectural_floor_faces': floor_face_count,
        'rays': {'pitch_degrees': [0, 10, 25, 45, 65, 85], 'yaw_step_degrees': 10,
                 'distance': 150, 'per_eye': 216, 'total': total['hit'] + total['miss'],
                 'hit': total['hit'], 'miss': total['miss'], 'eyes': samples},
        'old_two_triangle_roof_boundary': {'status': 'REJECTED_AS_SOURCE_UNSUPPORTED',
             'edge_count': len(edges), 'samples_total': len(allnear),
             'nearest_native_stone_wall_min_distance': min(v for v in wall_near_all if v is not None),
             'sampled_edges': edge_data},
        'no_validated_rim_to_make_new_candidate': True,
        'no_native_shader_pass_or_depth_or_original_texture_alpha_proven': True,
        'candidate_MENC_written': False,
        'limitations': [
            'Ray intersection cannot prove native shader opacity or playable collision.',
            'Projected source geometry is not a closed, source-supported ceiling.',
            'This audit does not triangulate a new roof, create a GPU device, or modify source files.',
            'A passing point clearance cannot establish full moving corridor clearance.',
        ],
    }
    output = HERE / 'source_aperture_audit.json'
    output.write_text(json.dumps(report, ensure_ascii=False, indent=2), encoding='utf8')
    print('R7_WC_S1_AUDIT', len(original), count, len(marker), total['hit'], total['miss'],
          'wallmin', report['old_two_triangle_roof_boundary']['nearest_native_stone_wall_min_distance'])


if __name__ == '__main__':
    main()
