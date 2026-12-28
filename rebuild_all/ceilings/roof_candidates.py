#!/usr/bin/env python3
"""Conservative, read-only XNA-XYZ Magicka roof hypothesis extractor.

Run with Blender 4.5 -b -t 1 --python roof_candidates.py -- [arguments].
Only writes NEW manifests/OBJ/MTL under this script's own ceilings/ directory.
Never edits or imports the original `.blend`, OBJ, XNB or game files.

A candidate requires a CLOSED contour of actual UPPER WALL RIM edges, a
known structural wall donor, an independently supported lower floor, a clear
roof plane, no nested voids, no graph forks, and no polygon self crossings.
Indoor XML is a necessary, not sufficient, condition. Everything is tagged
REVIEW_REQUIRED. Absence of candidates is correct fail-closed behavior.
"""

import argparse
import collections
import hashlib
import json
import math
import os
import re
import sys
from pathlib import Path


EPS = 1e-8
SCALE = 1000   # 1mm spatial welding *only* in diagnostics
MIN_WALL_DROP = 0.4
MAX_FLAT_EDGE_DY = 0.02
MAX_RIM_SPAN = 0.08
MIN_AREA = 9.0
MAX_AREA = 500.0
MIN_PERIM = 10.0
MAX_PERIM = 160.0
MAX_RING_VERTICES = 256
MAX_FACES = 1_000_000
MAX_VERTICES = 1_000_000
MAX_EDGE_KEYS = 1_800_000
MAX_CANDIDATES = 200
ROOT_RE = re.compile(r"^root_(\d+)_(visible|HIDDEN_IN_XNB)$")
THIS_DIR = Path(__file__).resolve().parent


class InvalidSource(ValueError):
    pass


def reject(ok, why):
    if not ok:
        raise InvalidSource(why)


def digest(path):
    h = hashlib.sha256()
    with path.open("rb") as fh:
        for chunk in iter(lambda: fh.read(1 << 20), b""):
            h.update(chunk)
    return h.hexdigest()


def qpoint(point):
    reject(len(point) == 3 and all(math.isfinite(v) and abs(v) < 1e5 for v in point), "invalid XYZ")
    return tuple(int(round(v * SCALE)) for v in point)


def ukey(a, b):
    return (a, b) if a < b else (b, a)


def pxyz(q):
    return tuple(value / SCALE for value in q)


def cross2(a, b, c):
    return (b[0] - a[0]) * (c[1] - a[1]) - (b[1] - a[1]) * (c[0] - a[0])


def area2(poly):
    return sum(poly[i][0] * poly[(i + 1) % len(poly)][1] -
               poly[(i + 1) % len(poly)][0] * poly[i][1] for i in range(len(poly)))


def on_segment(a, b, p, tolerance=1e-7):
    return abs(cross2(a, b, p)) <= tolerance and (
        min(a[0], b[0]) - tolerance <= p[0] <= max(a[0], b[0]) + tolerance and
        min(a[1], b[1]) - tolerance <= p[1] <= max(a[1], b[1]) + tolerance)


def segment_intersection(a, b, c, d):
    x1 = cross2(a, b, c)
    x2 = cross2(a, b, d)
    y1 = cross2(c, d, a)
    y2 = cross2(c, d, b)
    if (x1 > EPS and x2 < -EPS or x1 < -EPS and x2 > EPS) and (
        y1 > EPS and y2 < -EPS or y1 < -EPS and y2 > EPS):
        return True
    return any((on_segment(a, b, p) for p in (c, d))) or any(
        (on_segment(c, d, p) for p in (a, b)))


def simple(poly):
    if len(poly) < 3 or abs(area2(poly)) < 1e-7:
        return False
    for i in range(len(poly)):
        for j in range(i + 1, len(poly)):
            if j == i + 1 or (i == 0 and j == len(poly) - 1):
                continue
            if segment_intersection(poly[i], poly[(i + 1) % len(poly)],
                                    poly[j], poly[(j + 1) % len(poly)]):
                return False
    return True


def in_polygon(point, polygon):
    """Strict interior, boundary points return False to avoid cap-on-seam."""
    inside = False
    for i, a in enumerate(polygon):
        b = polygon[(i + 1) % len(polygon)]
        if on_segment(a, b, point):
            return False
        if ((a[1] > point[1]) != (b[1] > point[1])):
            x = a[0] + (point[1] - a[1]) * (b[0] - a[0]) / (b[1] - a[1])
            if point[0] < x:
                inside = not inside
    return inside


