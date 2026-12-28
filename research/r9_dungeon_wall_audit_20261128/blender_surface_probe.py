import bpy
from mathutils import Vector

scene = bpy.context.scene
horizontal = []
vertical = []
vertical_by_object = {}
for obj in scene.objects:
    if obj.type != 'MESH':
        continue
    matrix = obj.matrix_world
    rotation = matrix.to_3x3()
    for polygon in obj.data.polygons:
        center = matrix @ polygon.center
        normal = (rotation @ polygon.normal).normalized()
        if abs(normal.y) >= 0.85:
            if polygon.area >= 20.0:
                horizontal.append((polygon.area, center, normal, obj.name, polygon.index))
        elif abs(normal.y) <= 0.35:
            points = [matrix @ obj.data.vertices[index].co for index in polygon.vertices]
            minimum = Vector((min(p.x for p in points), min(p.y for p in points), min(p.z for p in points)))
            maximum = Vector((max(p.x for p in points), max(p.y for p in points), max(p.z for p in points)))
            vertical.append((polygon.area, center, normal, obj.name, polygon.index, minimum, maximum))
            aggregate = vertical_by_object.setdefault(obj.name, {'area': 0.0, 'faces': 0, 'minimum': minimum.copy(), 'maximum': maximum.copy()})
            aggregate['area'] += polygon.area
            aggregate['faces'] += 1
            for axis in range(3):
                aggregate['minimum'][axis] = min(aggregate['minimum'][axis], minimum[axis])
                aggregate['maximum'][axis] = max(aggregate['maximum'][axis], maximum[axis])

print(f'HORIZONTAL_SURFACES={len(horizontal)} VERTICAL_SURFACES={len(vertical)}', flush=True)
for area, center, normal, name, index in sorted(horizontal, key=lambda item: item[0], reverse=True)[:40]:
    print(
        f'HORIZONTAL AREA={area:.3f} CENTER={center.x:.3f},{center.y:.3f},{center.z:.3f} '
        f'NORMAL={normal.x:.3f},{normal.y:.3f},{normal.z:.3f} OBJECT={name} FACE={index}',
        flush=True,
    )
for name, aggregate in sorted(vertical_by_object.items(), key=lambda item: item[1]['area'], reverse=True):
    minimum = aggregate['minimum']
    maximum = aggregate['maximum']
    print(
        f'VERTICAL_OBJECT AREA={aggregate["area"]:.3f} FACES={aggregate["faces"]} '
        f'MIN={minimum.x:.3f},{minimum.y:.3f},{minimum.z:.3f} '
        f'MAX={maximum.x:.3f},{maximum.y:.3f},{maximum.z:.3f} OBJECT={name}',
        flush=True,
    )
