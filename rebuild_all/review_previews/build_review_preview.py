#!/usr/bin/env python3
"""Make an independent Blender copy with REVIEW_REQUIRED supplemental roof geometry.

No source BLEND, OBJ, XNB or installed game file is modified. Y is up in
Magicka; OBJ positions are imported with an identity XYZ transform.

blender -b -t 1 --factory-startup --python build_review_preview.py -- \
    <source.blend> <candidate.obj> <source_report.json> <new_preview.blend> <new_report.json>
"""
import hashlib
import json
import os
import re
import sys
from pathlib import Path

import bpy


def sha(path):
    h = hashlib.sha256()
    with path.open('rb') as fd:
        for part in iter(lambda: fd.read(1024 * 1024), b''):
            h.update(part)
    return h.hexdigest()


def fail(message):
    raise RuntimeError(message)


def require(condition, message):
    if not condition:
        fail(message)


def load_roof(path, expected_hash):
    verts, uv, tris, names, texture = [], [], [], [], ''
    current_obj = None
    source_hash = None
    for line in path.read_text(encoding='utf-8').splitlines():
        s = line.strip()
        if not s:
            continue
        if s.startswith('#'):
            m = re.search(r'original OBJ SHA256=([0-9a-fA-F]{64})', s)
            if m:
                source_hash = m.group(1).lower()
            m = re.search(r'original_diffuse_xnb=([^\s]+)', s)
            if m:
                texture = m.group(1)
            continue
        cmd, _, payload = s.partition(' ')
        if cmd == 'mtllib' or cmd == 'usemtl' or cmd == 'vn':
            continue
        if cmd == 'o':
            require(current_obj is None, 'Multiple candidate objects require separate explicit review')
            current_obj = payload
            require(current_obj.startswith('review_roof_'), 'Untrusted supplemental object name')
        elif cmd == 'v':
            require(len(verts) < 1000, 'Candidate vertex cap exceeded')
            p = list(map(float, payload.split()))
            require(len(p) == 3 and all(abs(c) < 10000 and c == c for c in p), 'Invalid candidate position')
            verts.append(p)
        elif cmd == 'vt':
            p = list(map(float, payload.split()))
            require(len(p) == 2 and all(abs(c) < 10000 and c == c for c in p), 'Invalid candidate UV')
            uv.append(p)
        elif cmd == 'f':
            require(current_obj and len(tris) < 1000, 'No candidate or too many polygons')
            refs = []
            for corner in payload.split():
                parts = corner.split('/')
                require(len(parts) >= 2 and parts[0].isdigit() and parts[1].isdigit(), 'Invalid face index')
                vi, ti = int(parts[0]) - 1, int(parts[1]) - 1
                require(0 <= vi < len(verts) and 0 <= ti < len(uv), 'Face out of bounds')
                refs.append((vi, ti))
            require(len(refs) == 3 and len({r[0] for r in refs}) == 3, 'Not a proper triangle')
            tris.append(refs)
        else:
            fail('Unsupported OBJ instruction: ' + cmd)
    require(source_hash == expected_hash.lower(), 'Candidate OBJ provenance SHA mismatch')
    require(verts and tris and current_obj, 'No valid supplemental mesh')
    return verts, uv, tris, current_obj, texture


