#!/usr/bin/env python3
"""Source-pinned, non-destructive first-frame visual review of animated hl_s2.

Executed with Blender 4.5 -b -t 1 --factory-startup --python THIS --
  <original hl_s2.blend> <original hl_s2.report.json>
  <XNA animated.export.json>

Only writes a new time-zero visual .blend + JSON in this script's directory.
The native animation is NOT baked: the preview represents first-frame pose.
"""
import hashlib
import json
import os
import sys
import traceback
from pathlib import Path

import bpy


def sha256(path):
    h = hashlib.sha256()
    with path.open('rb') as stream:
        for block in iter(lambda: stream.read(1 << 20), b''):
            h.update(block)
    return h.hexdigest()


def require(ok, why):
    if not ok:
        raise RuntimeError(why)


def main(args):
    require(len(args) == 3, 'Exactly three read-only inputs expected')
    blend, report_path, export_path = (Path(x).resolve() for x in args)
    for path in (blend, report_path, export_path):
        require(path.is_file(), 'Missing input ' + str(path))
    here = Path(__file__).resolve().parent
    output = here / 'Highlands__hl_s2.t0_VISIBILITY_REVIEW.blend'
    report_output = here / 'Highlands__hl_s2.t0_VISIBILITY_REVIEW.json'
    for dest in (output, report_output):
        require(not dest.exists(), 'Refusing to overwrite ' + str(dest))
    report = json.loads(report_path.read_text(encoding='utf-8-sig'))
    export = json.loads(export_path.read_text(encoding='utf-8-sig'))
    require(report['schema_version'] == 2 and report['status'] == 'ok', 'Invalid source Blender report')
    require(int(report['imported_scene']['mesh_faces']) == 48409, 'Source animated triangles changed')
    require(int(report['imported_scene']['mesh_object_count']) == 15, 'Source animated object count changed')
    require(export['source_bi_tree_roots'] == 0 and export['source_recursive_animated_parts'] == 16,
            'Incorrect native animation provenance')
    require(export['position_transform'].find('AnimatedLevelPart.Update local * parent') >= 0,
            'Native first-frame render transform is not verified')
    require(len(export['objects']) == 15, 'Expected 15 real mesh object groups')
    original_sha = sha256(blend)
    meta_sha = sha256(export_path)
    bpy.ops.wm.open_mainfile(filepath=str(blend), load_ui=False)
    objects = {obj.name: obj for obj in bpy.data.objects if obj.type == 'MESH'}
    require(len(objects) == 15, 'Original Blender mesh object count differs')
    status = []
    for item in export['objects']:
        name = item['name'] + ('_visible' if item['visible_in_game'] else '_HIDDEN_IN_XNB')
        require(name in objects, 'Native animated mesh missing ' + name)
        mesh = objects[name]
        require(len(mesh.data.polygons) == item['triangle_count'], 'Native mesh face count mismatch '+name)
        mesh.hide_render = not item['visible_in_game']
        mesh.hide_set(not item['visible_in_game'])
        mesh['native_visible_at_initial_frame'] = bool(item['visible_in_game'])
        mesh['native_source_animated_path'] = item['path']
        status.append({'name': name, 'native_visible_at_t0': bool(item['visible_in_game']),
                       'faces': len(mesh.data.polygons)})
    require(sum(x['faces'] for x in status) == 48409, 'Source faces mutated')
    require(sum(not x['native_visible_at_t0'] for x in status) == 2,
            'Expected exactly two initial hidden native models')
    bpy.context.scene['animated_snapshot_time_seconds'] = 0.0
    bpy.context.scene['note'] = 'Source XNA first-frame pose; animation timeline not reconstructed'
    stage = here / 'Highlands__hl_s2.t0_VISIBILITY_REVIEW.new_stage.blend'
    require(not stage.exists(), 'Stale temporary Blender stage')
    try:
        bpy.ops.wm.save_as_mainfile(filepath=str(stage), compress=True)
        require(stage.is_file() and stage.stat().st_size > 1000, 'Preview save failed')
        require(sha256(blend) == original_sha and sha256(export_path) == meta_sha,
                'Original Blender or source JSON changed concurrently')
        os.replace(stage, output)
        data = {
            'status': 'REVIEW_REQUIRED',
            'scope': 'first frame t=0 only; no animation timelines or gameplay runtime patches',
            'original_blend': str(blend), 'original_blend_sha256': original_sha,
            'source_export_json_sha256': meta_sha,
            'preview': str(output), 'preview_sha256': sha256(output),
            'mesh_faces': 48409, 'mesh_objects': 15,
            'hidden_meshes': [x['name'] for x in status if not x['native_visible_at_t0']],
            'native_object_visibility': status,
            'source_xnb_sha256': export['source_sha256'],
            'axis': 'Magicka source XYZ identity, Y-up',
            'game_files_changed': False,
        }
        stage_json = here / 'Highlands__hl_s2.t0_VISIBILITY_REVIEW.json.new_stage'
        require(not stage_json.exists(), 'Stale temporary JSON stage')
        stage_json.write_text(json.dumps(data, indent=2, ensure_ascii=False), encoding='utf-8')
        os.replace(stage_json, report_output)
        print('HIGHLANDS_T0_REVIEW_OK objects=15 faces=48409 hidden=2, original sha unchanged')
    finally:
        if stage.exists():
            stage.unlink()


if __name__ == '__main__':
    try:
        require('--' in sys.argv, 'Missing Blender -- separator')
        main(sys.argv[sys.argv.index('--') + 1:])
    except Exception:
        traceback.print_exc()
        sys.exit(1)