def triangulate(poly):
    """Deterministic ear clipping for a proven simple planar contour, no holes.

    XZ positive winding produces downward Y normal in XNA XYZ.
    """
    n = len(poly)
    if n < 3 or n > MAX_RING_VERTICES or not simple(poly):
        return None
    nodes = list(range(n))
    if area2(poly) < 0:
        nodes.reverse()
    faces = []
    for _ in range(n * n):
        if len(nodes) == 3:
            faces.append(tuple(nodes))
            return faces
        clipped = False
        for i in range(len(nodes)):
            a, b, c = (nodes[(i - 1) % len(nodes)], nodes[i], nodes[(i + 1) % len(nodes)])
            if cross2(poly[a], poly[b], poly[c]) <= 1e-8:
                continue
            if any(point_in_triangle(poly[k], poly[a], poly[b], poly[c])
                   for k in nodes if k not in (a, b, c)):
                continue
            faces.append((a, b, c))
            nodes.pop(i)
            clipped = True
            break
        if not clipped:
            return None
    return None


def point_in_triangle(p, a, b, c):
    return min(cross2(a, b, p), cross2(b, c, p), cross2(c, a, p)) >= -EPS


def inside_triangle_strict(p, a, b, c):
    return min(cross2(a, b, p), cross2(b, c, p), cross2(c, a, p)) > 1e-7


def donor_map(export):
    roots = {}
    for entry in export.get("roots", []):
        root_id = entry.get("id")
        reject(type(root_id) is int and root_id not in roots, "duplicate/bad source root id")
        texture = next((r.get("xnb_ref", "") for r in entry.get("texture_refs", [])
                        if r.get("role") == "diffuse0"), "")
        texture = texture.replace("\\", "/").lower()
        # Architectural surfaces only. Props, terrain, natural walls, water,
        # decals and stairs are intentionally excluded from roof hypotheses.
        wall_surface = (
            "/textures/surface/structure/stone/wall" in texture or
            "/textures/surface/structure/stone/brick" in texture or
            "/textures/surface/structure/wood/woodboards" in texture or
            "/textures/surface/structure/wall/" in texture
        )
        roots[root_id] = {
            "visible": entry.get("visible_in_game") is True,
            "exported": entry.get("exported") is True,
            "material": entry.get("material"),
            "effect": entry.get("effect"),
            "diffuse_xnb": texture,
            "wall_surface": wall_surface and entry.get("effect") == "RenderDeferredEffect",
            "floor_surface": (
                "/textures/surface/structure/floor/" in texture and
                entry.get("effect") == "RenderDeferredEffect"
            ),
        }
    reject(roots, "no XNB root provenance")
    return roots


