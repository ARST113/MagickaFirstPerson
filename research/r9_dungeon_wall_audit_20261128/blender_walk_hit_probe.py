import bpy
import os
import re
from pathlib import Path
from mathutils import Vector

root = Path('D:/SteamLibrary/steamapps/common/Magicka/FirstPersonMod/research/r9_dungeon_wall_audit_20261128')
log_path = root / os.environ.get('WALK_LOG_NAME', 'blender_walkthrough_wc_s3.out')
log = log_path.read_text(encoding='utf-8')
waypoints = {}
captures = {}
for line in log.splitlines():
    match = re.match(r'WALK_WAYPOINT_(\d+)=([^ ]+)', line)
    if match:
        waypoints[int(match.group(1))] = Vector(tuple(float(value) for value in match.group(2).split(',')))
    match = re.match(r'WALK_CAPTURE_(\d+)=.* WALK_CAMERA=([^ ]+) WALK_LOOK=([^ ]+) WALK_HIT=([^ ]+)', line)
    if match:
        captures[int(match.group(1))] = (
            Vector(tuple(float(value) for value in match.group(2).split(','))),
            Vector(tuple(float(value) for value in match.group(3).split(','))).normalized(),
            float(match.group(4)),
        )

scene = bpy.context.scene
depsgraph = bpy.context.evaluated_depsgraph_get()

def texture_names(material):
    if material is None or material.use_nodes is False:
        return []
    names = []
    for node in material.node_tree.nodes:
        if node.type != 'TEX_IMAGE':
            continue
        image = getattr(node, 'image', None)
        names.append(image.name if image is not None else '<missing-image>')
    return sorted(set(names))

def describe(label, origin, direction):
    hit = scene.ray_cast(depsgraph, origin, direction, distance=80.0)
    print(f'{label}_HIT={int(hit[0])}', flush=True)
    if not hit[0]:
        return
    location, normal, face_index, obj, matrix = hit[1:]
    material = obj.data.materials[obj.data.polygons[face_index].material_index] if obj.data.materials else None
    polygon = obj.data.polygons[face_index]
    uv_values = []
    for loop_index in polygon.loop_indices:
        uv_layer = obj.data.uv_layers.active
        if uv_layer is not None:
            uv = uv_layer.data[loop_index].uv
            uv_values.append((round(uv.x, 5), round(uv.y, 5)))
    uv_span = 0.0
    if uv_values:
        xs = [item[0] for item in uv_values]
        ys = [item[1] for item in uv_values]
        uv_span = (max(xs) - min(xs)) * (max(ys) - min(ys))
    print(
        f'{label}_OBJECT={obj.name} FACE={face_index} '
        f'LOCATION={location.x:.4f},{location.y:.4f},{location.z:.4f} '
        f'NORMAL={normal.x:.4f},{normal.y:.4f},{normal.z:.4f} '
        f'MATERIAL={material.name if material else "<none>"} '
        f'TEXTURES={",".join(texture_names(material)) or "<none>"} '
        f'UV_SPAN={uv_span:.6f}',
        flush=True,
    )

def describe_layers(label, origin, direction):
    current = origin.copy()
    for depth in range(8):
        hit = scene.ray_cast(depsgraph, current, direction, distance=80.0)
        if not hit[0]:
            break
        location, normal, face_index, obj, matrix = hit[1:]
        material = obj.data.materials[obj.data.polygons[face_index].material_index] if obj.data.materials else None
        print(
            f'{label}_LAYER_{depth:02d} DISTANCE={(location-origin).length:.4f} '
            f'OBJECT={obj.name} FACE={face_index} '
            f'MATERIAL={material.name if material else "<none>"} '
            f'TEXTURES={",".join(texture_names(material)) or "<none>"}',
            flush=True,
        )
        current = location + direction * 0.01

for index in sorted(captures):
    origin, forward, expected_distance = captures[index]
    describe(f'LOOK_{index:02d}', origin, forward)
    describe_layers(f'LOOK_{index:02d}', origin, forward)
    describe(f'FLOOR_{index:02d}', origin + Vector((0.0, 0.1, 0.0)), Vector((0.0, -1.0, 0.0)))
    describe(f'CEILING_{index:02d}', origin, Vector((0.0, 1.0, 0.0)))
