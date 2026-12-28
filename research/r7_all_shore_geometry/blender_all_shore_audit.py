"""Offline full-scene topology/provenance audit, run with Blender --background.

Reads each original (already exported) static OBJ in streaming mode. Uses no bpy
mesh import, rendering, source writes, nor Blender save operations; this prevents
root-merging, triangulation, reindexing, Blender auto-weld or OOM on 142 scenes.
The headless Blender Python runtime performs exact original face-index edge
incidence and source SHA comparison. These OBJ edges are RENDER geometry only.
Native Water/Lava are instead independently audited from XNB via .NET2 helper.
"""
import csv
import hashlib
import json
import math
import ntpath
import os
import pathlib
import sys
import time
import traceback
import xml.etree.ElementTree as ET

import bpy


def require(cond, message):
    if not cond:
        raise ValueError(message)


def sha256(path):
    h = hashlib.sha256()
    with open(path, 'rb') as inp:
        for block in iter(lambda: inp.read(1024 * 1024), b''):
            h.update(block)
    return h.hexdigest().upper()


def read_json(path):
    with open(path, 'r', encoding='utf-8-sig') as inp:
        return json.load(inp)


def read_tsv(path):
    with open(path, 'r', encoding='utf-8-sig', newline='') as inp:
        return list(csv.DictReader(inp, delimiter='\t'))


def write_csv(path, rows, columns):
    with open(path, 'w', encoding='utf-8-sig', newline='') as out:
        w = csv.DictWriter(out, fieldnames=columns, extrasaction='ignore')
        w.writeheader()
        w.writerows(rows)


def source_key(path):
    return ntpath.normcase(ntpath.normpath(str(path)))


def parse_obj_topology(path):
    """All faces and edges, per object, in a streaming parser (Blender host).

    Each distinct *vertex index* is kept exactly; coincident vertices/seams are
    not welded. A boundary edge is incident to just one triangle *in one root*.
    That topology does not imply physical void, water or wall/collision safety.
    """
    total_verts = total_vts = faces = obj_count = degenerate = nontri = 0
    boundary_edges = nonmanifold_edges = zero_index = root_faces = root_count = 0
    roots_with_boundaries = roots_with_nonmanifold = 0
    max_vertex_index = 0
    global_bbox = [[float('inf')] * 3, [float('-inf')] * 3]
    edges = {}
    current_root = None

    def flush_root():
        nonlocal edges, boundary_edges, nonmanifold_edges
        nonlocal roots_with_boundaries, roots_with_nonmanifold, root_count
        nonlocal root_faces
        if current_root is None:
            return
        root_count += 1
        b = sum(1 for n in edges.values() if n == 1)
        n = sum(1 for n in edges.values() if n > 2)
        boundary_edges += b
        nonmanifold_edges += n
        roots_with_boundaries += int(b > 0)
        roots_with_nonmanifold += int(n > 0)
        edges.clear()
        root_faces = 0

    with open(path, 'r', encoding='utf-8-sig', newline='') as inp:
        for n, line in enumerate(inp, 1):
            if line.startswith('v '):
                total_verts += 1
                parts = line.split()
                if len(parts) < 4:
                    raise ValueError(f'malformed OBJ vertex {n}')
                p = [float(parts[i]) for i in (1, 2, 3)]
                if not all(math.isfinite(v) for v in p):
                    raise ValueError(f'nonfinite OBJ vertex {n}')
                for axis in range(3):
                    global_bbox[0][axis] = min(global_bbox[0][axis], p[axis])
                    global_bbox[1][axis] = max(global_bbox[1][axis], p[axis])
            elif line.startswith('vt '):
                total_vts += 1
            elif line.startswith('o '):
                flush_root()
                current_root = line[2:].strip()
                obj_count += 1
            elif line.startswith('f '):
                require(current_root is not None, f'OBJ face outside object at line {n}')
                tokens = line.split()[1:]
                if len(tokens) != 3:
                    nontri += 1
                    continue
                tri = []
                for part in tokens:
                    vi = int(part.split('/')[0])
                    if vi <= 0:
                        zero_index += 1
                        raise ValueError(f'nonpositive vertex index line {n}')
                    max_vertex_index = max(max_vertex_index, vi)
                    tri.append(vi)
                if len(set(tri)) != 3:
                    degenerate += 1
                faces += 1
                root_faces += 1
                for a, b in ((tri[0], tri[1]), (tri[1], tri[2]), (tri[2], tri[0])):
                    key = (min(a, b), max(a, b))
                    edges[key] = edges.get(key, 0) + 1
    flush_root()
    require(max_vertex_index <= total_verts, 'OBJ face index exceeds vertex count')
    require(nontri == 0, 'OBJ has non-triangular faces (cannot assert triangle topology)')
    require(obj_count == root_count, 'per-root accounting mismatch')
    return {
        'obj_object_count': obj_count,
        'obj_vertices': total_verts,
        'obj_texture_coordinates': total_vts,
        'obj_triangles': faces,
        'obj_degenerate_index_triangles': degenerate,
        'obj_boundary_edges': boundary_edges,
        'obj_nonmanifold_edges': nonmanifold_edges,
        'obj_roots_with_open_edges': roots_with_boundaries,
        'obj_roots_with_nonmanifold_edges': roots_with_nonmanifold,
        'obj_bounds_xyz': None if total_verts == 0 else global_bbox,
        'obj_mesh_status': 'VALID_SOURCE_INDEX_TOPOLOGY',
    }