def parse_obj(obj_path, export):
    """Read actual XNB-exported XYZ, no Blender axis conversion or UV edits."""
    reject(obj_path.is_file() and obj_path.stat().st_size <= 350 * 1024 * 1024, "OBJ absent or too large")
    roots = donor_map(export)
    vertices = []
    faces = []   # triangle vertex keys, root id, face Y normal, wall_source
    current_root = None
    current_material = None
    seen_root_ids = set()
    groups = 0
    for raw in obj_path.open("r", encoding="utf-8-sig", errors="strict"):
        line = raw.strip()
        if not line or line.startswith("#"):
            continue
        tag, _, payload = line.partition(" ")
        if tag == "v":
            pieces = payload.split()
            reject(len(pieces) == 3 and len(vertices) < MAX_VERTICES, "invalid vertex/too many")
            vertices.append(qpoint(tuple(map(float, pieces))))
        elif tag == "o":
            match = ROOT_RE.fullmatch(payload.strip())
            reject(match is not None, "unexpected OBJ object naming: " + payload[:100])
            current_root = int(match.group(1))
            reject(current_root in roots and current_root not in seen_root_ids, "root missing/duplicate")
            seen_root_ids.add(current_root)
            state = match.group(2)
            reject(state in ("visible", "HIDDEN_IN_XNB"), "unexpected OBJ visibility: " + state)
            reject((state == "visible") == roots[current_root]["visible"], "OBJ visibility differs from XNB metadata")
            current_material = None
            groups += 1
        elif tag == "usemtl":
            reject(current_root is not None and payload == roots[current_root]["material"], "OBJ material provenance mismatch")
            current_material = payload
        elif tag == "f":
            reject(current_root is not None and current_material is not None, "OBJ face missing material/root")
            pieces = payload.split()
            reject(len(pieces) == 3 and len(faces) < MAX_FACES, "nontriangle OBJ or face count overflow")
            ids = []
            for item in pieces:
                value = item.split("/")[0]
                reject(value.isdigit() and int(value) > 0 and int(value) <= len(vertices), "invalid/nonpositive OBJ vertex index")
                ids.append(int(value) - 1)
            pts = tuple(vertices[i] for i in ids)
            # XNB can contain zero-area decoration triangles and duplicated
            # vertex positions; preserve their source face count, then skip
            # degenerates only when building structural evidence below.
            if roots[current_root]["visible"]:
                faces.append((pts, current_root))
        elif tag in ("mtllib", "vt", "vn", "g", "s"):
            continue
        else:
            raise InvalidSource("unrecognized OBJ record " + tag)
    expected_ids = {root for root,data in roots.items() if data["exported"]}
    reject(groups == int(export.get("exported_roots", -1)) == len(expected_ids),
           "root count differs from pinned XNB exporter")
    reject(seen_root_ids == expected_ids,"OBJ root ids differ from exporter-recorded roots")
    reject(len(faces) > 0 and vertices, "no visible geometry")
    expected_faces = sum(int(r.get("primitive_count", 0)) for r in export["roots"] if r.get("visible_in_game"))
    reject(len(faces) == expected_faces, "visible face count differs from exporter manifest")
    return vertices, faces, roots


def structural_rim_edges(faces, roots):
    """Return upper wall rim graph from triangles sharing author XYZ edges.

    A rim edge must have a supporting verticalish wall triangle and a
    downward third vertex >=0.4 below that horizontal upper edge.
    A root's texture must explicitly belong to an architectural wall surface.
    Edges touched by >=3 source faces are unsafe; no such edge is accepted.
    """
    incidence = collections.Counter()
    upper_incidence = collections.Counter()
    all_wall_upper = collections.defaultdict(set)
    all_faces = []
    for pts, root in faces:
        a, b, c = pts
        a_f, b_f, c_f = pxyz(a), pxyz(b), pxyz(c)
        ab = tuple(b_f[i] - a_f[i] for i in range(3))
        ac = tuple(c_f[i] - a_f[i] for i in range(3))
        ny = ab[2] * ac[0] - ab[0] * ac[2]
        nx = ab[1] * ac[2] - ab[2] * ac[1]
        nz = ab[0] * ac[1] - ab[1] * ac[0]
        magnitude = math.sqrt(nx * nx + ny * ny + nz * nz)
        if magnitude < EPS:
            continue
        source_wall = roots[root]["wall_surface"]
        for i, j in ((0, 1), (1, 2), (2, 0)):
            edge = ukey(pts[i], pts[j])
            incidence[edge] += 1
            reject(len(incidence) <= MAX_EDGE_KEYS, "edge key safety limit exceeded")
            if not source_wall or abs(ny / magnitude) > .35:
                continue
            third = pts[3-i-j]
            upper = (pts[i][1] + pts[j][1]) / (2.0 * SCALE)
            if abs(pts[i][1] - pts[j][1]) / SCALE > MAX_FLAT_EDGE_DY:
                continue
            if upper - third[1] / SCALE < MIN_WALL_DROP:
                continue
            if math.hypot((pts[i][0]-pts[j][0])/SCALE, (pts[i][2]-pts[j][2])/SCALE) < .1:
                continue
            all_wall_upper[edge].add(root)
            upper_incidence[edge] += 1
        all_faces.append((pts, root, ny / magnitude))
    rejected_incidence = sum(1 for edge in all_wall_upper
                             if incidence[edge] > 2 or upper_incidence[edge] != 1)
    eligible = {edge: ids for edge, ids in all_wall_upper.items()
                if incidence[edge] <= 2 and upper_incidence[edge] == 1}
    return eligible, all_faces, {"wall_upper_edges": len(all_wall_upper),
                                 "ambiguous_incidence_edges": rejected_incidence,
                                 "eligible_upper_edges": len(eligible)}


