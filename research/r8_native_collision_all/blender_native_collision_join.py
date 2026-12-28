"""Blender 4.5 headless, immutable XNB/OBJ provenance and Y-up spatial analysis.

The binary LevelModel collision topology is sourced from the independently
compiled, original-XNB-validated NativeLevelCollisionProbe. Blender computes
coordinate-bound overlap and consistency checks from its decoded XYZ bounds;
NO physics or game is executed and no source mesh is generated or modified.
"""
import bpy
import csv
import hashlib
import json
import math
import ntpath
import pathlib
import sys
import traceback
from collections import Counter, defaultdict


def require(cond, message):
    if not cond:
        raise RuntimeError(message)


def read_tsv(path):
    with open(path, 'r', encoding='utf-8-sig', newline='') as inp:
        return list(csv.DictReader(inp, delimiter='\t'))


def read_csv(path):
    with open(path, 'r', encoding='utf-8-sig', newline='') as inp:
        return list(csv.DictReader(inp))


def digest(path):
    h = hashlib.sha256()
    with open(path, 'rb') as inp:
        for block in iter(lambda: inp.read(1024 * 1024), b''):
            h.update(block)
    return h.hexdigest().upper()


def write_csv(path, rows, cols):
    with open(path, 'w', encoding='utf-8-sig', newline='') as out:
        w = csv.DictWriter(out, fieldnames=cols, extrasaction='ignore')
        w.writeheader()
        w.writerows(rows)


def key(path):
    return ntpath.normcase(ntpath.normpath(path))


def boxes_overlap(a, b, xz_eps=0.0, y_eps=0.0):
    """Native Magicka Y-up AABB overlap; not a true collision/visibility test."""
    amin = [float(a[f'min_{s}']) for s in 'xyz']
    amax = [float(a[f'max_{s}']) for s in 'xyz']
    bmin = [float(b[f'min_{s}']) for s in 'xyz']
    bmax = [float(b[f'max_{s}']) for s in 'xyz']
    return all(amin[i] <= bmax[i] + (y_eps if i == 1 else xz_eps)
               and bmin[i] <= amax[i] + (y_eps if i == 1 else xz_eps)
               for i in range(3))


def bounds_finite(row):
    try:
        lo = [float(row[f'min_{s}']) for s in 'xyz']
        hi = [float(row[f'max_{s}']) for s in 'xyz']
        return all(math.isfinite(lo[i]) and math.isfinite(hi[i])
                   and lo[i] <= hi[i] for i in range(3))
    except (TypeError, ValueError, KeyError):
        return False


