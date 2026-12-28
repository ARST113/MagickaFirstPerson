"""FPS enclosure overlays v2. Never modifies original content.

v1 put each ceiling triangle at its own floor height + 6 m and raised every
wall top by 6 m, so the ceiling cut through walls at several heights (low and
crooked in game). v2 uses ONE flat ceiling plane per scene:

  H = highest top edge of the scene's original architectural walls.

* every original wall top below H is extended straight up to exactly H;
* the ceiling covers the whole XZ footprint of the level's walkable/upward
  geometry (floors, stairs, carpets, props) as one flat plane at H;
* where that footprint's outline has no original wall, a new wall is raised
  from the floor to H, so open sides of rooms are closed too.

Ceiling and new walls reuse the scene's dominant original stone wall root as
texture donor, with planar UVs at that root's own texel density.
Output format is unchanged (MENC v1), runtime code needs no change.
"""
import collections
import json
import math
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
import generate_enclosures as v1  # noqa: E402

BASE = v1.BASE
CELL = 0.25          # footprint raster, metres
WALL_CLEAR = 0.6     # outline edges this close to an original wall need no new wall
MIN_ROOM = 2.5       # H must be at least this far above the lowest floor
MAX_ROOM = 12.0      # ceiling never higher than this above its floor cell


def read_all_faces(path):
    import re
    positions, uvs, faces = [], [], []
    root = None
    for line in path.open(encoding='utf-8-sig'):
        fields = line.split()
        if not fields:
            continue
        if fields[0] == 'o':
            match = re.match(r'root_(\d+)_visible$', fields[1])
            root = int(match[1]) if match else None
        elif fields[0] == 'v':
            positions.append(tuple(map(float, fields[1:4])))
        elif fields[0] == 'vt':
            uvs.append(tuple(map(float, fields[1:3])))
        elif fields[0] == 'f' and root is not None:
            verts = []
            for field in fields[1:4]:
                ids = field.split('/')
                verts.append((positions[int(ids[0]) - 1], uvs[int(ids[1]) - 1] if len(ids) > 1 and ids[1] else (0.0, 0.0)))
            faces.append((root, verts))
    return faces