def trace_cycles(edges):
    adjacency = collections.defaultdict(set)
    for a, b in edges:
        adjacency[a].add(b)
        adjacency[b].add(a)
    visited = set()
    cycles = []
    blocked_components = 0
    for start in adjacency:
        if start in visited:
            continue
        component = set()
        stack = [start]
        while stack:
            current = stack.pop()
            if current in component:
                continue
            component.add(current)
            stack.extend(adjacency[current])
        visited.update(component)
        if any(len(adjacency[v]) != 2 for v in component) or len(component) < 3:
            blocked_components += 1
            continue
        ordered = [min(component)]
        previous = None
        while len(ordered) < len(component):
            options = sorted(adjacency[ordered[-1]] - ({previous} if previous else set()))
            reject(len(options) >= 1, "broken cycle trace")
            next_v = options[0]
            if next_v == ordered[0]:
                break
            reject(next_v not in ordered, "cycle repeats vertex")
            previous, next_v, ordered = ordered[-1], next_v, ordered + [next_v]
        if len(ordered) == len(component) and ordered[0] in adjacency[ordered[-1]]:
            cycles.append(ordered)
        else:
            blocked_components += 1
    return cycles, blocked_components


def clean_collinear(ring):
    points = list(ring)
    for _ in range(len(points)):
        deleted = False
        if len(points) <= 3:
            break
        for i in range(len(points)):
            a, b, c = (points[i - 1], points[i], points[(i + 1) % len(points)])
            if abs(cross2((a[0], a[2]), (b[0], b[2]), (c[0], c[2]))) < 1e-6:
                points.pop(i)
                deleted = True
                break
        if not deleted:
            break
    return points


def build_candidate(ring, edge_roots):
    reject(len(ring) >= 3, "internal loop error")
    plan = [(p[0]/SCALE, p[2]/SCALE) for p in ring]
    ys = [p[1] / SCALE for p in ring]
    a = abs(area2(plan)) / 2.0
    perimeter = sum(math.dist(plan[i], plan[(i+1)%len(plan)]) for i in range(len(plan)))
    if (not MIN_AREA <= a <= MAX_AREA or not MIN_PERIM <= perimeter <= MAX_PERIM or
            max(ys) - min(ys) > MAX_RIM_SPAN or len(ring) > MAX_RING_VERTICES or not simple(plan)):
        return None
    cleaned = clean_collinear(ring)
    xy = [(p[0]/SCALE, p[2]/SCALE) for p in cleaned]
    faces = triangulate(xy)
    if faces is None:
        return None
    donor_ids = sorted({root for i in range(len(ring))
                        for root in edge_roots[ukey(ring[i], ring[(i+1)%len(ring)])]})
    if not donor_ids:
        return None
    projected = sum(abs(cross2(xy[a],xy[b],xy[c]))/2.0 for a,b,c in faces)
    if abs(projected - a) > max(0.003, a * 0.0005):
        return None
    return {"ring": cleaned, "ring_key":frozenset(ring), "poly": xy, "y": sum(ys)/len(ys),
            "area": a, "perimeter": perimeter, "faces": faces,
            "root_ids": donor_ids,
            "bbox": [[min(p[0] for p in xy),min(p[1] for p in xy)],
                     [max(p[0] for p in xy),max(p[1] for p in xy)]]}


def point_floor_and_roof(faces, roots, xy, rim_height):
    """Witness a real planar floor below a sample and detect existing roof.

    Quantized original vertices only. Return (floor_distance, same-height roof).
    """
    best_floor = None
    roof = False
    x, z = xy
    for pts, root, normal_y in faces:
        if abs(normal_y) < .75:
            continue
        a,b,c = (pxyz(p) for p in pts)
        if not (min(a[0],b[0],c[0]) <= x <= max(a[0],b[0],c[0]) and
                min(a[2],b[2],c[2]) <= z <= max(a[2],b[2],c[2])):
            continue
        det = cross2((a[0],a[2]),(b[0],b[2]),(c[0],c[2]))
        if abs(det) < 1e-8:
            continue
        u = cross2((x,z),(b[0],b[2]),(c[0],c[2])) / det
        v = cross2((a[0],a[2]),(x,z),(c[0],c[2])) / det
        w = 1-u-v
        if min(u,v,w) < -1e-6:
            continue
        y = u*a[1]+v*b[1]+w*c[1]
        if abs(y-rim_height) < .25:
            roof = True
        elif roots[root]["floor_surface"] and .7 < rim_height-y < 12.:
            dist = rim_height-y
            if best_floor is None or dist < best_floor:
                best_floor = dist
    return best_floor, roof


