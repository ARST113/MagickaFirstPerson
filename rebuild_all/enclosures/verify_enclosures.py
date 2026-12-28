"""Offline verification of generated FPS enclosure overlays (MENC v1).

For every scene with a generated binary:
  1. format/runtime checks exactly as SceneEnclosureGeometry.TryCreate does
     (magic, version, source path under Content/Levels, source XNB SHA-256,
     donor root id range, donor stride 60 + RenderDeferredEffect + diffuse0,
     vertex count multiple of 3 and <= 60000, finite coordinates, no trailing bytes);
  2. geometry sanity (degenerate triangles, unit normals, UV finite);
  3. "black void" coverage: from sampled floor points at eye height (1.6 m)
     rays go straight up and in 8 directions tilted 15 deg up; a ray that hits
     no triangle within 60 m would show the black clear colour in game.
     Coverage is measured on the original level alone and with the overlay;
  4. ceiling clearance above the sampled eye points.
No game process is involved. Writes verify_report.json and verify_report.md.
"""
import hashlib
import argparse
import json
import math
import struct
import sys
from pathlib import Path

import numpy as np

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
import generate_enclosures as v1  # noqa: E402
import generate_enclosures_v2 as v2  # noqa: E402

GAME = v1.BASE.parent.parent
EYE = 1.6
RAY_LEN = 60.0
SAMPLES = 64
rng = np.random.default_rng(1703)


def parse_menc(path):
    data = path.read_bytes()
    issues = []
    o = 0

    def take(fmt):
        nonlocal o
        size = struct.calcsize(fmt)
        if o + size > len(data):
            raise ValueError('truncated')
        value = struct.unpack_from(fmt, data, o)
        o += size
        return value
    magic, version, plen, groups = take('<iiii')
    if magic != 0x434e454d or version != 1:
        issues.append('bad magic/version')
    if not (1 <= plen <= 1024 and 1 <= groups <= 4096):
        issues.append('bad header sizes')
    rel = data[o:o + plen].decode('utf-8'); o += plen
    sha = data[o:o + 32].hex(); o += 32
    out = []
    for _ in range(groups):
        root, count = take('<ii')
        if count < 3 or count > 60000 or count % 3:
            issues.append('bad vertex count %d (root %d)' % (count, root))
        floats = np.frombuffer(data, dtype='<f4', count=count * 15, offset=o).reshape(count, 15)
        o += count * 60
        out.append((root, floats))
    if o != len(data):
        issues.append('trailing bytes')
    return rel, sha, out, issues


def tri_arrays(faces):
    if not faces:
        return np.zeros((0, 3, 3))
    return np.array([[v[0] for v in vs] for _, vs in faces], dtype=np.float64)


def ray_hits(tris, origins, dirs, max_t):
    """Möller-Trumbore, all rays x all triangles in chunks. Returns nearest t (inf = miss)."""
    best = np.full(len(origins), np.inf)
    if len(tris) == 0:
        return best
    v0 = tris[:, 0]; e1 = tris[:, 1] - v0; e2 = tris[:, 2] - v0
    for i in range(len(origins)):
        d = dirs[i]; orig = origins[i]
        p = np.cross(d, e2)
        det = np.einsum('ij,ij->i', e1, p)
        ok = np.abs(det) > 1e-9
        inv = np.where(ok, 1.0 / np.where(ok, det, 1.0), 0.0)
        s = orig - v0
        u = np.einsum('ij,ij->i', s, p) * inv
        q = np.cross(s, e1)
        v = (q @ d) * inv
        t = np.einsum('ij,ij->i', e2, q) * inv
        hit = ok & (u >= 0) & (v >= 0) & (u + v <= 1) & (t > 1e-3) & (t < max_t)
        if hit.any():
            best[i] = t[hit].min()
    return best


def sample_eyes(faces):
    up = []
    for _, vs in faces:
        p = np.array([v[0] for v in vs])
        n = np.cross(p[1] - p[0], p[2] - p[0])
        area = np.linalg.norm(n) / 2
        if area > 0.05 and n[1] / (2 * area) > 0.85:
            up.append((p, area))
    if not up:
        return np.zeros((0, 3))
    weights = np.array([a for _, a in up]); weights /= weights.sum()
    pick = rng.choice(len(up), size=min(SAMPLES, len(up) * 4), p=weights)
    eyes = []
    for i in pick:
        p = up[i][0]
        a, b = rng.random(2)
        if a + b > 1:
            a, b = 1 - a, 1 - b
        pt = p[0] + a * (p[1] - p[0]) + b * (p[2] - p[0])
        eyes.append(pt + np.array([0, EYE, 0]))
    return np.array(eyes)


