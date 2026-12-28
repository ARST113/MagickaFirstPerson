"""Independently imports source-verified native physics OBJ in Blender headless.

Never saves a .blend or writes/edits source OBJ/XNB. Blender is an in-memory QA
consumer. Imported meshes are discarded after each XNB model to bound memory.
"""
import bpy
import csv
import hashlib
import json
import math
import pathlib
import os
import sys
import traceback
from collections import Counter, defaultdict


def require(ok, why):
    if not ok:
        raise ValueError(why)


def digest(path):
    sha = hashlib.sha256()
    with open(path, 'rb') as file:
        for block in iter(lambda: file.read(1024*1024), b''):
            sha.update(block)
    return sha.hexdigest().upper()


def tsv(path):
    with open(path, 'r', encoding='utf-8-sig', newline='') as f:
        return list(csv.DictReader(f, delimiter='\t'))


def native_edge_incidence(obj):
    mesh = obj.data
    incidence = Counter()
    for polygon in mesh.polygons:
        verts = list(polygon.vertices)
        for i, a in enumerate(verts):
            b = verts[(i+1)%len(verts)]
            incidence[(min(a, b), max(a, b))] += 1
    return sum(n==1 for n in incidence.values()), sum(n>2 for n in incidence.values())


def raw_obj_index_inventory(path):
    # Blender's OBJ importer intentionally discards orphan vertices. Track
    # source-declared vertices and source-face-referenced vertices separately.
    # The original native index list is already SHA-pinned by .NET validator.
    vertices = [None]
    groups = {}
    current = None
    with open(path, 'r', encoding='utf-8-sig') as objfile:
        for line in objfile:
            if line.startswith('o '):
                current = line[2:].strip()
                require(current not in groups, 'duplicate source OBJ object name')
                groups[current] = {'declared': 0, 'used': set(), 'faces': 0, 'bounds': None}
            elif line.startswith('v '):
                require(current is not None, 'source OBJ vertex outside physical object')
                xyz = [float(n) for n in line.split()[1:4]]
                require(len(xyz) == 3 and all(math.isfinite(n) for n in xyz), 'invalid source OBJ vertex')
                vertices.append(xyz)
                groups[current]['declared'] += 1
            elif line.startswith('f '):
                require(current is not None, 'source OBJ face outside object')
                tokens = line.split()[1:]
                require(len(tokens) == 3, 'non-triangular source OBJ face')
                for token in tokens:
                    i = int(token.split('/')[0])
                    require(0 < i < len(vertices), 'source OBJ triangle out of bounds')
                    groups[current]['used'].add(i)
                groups[current]['faces'] += 1
    for group in groups.values():
        if group['used']:
            values = [vertices[i] for i in group['used']]
            group['bounds'] = [[min(v[axis] for v in values) for axis in range(3)],
                               [max(v[axis] for v in values) for axis in range(3)]]
    return groups


def cleanup():
    for obj in list(bpy.data.objects):
        bpy.data.objects.remove(obj, do_unlink=True)
    for mesh in list(bpy.data.meshes):
        if mesh.users == 0:
            bpy.data.meshes.remove(mesh)