def witness_samples(candidate, all_faces, roots):
    """Sample interior surface support; 3 or more samples required.

    Fail-closed if the roof already exists or we cannot verify a floor.
    """
    x0,z0 = candidate["bbox"][0]
    x1,z1 = candidate["bbox"][1]
    probes = []
    for i in range(1,6):
        for j in range(1,6):
            xy = (x0+(x1-x0)*i/6, z0+(z1-z0)*j/6)
            if in_polygon(xy, candidate["poly"]):
                probes.append(xy)
    if len(probes) < 3:
        return False, "insufficient_interior_samples", {"sample_count":len(probes)}
    floor_hits = 0
    roof_hits = 0
    for point in probes:
        floor, roof = point_floor_and_roof(all_faces, roots, point, candidate["y"])
        floor_hits += floor is not None
        roof_hits += roof
    stats = {"sample_count":len(probes), "floor_hits":floor_hits,
             "same_height_surface_hits":roof_hits}
    if roof_hits:
        return False, "existing_horizontal_surface_inside", stats
    if floor_hits < max(3, math.ceil(len(probes)*.75)):
        return False, "floor_under_rim_not_confirmed", stats
    return True, None, stats


def overlaps_or_holes(candidate, all_loops, all_rim_edges):
    """No guessing skylights, mezzanines, courtyards or corridor holes."""
    outer = candidate["poly"]
    for other in all_loops:
        if other is candidate:
            continue
        if abs(other["y"]-candidate["y"]) > .25:
            continue
        inner = other["poly"]
        if other.get("ring_key") == candidate["ring_key"]:
            continue
        if any(in_polygon(p, outer) for p in inner):
            return "nested_upper_rim_or_portal_hole"
        if any(in_polygon(p, inner) for p in outer):
            return "overlapping_or_nested_roof_rims"
        for i,a in enumerate(outer):
            b = outer[(i+1)%len(outer)]
            for j,c in enumerate(inner):
                d = inner[(j+1)%len(inner)]
                if segment_intersection(a,b,c,d):
                    return "rim_intersection_or_shared_edge"
    # Open/branched upper rim *inside* an otherwise valid closed outline can
    # describe doorways, stair shafts or an unfinished inner wall. Never fill.
    boundary = set(candidate["ring"])
    for a,b in all_rim_edges:
        if a in boundary and b in boundary:
            continue
        if abs((a[1]+b[1])/(2*SCALE)-candidate["y"]) > .25:
            continue
        xz_a = (a[0]/SCALE,a[2]/SCALE)
        xz_b = (b[0]/SCALE,b[2]/SCALE)
        if in_polygon(xz_a,outer) or in_polygon(xz_b,outer):
            return "unresolved_interior_wall_rim_or_open_portal"
    return None


def identify(faces, roots):
    edges, all_faces, counts = structural_rim_edges(faces, roots)
    cycles, blocked = trace_cycles(edges)
    counts["closed_rim_cycles"] = len(cycles)
    counts["open_or_branch_components"] = blocked
    prefiltered = []
    # Small closed voids, even below MIN_AREA, may be windows or shafts: they
    # must still block a larger roof proposal enclosing them.
    all_regions = []
    for cycle in cycles:
        ring2d = [(p[0]/SCALE,p[2]/SCALE) for p in cycle]
        yspan = max(p[1] for p in cycle) - min(p[1] for p in cycle)
        if 0 < abs(area2(ring2d)) and yspan <= MAX_RIM_SPAN * SCALE and simple(ring2d):
            all_regions.append({"poly":ring2d,"ring_key":frozenset(cycle),
                                "y":sum(p[1]/SCALE for p in cycle)/len(cycle)})
        candidate = build_candidate(cycle, edges)
        if candidate is not None:
            prefiltered.append(candidate)
    counts["size_planarity_simple_pass"] = len(prefiltered)
    accepted = []
    refusals = collections.Counter()
    for c in prefiltered:
        why = overlaps_or_holes(c, all_regions, edges)
        if why:
            refusals[why] += 1
            continue
        ok, why, stats = witness_samples(c, all_faces, roots)
        c["witness"] = stats
        if not ok:
            refusals[why] += 1
            continue
        if len(accepted) >= MAX_CANDIDATES:
            raise InvalidSource("candidate cap exceeded, refusing partial output")
        c["review_state"] = "REVIEW_REQUIRED"
        accepted.append(c)
    counts["rejected_reasons"] = dict(sorted(refusals.items()))
    counts["candidate_count"] = len(accepted)
    return accepted, counts


