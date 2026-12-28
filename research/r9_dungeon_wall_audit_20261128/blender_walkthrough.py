import bpy
import math
import os
import time
from collections import deque
from mathutils import Vector

scene = bpy.context.scene
depsgraph = bpy.context.evaluated_depsgraph_get()
capture_prefix = os.environ.get('WALK_CAPTURE_PREFIX', 'walk_wc_s3')
native_start = os.environ.get('WALK_NATIVE_START')
native_end = os.environ.get('WALK_NATIVE_END')
validate_only = os.environ.get('WALK_VALIDATE_ONLY') == '1'
eye_height = 1.65
view_pitch = float(os.environ.get('WALK_PITCH', '0.0'))
down = Vector((0.0, -1.0, 0.0))
up = Vector((0.0, 1.0, 0.0))
body_directions = [
    Vector((1.0, 0.0, 0.0)),
    Vector((-1.0, 0.0, 0.0)),
    Vector((0.0, 0.0, 1.0)),
    Vector((0.0, 0.0, -1.0)),
    Vector((0.70710678, 0.0, 0.70710678)),
    Vector((-0.70710678, 0.0, -0.70710678)),
    Vector((0.70710678, 0.0, -0.70710678)),
    Vector((-0.70710678, 0.0, 0.70710678)),
]


def vector_arg(name):
    parts = [float(value) for value in os.environ[name].split(',')]
    if len(parts) != 3:
        raise ValueError(name)
    return Vector(parts)


def ray(origin, direction, distance):
    return scene.ray_cast(depsgraph, origin, direction, distance=distance)


def body_clear(eye):
    for height in (0.35, 1.1):
        for direction in body_directions:
            hit = ray(eye + Vector((0.0, height, 0.0)), direction, 0.32)
            if hit[0] and (hit[1] - eye).length < 0.29:
                return False
    return True


def snap_floor(position, expected_obj=None, expected_face=None):
    ray_offset = 0.15 if expected_obj is not None else 2.15
    hit = ray(position + Vector((0.0, ray_offset, 0.0)), down, 12.0)
    if not hit[0] or abs(hit[2].y) < 0.65:
        return None
    if abs(hit[1].y - position.y) > 2.0:
        return None
    if expected_obj is not None:
        if hit[4].name != expected_obj or hit[3] != expected_face:
            return None
        if abs(hit[1].y - position.y) > 0.45:
            return None
    eye = Vector((position.x, hit[1].y + eye_height, position.z))
    ceiling = ray(eye, up, 8.0)
    if ceiling[0] and ceiling[1].y - eye.y < 2.1:
        return None
    if not body_clear(eye):
        return None
    return {
        'floor': hit[1].copy(),
        'eye': eye,
        'object': hit[4].name,
        'face': hit[3],
    }


def spatial_key(position, size):
    return (
        math.floor(position.x / size),
        math.floor(position.y / size),
        math.floor(position.z / size),
    )


def deduplicate(items, size=0.65):
    bins = {}
    result = []
    for item in sorted(items, key=lambda value: value.get('area', 0.0), reverse=True):
        key = spatial_key(item['eye'], size)
        duplicate = False
        for dx in (-1, 0, 1):
            for dy in (-1, 0, 1):
                for dz in (-1, 0, 1):
                    for other in bins.get((key[0] + dx, key[1] + dy, key[2] + dz), []):
                        if (other['eye'] - item['eye']).length < size:
                            duplicate = True
                            break
                    if duplicate:
                        break
                if duplicate:
                    break
            if duplicate:
                break
        if not duplicate:
            bins.setdefault(key, []).append(item)
            result.append(item)
    return result


def clear_segment(start_eye, end_eye):
    delta = end_eye - start_eye
    distance = delta.length
    if distance < 0.05:
        return True
    direction = delta / distance
    obstruction = ray(start_eye + direction * 0.2, direction, max(0.01, distance - 0.4))
    if obstruction[0]:
        return False
    samples = max(2, int(math.ceil(distance / 0.55)))
    for index in range(1, samples):
        amount = index / samples
        eye = start_eye.lerp(end_eye, amount)
        floor = ray(eye + Vector((0.0, 0.12, 0.0)), down, 3.0)
        if not floor[0] or abs(floor[2].y) < 0.65:
            return False
        if abs((floor[1].y + eye_height) - eye.y) > 0.65:
            return False
        ceiling = ray(eye, up, 5.0)
        if ceiling[0] and ceiling[1].y - eye.y < 2.05:
            return False
        if not body_clear(eye):
            return False
    return True


