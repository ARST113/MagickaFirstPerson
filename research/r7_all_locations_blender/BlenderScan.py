"""Headless, read-only open-and-inspect scan of the original Blender artifacts.

Use Blender 4.x with --background --factory-startup --python-exit-code 1:
  blender ... --python BlenderScan.py -- --jobs blender_jobs.json --start 0
          --count 12 --out blender_batches/000.jsonl
Source .blend files are only opened; no save/export/packing or rendering.
All JSONL writes remain inside research/r7_all_locations_blender/.
"""
import argparse
import datetime
import json
import math
from pathlib import Path
import sys
import traceback

import bpy

HERE = Path(__file__).resolve().parent


def collect(job):
    path = Path(job['blend_abs'])
    answer = {'index': job['index'], 'scene': job['scene'], 'kind': job['kind'],
              'source_blend': job['blend_rel'], 'blender_open_pass': False,
              'face_count_match_source': None, 'native_visibility_verified': False,
              'native_collision_verified': False, 'native_render_depth_verified': False,
              'game_started': False, 'file_saved': False, 'warnings': [], 'errors': []}
    if not path.is_file():
        answer['errors'].append('BLEND_FILE_MISSING')
        return answer
    try:
        bpy.ops.wm.open_mainfile(filepath=str(path), load_ui=False, use_scripts=False)
        mesh_objects = [o for o in bpy.data.objects if o.type == 'MESH']
        visible_objects = [o for o in mesh_objects if not o.hide_render]
        answer['mesh_object_count'] = len(mesh_objects)
        answer['blender_hide_render_mesh_count'] = len(mesh_objects) - len(visible_objects)
        answer['root_name_mesh_count'] = sum(o.name.startswith('root_') for o in mesh_objects)
        answer['animated_name_mesh_count'] = sum(o.name.startswith('animated_g') for o in mesh_objects)
        answer['faces'] = sum(len(o.data.polygons) for o in mesh_objects)
        answer['vertices'] = sum(len(o.data.vertices) for o in mesh_objects)
        answer['edges'] = sum(len(o.data.edges) for o in mesh_objects)
        answer['loops'] = sum(len(o.data.loops) for o in mesh_objects)
        answer['uv_map_count'] = sum(len(o.data.uv_layers) for o in mesh_objects)
        answer['meshes_with_zero_uv_layers'] = sum(not bool(o.data.uv_layers) for o in mesh_objects)
        answer['polygons_nontriangular'] = sum(sum(len(poly.vertices) != 3 for poly in o.data.polygons) for o in mesh_objects)
        answer['polygons_zero_or_near_zero_area'] = sum(sum((not math.isfinite(poly.area)) or poly.area <= 1e-10 for poly in o.data.polygons) for o in mesh_objects)
        answer['material_slot_count'] = sum(len(o.material_slots) for o in mesh_objects)
        answer['blender_material_count'] = len(bpy.data.materials)
        answer['blender_images_total'] = len(bpy.data.images)
        missing_images = []
        external_file_images = 0
        packed = 0
        for img in bpy.data.images:
            if img.packed_file:
                packed += 1
                continue
            if img.source != 'FILE':
                continue
            external_file_images += 1
            abspath = bpy.path.abspath(img.filepath, library=img.library)
            if not abspath or not Path(abspath).is_file():
                missing_images.append({'name': img.name, 'path': img.filepath})
        answer['external_image_files'] = external_file_images
        answer['packed_images'] = packed
        answer['missing_external_images'] = missing_images[:25]
        answer['missing_external_image_count'] = len(missing_images)
        if missing_images:
            answer['warnings'].append('IMAGE_FILE_REFERENCES_MISSING')
        expected = job.get('expected_faces')
        if expected is not None:
            answer['face_count_match_source'] = int(expected) == answer['faces']
            if not answer['face_count_match_source']:
                answer['errors'].append('SOURCE_FACE_COUNT_CHANGED')
        if answer['faces'] <= 0 and not (job['scene'].startswith('Highlands/') and job['kind'] == 'source_static_only'):
            answer['errors'].append('BLEND_NO_GEOMETRY')
        if job['kind'] == 'reconstructed':
            answer['warnings'].append('AUTHORED_BLENDER_ONLY_NATIVE_RENDER_COLLISION_UNVERIFIED')
        if job['kind'] in ('original', 'textured') and answer['polygons_nontriangular'] != 0:
            answer['warnings'].append('ORIGINAL_SOURCE_NONTRIANGLE_REVIEW_REQUIRED')
        if answer['polygons_zero_or_near_zero_area']:
            answer['warnings'].append('SOURCE_OR_AUTHORED_DEGENERATE_TRIANGLES')
        answer['blender_open_pass'] = len(answer['errors']) == 0
        answer['blender_version'] = bpy.app.version_string
    except BaseException as ex:
        answer['errors'].append(type(ex).__name__ + ': ' + str(ex))
        answer['traceback_tail'] = traceback.format_exc()[-4000:]
    return answer


def main():
    cli = argparse.ArgumentParser()
    cli.add_argument('--jobs', required=True)
    cli.add_argument('--out', required=True)
    cli.add_argument('--start', type=int, required=True)
    cli.add_argument('--count', type=int, required=True)
    args = cli.parse_args(sys.argv[sys.argv.index('--') + 1:])
    job_file = Path(args.jobs).resolve()
    out_file = Path(args.out).resolve()
    assert job_file.parent == HERE and out_file.parent == HERE / 'blender_batches', 'WRITE_OUTSIDE_RESEARCH_FORBIDDEN'
    jobs = json.loads(job_file.read_text(encoding='utf8'))
    assert args.start >= 0 and args.count > 0 and args.start < len(jobs)
    selected = jobs[args.start:args.start + args.count]
    out_file.parent.mkdir(parents=True, exist_ok=True)
    opened = 0
    with out_file.open('w', encoding='utf8') as sink:
        for job in selected:
            report = collect(job)
            sink.write(json.dumps(report, ensure_ascii=False) + '\n')
            sink.flush()
            if report['blender_open_pass']:
                opened += 1
    print('BLENDER_OFFLINE_BATCH start=%d count=%d pass=%d fail=%d' % (args.start, len(selected), opened, len(selected) - opened))


if __name__ == '__main__':
    main()