def run(argv):
    require(len(argv) == 5, 'Expected source.blend candidate.obj source-report.json output.blend report.json')
    source, roof, source_report, output, report = map(lambda a: Path(a).resolve(), argv)
    safe_dir = Path(__file__).resolve().parent
    for dest in (output, report):
        require(dest.parent == safe_dir, 'New output must be in isolated review_previews directory')
        require(not dest.exists(), 'Refusing to overwrite: ' + str(dest))
    require(output.suffix.lower() == '.blend' and report.suffix.lower() == '.json', 'Unexpected output extension')
    for src in (source, roof, source_report):
        require(src.is_file(), 'Missing source: ' + str(src))
    old_blend_sha, old_obj_sha = sha(source), sha(roof)
    metadata = json.loads(source_report.read_text(encoding='utf-8-sig'))
    require(metadata.get('schema_version') == 2 and metadata.get('status') == 'ok', 'Unvalidated source Blender report')
    expected = metadata.get('source_obj', {}).get('sha256')
    require(isinstance(expected, str) and len(expected) == 64, 'Missing verified original OBJ hash')
    verts, uv, tris, obj_name, tex = load_roof(roof, expected)
    require('REVIEW_REQUIRED' in roof.read_text(encoding='utf-8').splitlines()[1], 'Not a review-only candidate')
    bpy.ops.wm.open_mainfile(filepath=str(source), load_ui=False)
    meshes_before = [o for o in bpy.data.objects if o.type == 'MESH']
    faces_before = sum(len(o.data.polygons) for o in meshes_before)
    require(faces_before == metadata['imported_scene']['mesh_faces'], 'Original BLEND geometry differs from report')
    # By constructing bpy mesh manually there is no Blender OBJ importer axis conversion.
    mesh = bpy.data.meshes.new(obj_name + '_Y_up_mesh')
    mesh.from_pydata(verts, [], [[r[0] for r in tri] for tri in tris])
    mesh.update()
    layer = mesh.uv_layers.new(name='UVMap')
    for polygon, tri in zip(mesh.polygons, tris):
        for loop_index, (_, ti) in zip(polygon.loop_indices, tri):
            layer.data[loop_index].uv = uv[ti]
    obj = bpy.data.objects.new(obj_name + '_REVIEW_REQUIRED', mesh)
    bpy.context.scene.collection.objects.link(obj)
    obj['REVIEW_REQUIRED'] = True
    obj['source_geometry_sha256'] = expected
    obj['candidate_obj_sha256'] = old_obj_sha
    obj['native_diffuse_xnb'] = tex
    # Preserve native material provenance when available; current source
    # materials may themselves be untextured placeholders.
    material = bpy.data.materials.get('xnb_root_0004')
    if material:
        mesh.materials.append(material)
    require(sum(len(o.data.polygons) for o in bpy.data.objects if o.type == 'MESH') == faces_before + len(tris),
            'Unexpected source geometry change during import')
    stage = output.with_name(output.stem + '.new_stage.blend')
    require(not stage.exists(), 'Stale staging output')
    try:
        bpy.ops.wm.save_as_mainfile(filepath=str(stage), compress=True)
        require(stage.exists() and stage.stat().st_size > 1000, 'Preview did not save')
        require(sha(source) == old_blend_sha and sha(roof) == old_obj_sha, 'Source changed during preview')
        os.replace(str(stage), str(output))
        result = dict(status='REVIEW_REQUIRED', installable=False, preview=str(output),
                      preview_sha256=sha(output), original_blend=str(source),
                      original_blend_sha256=old_blend_sha, original_obj_sha256=expected,
                      candidate_obj=str(roof), candidate_sha256=old_obj_sha,
                      object=obj.name, candidate_faces=len(tris), candidate_vertices=len(verts),
                      original_mesh_faces=faces_before, preview_mesh_faces=faces_before + len(tris),
                      native_diffuse_xnb=tex, reused_source_material=material is not None,
                      axis_policy='identity XYZ; original XNA Y-up')
        temp = report.with_suffix('.json.new_stage')
        require(not temp.exists(), 'Stale JSON staging output')
        temp.write_text(json.dumps(result, ensure_ascii=False, indent=2), encoding='utf-8')
        os.replace(str(temp), str(report))
        print('REVIEW_PREVIEW_OK original_faces=%d candidate_faces=%d output=%s' %
              (faces_before, len(tris), output))
    finally:
        if stage.exists():
            stage.unlink()


if __name__ == '__main__':
    try:
        require('--' in sys.argv, 'Missing Blender argument marker')
        run(sys.argv[sys.argv.index('--') + 1:])
    except Exception:
        import traceback
        traceback.print_exc()
        sys.exit(1)