def nearest_node(nodes, position, horizontal_only=False):
    def distance(item):
        delta = item['eye'] - position
        return math.hypot(delta.x, delta.z) if horizontal_only else delta.length
    return min(range(len(nodes)), key=lambda index: distance(nodes[index]))


def build_native_route():
    start_marker = vector_arg('WALK_NATIVE_START')
    end_marker = vector_arg('WALK_NATIVE_END')
    start = snap_floor(start_marker)
    if start is None:
        raise RuntimeError('Native start marker has no usable floor')
    candidates = []
    for obj in scene.objects:
        if obj.type != 'MESH':
            continue
        matrix = obj.matrix_world
        rotation = matrix.to_3x3()
        for polygon in obj.data.polygons:
            if polygon.area < 0.75:
                continue
            center = matrix @ polygon.center
            normal = (rotation @ polygon.normal).normalized()
            if abs(normal.y) < 0.85:
                continue
            sample_positions = [center]
            if polygon.area >= 40.0:
                world_vertices = [matrix @ obj.data.vertices[index].co for index in polygon.vertices]
                minimum_x = min(point.x for point in world_vertices)
                maximum_x = max(point.x for point in world_vertices)
                minimum_z = min(point.z for point in world_vertices)
                maximum_z = max(point.z for point in world_vertices)
                spacing = 3.0
                x = minimum_x + spacing * 0.5
                while x < maximum_x:
                    z = minimum_z + spacing * 0.5
                    while z < maximum_z:
                        sample_positions.append(Vector((x, center.y, z)))
                        z += spacing
                    x += spacing
            for sample_position in sample_positions:
                snapped = snap_floor(sample_position, obj.name, polygon.index)
                if snapped is None:
                    continue
                snapped['area'] = polygon.area
                snapped['source_center'] = center
                candidates.append(snapped)
    nodes = deduplicate(candidates)
    end = snap_floor(end_marker)
    if end is None:
        end = min(
            nodes,
            key=lambda item: math.hypot(
                item['eye'].x - end_marker.x,
                item['eye'].z - end_marker.z,
            ),
        )
        print(
            f'WALK_NATIVE_END_SNAP=nearest_floor '
            f'OFFSET={math.hypot(end["eye"].x-end_marker.x,end["eye"].z-end_marker.z):.3f}',
            flush=True,
        )
    else:
        print('WALK_NATIVE_END_SNAP=exact_marker', flush=True)
    start_candidates = [index for index, node in enumerate(nodes) if abs(node['floor'].y - start['floor'].y) <= 0.5]
    end_candidates = [index for index, node in enumerate(nodes) if abs(node['floor'].y - end['floor'].y) <= 0.5]
    if not start_candidates or not end_candidates:
        raise RuntimeError('No route nodes on the native start/end floor level')
    start_index = min(start_candidates, key=lambda index: (nodes[index]['eye'] - start['eye']).length)
    end_index = min(end_candidates, key=lambda index: (nodes[index]['eye'] - end['eye']).length)
    print(
        f'WALK_NATIVE_START_FLOOR={start["floor"].x:.3f},{start["floor"].y:.3f},{start["floor"].z:.3f} '
        f'OBJECT={start["object"]} FACE={start["face"]}',
        flush=True,
    )
    print(
        f'WALK_NATIVE_END_FLOOR={end["floor"].x:.3f},{end["floor"].y:.3f},{end["floor"].z:.3f} '
        f'OBJECT={end["object"]} FACE={end["face"]}',
        flush=True,
    )
    bins = {}
    cell_size = 6.0
    adjacency = {index: set() for index in range(len(nodes))}
    for index, node in enumerate(nodes):
        key = spatial_key(node['eye'], cell_size)
        for dx in (-1, 0, 1):
            for dy in (-1, 0, 1):
                for dz in (-1, 0, 1):
                    for other, other_position in bins.get((key[0] + dx, key[1] + dy, key[2] + dz), []):
                        if other == index:
                            continue
                        distance = (node['eye'] - other_position).length
                        if distance > 6.0 or abs(node['floor'].y - nodes[other]['floor'].y) > 0.8:
                            continue
                        if clear_segment(other_position, node['eye']):
                            adjacency[index].add(other)
                            adjacency[other].add(index)
        bins.setdefault(key, []).append((index, node['eye']))
    edge_count = sum(len(items) for items in adjacency.values()) // 2
    print(f'WALK_NATIVE_NODES={len(nodes)} WALK_NATIVE_EDGES={edge_count}', flush=True)
    if os.environ.get('WALK_DEBUG') == '1':
        for label, anchor in (('START', start['eye']), ('END', end['eye'])):
            nearest = sorted(range(len(nodes)), key=lambda index: (nodes[index]['eye'] - anchor).length)[:8]
            for index in nearest:
                node = nodes[index]
                print(
                    f'WALK_DEBUG_{label} INDEX={index} EYE={node["eye"].x:.3f},{node["eye"].y:.3f},{node["eye"].z:.3f} '
                    f'FLOOR={node["floor"].x:.3f},{node["floor"].y:.3f},{node["floor"].z:.3f} '
                    f'DEGREE={len(adjacency[index])} OBJECT={node["object"]} FACE={node["face"]}',
                    flush=True,
                )
    parents = {start_index: None}
    queue = deque([start_index])
    while queue and end_index not in parents:
        current = queue.popleft()
        for neighbor in sorted(adjacency[current]):
            if neighbor not in parents:
                parents[neighbor] = current
                queue.append(neighbor)
    if end_index not in parents:
        raise RuntimeError(
            f'No native route: start_component={len(parents)} '
            f'start_offset={(nodes[start_index]["eye"]-start["eye"]).length:.3f} '
            f'end_offset={(nodes[end_index]["eye"]-end["eye"]).length:.3f}'
        )
    route = []
    current = end_index
    while current is not None:
        route.append(current)
        current = parents[current]
    route.reverse()
    positions = [start['eye']]
    positions.extend(nodes[index]['eye'] for index in route)
    if (positions[-1] - end['eye']).length > 0.05:
        positions.append(end['eye'])
    simplified = [positions[0]]
    index = 1
    while index < len(positions) - 1:
        if clear_segment(simplified[-1], positions[index + 1]):
            index += 1
            continue
        simplified.append(positions[index])
        index += 1
    simplified.append(positions[-1])
    print(
        f'WALK_NATIVE_ROUTE_NODES={len(route)} '
        f'WALK_NATIVE_ROUTE_WAYPOINTS={len(simplified)} '
        f'WALK_NATIVE_START_OFFSET={(nodes[start_index]["eye"]-start["eye"]).length:.3f} '
        f'WALK_NATIVE_END_OFFSET={(nodes[end_index]["eye"]-end["eye"]).length:.3f}',
        flush=True,
    )
    return simplified