def texel_density(faces, root):
    ratios = []
    for r, vs in faces:
        if r != root:
            continue
        p = [v[0] for v in vs]; t = [v[1] for v in vs]
        area_p = v1.length(v1.cross(v1.sub(p[1], p[0]), v1.sub(p[2], p[0])))
        area_t = abs((t[1][0] - t[0][0]) * (t[2][1] - t[0][1]) - (t[2][0] - t[0][0]) * (t[1][1] - t[0][1]))
        if area_p > 1e-4 and area_t > 1e-8:
            ratios.append(math.sqrt(area_t / area_p))
    ratios.sort()
    return ratios[len(ratios) // 2] if ratios else 0.25


def point_in_tri(x, z, a, b, c):
    d1 = (x - b[0]) * (a[2] - b[2]) - (a[0] - b[0]) * (z - b[2])
    d2 = (x - c[0]) * (b[2] - c[2]) - (b[0] - c[0]) * (z - c[2])
    d3 = (x - a[0]) * (c[2] - a[2]) - (c[0] - a[0]) * (z - a[2])
    neg = d1 < 0 or d2 < 0 or d3 < 0
    pos = d1 > 0 or d2 > 0 or d3 > 0
    return not (neg and pos)


def tri_y(x, z, a, b, c):
    n = v1.cross(v1.sub(b, a), v1.sub(c, a))
    if abs(n[1]) < 1e-9:
        return min(a[1], b[1], c[1])
    return a[1] - (n[0] * (x - a[0]) + n[2] * (z - a[2])) / n[1]


RADIUS = 10.0        # wall tops this close (XZ) define a floor cell's ceiling height


ARCH_FOLDERS = ('/structure/', '/nature/rock', '/nature/ground')


def diffuse_ref(root):
    return next((t['xnb_ref'].replace('\\', '/').lower() for t in root['texture_refs']
                 if t['role'] == 'diffuse0'), '')


def runtime_donor(root):
    """Roots the runtime can clone a material/vertex layout from (SceneEnclosureGeometry)."""
    # 60 = single texture, 80 = two-texture blend; the runtime converts the
    # canonical 60-byte vertices into the donor's declaration (VertexLayout.cs).
    return bool(root.get('visible_in_game') and root.get('exported') and root.get('vertex_stride') in (60, 80)
                and root.get('uv0_exported') and root.get('effect') == 'RenderDeferredEffect')


def classify(meta, faces):
    """Wall sources by geometry + architectural material, not by texture file name.

    v1 only knew '.../stone/wall' and '.../stone/brick' names, so dungeons, caves,
    mines and timber rooms got nothing. Furniture/props (object/*) never qualify.
    """
    vertical = collections.Counter()
    for root, vs in faces:
        p = [v[0] for v in vs]
        c = v1.cross(v1.sub(p[1], p[0]), v1.sub(p[2], p[0]))
        area = v1.length(c) / 2
        if area > 0 and abs(c[1]) / (2 * area) < 0.12:
            vertical[root] += area
    sources, donors = {}, {}
    for r in meta['roots']:
        if not (r.get('visible_in_game') and r.get('exported')):
            continue
        tex = '/' + diffuse_ref(r)
        if not any(f in tex for f in ARCH_FOLDERS):
            continue
        (lo, hi) = r.get('bounds') or ((0, 0, 0), (0, 0, 0))
        if hi[1] - lo[1] < 1.5 or vertical[r['id']] < 2.0:
            continue
        sources[r['id']] = 'wall'
        if runtime_donor(r):
            donors[r['id']] = vertical[r['id']]
    return sources, donors


def generate(faces, kinds, donors=None):
    groups = collections.defaultdict(list)
    edges = v1.top_edges([f for f in faces if f[0] in kinds], kinds)
    if not edges:
        return groups, {}
    if donors is None:  # legacy call: every wall root is a valid donor
        donors = {root: 1.0 for root in kinds}
    if not donors:
        return groups, {}
    # Dominant stone/rock surface of the scene: ceiling, outline walls and the
    # extensions of walls whose own layout the runtime cannot clone.
    donor = max(donors, key=lambda r: donors[r])
    k = texel_density(faces, donor)

    # Wall-top samples in a 4 m spatial hash.
    bucket = collections.defaultdict(list)
    for _, _, a, b, _, _ in edges:
        steps = max(1, int(math.hypot(b[0][0] - a[0][0], b[0][2] - a[0][2])))
        for s in range(steps + 1):
            t = s / steps
            x = a[0][0] + (b[0][0] - a[0][0]) * t
            z = a[0][2] + (b[0][2] - a[0][2]) * t
            y = a[0][1] + (b[0][1] - a[0][1]) * t
            bucket[(math.floor(x / 4), math.floor(z / 4))].append((x, z, y))
    reach = int(math.ceil(RADIUS / 4))

    def local_top(x, z, at_least):
        best = None
        bx, bz = math.floor(x / 4), math.floor(z / 4)
        for i in range(bx - reach, bx + reach + 1):
            for j in range(bz - reach, bz + reach + 1):
                for sx, sz, sy in bucket.get((i, j), ()):
                    if sy >= at_least and (sx - x) ** 2 + (sz - z) ** 2 <= RADIUS * RADIUS:
                        if best is None or sy > best:
                            best = sy
        return None if best is None else math.ceil(best / 0.25) * 0.25

    # 1) Original wall tops extended up to the local ceiling height (+0.1 overlap).
    raised = 0
    for key, root, a, b, c, normal in edges:
        base = min(a[0][1], b[0][1])
        target = local_top((a[0][0] + b[0][0]) / 2, (a[0][2] + b[0][2]) / 2, base)
        if target is None:
            continue
        target += 0.1
        if target - base < 0.05:
            continue
        if root not in donors:
            # Same plane, donor material, planar UVs at the donor's texel density.
            tangent = v1.norm((b[0][0] - a[0][0], 0.0, b[0][2] - a[0][2]))
            def pv(p, y):
                u = (p[0] * tangent[0] + p[2] * tangent[2]) * k
                return v1.vertex((p[0], y, p[2]), (u, -y * k), normal, tangent)
            quad = [pv(a[0], a[0][1]), pv(b[0], b[0][1]), pv(b[0], target), pv(a[0], target)]
            groups[donor].extend([quad[i] for i in (1, 0, 3, 1, 3, 2)])
            raised += 1
            continue
        edge = v1.sub(b[0], a[0])
        drop = v1.sub(c[0], a[0])
        h2 = edge[0] ** 2 + edge[2] ** 2
        t = (drop[0] * edge[0] + drop[2] * edge[2]) / h2
        dy = drop[1] - t * edge[1]
        grad = tuple((c[1][i] - a[1][i] - t * (b[1][i] - a[1][i])) / dy for i in (0, 1))
        ra = target - a[0][1]
        rb = target - b[0][1]
        topa = ((a[0][0], target, a[0][2]), tuple(a[1][i] + ra * grad[i] for i in (0, 1)))
        topb = ((b[0][0], target, b[0][2]), tuple(b[1][i] + rb * grad[i] for i in (0, 1)))
        tangent = v1.norm(edge)
        quad = [v1.vertex(*v, normal, tangent) for v in (a, b, topb, topa)]
        groups[root].extend([quad[i] for i in (1, 0, 3, 1, 3, 2)])
        raised += 1

    # 2) Footprint raster of upward-facing visible geometry; wall presence raster.
    occupied = {}
    wallcells = set()
    for root, vs in faces:
        p = [v[0] for v in vs]
        n = v1.norm(v1.cross(v1.sub(p[1], p[0]), v1.sub(p[2], p[0])))
        if abs(n[1]) < 0.35:
            for i in range(3):
                q, r = p[i], p[(i + 1) % 3]
                steps = max(1, int(math.hypot(r[0] - q[0], r[2] - q[2]) / (CELL / 2)))
                for s in range(steps + 1):
                    x = q[0] + (r[0] - q[0]) * s / steps
                    z = q[2] + (r[2] - q[2]) * s / steps
                    wallcells.add((math.floor(x / CELL), math.floor(z / CELL)))
            continue
        if n[1] < 0:
            continue
        x0 = math.floor(min(q[0] for q in p) / CELL)
        x1 = math.floor(max(q[0] for q in p) / CELL)
        z0 = math.floor(min(q[2] for q in p) / CELL)
        z1 = math.floor(max(q[2] for q in p) / CELL)
        if (x1 - x0 + 1) * (z1 - z0 + 1) > 400000:
            continue
        for ix in range(x0, x1 + 1):
            for iz in range(z0, z1 + 1):
                cx = (ix + 0.5) * CELL
                cz = (iz + 0.5) * CELL
                if point_in_tri(cx, cz, *p):
                    y = tri_y(cx, cz, *p)
                    old = occupied.get((ix, iz))
                    occupied[(ix, iz)] = y if old is None else min(old, y)
    # Ceiling height per cell; cells with no wall nearby stay open.
    height = {}
    for (ix, iz), y in occupied.items():
        h = local_top((ix + 0.5) * CELL, (iz + 0.5) * CELL, y + MIN_ROOM)
        if h is not None:
            # A nearby cliff or tower must not lift a room's ceiling out of
            # sight; taller walls simply continue above the ceiling.
            h = min(h, math.ceil((y + MAX_ROOM) / 0.25) * 0.25)
            height[(ix, iz)] = h
    if not height:
        return collections.defaultdict(list), {}

    down = (0.0, -1.0, 0.0)
    tx = (1.0, 0.0, 0.0)

    def cv(x, z, h):
        return v1.vertex((x, h, z), (x * k, z * k), down, tx)

    # 3) Flat ceilings: merge equal-height cells into row runs.
    rows = collections.defaultdict(list)
    for (ix, iz), h in height.items():
        rows[(iz, h)].append(ix)
    ceiling = 0
    for (iz, h), xs in rows.items():
        xs.sort()
        start = prev = xs[0]
        for ix in xs[1:] + [None]:
            if ix is not None and ix == prev + 1:
                prev = ix
                continue
            ax, bx = start * CELL, (prev + 1) * CELL
            az, bz = iz * CELL, (iz + 1) * CELL
            q = [cv(ax, az, h), cv(bx, az, h), cv(bx, bz, h), cv(ax, bz, h)]
            groups[donor].extend([q[0], q[2], q[1], q[0], q[3], q[2]])
            ceiling += 2
            if ix is not None:
                start = prev = ix

    def vertical(a, b, lo, hi, inward):
        tangent = v1.norm((b[0] - a[0], 0.0, b[1] - a[1]))

        def wv(pt, yy):
            u = (pt[0] * tangent[0] + pt[1] * tangent[2]) * k
            return v1.vertex((pt[0], yy, pt[1]), (u, -yy * k), inward, tangent)
        q = [wv(a, lo), wv(b, lo), wv(b, hi), wv(a, hi)]
        tri = [q[0], q[1], q[2], q[0], q[2], q[3]]
        n = v1.cross(v1.sub(tri[1][:3], tri[0][:3]), v1.sub(tri[2][:3], tri[0][:3]))
        if n[0] * inward[0] + n[2] * inward[2] < 0:
            tri = [q[0], q[2], q[1], q[0], q[3], q[2]]
        groups[donor].extend(tri)

    radius_cells = int(math.ceil(WALL_CLEAR / CELL))

    def near_wall(ix, iz):
        return any((ix + dx, iz + dz) in wallcells
                   for dx in range(-radius_cells, radius_cells + 1)
                   for dz in range(-radius_cells, radius_cells + 1))

    # 4) Outline walls where no original wall stands; steps between ceiling heights.
    outline = steps_quads = 0
    for (ix, iz), h in height.items():
        y = occupied[(ix, iz)]
        cx, cz = (ix + 0.5) * CELL, (iz + 0.5) * CELL
        for dx, dz in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            ex, ez = cx + dx * CELL / 2, cz + dz * CELL / 2
            px, pz = -dz * CELL / 2, dx * CELL / 2
            a = (ex - px, ez - pz)
            b = (ex + px, ez + pz)
            inward = (-float(dx), 0.0, -float(dz))
            other = height.get((ix + dx, iz + dz))
            if other is not None:
                if other > h + 0.05:
                    vertical(a, b, h, other, inward)
                    steps_quads += 1
                continue
            if (ix + dx, iz + dz) in occupied or near_wall(ix, iz):
                continue
            vertical(a, b, y - 0.3, h, inward)
            outline += 1
    return groups, dict(height_min=min(height.values()), height_max=max(height.values()),
                        floor=min(occupied.values()), donor=donor, texel_density=k,
                        raised_walls=raised, ceiling_triangles=ceiling,
                        outline_wall_quads=outline, step_quads=steps_quads)


def main():
    out = HERE / 'generated_v2'; out.mkdir(parents=True, exist_ok=True)
    export_index = {}
    for directory in (BASE / 'output/geometry_obj', BASE / 'exports', BASE / 'recovery'):
        if directory.exists():
            for path in directory.rglob('*.export.json'):
                data = json.loads(path.read_text(encoding='utf-8-sig'))
                export_index.setdefault(data.get('source_sha256', '').lower(), path)
    manifest, names, cache = [], {}, {}
    only = set(a.lower() for a in sys.argv[1:])
    for entry in json.loads((BASE / 'output/scene_manifest.json').read_text(encoding='utf-8-sig')):
        rec = dict(scene=entry['scene'], model=entry['model'], indoor=entry['indoor'])
        manifest.append(rec)
        if not entry['indoor']:
            rec['status'] = 'outdoor_excluded'; continue
        if only and entry['model'].lower() not in only:
            rec['status'] = 'skipped'; continue
        source = Path(entry['model_path']); source_hash = v1.sha(source)
        if source_hash not in cache:
            export = export_index.get(source_hash)
            if export is None:
                cache[source_hash] = dict(status='source_export_missing')
            else:
                meta = json.loads(export.read_text(encoding='utf-8-sig'))
                faces = read_all_faces(export.with_suffix('').with_suffix('.obj'))
                kinds, donors = classify(meta, faces)
                groups, stats = generate(faces, kinds, donors)
                if groups:
                    name = entry['model'] + '_' + source_hash[:12]
                    relative = source.relative_to(BASE.parent.parent).as_posix()
                    v1.write_binary(out / (name + '.bin'), relative, source_hash, groups)
                    v1.write_obj(out / (name + '.obj'), groups)
                    cache[source_hash] = dict(status='generated_v2_requires_game_review', binary=name + '.bin', **stats)
                else:
                    cache[source_hash] = dict(status='no_supported_architectural_enclosure')
        rec.update(cache[source_hash])
        if rec.get('binary'):
            for n in (Path(entry['scene'].replace('\\', '/')).stem, entry['model']):
                names[n.lower()] = rec['binary']
    (HERE / 'coverage_manifest_v2.json').write_text(json.dumps(dict(format='MENC-v1/v2-generator', scenes=manifest), indent=2), encoding='utf-8')
    (out / 'enclosures.index').write_text(''.join(n + '\t' + b + '\n' for n, b in sorted(names.items())), encoding='utf-8')
    print(json.dumps(collections.Counter(r.get('status') for r in manifest)))
    for r in manifest:
        if r.get('binary'):
            print(r['model'], {k: (round(v, 2) if isinstance(v, float) else v) for k, v in r.items() if k in ('height_min', 'height_max', 'floor', 'raised_walls', 'ceiling_triangles', 'outline_wall_quads', 'step_quads')})


if __name__ == '__main__':
    main()