def serialize_candidate(candidate, roots):
    return {"review_state":"REVIEW_REQUIRED",
            "classification":"topologically_closed_structural_wall_upper_rim_hypothesis",
            "area_world_units2":round(candidate["area"],4),
            "perimeter_world_units":round(candidate["perimeter"],4),
            "rim_height_y":round(candidate["y"],4),
            "source_wall_root_ids":candidate["root_ids"],
            "texture_provenance":[roots[i]["diffuse_xnb"] for i in candidate["root_ids"]],
            "bbox_xz":candidate["bbox"],
            "vertex_count":len(candidate["ring"]),"triangle_count":len(candidate["faces"]),
            "floor_and_roof_witness":candidate["witness"],
            "limits":"Not a game-ready mesh. Artist must review all door/portal/courtyard uses."}


def obj_artifact(candidates, roots, model, input_digest):
    lines = ["# RESEARCH ONLY: REVIEW_REQUIRED; supplemental roof hypotheses, never auto-install",
             "# Source model " + model + "; original OBJ SHA256=" + input_digest,
             "# XNA original axes: X,Y(up),Z. No Blender coordinate conversion applied."]
    mtl = ["# REVIEW_REQUIRED only; actual materials remain XNB external references."]
    vertex_offset = 0
    for i,c in enumerate(candidates):
        root = c["root_ids"][0]
        lines.extend(("o review_roof_%04d" % i,
                      "# source_root="+str(root)+" original_diffuse_xnb="+roots[root]["diffuse_xnb"],
                      "usemtl review_native_root_%04d" % root))
        for p in c["ring"]:
            x,y,z = pxyz(p)
            lines.append("v %.6f %.6f %.6f"%(x,y,z))
        for p in c["ring"]:
            x,y,z = pxyz(p)
            lines.append("vt %.6f %.6f" % (x*.18,z*.18))
        lines.append("vn 0.000000 -1.000000 0.000000")
        n_index = i + 1
        for tri in c["faces"]:
            a,b,d=(vertex_offset+t+1 for t in tri)
            lines.append("f %d/%d/%d %d/%d/%d %d/%d/%d" %
                         (a,a,n_index,b,b,n_index,d,d,n_index))
        mtl.extend(("newmtl review_native_root_%04d"%root,
                    "# source_root_id %d"%root,
                    "# original_xnb_diffuse0 "+roots[root]["diffuse_xnb"],
                    "# NO map_Kd: original XNB texture intentionally not decoded",
                    "Kd 0.8 0.8 0.8",""))
        vertex_offset += len(c["ring"])
    return "\n".join(lines)+"\n", "\n".join(mtl)+"\n"


def safe_path(base, part):
    """No output path traversal from asset model names."""
    reject(re.fullmatch(r"[A-Za-z0-9_-]{1,120}", part) is not None,
           "unsafe model identifier")
    return base / part


def create_new_text(path, content):
    path.parent.mkdir(parents=True, exist_ok=True)
    with path.open("x", encoding="utf-8", newline="\n") as fh:
        fh.write(content)


def scene_data(entries):
    # Group manifest rows by physical source model: the same XNB can appear in
    # multiple scenes with *different* indoor flags; reject conflicting usage.
    models = collections.defaultdict(list)
    for entry in entries:
        reject(entry.get("status") == "ready", "scene manifest has nonready row")
        key = str(entry.get("model_path", "")).replace("/", "\\").lower()
        reject(key.endswith(".xnb") and "\\content\\levels\\" in key,
               "scene model outside Content/Levels")
        models[key].append(entry)
    return models