def build_cluster_route():
    candidates = []
    for obj in scene.objects:
        if obj.type != 'MESH':
            continue
        matrix = obj.matrix_world
        rotation = matrix.to_3x3()
        for polygon in obj.data.polygons:
            if polygon.area < 12.0:
                continue
            center = matrix @ polygon.center
            normal = (rotation @ polygon.normal).normalized()
            if abs(normal.y) < 0.90:
                continue
            candidates.append((center, polygon.area))
    clusters = []
    for center, area in sorted(candidates, key=lambda item: item[1], reverse=True):
        for cluster in clusters:
            delta = center - cluster['center']
            if abs(delta.y) < 1.5 and math.hypot(delta.x, delta.z) < 5.0:
                total = cluster['area'] + area
                cluster['center'] = (cluster['center'] * cluster['area'] + center * area) / total
                cluster['area'] = total
                break
        else:
            clusters.append({'center': center.copy(), 'area': area})
    clusters = [cluster for cluster in clusters if cluster['area'] >= 24.0]
    clusters.sort(key=lambda cluster: cluster['area'], reverse=True)
    clusters = clusters[:24]
    if not clusters:
        raise RuntimeError('No walkable floor clusters found')
    valid = []
    for cluster in clusters:
        position = cluster['center'] + Vector((0.0, 1.65, 0.0))
        floor_hit = ray(position + Vector((0.0, 0.1, 0.0)), down, 2.1)
        if not floor_hit[0]:
            continue
        floor_height = position.y - floor_hit[1].y
        if abs(floor_height - 1.65) > 0.35 or abs(floor_hit[2].y) < 0.75:
            continue
        ceiling_hit = ray(position, up, 6.0)
        if ceiling_hit[0] and (ceiling_hit[1] - position).length < 2.2:
            continue
        valid.append({'center': cluster['center'], 'area': cluster['area'], 'position': position})
    if not valid:
        raise RuntimeError('No validated eye-height floor clusters found')
    adjacency = {index: set() for index in range(len(valid))}
    for left in range(len(valid)):
        for right in range(left + 1, len(valid)):
            start_position = valid[left]['position']
            end_position = valid[right]['position']
            delta = end_position - start_position
            distance = delta.length
            if distance < 1.0 or distance > 42.0:
                continue
            direction = delta / distance
            obstruction = ray(start_position + direction * 0.25, direction, distance=distance - 0.5)
            if not obstruction[0]:
                adjacency[left].add(right)
                adjacency[right].add(left)
    unvisited = set(range(len(valid)))
    components = []
    while unvisited:
        seed = next(iter(unvisited))
        component = {seed}
        stack = [seed]
        unvisited.remove(seed)
        while stack:
            current = stack.pop()
            for neighbor in adjacency[current]:
                if neighbor in unvisited:
                    unvisited.remove(neighbor)
                    component.add(neighbor)
                    stack.append(neighbor)
        components.append(component)
    component = max(components, key=lambda item: (len(item), sum(valid[index]['area'] for index in item)))
    remaining = set(component)
    start = max(remaining, key=lambda index: (len(adjacency[index]), valid[index]['area']))
    ordered = [start]
    remaining.remove(start)
    while remaining:
        connected = [index for index in remaining if index in adjacency[ordered[-1]]]
        if not connected:
            break
        current_position = valid[ordered[-1]]['position']
        nearest = min(connected, key=lambda index: (current_position - valid[index]['position']).length)
        ordered.append(nearest)
        remaining.remove(nearest)
    if len(ordered) < 2:
        ordered = sorted(component, key=lambda index: valid[index]['area'], reverse=True)[:8]
    positions = [valid[index]['position'] for index in ordered]
    print(
        f'WALK_VALIDATED_FLOORS={len(valid)} WALK_COMPONENT={len(component)} '
        f'WALK_CLEAR_EDGES={sum(len(items) for items in adjacency.values()) // 2}',
        flush=True,
    )
    return positions