def main():
    argv = sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else []
    require(len(argv) == 4, 'Usage: <project> <collision_sources.tsv> <collision_meshes.tsv> <r8_results>')
    project = pathlib.Path(argv[0]).resolve()
    original_results = pathlib.Path(argv[3]).resolve()
    owned = project / 'research' / 'r8_native_collision_all'
    require(str(original_results).casefold().startswith(str(owned).casefold()),
            'Reports must stay inside isolated research/r8_native_collision_all')
    original_results.mkdir(parents=True, exist_ok=True)
    manifest_path = project / 'rebuild_all' / 'output' / 'scene_manifest.json'
    manifest = json.loads(manifest_path.read_text(encoding='utf-8-sig'))
    source = read_tsv(argv[1])
    mesh = read_tsv(argv[2])
    water_source = read_tsv(owned.parent / 'r7_all_shore_geometry' / '_bin' / 'sources_all.tsv')
    water_mesh = read_tsv(owned.parent / 'r7_all_shore_geometry' / '_bin' / 'meshes_all.tsv')
    r7_scenes = read_csv(owned.parent / 'r7_all_shore_geometry' / 'results' / 'all142_final_20261110' / 'scene_shore_matrix.csv')

    src = {key(s['xnb_path']): s for s in source}
    water = defaultdict(list)
    for w in water_mesh:
        water[key(w['xnb_path'])].append(w)
    physical = defaultdict(list)
    for m in mesh:
        physical[key(m['xnb_path'])].append(m)
    original_water = {key(w['xnb_path']): w for w in water_source}
    original_scenes = {s['scene'].replace('\\', '/').lower(): s for s in r7_scenes}
    require(len(manifest) == 142 and len(src) == 131 and len(original_scenes) == 142,
            'Source manifest sizes changed; cannot claim full game audit')
    require(len(original_water) == 131, 'r7 original XNB source inventory changed')

    matrix = []
    collider_scene_instances = []
    water_bbox_contacts = []
    problems = []
    checked_phys = 0
    for model in manifest:
        name = model['scene'].replace('\\', '/')
        k = key(model['model_path'])
        x = src.get(k)
        r7 = original_scenes.get(name.lower())
        ws = water.get(k, [])
        ms = physical.get(k, [])
        if x is None or r7 is None:
            problems.append(f'{name}: XNB or r7 scene missing')
            continue
        source_same = (x['xnb_sha256'].upper() == r7['source_xnb_sha256'].upper()
                       == original_water[k]['xnb_sha256'].upper())
        exact = x['status'] in ('EXACT_10_SLOT_CAMERA_NAV_AND_SHARED_TO_EOF_ZERO_FORCEFIELDS',
                                'EXACT_SEQUENTIAL_LEVELMODEL_TO_EOF')
        slots = [m for m in ms if m['mesh_kind'] == 'LevelModel.CollisionSkin']
        cameras = [m for m in ms if m['mesh_kind'] == 'LevelModel.CameraMesh']
        valid_slot_numbers = sorted(int(m['slot_index']) for m in slots) == list(range(10))
        valid_camera = len(cameras) == 1 and cameras[0]['slot_index'] == '10'
        validated = source_same and exact and valid_slot_numbers and valid_camera
        if validated:
            checked_phys += 1
            require(all(m['xnb_sha256'].upper() == x['xnb_sha256'].upper() for m in ms),
                    'Source XNB mismatch in native collider row: '+name)
            require(all(int(m['triangles']) >= 0 and int(m['vertices']) >= 0 and
                        int(m['index_boundary_edges']) <= 3*int(m['triangles']) and
                        int(m['index_nonmanifold_edges']) <= 3*int(m['triangles'])
                        for m in ms), 'Invalid decoded physical mesh topology: '+name)
            require(all(bounds_finite(m) for m in ms if m['present'].lower() == 'true' and int(m['triangles']) > 0),
                    'Invalid decoded native Y-up XYZ AABB: '+name)
            require(sum(m['present'].lower() == 'true' for m in slots)
                    == int(x['present_collision_slots']), 'Present slot count mismatch: '+name)
            for m in ms:
                collider_scene_instances.append({'scene': name, 'indoor': model['indoor'], **m})
        else:
            reason = f'{name}: {x["status"]}; evidence_sha_match={source_same}; slots={len(slots)}; cameras={len(cameras)}'
            problems.append(reason)

        active = [m for m in slots if m['present'].lower() == 'true' and int(m['triangles']) > 0] if validated else []
        with_water = sum(w['collision_enabled'].lower() == 'true' for w in ws)
        overlap_total = 0
        overlap_water_distinct = set()
        if validated:
            for w in ws:
                for c in active:
                    if boxes_overlap(w,c):
                        overlap_total += 1
                        overlap_water_distinct.add(w['water_index'])
                        water_bbox_contacts.append({
                            'scene': name, 'water_index': w['water_index'],
                            'water_xnb_sha256': w['xnb_sha256'],
                            'water_collision_enabled': w['collision_enabled'],
                            'water_boundary_edges': w['boundary_edges'],
                            'levelmodel_slot_index': c['slot_index'],
                            'collision_mesh_sha256': c['serialized_mesh_sha256'],
                            'collision_triangles': c['triangles'],
                            'comparison': 'RAW_NATIVE_XYZ_Y_UP_AABB_OVERLAP_ONLY',
                            'water_bbox_xyz': json.dumps([[float(w[f'min_{i}']) for i in 'xyz'],
                                                          [float(w[f'max_{i}']) for i in 'xyz']]),
                            'collision_bbox_xyz': json.dumps([[float(c[f'min_{i}']) for i in 'xyz'],
                                                              [float(c[f'max_{i}']) for i in 'xyz']]),
                        })
        row = {
            'scene': name,
            'indoor': model['indoor'],
            'model': model['model'],
            'model_xnb_path': model['model_path'],
            'original_xnb_sha256': x['xnb_sha256'],
            'r7_original_xnb_sha256_matches': source_same,
            'physical_parse_status': x['status'],
            'physical_error': x['error'],
            'levelmodel_10_source_slots_verified': validated,
            'levelmodel_nonempty_collision_slots': sum(m['present'].lower()=='true' for m in slots) if validated else '',
            'levelmodel_collision_triangles': sum(int(m['triangles']) for m in active) if validated else '',
            'levelmodel_collision_boundary_edges': sum(int(m['index_boundary_edges']) for m in active) if validated else '',
            'camera_mesh_present': cameras[0]['present'] if validated else '',
            'camera_mesh_triangles': cameras[0]['triangles'] if validated else '',
            'camera_mesh_boundary_edges': cameras[0]['index_boundary_edges'] if validated else '',
            'levelmodel_nav_vertices': x['nav_vertices'] if validated else '',
            'levelmodel_nav_triangles': x['nav_triangles'] if validated else '',
            'water_render_mesh_count_source': len(ws),
            'water_collision_enabled_mesh_count_source': with_water,
            'water_original_render_boundary_edges': sum(int(w['boundary_edges']) for w in ws),
            'levelmodel_vs_water_bbox_overlap_count': overlap_total if validated else '',
            'water_meshes_bbox_intersecting_levelmodel': len(overlap_water_distinct) if validated else '',
            'geometry_coordinates': 'NATIVE_MAGICKA_XYZ_Y_UP_UNTRANSFORMED',
            'spatial_comparison_caveat': 'AABB overlap is only a conservative candidate; not a proven solid wall or water shoreline contact',
            'source_evidence_class': 'FULL_NATIVE_SERIALIZED_PHYSICS_10_PLUS_CAMERA' if validated else 'FAIL_CLOSED_UNVERIFIED',
        }
        matrix.append(row)
        print('BLENDER_R8_SCENE', len(matrix), '/', len(manifest), name,
              'physical=' + row['source_evidence_class'],
              'slots=' + str(row['levelmodel_nonempty_collision_slots']), flush=True)

    require(len(matrix) == 142, 'Not all manifest scenes reached join')
    eligible_xnb = [s for s in source if s['status'] in (
        'EXACT_10_SLOT_CAMERA_NAV_AND_SHARED_TO_EOF_ZERO_FORCEFIELDS',
        'EXACT_SEQUENTIAL_LEVELMODEL_TO_EOF')]
    summary = {
        'schema_version': 1,
        'mode': 'BLENDER_4_5_HEADLESS_NATIVE_PHYSICS_XYZ_Y_UP_AABB_QA_NO_GAME',
        'blender_version': bpy.app.version_string,
        'original_scene_manifest_sha256': digest(manifest_path),
        'r7_water_source_sha256': digest(owned.parent / 'r7_all_shore_geometry' / '_bin' / 'meshes_all.tsv'),
        'source_collision_tsv_sha256': digest(argv[1]),
        'source_collision_mesh_tsv_sha256': digest(argv[2]),
        'scene_rows': len(matrix),
        'unique_source_xnb': len(source),
        'unique_physically_verified_model_xnb': len(eligible_xnb),
        'unique_fail_closed_model_xnb': len(source)-len(eligible_xnb),
        'verified_physical_scene_rows': checked_phys,
        'unverified_physical_scene_rows': len(matrix)-checked_phys,
        'physics_slot_meshes_scene_rows': len([m for m in collider_scene_instances if m['mesh_kind']=='LevelModel.CollisionSkin']),
        'nonempty_collision_slots_scene_rows': sum(int(r['levelmodel_nonempty_collision_slots']) for r in matrix if r['levelmodel_10_source_slots_verified']),
        'physics_triangles_scene_rows': sum(int(r['levelmodel_collision_triangles']) for r in matrix if r['levelmodel_10_source_slots_verified']),
        'water_scene_instances': sum(r['water_render_mesh_count_source'] for r in matrix),
        'native_water_collision_instances': sum(r['water_collision_enabled_mesh_count_source'] for r in matrix),
        'raw_aabb_water_vs_native_collision_candidate_pairs': len(water_bbox_contacts),
        'physical_fail_closed_examples': problems[:100],
        'limitations': [
            'Untyped raw XNB physics is rejected unless ten slots, CameraMesh, triggers, locators, NavMesh and all shared effects consume exact source payload.',
            'Native physics slots are not visible BiTree OBJ; per-scene source SHA is pinned to original XNB and r7.',
            'Water and physics boxes are in original Y-up XYZ; AABB overlap is NOT exact triangle contact or gameplay collider behavior.',
            'Animated liquid meshes may require native scene transforms not captured by raw XNB; water/physics AABB is only a potential geometric candidate.',
            'No game launch, renderer, render preview, physics mutation, source XNB or DLL changes.',
        ],
    }
    write_csv(original_results/'scene_native_collision_matrix_142.csv',matrix,list(matrix[0]))
    write_csv(original_results/'physical_mesh_scene_instances.csv',collider_scene_instances,
              list(collider_scene_instances[0]) if collider_scene_instances else ['scene'])
    write_csv(original_results/'water_to_levelmodel_bbox_candidates.csv',water_bbox_contacts,
              list(water_bbox_contacts[0]) if water_bbox_contacts else ['scene'])
    with open(original_results/'summary.json','w',encoding='utf-8') as f:
        json.dump(summary,f,ensure_ascii=False,indent=2);f.write('\n')
    print('R8_SUMMARY',json.dumps(summary,ensure_ascii=False),flush=True)


if __name__ == '__main__':
    try:
        main()
    except Exception:
        traceback.print_exc()
        sys.exit(2)
