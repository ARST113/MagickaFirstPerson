"""Headless, geometry-preserving Magicka OBJ -> Blender 4.5 import and QA.

Usage:
    blender -b -t 1 --python blender_import.py -- INPUT.obj OUTPUT.blend REPORT.json

Geometry is never altered, capped, sealed, merged, decimated, or re-exported.
The JSON diagnostics indicate possible ceiling openings; no mesh edits are made.
"""

import hashlib
import json
import math
import os
import sys
import tempfile
import traceback
from array import array
from collections import Counter, defaultdict
from pathlib import Path

import bpy
import bmesh
from mathutils import Vector


KEY_SCALE = 10000.0          # 0.0001-world-unit spatial vertex weld, QA only
MAX_BOUNDARY_KEYS = 750000  # protect memory on unusually large XNB levels
MAX_LOOP_REPORT = 200
MAX_OBJECT_REPORT = 10000
MIN_CEILING_AREA = 4.0     # world units squared, heuristic only
MIN_VERTICAL_RIM_RATIO = 0.7
MAX_REPEATED_INDEX_FACE_DETAILS = 10000
# Magicka 1/XNA world coordinates are Y-up. Keep the OBJ world axes EXACTLY
# as exported; Blender's native Z-up viewport convention does not change them.
GAME_UP_AXIS = 1


def finite_vec(values):
    return all(math.isfinite(value) for value in values)


def source_obj_scan(path):
    """Stream source geometry/provenance without loading the OBJ in memory."""
    hasher = hashlib.sha256()
    with path.open("rb") as stream:
        for chunk in iter(lambda: stream.read(1048576), b""):
            hasher.update(chunk)
    result = {
        "sha256": hasher.hexdigest(),
        "vertex_count": 0,
        "uv_coordinate_count": 0,
        "normal_count": 0,
        "face_count": 0,
        "face_corner_count": 0,
        "faces_per_obj": {},
        "repeated_index_degenerate_faces": [],
        "face_corners_with_uv": 0,
        "face_corners_with_normal": 0,
        "material_libraries": [],
        "material_names": [],
        "objects": [],
        "groups": [],
        "bbox_min": [math.inf] * 3,
        "bbox_max": [-math.inf] * 3,
    }
    mtllib = set()
    materials = set()
    objects = set()
    groups = set()
    vertices = array("d")
    vertex_used = bytearray()
    corner_sums = [0.0] * 3
    corner_square_sums = [0.0] * 3
    current_obj = "__implicit__"
    with path.open("r", encoding="utf-8-sig", errors="replace") as stream:
        for lineno, raw in enumerate(stream, 1):
            line = raw.strip()
            if not line or line.startswith("#"):
                continue
            parts = line.split()
            op = parts[0]
            if op == "v":
                if len(parts) < 4:
                    raise ValueError("Invalid OBJ vertex at line %d" % lineno)
                pos = [float(value) for value in parts[1:4]]
                if not finite_vec(pos):
                    raise ValueError("Nonfinite OBJ vertex at line %d" % lineno)
                if len(parts) in (5, 8):
                    w = float(parts[4])
                    if not math.isfinite(w) or abs(w - 1.0) > 1e-8:
                        raise ValueError("OBJ homogeneous vertex w!=1 at line %d" % lineno)
                result["vertex_count"] += 1
                vertices.extend(pos)
                vertex_used.append(0)
                for axis in range(3):
                    result["bbox_min"][axis] = min(result["bbox_min"][axis], pos[axis])
                    result["bbox_max"][axis] = max(result["bbox_max"][axis], pos[axis])
            elif op == "vt":
                result["uv_coordinate_count"] += 1
            elif op == "vn":
                result["normal_count"] += 1
            elif op == "f":
                corners = len(parts) - 1
                if corners < 3:
                    raise ValueError("OBJ face has fewer than 3 corners at line %d" % lineno)
                result["face_count"] += 1
                result["face_corner_count"] += corners
                counts = result["faces_per_obj"]
                counts[current_obj] = counts.get(current_obj, 0) + 1
                face_vertex_indices = []
                face_xyz = []
                for entry in parts[1:]:
                    fields = entry.split("/")
                    if not fields[0]:
                        raise ValueError("Missing OBJ vertex index at line %d" % lineno)
                    index = int(fields[0])
                    if index == 0:
                        raise ValueError("OBJ uses invalid vertex index 0 at line %d" % lineno)
                    if index < 0:
                        index = result["vertex_count"] + index
                    else:
                        index -= 1
                    if index < 0 or index >= result["vertex_count"]:
                        raise ValueError("OBJ face references unknown vertex at line %d" % lineno)
                    vertex_used[index] = 1
                    face_vertex_indices.append(index)
                    face_xyz.append([vertices[index * 3 + axis] for axis in range(3)])
                    if len(fields) > 1 and fields[1]:
                        result["face_corners_with_uv"] += 1
                    if len(fields) > 2 and fields[2]:
                        result["face_corners_with_normal"] += 1
                    for axis in range(3):
                        value = vertices[index * 3 + axis]
                        corner_sums[axis] += value
                        corner_square_sums[axis] += value * value
                if (len(face_vertex_indices) == 3 and
                        len(set(face_vertex_indices)) < 3):
                    # An OBJ triangle with repeated vertex indices is not a
                    # polygon; Blender is allowed to discard that face. Do not
                    # exempt generic near-zero-area or collinear triangles.
                    degenerate_list = result["repeated_index_degenerate_faces"]
                    if len(degenerate_list) >= MAX_REPEATED_INDEX_FACE_DETAILS:
                        raise ValueError("Too many repeated-index face records to audit safely")
                    degenerate_list.append({
                        "source_line": lineno,
                        "source_object": current_obj,
                        "source_face_ordinal_in_object": counts[current_obj],
                        "vertex_indices_obj_1based": [index + 1 for index in face_vertex_indices],
                        "vertex_coordinates": face_xyz,
                        "reason": "same source vertex index occurs more than once in this face",
                    })
            elif op == "mtllib":
                for name in parts[1:]:
                    if name not in mtllib:
                        mtllib.add(name)
                        result["material_libraries"].append(name)
            elif op == "usemtl":
                name = line[len("usemtl"):].strip()
                if name and name not in materials:
                    materials.add(name)
                    result["material_names"].append(name)
            elif op == "o":
                name = line[1:].strip()
                current_obj = name or "__implicit__"
                if name and name not in objects:
                    objects.add(name)
                    result["objects"].append(name)
            elif op == "g":
                name = line[1:].strip()
                if name and name not in groups:
                    groups.add(name)
                    result["groups"].append(name)
    if result["vertex_count"] == 0 or result["face_count"] == 0:
        raise ValueError("OBJ contains no vertices or no faces: " + str(path))
    n_corners = result["face_corner_count"]
    result["source_vertex_indices_unreferenced_by_faces"] = vertex_used.count(0)
    result["face_corner_mean_xyz"] = [value / n_corners for value in corner_sums]
    result["face_corner_mean_square_xyz"] = [value / n_corners for value in corner_square_sums]
    result["material_libraries_found"] = {
        name: (path.parent / name).is_file() for name in result["material_libraries"]
    }
    return result