def norm_path(root, value):
    path = pathlib.Path(value)
    return path if path.is_absolute() else root / path


def main():
    args = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
    require(len(args) == 4, 'Arguments: project_root native_source.tsv native_water_mesh.tsv output_dir')
    project = pathlib.Path(args[0]).resolve()
    sources_tsv = pathlib.Path(args[1]).resolve()
    water_tsv = pathlib.Path(args[2]).resolve()
    out = pathlib.Path(args[3]).resolve()
    require(out.is_relative_to(project / 'research' / 'r7_all_shore_geometry') if hasattr(out, 'is_relative_to')
            else str(out).lower().startswith(str(project / 'research' / 'r7_all_shore_geometry').lower()),
            'refusing reports outside sole owned r7_all_shore_geometry path')
    out.mkdir(parents=True, exist_ok=True)
    manifest_path = project / 'rebuild_all' / 'output' / 'scene_manifest.json'
    static_obj_root = project / 'rebuild_all' / 'output' / 'geometry_obj'
    report_root = project / 'rebuild_all' / 'output' / 'blender_reports'
    pilot_root = project / 'rebuild_all' / 'exports'
    game_root = project.parent
    levels_root = game_root / 'Content' / 'Levels'
    manifest = read_json(manifest_path)
    source_rows = read_tsv(sources_tsv)
    mesh_rows = read_tsv(water_tsv)
    source_by_key = {source_key(r['xnb_path']): r for r in source_rows}
    mesh_by_key = {}
    for mesh in mesh_rows:
        mesh_by_key.setdefault(source_key(mesh['xnb_path']), []).append(mesh)

    start = time.monotonic()
    scene_rows = []
    instantiated_water_rows = []
    obj_rows = []
    errors = []
    duplicates = set()
    for idx, scene in enumerate(manifest, 1):
        scene_id = scene['scene'].replace('\\', '/')
        require(scene_id not in duplicates, 'duplicate scene XML path: ' + scene_id)
        duplicates.add(scene_id)
        folder = pathlib.Path(scene_id).parent
        stem = pathlib.Path(scene_id).stem
        source_xnb_path = pathlib.Path(scene['model_path'])
        scene_path = levels_root / scene_id
        prior_blender = report_root / folder / (stem + '.json')
        standard_obj = static_obj_root / folder / (stem + '.obj')
        pilot_obj = pilot_root / (stem + '.obj')
        prior = read_json(prior_blender) if prior_blender.exists() else {}
        allowed_pilot = (folder.as_posix().lower() == 'wizardcastle' and stem in ('wc_s1', 'wc_s2'))
        declared_obj = pathlib.Path(prior.get('source_path', '')) if prior.get('source_path') else standard_obj
        if (source_key(declared_obj) == source_key(standard_obj)):
            obj_path = standard_obj
        elif allowed_pilot and source_key(declared_obj) == source_key(pilot_obj):
            obj_path = pilot_obj
        else:
            obj_path = declared_obj
            errors.append(f'{scene_id}: UNTRUSTED_BLENDER_OBJ_LOCATOR={declared_obj}')

        # Historical WizardCastle pilot objects live under rebuild_all/exports;
        # provenance metadata must be selected from the exact same OBJ folder.
        export_json = obj_path.parent / (stem + '.export.json')

        src_key = source_key(source_xnb_path)
        src = source_by_key.get(src_key)
        meshes = mesh_by_key.get(src_key, [])
        xml_indoor = None
        xml_error = ''
        try:
            doc = ET.parse(scene_path)
            xml_indoor = (doc.findtext('./Indoor') or '').strip().lower() == 'true'
            require((doc.findtext('./model') or '').strip() == scene['model'], 'XML model mismatch manifest')
        except Exception as e:
            xml_error = type(e).__name__ + ':' + str(e)
        metadata = read_json(export_json) if export_json.exists() else {}
        source_sha = src['xnb_sha256'].upper() if src is not None else ''
        exporter_sha = str(metadata.get('source_sha256', '')).upper()
        animated_snapshot_t0 = scene_id.lower() == 'highlands/hl_s2.xml'
        source_kind = 'ANIMATED_SOURCE_T0_POSE' if animated_snapshot_t0 else 'STATIC_BITREE'
        xnb_exists = source_xnb_path.is_file()
        source_native_status = src['water_parse_status'] if src is not None else 'MISSING_NATIVE_SCAN'
        obj_exists = obj_path.is_file()
        obj_sha = sha256(obj_path) if obj_exists else ''
        obj_report_sha = str(prior.get('source_obj', {}).get('sha256', '')).upper()
        rendered_sha_match = bool(obj_sha and obj_report_sha and obj_sha == obj_report_sha)
        xnb_export_sha_match = bool(source_sha and exporter_sha and source_sha == exporter_sha)
        obj_topology = {}
        topology_error = ''
        if obj_exists:
            try:
                obj_topology = parse_obj_topology(obj_path)
            except Exception as e:
                topology_error = f'{type(e).__name__}:{e}'
        else:
            topology_error = 'MISSING_OBJ'
        prior_source = prior.get('source_obj', {})
        source_counts_match = bool(obj_topology and
                                   obj_topology['obj_vertices'] == int(prior_source.get('vertex_count', -1)) and
                                   obj_topology['obj_triangles'] == int(prior_source.get('face_count', -1)))
        if animated_snapshot_t0:
            exported_verts = int(metadata.get('vertices', -1))
            exported_faces = int(metadata.get('triangles', -1))
            exported_roots = int(metadata.get('object_count', -1))
            animated_source_pin = (int(metadata.get('source_top_animated_level_parts', -1)) == 4 and
                                   int(metadata.get('source_recursive_animated_parts', -1)) == 16 and
                                   float(metadata.get('animated_pose_time_seconds', -1)) == 0.0 and
                                   metadata.get('obj') == 'hl_s2_animated_v2.obj' and
                                   len(metadata.get('objects', [])) == 15)
        else:
            exported_verts = int(metadata.get('exported_vertices', -1))
            exported_faces = int(metadata.get('exported_triangles', -1))
            exported_roots = int(metadata.get('exported_roots', -1))
            animated_source_pin = True
        exporter_counts_match = bool(obj_topology and animated_source_pin and
                                     obj_topology['obj_vertices'] == exported_verts and
                                     obj_topology['obj_triangles'] == exported_faces and
                                     obj_topology['obj_object_count'] == exported_roots)
        if topology_error or xml_error or not xnb_exists or not rendered_sha_match or not xnb_export_sha_match or not source_counts_match or not exporter_counts_match:
            errors.append(scene_id + ': ' + ';'.join(filter(None, [
                topology_error, xml_error,
                'MISSING_XNB' if not xnb_exists else '',
                'BLENDER_OBJ_SHA_MISMATCH' if not rendered_sha_match else '',
                'EXPORTER_XNB_SHA_MISMATCH' if not xnb_export_sha_match else '',
                'BLENDER_SOURCE_VERTEX_FACE_COUNT_MISMATCH' if not source_counts_match else '',
                'EXPORTER_SOURCE_VERTEX_FACE_ROOT_COUNT_MISMATCH' if not exporter_counts_match else '',
            ])))
        collision_count = sum(m['collision_enabled'].lower() == 'true' for m in meshes)
        mesh_faces = sum(int(m['triangles']) for m in meshes)
        mesh_boundary = sum(int(m['boundary_edges']) for m in meshes)
        row = {
            'scene': scene_id,
            'indoor_xml': xml_indoor,
            'scene_model': scene['model'],
            'source_xnb_path': str(source_xnb_path),
            'source_xnb_sha256': source_sha,
            'source_xnb_exporter_sha256_matches': xnb_export_sha_match,
            'xnb_water_readers_status': source_native_status,
            'native_water_render_meshes': len(meshes),
            'native_WaterMesh_IceMesh_collision_pairs': collision_count,
            'native_water_render_triangles': mesh_faces,
            'native_water_render_boundary_edges': mesh_boundary,
            'native_water_boundary_evidence': ('SOURCE_INDEXED_RENDER_BOUNDARY' if meshes else
                                                'NONE_BY_READER_MANIFEST' if source_native_status == 'NO_NATIVE_WATER_READER_IN_LEVEL_XNB' else
                                                'FAIL_CLOSED_UNKNOWN'),
            'native_levelmodel_collision_slots_defined_by_code': 10,
            'native_levelmodel_collision_per_scene_decoded': False,
            'native_levelmodel_collision_coverage': 'UNVERIFIED_PER_SCENE_SLOTS',
            'obj_path': str(obj_path),
            'obj_sha256': obj_sha,
            'obj_matches_prior_blender_source_sha256': rendered_sha_match,
            'obj_matches_prior_blender_source_counts': source_counts_match,
            'obj_matches_exporter_source_counts': exporter_counts_match,
            'obj_source_kind': source_kind,
            'obj_static_BiTree_only': not animated_snapshot_t0,
            'obj_topology_error': topology_error,
            'scene_xml_error': xml_error,
            **obj_topology,
        }
        row['scene_evidence_status'] = ('VERIFIED_STATIC_AND_NATIVE_WATER' if not topology_error and
                                        not xml_error and rendered_sha_match and xnb_export_sha_match and
                                        source_counts_match and exporter_counts_match and
                                        source_native_status in ('STRICT_WATER_RENDER_AND_COLLISION_FLAG_DECODED',
                                                                 'NO_NATIVE_WATER_READER_IN_LEVEL_XNB')
                                        else 'FAIL_CLOSED_INCOMPLETE')
        scene_rows.append(row)
        obj_rows.append({'scene': scene_id, 'obj_path': str(obj_path), 'obj_sha256': obj_sha, **obj_topology})
        for m in meshes:
            instantiated_water_rows.append({'scene': scene_id, 'indoor_xml': xml_indoor, **m})
        print('BLENDER_SHORE_SCENE', idx, '/', len(manifest), scene_id,
              'status=' + row['scene_evidence_status'], 'water=' + str(len(meshes)),
              'obj_faces=' + str(obj_topology.get('obj_triangles', '?')), flush=True)

    # 23 non-level XML documents are recorded, never mistaken for playable scenes.
    known = set(scene['scene'].replace('\\', '/').lower() for scene in manifest)
    xml_rows = []
    for xml in sorted(levels_root.rglob('*.xml')):
        name = xml.relative_to(levels_root).as_posix()
        kind = 'PLAYABLE_LEVEL_SCENE' if name.lower() in known else 'NON_LEVEL_DIALOG_OR_CUTSCENE_XML'
        xml_rows.append({'xml': name, 'kind': kind, 'sha256': sha256(xml), 'bytes': xml.stat().st_size})

    def total(key):
        return sum(int(r.get(key, 0)) for r in scene_rows)

    fail_rows = [r for r in scene_rows if r['scene_evidence_status'] != 'VERIFIED_STATIC_AND_NATIVE_WATER']
    water_scenes = [r for r in scene_rows if r['native_water_render_meshes'] > 0]
    summary = {
        'schema_version': 1,
        'analysis_mode': 'OFFLINE_HEADLESS_BLENDER_PYTHON_SOURCE_TOPOLOGY_NO_GAME_LAUNCH',
        'blender_version': bpy.app.version_string,
        'scene_manifest_path': str(manifest_path),
        'scene_manifest_sha256': sha256(manifest_path),
        'total_xml': len(xml_rows),
        'playable_scene_xml': len(scene_rows),
        'other_dialog_cutscene_xml': len(xml_rows)-len(scene_rows),
        'unique_model_xnb_paths': len(source_by_key),
        'native_water_render_scene_rows': len(water_scenes),
        'native_water_render_mesh_instances_scene_rows': total('native_water_render_meshes'),
        'native_water_collision_mesh_instances_scene_rows': total('native_WaterMesh_IceMesh_collision_pairs'),
        'unique_native_water_meshes': len(mesh_rows),
        'unique_native_water_collision_pairs': sum(m['collision_enabled'].lower() == 'true' for m in mesh_rows),
        'native_water_triangles_scene_instances': total('native_water_render_triangles'),
        'native_water_boundary_edges_scene_instances': total('native_water_render_boundary_edges'),
        'exported_obj_triangles_total': total('obj_triangles'),
        'static_BiTree_obj_triangles': sum(int(r.get('obj_triangles', 0)) for r in scene_rows
                                           if r['obj_source_kind'] == 'STATIC_BITREE'),
        'animated_T0_obj_triangles': sum(int(r.get('obj_triangles', 0)) for r in scene_rows
                                         if r['obj_source_kind'] == 'ANIMATED_SOURCE_T0_POSE'),
        'static_BiTree_scene_rows': sum(r['obj_source_kind'] == 'STATIC_BITREE' for r in scene_rows),
        'animated_T0_scene_rows': sum(r['obj_source_kind'] == 'ANIMATED_SOURCE_T0_POSE' for r in scene_rows),
        'static_render_obj_index_boundary_edges': total('obj_boundary_edges'),
        'static_render_obj_nonmanifold_edges': total('obj_nonmanifold_edges'),
        'source_xnb_exporter_sha_match_scene_rows': sum(r['source_xnb_exporter_sha256_matches'] for r in scene_rows),
        'obj_prior_blender_sha_match_scene_rows': sum(r['obj_matches_prior_blender_source_sha256'] for r in scene_rows),
        'obj_prior_blender_counts_match_scene_rows': sum(r['obj_matches_prior_blender_source_counts'] for r in scene_rows),
        'obj_exporter_counts_match_scene_rows': sum(r['obj_matches_exporter_source_counts'] for r in scene_rows),
        'verified_scene_rows': len(scene_rows) - len(fail_rows),
        'fail_closed_scene_rows': len(fail_rows),
        'native_levelmodel_collision_mesh_instance_counts_proven': False,
        'native_levelmodel_collision_slots_source_code_only_per_scene': 10,
        'missing_or_failed_detail': errors[:100],
        'seconds_elapsed': round(time.monotonic()-start, 3),
        'interpretation': [
            'Water count and flags are read from original XNB typed RenderDeferredLiquidEffect+Water VBO/IBO schema.',
            'One collision-enabled native Water mesh creates both WaterMesh and IceMesh, mutually filtered by freeze state.',
            '141 static OBJ topology samples visible BiTree render geometry only; Highlands/hl_s2 is native animated T0 pose OBJ.',
            'OBJ open edges retain source vertex indices and can include intentional seams/duplicates.',
            'Per-scene original LevelModel 10 physics collision slots remain UNVERIFIED without full native reader parse.',
            'Blender launched headlessly; streaming topology only; no meshes imported/reexported and no game launched.',
        ],
    }
    columns = list(dict.fromkeys(key for row in scene_rows for key in row))
    for row in scene_rows:
        # JSON-compatible bounds in CSV (avoid Python list repr ambiguity).
        if isinstance(row.get('obj_bounds_xyz'), list):
            row['obj_bounds_xyz'] = json.dumps(row['obj_bounds_xyz'], separators=(',', ':'))
    write_csv(out / 'scene_shore_matrix.csv', scene_rows, columns)
    write_csv(out / 'water_mesh_scene_instances.csv', instantiated_water_rows,
              list(dict.fromkeys(key for row in instantiated_water_rows for key in row)) if instantiated_water_rows else ['scene'])
    write_csv(out / 'all_game_xml_inventory.csv', xml_rows, ['xml', 'kind', 'sha256', 'bytes'])
    write_csv(out / 'obj_topology_full.csv', obj_rows,
              list(dict.fromkeys(key for row in obj_rows for key in row)))
    with open(out / 'summary.json', 'w', encoding='utf-8') as handle:
        json.dump(summary, handle, ensure_ascii=False, indent=2)
        handle.write('\n')
    print('SHORE_MATRIX_SUMMARY', json.dumps(summary, ensure_ascii=False), flush=True)
    if len(scene_rows) != 142 or len(xml_rows) != 165:
        raise RuntimeError('Source inventory changed: update scene manifest/coverage before claiming completeness')
    if fail_rows:
        raise RuntimeError(f'{len(fail_rows)} scene rows failed closed; see summary.json')


if __name__ == '__main__':
    try:
        main()
    except Exception:
        traceback.print_exc()
        sys.exit(2)