def directions():
    dirs = [(0.0, 1.0, 0.0)]
    el = math.radians(15)
    for k in range(8):
        az = k * math.pi / 4
        dirs.append((math.cos(el) * math.cos(az), math.sin(el), math.cos(el) * math.sin(az)))
    return np.array(dirs)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--output-dir', type=Path, default=HERE)
    parser.add_argument('--manifest', type=Path, default=HERE / 'coverage_manifest_v2.json')
    parser.add_argument('--geometry-dir', type=Path, default=HERE / 'generated_v2')
    parser.add_argument('--ray-distance', type=float, default=RAY_LEN)
    args = parser.parse_args()
    args.output_dir.mkdir(parents=True, exist_ok=True)
    manifest = json.loads(args.manifest.read_text(encoding='utf-8'))
    export_index = {}
    for directory in (v1.BASE / 'output/geometry_obj', v1.BASE / 'exports', v1.BASE / 'recovery'):
        if directory.exists():
            for p in directory.rglob('*.export.json'):
                d = json.loads(p.read_text(encoding='utf-8-sig'))
                export_index.setdefault(d.get('source_sha256', '').lower(), p)
    out_dir = args.geometry_dir
    index = {}
    for line in (out_dir / 'enclosures.index').read_text(encoding='utf-8').splitlines():
        name, binary = line.split('\t')
        index[name] = binary
    dirs = directions()
    results = []
    done = set()
    for rec in manifest['scenes']:
        binary = rec.get('binary')
        if not binary or binary in done:
            continue
        done.add(binary)
        r = dict(model=rec['model'], binary=binary, issues=[])
        rel, sha, groups, issues = parse_menc(out_dir / binary)
        r['issues'] += issues
        src = GAME / rel
        if not str(src.resolve()).lower().startswith(str((GAME / 'Content' / 'Levels').resolve()).lower()):
            r['issues'].append('source outside Content/Levels')
        if hashlib.sha256(src.read_bytes()).hexdigest() != sha:
            r['issues'].append('source XNB fingerprint mismatch')
        export = export_index[sha]
        meta = json.loads(export.read_text(encoding='utf-8-sig'))
        roots = {x['id']: x for x in meta['roots']}
        tree_count = max(roots) + 1
        gen_tris = []
        degenerate = 0
        for root, f in groups:
            if not (0 <= root < tree_count):
                r['issues'].append('root id out of range %d' % root)
                continue
            if not v2.runtime_donor(roots[root]):
                r['issues'].append('root %d not a runtime donor (stride %s, %s)' % (
                    root, roots[root].get('vertex_stride'), roots[root].get('effect')))
            if not v2.diffuse_ref(roots[root]):
                r['issues'].append('root %d has no diffuse0' % root)
            if not np.isfinite(f).all() or np.abs(f).max() > 1e5:
                r['issues'].append('non-finite/huge vertex in root %d' % root)
            pos = f[:, 0:3].astype(np.float64).reshape(-1, 3, 3)
            nrm = np.linalg.norm(f[:, 3:6], axis=1)
            if np.abs(nrm - 1).max() > 0.02:
                r['issues'].append('non-unit normals in root %d' % root)
            area = np.linalg.norm(np.cross(pos[:, 1] - pos[:, 0], pos[:, 2] - pos[:, 0]), axis=1) / 2
            degenerate += int((area < 1e-6).sum())
            gen_tris.append(pos)
        gen = np.concatenate(gen_tris) if gen_tris else np.zeros((0, 3, 3))
        faces = v2.read_all_faces(export.with_suffix('').with_suffix('.obj'))
        orig = tri_arrays(faces)
        eyes = sample_eyes(faces)
        origins = np.repeat(eyes, len(dirs), axis=0)
        rays = np.tile(dirs, (len(eyes), 1))
        t_orig = ray_hits(orig, origins, rays, args.ray_distance)
        t_gen = ray_hits(gen, origins, rays, args.ray_distance)
        t_all = np.minimum(t_orig, t_gen)
        up_mask = np.tile(np.arange(len(dirs)) == 0, len(eyes))
        def pct(t, mask):
            m = t[mask]
            return round(100.0 * np.isfinite(m).mean(), 1) if len(m) else None
        clear = t_all[up_mask]
        clear = clear[np.isfinite(clear)] + EYE
        r.update(
            triangles=int(len(gen)), degenerate=degenerate, eye_samples=int(len(eyes)),
            up_covered_before=pct(t_orig, up_mask), up_covered_after=pct(t_all, up_mask),
            side_covered_before=pct(t_orig, ~up_mask), side_covered_after=pct(t_all, ~up_mask),
            ceiling_clearance_min=round(float(clear.min()), 2) if len(clear) else None,
            ceiling_clearance_median=round(float(np.median(clear)), 2) if len(clear) else None,
            low_ceiling_samples=int((clear < 2.2).sum()),
        )
        r['ok'] = not r['issues']
        results.append(r)
        print('%-22s ok=%s tris=%6d up %5s%% -> %5s%%  side %5s%% -> %5s%%  clear med %s min %s %s' % (
            r['model'], r['ok'], r['triangles'], r['up_covered_before'], r['up_covered_after'],
            r['side_covered_before'], r['side_covered_after'], r['ceiling_clearance_median'],
            r['ceiling_clearance_min'], '; '.join(r['issues'][:2])), flush=True)
    (args.output_dir / 'verify_report.json').write_text(json.dumps(results, indent=2), encoding='utf-8')
    lines = ['# Enclosure verification', '',
             '| scene | format | tris | up covered before → after | sides before → after | ceiling clearance median / min | issues |',
             '|---|---|---:|---|---|---|---|']
    for r in results:
        lines.append('| %s | %s | %d | %s%% → %s%% | %s%% → %s%% | %s / %s m | %s |' % (
            r['model'], 'ok' if r['ok'] else 'FAIL', r['triangles'], r['up_covered_before'], r['up_covered_after'],
            r['side_covered_before'], r['side_covered_after'], r['ceiling_clearance_median'],
            r['ceiling_clearance_min'], '; '.join(r['issues']) or '-'))
    (args.output_dir / 'verify_report.md').write_text('\n'.join(lines) + '\n', encoding='utf-8')
    bad = [r for r in results if not r['ok']]
    print('scenes=%d failed=%d' % (len(results), len(bad)))
    return 1 if bad else 0


if __name__ == '__main__':
    sys.exit(main())