def qpoint(point):
    return tuple(int(round(float(v) * KEY_SCALE)) for v in point)


def canonical_edge(a, b):
    return (a, b) if a < b else (b, a)


def box_extend(minimum, maximum, point):
    for axis in range(3):
        minimum[axis] = min(minimum[axis], float(point[axis]))
        maximum[axis] = max(maximum[axis], float(point[axis]))


def cycle_trace(start, adjacency, component):
    """Produce one cycle for a degree-2 connected boundary component."""
    if len(component) < 3 or any(len(adjacency[key]) != 2 for key in component):
        return None
    chain = [start]
    visited = {start}
    previous = None
    current = start
    while True:
        neighbors = adjacency[current]
        nxt = neighbors[0] if neighbors[0] != previous else neighbors[1]
        if nxt == start:
            return chain if len(chain) == len(component) else None
        if nxt in visited:
            return None
        chain.append(nxt)
        visited.add(nxt)
        previous, current = current, nxt


def signed_area_2d(vertices):
    return 0.5 * sum(
        vertices[i][0] * vertices[(i + 1) % len(vertices)][1] -
        vertices[(i + 1) % len(vertices)][0] * vertices[i][1]
        for i in range(len(vertices))
    )


def boundary_qa(boundaries, bbox_min, bbox_max, truncated):
    """Weld boundary *diagnostics* across OBJ objects/material splits.

    Only edges with one incident face in their source mesh enter the map.
    Coincident seam edges from separate mesh objects cancel when count == 2.
    Any edge count >=3 is ambiguous and must not be interpreted as a hole.
    """
    if truncated:
        return {
            "analysis_truncated": True,
            "reason": "Boundary edge key safety limit reached; no complete loop claims",
            "max_boundary_keys": MAX_BOUNDARY_KEYS,
            "candidate_count": None,
            "open_edge_count": None,
            "candidate_loops": [],
        }

    exposed = {edge: value for edge, value in boundaries.items() if value[0] == 1}
    duplicate = sum(1 for value in boundaries.values() if value[0] == 2)
    ambiguous = sum(1 for value in boundaries.values() if value[0] >= 3)
    adjacency = defaultdict(list)
    for a, b in exposed:
        adjacency[a].append(b)
        adjacency[b].append(a)

    seen = set()
    candidates = []
    component_count = 0
    closed_cycle_count = 0
    nonloop_components = 0
    for origin in adjacency:
        if origin in seen:
            continue
        component_count += 1
        stack = [origin]
        component = set()
        while stack:
            node = stack.pop()
            if node in component:
                continue
            component.add(node)
            seen.add(node)
            stack.extend(adjacency[node])
        cycle = cycle_trace(origin, adjacency, component)
        if cycle is None:
            nonloop_components += 1
            continue
        closed_cycle_count += 1
        points_xz = [(key[0] / KEY_SCALE, key[2] / KEY_SCALE) for key in cycle]
        area = abs(signed_area_2d(points_xz))
        min_height = min(key[GAME_UP_AXIS] / KEY_SCALE for key in cycle)
        max_height = max(key[GAME_UP_AXIS] / KEY_SCALE for key in cycle)
        perimeter = 0.0
        vertical_rim = 0
        for index, a in enumerate(cycle):
            b = cycle[(index + 1) % len(cycle)]
            delta = [float(a[axis] - b[axis]) / KEY_SCALE for axis in range(3)]
            perimeter += math.sqrt(sum(d * d for d in delta))
            key = canonical_edge(a, b)
            if boundaries[key][1]:
                vertical_rim += 1
        vertical_ratio = vertical_rim / float(len(cycle))
        tolerance_z = max(0.025, min(0.20, 0.01 * math.sqrt(area)))
        approximately_horizontal = max_height - min_height <= tolerance_z
        significant = area >= MIN_CEILING_AREA and perimeter >= 8.0
        potential_ceiling = (
            approximately_horizontal and significant and
            vertical_ratio >= MIN_VERTICAL_RIM_RATIO
        )
        if not potential_ceiling:
            continue
        avg_x = sum(p[0] for p in points_xz) / len(points_xz)
        avg_y = sum(key[GAME_UP_AXIS] / KEY_SCALE for key in cycle) / len(cycle)
        avg_z = sum(p[1] for p in points_xz) / len(points_xz)
        scene_height = max(1e-9, bbox_max[GAME_UP_AXIS] - bbox_min[GAME_UP_AXIS])
        candidates.append({
            "centroid_xyz": [round(avg_x, 5), round(avg_y, 5), round(avg_z, 5)],
            "area_xz_world_units2": round(area, 5),
            "perimeter_world_units": round(perimeter, 5),
            "ring_vertices": len(cycle),
            "height_span_world_units": round(max_height - min_height, 5),
            "height_fraction_of_scene": round((avg_y - bbox_min[GAME_UP_AXIS]) / scene_height, 4),
            "vertical_sidewall_fraction": round(vertical_ratio, 4),
            "confidence": "heuristic: horizontal open loop bordered by vertical faces",
            "bbox_xz": [
                [round(min(point[0] for point in points_xz), 5),
                 round(min(point[1] for point in points_xz), 5)],
                [round(max(point[0] for point in points_xz), 5),
                 round(max(point[1] for point in points_xz), 5)],
            ],
        })

    candidates.sort(key=lambda item: item["area_xz_world_units2"], reverse=True)
    return {
        "analysis_truncated": False,
        "quantization_world_units": 1.0 / KEY_SCALE,
        "up_axis": "Y",
        "horizontal_area_axes": "X,Z",
        "open_edge_count": len(exposed),
        "seam_edge_pairs_cancelled": duplicate,
        "ambiguous_edges_incidence_ge3": ambiguous,
        "boundary_components": component_count,
        "closed_boundary_loops": closed_cycle_count,
        "noncycle_boundary_components": nonloop_components,
        "min_candidate_area_world_units2": MIN_CEILING_AREA,
        "candidate_count": len(candidates),
        "candidate_loops": candidates[:MAX_LOOP_REPORT],
        "candidate_report_truncated": len(candidates) > MAX_LOOP_REPORT,
        "limitations": (
            "A geometric hypothesis only. Open boundaries can also be doors, " 
            "windows, caves, map edges, UV seams, or deliberate portals; " 
            "fully missing roofs without a continuous boundary may be missed. " 
            "No geometry was created or filled."
        ),
    }