if native_start and native_end:
    positions = build_native_route()
else:
    positions = build_cluster_route()

if len(positions) < 2:
    raise RuntimeError('Walkthrough requires at least two positions')
for index, position in enumerate(positions):
    print(f'WALK_WAYPOINT_{index:02d}={position.x:.3f},{position.y:.3f},{position.z:.3f}', flush=True)
if validate_only:
    print('WALK_VALIDATION_COMPLETE', flush=True)
else:
    for window in bpy.context.window_manager.windows:
        for area in window.screen.areas:
            if area.type != 'VIEW_3D':
                continue
            space = area.spaces.active
            shading_mode = os.environ.get('WALK_SHADING', 'MATERIAL')
            space.shading.type = shading_mode
            if shading_mode == 'SOLID':
                space.shading.color_type = 'MATERIAL'
                space.shading.show_backface_culling = False
                space.shading.show_shadows = True
                space.shading.show_cavity = True
            else:
                space.shading.use_scene_world = False
                space.shading.use_scene_lights = False
            space.overlay.show_overlays = False
            space.show_gizmo = False
            space.show_region_ui = False
            space.show_region_tool_header = False
            space.lens = 50
            region = next((item for item in area.regions if item.type == 'WINDOW'), None)
            if region is None:
                continue
            view = space.region_3d
            view.view_perspective = 'PERSP'
            view.view_distance = 6.0
            initial_forward = (positions[1] - positions[0]).normalized()

            def set_view(position, forward):
                direction = Vector((forward.x, forward.y + view_pitch, forward.z)).normalized()
                view.view_location = position + direction * 6.0
                view.view_distance = 6.0
                view.view_rotation = direction.to_track_quat('-Z', 'Y')
                for area_to_tag in window.screen.areas:
                    if area_to_tag.type == 'VIEW_3D':
                        area_to_tag.tag_redraw()

            set_view(positions[0], initial_forward)
            print(
                f'WALK_VIEW_ORIGIN={positions[0].x:.3f},{positions[0].y:.3f},{positions[0].z:.3f} '
                f'WALK_VIEW_FORWARD={initial_forward.x:.3f},{initial_forward.y:.3f},{initial_forward.z:.3f}',
                flush=True,
            )
            state = {
                'segment': 0,
                'elapsed': 0.0,
                'holding': True,
                'captured_start': False,
                'last_time': time.monotonic(),
            }
            warmup = float(os.environ.get('WALK_WARMUP', '5.0'))

            def capture(index):
                filepath = (
                    'D:/SteamLibrary/steamapps/common/Magicka/FirstPersonMod/'
                    'research/r9_dungeon_wall_audit_20261128/'
                    f'{capture_prefix}_{index:02d}.png'
                )
                with bpy.context.temp_override(window=window, area=area, region=region):
                    bpy.ops.screen.screenshot(filepath=filepath, check_existing=False)
                camera_matrix = view.view_matrix.inverted()
                actual_origin = camera_matrix.translation
                actual_forward = camera_matrix.to_3x3() @ Vector((0.0, 0.0, -1.0))
                view_hit = ray(actual_origin, actual_forward, 30.0)
                floor_hit = ray(actual_origin, down, 8.0)
                ceiling_hit = ray(actual_origin, up, 12.0)
                look_distance = (view_hit[1] - actual_origin).length if view_hit[0] else -1.0
                floor_distance = (floor_hit[1] - actual_origin).length if floor_hit[0] else -1.0
                ceiling_distance = (ceiling_hit[1] - actual_origin).length if ceiling_hit[0] else -1.0
                object_name = view_hit[4].name if view_hit[0] else '<none>'
                material = None
                if view_hit[0]:
                    mesh = view_hit[4].data
                    if mesh.materials:
                        material = mesh.materials[mesh.polygons[view_hit[3]].material_index]
                material_name = material.name if material else '<none>'
                print(
                    f'WALK_CAPTURE_{index:02d}={filepath} '
                    f'WALK_CAMERA={actual_origin.x:.3f},{actual_origin.y:.3f},{actual_origin.z:.3f} '
                    f'WALK_LOOK={actual_forward.x:.3f},{actual_forward.y:.3f},{actual_forward.z:.3f} '
                    f'WALK_HIT={look_distance:.3f} WALK_OBJECT={object_name} '
                    f'WALK_MATERIAL={material_name} WALK_FLOOR={floor_distance:.3f} '
                    f'WALK_CEILING={ceiling_distance:.3f}',
                    flush=True,
                )
                return None

            def tick():
                now = time.monotonic()
                delta_time = min(now - state['last_time'], 0.5)
                state['last_time'] = now
                if state['holding']:
                    state['elapsed'] += delta_time
                    if state['elapsed'] >= warmup:
                        state['holding'] = False
                        state['elapsed'] = 0.0
                        if not state['captured_start']:
                            state['captured_start'] = True
                            bpy.app.timers.register(lambda: capture(0), first_interval=0.35)
                    return 0.05
                segment = state['segment']
                if segment >= len(positions) - 1:
                    print('WALKTHROUGH_COMPLETE', flush=True)
                    return None
                start_position = positions[segment]
                end_position = positions[segment + 1]
                start_forward = (end_position - start_position).normalized()
                end_forward = start_forward
                if segment + 2 < len(positions):
                    end_forward = (positions[segment + 2] - end_position).normalized()
                else:
                    end_forward = -start_forward
                duration = max(2.5, min(6.0, (end_position - start_position).length / 3.0))
                amount = min(state['elapsed'] / duration, 1.0)
                smooth = amount * amount * (3.0 - 2.0 * amount)
                position = start_position.lerp(end_position, smooth)
                forward = start_forward.lerp(end_forward, smooth).normalized()
                set_view(position, forward)
                state['elapsed'] += delta_time
                if amount >= 1.0:
                    state['segment'] += 1
                    state['elapsed'] = 0.0
                    state['holding'] = True
                    print(f'WALK_SEGMENT_{state["segment"]:02d}', flush=True)
                    bpy.app.timers.register(lambda index=state['segment']: capture(index), first_interval=0.35)
                return 0.05

            bpy.app.timers.register(tick, first_interval=1.0)