def process_model(model_entries, exports_dir, fallback_exports=None, blender_reports=None):
    names = sorted({Path(row["model_path"]).stem for row in model_entries})
    reject(len(names) == 1, "conflicting model path stems")
    model = names[0]
    key = {"model":model,
           "scenes":[{"scene":row["scene"],"indoor":row.get("indoor")} for row in model_entries],
           "review_state":"NO_CANDIDATE", "status":None,"candidates":[]}
    flags = {row.get("indoor") for row in model_entries}
    if flags != {True}:
        key["status"] = "SKIPPED_OUTDOOR" if False in flags else "SKIPPED_INDOOR_UNCONFIRMED"
        return key, None
    # The all-scenes exporter writes by XML SCENE path (which may differ from
    # the XNB model name, e.g. chs_dungeons_ch1_s1 -> ch_dungeons_ch1_s1).
    # The older two-scene pilot uses flat model-basename OBJ paths instead.
    possibilities = []
    for scene in model_entries:
        relative = Path(str(scene["scene"]).replace("\\", "/")).with_suffix(".obj")
        if relative.is_absolute() or ".." in relative.parts:
            raise InvalidSource("unsafe XML scene relative path")
        possibilities.append(exports_dir / relative)
    possibilities.append(exports_dir / (model + ".obj"))
    if fallback_exports:
        possibilities.append(fallback_exports / (model + ".obj"))
    obj = next((file for file in possibilities if file.is_file() and
                file.with_suffix(".export.json").is_file()), None)
    if obj is None:
        key["status"] = "AWAITING_ORIGINAL_OBJ_EXPORT"
        return key, None
    provenance = obj.with_suffix(".export.json")
    source_xnb = Path(model_entries[0]["model_path"])
    reject(source_xnb.is_file(), "missing source XNB")
    with provenance.open(encoding="utf-8") as fh:
        export = json.load(fh)
    reject(export.get("source_file", "").lower() == source_xnb.name.lower(),
           "export file does not match source XNB")
    reject(str(export.get("source_sha256", "")).lower() == digest(source_xnb),
           "export source checksum stale")
    reject(export.get("obj") == obj.name and type(export.get("visible_only")) is bool,
           "exporter metadata missing")
    obj_sha = digest(obj)
    if blender_reports:
        # The upstream blender_import.py report provides an independent check
        # of OBJ face totals and geometry preservation, when it corresponds
        # to exactly this chosen OBJ (pilot OBJ may be a different revision).
        report_file = blender_reports / Path(str(model_entries[0]["scene"]).replace("\\", "/")).with_suffix(".json")
        if report_file.is_file():
            with report_file.open(encoding="utf-8") as report_stream:
                qa = json.load(report_stream)
            if Path(str(qa.get("source_path", ""))).resolve() == obj.resolve():
                reject(qa.get("status") == "ok" and qa.get("source_obj", {}).get("sha256", "").lower() == obj_sha,
                       "Blender QA report source hash/status mismatch")
                classification = qa.get("geometry_preservation",{}).get("classification","")
                reject(classification in ("lossless_original", "lossless_original_as_imported",
                                          "lossless_original_except_nonpolygon_degenerate"),
                       "Blender geometry preservation QA did not pass")
                key["blender_qa"] = "MATCHING_PASSED_"+classification
            else:
                key["blender_qa"] = "DIFFERENT_OBJ_EXPORT_NOT_APPLICABLE"
        else:
            key["blender_qa"] = "REPORT_NOT_YET_PRESENT"
    vertices, faces, roots = parse_obj(obj, export)
    candidates, stats = identify(faces, roots)
    for item in candidates:
        for root_id in item["root_ids"]:
            original_ref = roots[root_id]["diffuse_xnb"]
            reject(original_ref and original_ref.endswith("_0"), "candidate donor lacks native diffuse XNB")
            texture = (source_xnb.parent / (original_ref+".xnb")).resolve()
            reject(texture.is_file() and "content\\levels\\textures" in str(texture).lower(),
                   "candidate donor texture missing or outside Content/Levels/Textures")
    key.update({"status":"REVIEW_REQUIRED" if candidates else "SCANNED_NO_SAFE_RIM",
                "review_state":"REVIEW_REQUIRED" if candidates else "NO_CANDIDATE",
                "source_xnb_sha256":export["source_sha256"],
                "source_obj_sha256":obj_sha,
                "source_obj":str(obj),
                "source_export_json":str(provenance),
                "input_visible_triangles":len(faces),
                "source_vertex_count":len(vertices),"geometry_diagnostics":stats,
                "candidates":[serialize_candidate(c, roots) for c in candidates]})
    return key, (candidates, roots) if candidates else None