def scene_diagnostics(source):
    meshes = [ob for ob in bpy.context.scene.objects if ob.type == "MESH"]
    if not meshes:
        raise ValueError("OBJ import produced no mesh objects")
    if len(meshes) > MAX_OBJECT_REPORT:
        raise ValueError("Unexpected mesh object count exceeds safety limit")

    bbox_min = [math.inf] * 3
    bbox_max = [-math.inf] * 3
    boundaries = {}
    boundary_truncated = False
    objects = []
    scene_faces = 0
    scene_corners = 0
    scene_verts = 0
    scene_edges = 0
    scene_triangles = 0
    scene_boundary_edges = 0
    scene_nonmanifold_edges = 0
    scene_degenerate_faces = 0
    scene_normals = Counter()
    corner_sums = [0.0] * 3
    corner_square_sums = [0.0] * 3

    for ob in sorted(meshes, key=lambda item: item.name):
        mesh = ob.data
        matrix = ob.matrix_world
        normal_matrix = matrix.to_3x3().inverted_safe().transposed()
        local_min = [math.inf] * 3
        local_max = [-math.inf] * 3
        for vertex in mesh.vertices:
            world = matrix @ vertex.co
            if not finite_vec(world):
                raise ValueError("Non-finite imported vertex in " + ob.name)
            box_extend(local_min, local_max, world)
            box_extend(bbox_min, bbox_max, world)
        counts = Counter()
        material_face_counts = Counter()
        for face in mesh.polygons:
            scene_corners += len(face.vertices)
            for vertex_idx in face.vertices:
                corner_world = matrix @ mesh.vertices[vertex_idx].co
                for axis in range(3):
                    value = float(corner_world[axis])
                    corner_sums[axis] += value
                    corner_square_sums[axis] += value * value
            if face.area <= 1e-10:
                scene_degenerate_faces += 1
            normal = normal_matrix @ face.normal
            if normal.length_squared <= 1e-12:
                bucket = "zero"
            elif normal.normalized()[GAME_UP_AXIS] > 0.9:
                bucket = "up"
            elif normal.normalized()[GAME_UP_AXIS] < -0.9:
                bucket = "down"
            else:
                bucket = "side_or_sloped"
            counts[bucket] += 1
            scene_normals[bucket] += 1
            mat_name = (
                mesh.materials[face.material_index].name
                if face.material_index < len(mesh.materials) and
                mesh.materials[face.material_index] is not None
                else "<unassigned>"
            )
            material_face_counts[mat_name] += 1

        bm = bmesh.new()
        try:
            bm.from_mesh(mesh)
            bm.normal_update()
            local_boundaries = 0
            nonmanifold = 0
            wire_edges = 0
            for edge in bm.edges:
                incidence = len(edge.link_faces)
                if incidence == 0:
                    wire_edges += 1
                elif incidence >= 3:
                    nonmanifold += 1
                elif incidence == 1:
                    local_boundaries += 1
                    if boundary_truncated:
                        continue
                    a = qpoint(matrix @ edge.verts[0].co)
                    b = qpoint(matrix @ edge.verts[1].co)
                    if a == b:
                        continue
                    key = canonical_edge(a, b)
                    if key not in boundaries and len(boundaries) >= MAX_BOUNDARY_KEYS:
                        boundary_truncated = True
                        boundaries.clear()
                        continue
                    face_normal = normal_matrix @ edge.link_faces[0].normal
                    sidewall = (
                        face_normal.length_squared > 1e-12 and
                        abs(face_normal.normalized()[GAME_UP_AXIS]) < 0.45
                    )
                    record = boundaries.setdefault(key, [0, 0])
                    record[0] += 1
                    if sidewall:
                        record[1] += 1
        finally:
            bm.free()

        mesh.calc_loop_triangles()
        triangulated = len(mesh.loop_triangles)
        scene_triangles += triangulated
        scene_faces += len(mesh.polygons)
        scene_verts += len(mesh.vertices)
        scene_edges += len(mesh.edges)
        scene_boundary_edges += local_boundaries
        scene_nonmanifold_edges += nonmanifold
        objects.append({
            "name": ob.name,
            "source_mesh_datablock": mesh.name,
            "vertices": len(mesh.vertices),
            "edges": len(mesh.edges),
            "faces": len(mesh.polygons),
            "face_corners": sum(len(face.vertices) for face in mesh.polygons),
            "triangles_after_non_destructive_triangulation": triangulated,
            "boundary_edges_per_object": local_boundaries,
            "nonmanifold_edges_incidence_ge3": nonmanifold,
            "wire_edges": wire_edges,
            "normal_faces": dict(counts),
            "material_face_counts": dict(material_face_counts),
            "uv_layer_names": [layer.name for layer in mesh.uv_layers],
            "world_bbox_min": local_min,
            "world_bbox_max": local_max,
            "world_matrix": [[float(value) for value in row] for row in matrix],
        })

    bbox_error = max(
        abs(bbox_min[axis] - source["bbox_min"][axis]) for axis in range(3)
    )
    bbox_error = max(
        bbox_error,
        *(abs(bbox_max[axis] - source["bbox_max"][axis]) for axis in range(3))
    )
    max_scale = max(1.0, *(abs(x) for x in source["bbox_min"] + source["bbox_max"]))
    coord_tolerance = max(0.0001, max_scale * 1e-6)
    imported_corner_mean = [value / scene_corners for value in corner_sums]
    imported_corner_square_mean = [value / scene_corners for value in corner_square_sums]
    corner_mean_error = max(
        abs(imported_corner_mean[axis] - source["face_corner_mean_xyz"][axis])
        for axis in range(3)
    )
    corner_square_error = max(
        abs(imported_corner_square_mean[axis] - source["face_corner_mean_square_xyz"][axis])
        for axis in range(3)
    )
    corner_second_tolerance = max(0.001, max_scale * max_scale * 2e-6)
    checks = {
        "face_count_identical": scene_faces == source["face_count"],
        "face_corner_count_identical": scene_corners == source["face_corner_count"],
        "world_bbox_matches_source": bbox_error <= coord_tolerance,
        "face_corner_mean_matches_source": corner_mean_error <= coord_tolerance,
        "face_corner_second_moment_matches_source": corner_square_error <= corner_second_tolerance,
        "bounding_box_max_error": bbox_error,
        "bounding_box_tolerance": coord_tolerance,
        "face_corner_mean_error": corner_mean_error,
        "face_corner_second_moment_error": corner_square_error,
        "face_corner_second_moment_tolerance": corner_second_tolerance,
        "source_vertex_count": source["vertex_count"],
        "imported_vertex_count": scene_verts,
        "note": "UV/material seams can duplicate vertices; topology and source/world bounding boxes are invariants.",
    }

    return {
        "mesh_object_count": len(meshes),
        "mesh_vertices": scene_verts,
        "mesh_edges": scene_edges,
        "mesh_faces": scene_faces,
        "mesh_face_corners": scene_corners,
        "face_corner_mean_xyz": imported_corner_mean,
        "face_corner_mean_square_xyz": imported_corner_square_mean,
        "triangles_if_triangulated": scene_triangles,
        "mesh_boundary_edges_per_object_total": scene_boundary_edges,
        "mesh_nonmanifold_edges_per_object_total": scene_nonmanifold_edges,
        "degenerate_face_count": scene_degenerate_faces,
        "face_normal_directions": dict(scene_normals),
        "bbox_min": bbox_min,
        "bbox_max": bbox_max,
        "materials": sorted(material.name for material in bpy.data.materials),
        "checks": checks,
        "boundary": boundary_qa(boundaries, bbox_min, bbox_max, boundary_truncated),
        "mesh_objects": objects,
    }