def main():
    a = sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else []
    require(len(a)==4, 'Usage <project> <verification_with_obj.tsv> <mesh.tsv> <new_output_dir>')
    root = pathlib.Path(a[0]).resolve()
    owned = root / 'research' / 'r8_native_collision_all'
    report = pathlib.Path(a[3]).resolve()
    require(str(report).lower().startswith(str(owned).lower()), 'Output must be in isolated r8 research')
    report.mkdir(parents=True, exist_ok=True)
    rows = tsv(a[1])
    physics = defaultdict(list)
    for m in tsv(a[2]):
        physics[m['xnb_path'].lower()].append(m)
    bad = []
    qa = []
    maximum = int(os.environ.get('R8_BLENDER_TEST_LIMIT', '0'))
    attempted = 0
    for item in rows:
        if item['verification'] != 'PASS_ORIGINAL_BYTES_AND_NATIVE_GEOMETRY':
            continue
        if maximum and attempted >= maximum:
            break
        attempted += 1
        src = item['xnb_path'].lower()
        objpath = pathlib.Path(item['obj_path'])
        original = physics[src]
        expected = {
            ('camera_mesh' if m['mesh_kind']=='LevelModel.CameraMesh' else 'collision_slot_'+m['slot_index']): m
            for m in original if m['present'].lower() == 'true' and int(m['triangles']) > 0
        }
        try:
            require(objpath.is_file(), f'missing source collider OBJ {objpath}')
            require(digest(objpath) == item['obj_sha256'].upper(), f'OBJ SHA mismatch {objpath}')
            raw = raw_obj_index_inventory(objpath)
            require(all(name in raw for name in expected), 'missing source OBJ object from declared XNB geometry')
            cleanup()
            # OBJ source and Magicka coordinate system both use X right,
            # Y up, and Z depth: import without arbitrary vertex reorientation.
            bpy.ops.wm.obj_import(filepath=str(objpath), forward_axis='NEGATIVE_Z', up_axis='Y',
                                  validate_meshes=False)
            meshes = {o.name: o for o in bpy.data.objects if o.type == 'MESH'}
            require(set(meshes) == set(expected),
                    'Imported native object name set differs, expected '+str(sorted(expected))+
                    ' got '+str(sorted(meshes)))
            for name, source in expected.items():
                imported = meshes[name]
                geo = imported.data
                nv, nt = len(geo.vertices), len(geo.polygons)
                native_count = int(source['vertices'])
                # Match native-XNB full vertex count against declared OBJ,
                # and imported vertex count against face-referenced subset.
                # Blender drops orphan/unreferenced vertices on OBJ import.
                referenced_count = len(raw[name]['used'])
                require(raw[name]['declared'] == native_count and raw[name]['faces'] == int(source['triangles']),
                        f'{name}: raw OBJ differs native source vertices/faces')
                require(nv == referenced_count and nt == int(source['triangles']),
                        f'{name}: Blender face/referenced-vertex mismatch: {nv}/{nt} vs {referenced_count}/{source["triangles"]}')
                require(all(len(p.vertices) == 3 for p in geo.polygons), name+': Blender imported non-triangle polygons')
                bounds = [[float('inf')]*3, [float('-inf')]*3]
                for v in geo.vertices:
                    for axis in range(3):
                        p = float(v.co[axis]);require(math.isfinite(p), name+': nonfinite imported vertex')
                        bounds[0][axis] = min(bounds[0][axis], p)
                        bounds[1][axis] = max(bounds[1][axis], p)
                # Native source's full bbox can include orphan vertices.
                # Imported bbox must equal the exact *referenced subset* bbox.
                require(raw[name]['bounds'] is not None, 'referenced geometry unexpectedly empty')
                for axis, char in enumerate('xyz'):
                    require(abs(bounds[0][axis]-raw[name]['bounds'][0][axis]) <= 0.001 and
                            abs(bounds[1][axis]-raw[name]['bounds'][1][axis]) <= 0.001,
                            name+': referenced Y-up XYZ bounds changed by Blender import')
                boundary, nonmanifold = native_edge_incidence(imported)
                require(boundary == int(source['index_boundary_edges']) and
                        nonmanifold == int(source['index_nonmanifold_edges']),
                        name+': Blender topology changed from original index edge incidence')
                qa.append({'xnb_path': item['xnb_path'], 'source_xnb_sha256': item['xnb_sha256'],
                           'obj_sha256': item['obj_sha256'], 'mesh': name,
                           'source_mesh_sha256': source['serialized_mesh_sha256'],
                           'vertices': nv, 'triangles': nt,
                           'source_declared_vertices': native_count,
                           'source_referenced_vertices': referenced_count,
                           'source_unreferenced_vertices': native_count-referenced_count,
                           'boundary_edges': boundary, 'nonmanifold_edges': nonmanifold,
                           'blender_verification': 'SOURCE_TOPOLOGY_MATCH'})
            print('BLENDER_R8_NATIVE_QA', attempted, 'PASS', objpath.name, len(expected), flush=True)
        except Exception as ex:
            bad.append({'xnb_path': item['xnb_path'], 'obj_path': str(objpath),
                        'error': repr(ex)})
            print('BLENDER_R8_NATIVE_QA', attempted, 'FAIL', objpath.name, repr(ex), flush=True)
        finally:
            cleanup()
    summary = {
        'schema_version': 1,
        'blender_version': bpy.app.version_string,
        'blender_mode': 'HEADLESS_BPY_OBJ_IMPORT_IN_MEMORY_NO_SAVE_OR_SOURCE_EDITS',
        'candidate_verified_xnb': sum(r['verification']=='PASS_ORIGINAL_BYTES_AND_NATIVE_GEOMETRY' for r in rows),
        'actually_imported_xnb': attempted,
        'verified_physical_mesh_objects': len(qa),
        'source_unreferenced_vertices_discarded_by_blender': sum(r['source_unreferenced_vertices'] for r in qa),
        'failed_xnb': len(bad),
        'failures': bad,
        'original_native_y_up_xyz_verified': len(bad)==0,
    }
    with open(report/'imported_meshes_verified.csv', 'w', newline='', encoding='utf-8-sig') as f:
        fields=['xnb_path', 'source_xnb_sha256','obj_sha256','mesh','source_mesh_sha256',
                'vertices','triangles','source_declared_vertices','source_referenced_vertices',
                'source_unreferenced_vertices','boundary_edges','nonmanifold_edges','blender_verification']
        writer=csv.DictWriter(f,fieldnames=fields);writer.writeheader();writer.writerows(qa)
    with open(report/'summary.json','w',encoding='utf-8') as f:
        json.dump(summary, f, ensure_ascii=False, indent=2);f.write('\n')
    print('BLENDER_R8_NATIVE_QA_SUMMARY',json.dumps(summary,ensure_ascii=False), flush=True)
    if bad:
        sys.exit(2)


if __name__ == '__main__':
    try:
        main()
    except Exception:
        traceback.print_exc()
        sys.exit(3)
