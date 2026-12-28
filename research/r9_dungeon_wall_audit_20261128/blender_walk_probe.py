import bpy
import json
import math
from mathutils import Vector

scene = bpy.context.scene
meshes = [obj for obj in scene.objects if obj.type == 'MESH']
all_points = []
floor_faces = []
horizontal_faces = []
horizontal_y_faces = []
wall_faces = []

for obj in meshes:
    matrix = obj.matrix_world
    for poly in obj.data.polygons:
        if poly.area < 0.5:
            continue
        center = matrix @ poly.center
        normal = (matrix.to_3x3() @ poly.normal).normalized()
        points = [matrix @ obj.data.vertices[i].co for i in poly.vertices]
        all_points.extend(points)
        record = {
            "object": obj.name,
            "area": round(poly.area, 4),
            "center": [round(center.x, 4), round(center.y, 4), round(center.z, 4)],
            "normal": [round(normal.x, 4), round(normal.y, 4), round(normal.z, 4)],
        }
        if abs(normal.z) > 0.95:
            horizontal_faces.append(record)
        if abs(normal.y) > 0.92:
            horizontal_y_faces.append(record)
        if abs(normal.z) > 0.65:
            floor_faces.append(record)
        elif abs(normal.z) < 0.35:
            wall_faces.append(record)

if all_points:
    mins = [min(p[i] for p in all_points) for i in range(3)]
    maxs = [max(p[i] for p in all_points) for i in range(3)]
else:
    mins = maxs = [0.0, 0.0, 0.0]

floor_faces.sort(key=lambda item: item["area"], reverse=True)
horizontal_faces.sort(key=lambda item: item["area"], reverse=True)
horizontal_y_faces.sort(key=lambda item: item["area"], reverse=True)
wall_faces.sort(key=lambda item: item["area"], reverse=True)
print("WALK_PROBE_JSON=" + json.dumps({
    "scene": scene.name,
    "mesh_count": len(meshes),
    "bounds_min": [round(v, 4) for v in mins],
    "bounds_max": [round(v, 4) for v in maxs],
    "horizontal_faces": horizontal_faces[:120],
    "horizontal_y_faces": horizontal_y_faces[:240],
    "floor_faces": floor_faces[:40],
    "wall_faces": wall_faces[:20],
}, ensure_ascii=False))