def preservation_policy(source, scene):
    """Allow exactly the identified repeated-index NONPOLYGON faces to vanish.

    All other topology loss, including arbitrary triangles with zero geometric
    area but three distinct source indices, remains a hard import error.
    """
    checks = scene["checks"]
    common_ok = checks["world_bbox_matches_source"]
    required = (
        "face_count_identical", "face_corner_count_identical",
        "face_corner_mean_matches_source", "face_corner_second_moment_matches_source"
    )
    if common_ok and all(checks[key] for key in required):
        return {
            "classification": "lossless_original_as_imported",
            "source_face_count": source["face_count"],
            "blender_face_count": scene["mesh_faces"],
            "source_repeated_index_degenerate_faces": len(source["repeated_index_degenerate_faces"]),
            "source_degenerate_faces_dropped": 0,
            "confirmed_dropped_face_details": [],
        }

    repeated = source["repeated_index_degenerate_faces"]
    expected_missing_faces = len(repeated)
    expected_missing_corners = sum(len(face["vertex_indices_obj_1based"]) for face in repeated)
    if (not common_ok or not repeated or
        source["face_count"] - scene["mesh_faces"] != expected_missing_faces or
        source["face_corner_count"] - scene["mesh_face_corners"] != expected_missing_corners):
        raise ValueError("Unexpected geometry mismatch; only exactly proven repeated-index faces may be omitted")

    source_counts = source["faces_per_obj"]
    imported_counts = {obj["name"]: obj["faces"] for obj in scene["mesh_objects"]}
    # For exact source-object provenance, no name rewriting or splitting is
    # permitted in this exceptional path.
    if set(source_counts) != set(imported_counts):
        raise ValueError("Cannot confirm degenerate loss by original OBJ object name")
    missing_by_object = Counter(face["source_object"] for face in repeated)
    for name, expected in source_counts.items():
        actual = imported_counts[name]
        if expected - actual != missing_by_object.get(name, 0):
            raise ValueError("Non-degenerate topology loss detected in object " + name)

    source_corner_count = source["face_corner_count"]
    imported_corner_count = scene["mesh_face_corners"]
    face_corner_removed_sums = [0.0] * 3
    face_corner_removed_squares = [0.0] * 3
    for face in repeated:
        for point in face["vertex_coordinates"]:
            for axis in range(3):
                face_corner_removed_sums[axis] += point[axis]
                face_corner_removed_squares[axis] += point[axis] * point[axis]

    remaining_mean = [
        (source["face_corner_mean_xyz"][axis] * source_corner_count -
         face_corner_removed_sums[axis]) / imported_corner_count
        for axis in range(3)
    ]
    remaining_square_mean = [
        (source["face_corner_mean_square_xyz"][axis] * source_corner_count -
         face_corner_removed_squares[axis]) / imported_corner_count
        for axis in range(3)
    ]
    mean_error = max(
        abs(remaining_mean[axis] - scene["face_corner_mean_xyz"][axis])
        for axis in range(3)
    )
    square_error = max(
        abs(remaining_square_mean[axis] - scene["face_corner_mean_square_xyz"][axis])
        for axis in range(3)
    )
    if (mean_error > checks["bounding_box_tolerance"] or
        square_error > checks["face_corner_second_moment_tolerance"]):
        raise ValueError(
            "Blender lost geometry beyond proven source repeated-index triangles: "
            "corrected corner mean error %.9g, square error %.9g" %
            (mean_error, square_error)
        )
    return {
        "classification": "lossless_original_except_nonpolygon_degenerate",
        "source_face_count": source["face_count"],
        "blender_face_count": scene["mesh_faces"],
        "source_face_corners": source_corner_count,
        "blender_face_corners": imported_corner_count,
        "source_repeated_index_degenerate_faces": len(repeated),
        "source_degenerate_faces_dropped": len(repeated),
        "confirmed_dropped_face_details": repeated,
        "corrected_face_corner_mean_error": mean_error,
        "corrected_face_corner_second_moment_error": square_error,
        "note": (
            "Only source faces with repeated vertex INDICES are omitted; "
            "Blender cannot create a polygon with repeated corners. "
            "No other original face omissions are accepted or concealed."
        ),
    }