def run(args):
    manifest = Path(args.manifest).resolve(strict=True)
    exports = Path(args.exports).resolve(strict=True)
    fallback_exports = (Path(args.fallback_exports).resolve(strict=True)
                        if args.fallback_exports else None)
    blender_reports = (Path(args.blender_reports).resolve(strict=True)
                       if args.blender_reports else None)
    output = Path(args.output).resolve()
    reject(output == THIS_DIR or THIS_DIR in output.parents,
           "Output MUST be a subdirectory under isolated rebuild_all/ceilings")
    reject(not output.exists(), "Output exists: fail closed to avoid overwrites")
    with manifest.open(encoding="utf-8-sig") as fh:
        entries = json.load(fh)
    reject(isinstance(entries,list) and len(entries) >= 2,
           "bad scene manifest")
    models = scene_data(entries)
    wanted = set(args.only or [])
    if wanted:
        available = {Path(value[0]["model_path"]).stem for value in models.values()}
        reject(wanted <= available, "requested model absent from scene manifest")
    # No artifacts emitted until ALL selected source geometry passed parsing;
    # each failed input is reflected in a fail-closed catalog row.
    results = []
    payloads = []
    for _, subset in sorted(models.items()):
        name = Path(subset[0]["model_path"]).stem
        if wanted and name not in wanted:
            continue
        try:
            record, candidate_data = process_model(subset, exports, fallback_exports, blender_reports)
            if candidate_data:
                payloads.append((name,record,candidate_data))
        except (InvalidSource, OSError, ValueError, KeyError, TypeError, IndexError) as exc:
            record = {"model":name,
                      "scenes":[{"scene":v["scene"],"indoor":v.get("indoor")} for v in subset],
                      "status":"BLOCKED_AMBIGUOUS_SOURCE", "review_state":"NO_CANDIDATE",
                      "blocker": "%s: %s"%(type(exc).__name__,str(exc)[:450]), "candidates":[]}
        results.append(record)
    if not results:
        raise InvalidSource("no scenes selected")
    output.mkdir(parents=True,exist_ok=False)
    for name,record,(candidates,roots) in payloads:
        obj_text,mtl_text=obj_artifact(candidates,roots,name,record["source_obj_sha256"])
        # Use the XML scene path as an output stem to avoid collisions between
        # unrelated levels that happen to share their XNB model basenames.
        scene_stem = str(record["scenes"][0]["scene"]).replace("\\", "/").rsplit("/",1)
        name = safe_path(output,"__".join(scene_stem).removesuffix(".xml"))
        obj_name = name.name+".roof_candidates.obj"
        mtl_name = name.name+".roof_candidates.mtl"
        create_new_text(output / (name.name+".roof_candidates.mtl"),mtl_text)
        obj_text = "mtllib "+mtl_name+"\n"+obj_text
        create_new_text(output / obj_name,obj_text)
        record["candidate_obj"] = obj_name
        record["candidate_mtl"] = mtl_name
    counts = collections.Counter(row["status"] for row in results)
    summary = {"schema":1,"source_scene_manifest":str(manifest),
               "source_scene_manifest_sha256":digest(manifest),
               "original_source_policy":"read only; XNA OBJ XYZ, Y up",
               "roof_policy":"review-only; never auto-install or auto-close outdoor areas",
               "source_rows_total":len(entries),"selected_model_count":len(results),
               "selected_scene_rows":sum(len(row["scenes"]) for row in results),
               "status_counts":dict(sorted(counts.items())),"models":results}
    create_new_text(output / "roof_candidate_manifest.json",json.dumps(summary,ensure_ascii=False,indent=2,allow_nan=False)+"\n")
    printed_candidates = sum(len(items[0]) for _, _, items in payloads)
    print("ROOF_SCAN_DONE models=%d scene_rows=%d candidates=%d status=%s output=%s" %
          (len(results),summary["selected_scene_rows"],printed_candidates,dict(counts),output),flush=True)
    return summary


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--manifest",required=True)
    parser.add_argument("--exports",required=True)
    parser.add_argument("--fallback-exports")
    parser.add_argument("--blender-reports")
    parser.add_argument("--output",required=True)
    parser.add_argument("--only",nargs="*",default=[])
    options = parser.parse_args(sys.argv[sys.argv.index("--")+1:] if "--" in sys.argv else sys.argv[1:])
    run(options)


if __name__ == "__main__":
    try:
        main()
    except Exception as exc:
        print("ROOF_SCAN_FAILED",type(exc).__name__,str(exc),file=sys.stderr,flush=True)
        sys.exit(2)