def arguments():
    if "--" not in sys.argv:
        raise ValueError("Arguments must follow Blender's -- delimiter")
    args = sys.argv[sys.argv.index("--") + 1:]
    if len(args) != 3:
        raise ValueError(
            "Expected: blender -b -t 1 --python blender_import.py -- INPUT.obj OUTPUT.blend REPORT.json"
        )
    source, blend, report = (Path(arg).resolve() for arg in args)
    if source.suffix.lower() != ".obj" or blend.suffix.lower() != ".blend" or report.suffix.lower() != ".json":
        raise ValueError("Required extensions are .obj, .blend, .json")
    if not source.is_file():
        raise FileNotFoundError("Input OBJ does not exist: " + str(source))
    if len({str(path).casefold() for path in (source, blend, report)}) != 3:
        raise ValueError("Input/output paths must be distinct")
    for output in (blend, report):
        if output.exists():
            raise FileExistsError("Refusing to overwrite existing artifact: " + str(output))
        if not output.parent.is_dir():
            raise FileNotFoundError("Output parent directory must exist: " + str(output.parent))
    return source, blend, report


def write_json(path, data):
    with path.open("w", encoding="utf-8") as stream:
        json.dump(data, stream, indent=2, ensure_ascii=False, allow_nan=False)
        stream.write("\n")


def run():
    source, blend, report = arguments()
    summary = {
        "schema_version": 2,
        "status": "failed",
        "source_path": str(source),
        "blend_path": str(blend),
        "report_path": str(report),
        "blender_version": bpy.app.version_string,
        "axis_policy": "Magicka native Y-up OBJ XYZ kept as Blender XYZ identity; diagnostics use Y height and XZ area",
        "geometry_edit_policy": "none: no fill, weld, normal flip, decimation, remesh or triangulation",
    }
    try:
        summary["source_obj"] = source_obj_scan(source)
        bpy.ops.wm.read_factory_settings(use_empty=True)
        bpy.ops.wm.obj_import(
            filepath=str(source),
            forward_axis="Y",
            up_axis="Z",
            global_scale=1.0,
            use_split_objects=True,
            use_split_groups=False,
            validate_meshes=False,
        )
        summary["imported_scene"] = scene_diagnostics(summary["source_obj"])
        summary["geometry_preservation"] = preservation_policy(
            summary["source_obj"], summary["imported_scene"]
        )
        if summary["source_obj"]["face_corners_with_uv"] and not any(
            obj["uv_layer_names"] for obj in summary["imported_scene"]["mesh_objects"]
        ):
            raise ValueError("OBJ contains UV coordinates but imported meshes have no UV layers")

        # This .blend is staged in a temporary directory before it is moved to
        # the final destination. Keep image texture paths absolute so staging
        # does not silently break MTL image references on relocation. Geometry
        # and external image bytes remain untouched.
        for image in bpy.data.images:
            if image.source == "FILE" and image.filepath:
                image.filepath = str(Path(bpy.path.abspath(image.filepath)).resolve())
        bpy.context.preferences.filepaths.use_relative_paths = False
        summary["external_image_paths"] = [
            {
                "image": image.name,
                "filepath": image.filepath,
                "file_exists": Path(image.filepath).is_file(),
            }
            for image in bpy.data.images if image.source == "FILE" and image.filepath
        ]

        with tempfile.TemporaryDirectory(prefix=".blender_import_", dir=str(blend.parent)) as folder:
            stage_blend = Path(folder) / "stage.blend"
            stage_report = Path(folder) / "stage.json"
            result = bpy.ops.wm.save_as_mainfile(
                filepath=str(stage_blend), check_existing=False, relative_remap=False
            )
            if "FINISHED" not in result or not stage_blend.is_file():
                raise RuntimeError("Blender did not save the staged blend")
            summary["status"] = "ok"
            summary["output_blend_bytes"] = stage_blend.stat().st_size
            write_json(stage_report, summary)
            if blend.exists() or report.exists():
                raise FileExistsError("Another process created a destination during import")
            os.replace(str(stage_blend), str(blend))
            try:
                os.replace(str(stage_report), str(report))
            except Exception:
                blend.unlink()  # only the fresh file made by this process
                raise
        print("BLENDER_IMPORT_OK", str(blend), str(report), flush=True)
    except Exception as error:
        summary["error"] = "%s: %s" % (type(error).__name__, error)
        summary["traceback"] = traceback.format_exc(limit=12)
        try:
            if not report.exists():
                write_json(report, summary)
        except Exception:
            traceback.print_exc()
        raise


if __name__ == "__main__":
    try:
        run()
    except Exception:
        traceback.print_exc()
        sys.exit(1)
