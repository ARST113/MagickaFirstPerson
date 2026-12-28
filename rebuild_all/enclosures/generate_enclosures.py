"""Source-derived FPS enclosure overlays. Never modifies original content.

Wall tops are extended upward at their original XZ coordinates and UV density.
Indoor floors may supply a ceiling footprint only if architectural wall segments
surround the triangle on at least three sides. No convex hull, doorway bridge,
terrain, prop, collision, or outdoor blanket ceiling is generated.
"""
import collections
import hashlib
import json
import math
import re
import struct
from pathlib import Path

HERE = Path(__file__).resolve().parent
BASE = HERE.parent
WALL_RISE = 6.0
CEILING_RISE = 6.0


def sha(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def sub(a, b): return tuple(x-y for x, y in zip(a, b))
def cross(a, b): return (a[1]*b[2]-a[2]*b[1], a[2]*b[0]-a[0]*b[2], a[0]*b[1]-a[1]*b[0])
def length(a): return math.sqrt(sum(x*x for x in a))
def norm(a):
    n = length(a)
    return tuple(x/n for x in a) if n > 1e-8 else (0, 0, 0)
def qp(a): return tuple(round(x, 3) for x in a)


def donor_kind(r):
    texture = next((t['xnb_ref'].replace('\\', '/').lower() for t in r['texture_refs'] if t['role'] == 'diffuse0'), '')
    if not (r.get('visible_in_game') and r.get('exported') and r.get('vertex_stride') == 60 and r.get('uv0_exported') and r.get('effect') == 'RenderDeferredEffect'):
        return None
    if any(s in texture for s in ('/surface/structure/stone/wall', '/surface/structure/stone/brick', '/surface/structure/wall/')):
        return 'wall'
    if '/surface/structure/floor/' in texture and not any(s in texture for s in ('carpet', 'cloth', 'decal', 'rug')):
        return 'floor'
    return None


def read_obj(path, roots):
    positions, uvs, faces = [], [], []
    root = None
    for line in path.open(encoding='utf-8-sig'):
        fields = line.split()
        if not fields: continue
        if fields[0] == 'o':
            match = re.match(r'root_(\d+)_visible$', fields[1])
            root = int(match[1]) if match else None
        elif fields[0] == 'v': positions.append(tuple(map(float, fields[1:4])))
        elif fields[0] == 'vt': uvs.append(tuple(map(float, fields[1:3])))
        elif fields[0] == 'f' and root in roots:
            assert len(fields) == 4, 'non-triangle source'
            verts = []
            for field in fields[1:]:
                ids = field.split('/')
                verts.append((positions[int(ids[0])-1], uvs[int(ids[1])-1]))
            faces.append((root, verts))
    return faces


def top_edges(faces, roots):
    counts = collections.Counter()
    candidates = []
    for root, vs in faces:
        if roots[root] != 'wall': continue
        normal = norm(cross(sub(vs[1][0], vs[0][0]), sub(vs[2][0], vs[0][0])))
        if abs(normal[1]) > .12: continue
        for i in range(3):
            a, b, c = vs[i], vs[(i+1)%3], vs[(i+2)%3]
            key = tuple(sorted((qp(a[0]), qp(b[0]))))
            counts[key] += 1
            if abs(a[0][1]-b[0][1]) < .03 and .35 <= length(sub(a[0], b[0])) <= 60 and min(a[0][1], b[0][1])-c[0][1] > .6:
                candidates.append((key, root, a, b, c, normal))
    # Welding across material roots rejects internal triangle seams too.
    return [v for v in candidates if counts[v[0]] == 1]


def surround(p, edges):
    """Evidence in 3 of 4 angular sectors; cap footprint remains source floor."""
    sectors = set()
    for _, _, a, b, _, _ in edges:
        dx, dz = b[0][0]-a[0][0], b[0][2]-a[0][2]
        d2 = dx*dx+dz*dz
        t = max(0, min(1, ((p[0]-a[0][0])*dx+(p[2]-a[0][2])*dz)/d2))
        near = (a[0][0]+t*dx, (a[0][1]+b[0][1])/2, a[0][2]+t*dz)
        delta = sub(near, p)
        distance = math.hypot(delta[0], delta[2])
        if .2 < distance < 24 and 1.2 < delta[1] < 9:
            sectors.add(int((math.atan2(delta[2], delta[0])+math.pi)/(math.pi/2))%4)
    return len(sectors) >= 3


def vertex(p, uv, normal, tangent):
    return tuple(p)+tuple(normal)+tuple(uv)+(1., 1., 1., 1.)+tuple(tangent)


def generate(faces, roots, allow_ceiling=True):
    groups = collections.defaultdict(list)
    edges = top_edges(faces, roots)
    extensions = []
    for key, root, a, b, c, normal in edges:
        # Derive dUV/dY on the original wall plane, removing edgewise UV change.
        edge = sub(b[0], a[0]); drop = sub(c[0], a[0])
        horizontal2 = edge[0]**2+edge[2]**2
        t = (drop[0]*edge[0]+drop[2]*edge[2])/horizontal2
        dy = drop[1]-t*edge[1]
        gradient = tuple((c[1][k]-a[1][k]-t*(b[1][k]-a[1][k]))/dy for k in (0, 1))
        topa = ((a[0][0], a[0][1]+WALL_RISE, a[0][2]), tuple(a[1][k]+WALL_RISE*gradient[k] for k in (0,1)))
        topb = ((b[0][0], b[0][1]+WALL_RISE, b[0][2]), tuple(b[1][k]+WALL_RISE*gradient[k] for k in (0,1)))
        tangent = norm(edge)
        quad = [vertex(*v, normal, tangent) for v in (a, b, topb, topa)]
        # Preserve original face winding: its third point was below the edge;
        # extension lies above, so reverse edge direction.
        groups[root].extend([quad[i] for i in (1,0,3,1,3,2)])
        extensions.append({'root': root, 'source_edge': [a[0], b[0]], 'rise': WALL_RISE})
    ceiling_count = 0
    if allow_ceiling:
        for root, vs in faces:
            if roots[root] != 'floor': continue
            n = norm(cross(sub(vs[1][0], vs[0][0]), sub(vs[2][0], vs[0][0])))
            if abs(n[1]) < .995 or max(v[0][1] for v in vs)-min(v[0][1] for v in vs) > .03: continue
            center = tuple(sum(v[0][k] for v in vs)/3 for k in range(3))
            if not surround(center, edges): continue
            # Every projected ceiling triangle exactly copies an existing floor;
            # floor holes and stair slopes remain holes in the overhead surface.
            order = (0,1,2) if n[1] < 0 else (2,1,0)
            tangent = norm(sub(vs[1][0], vs[0][0]))
            for i in order:
                p, uv = vs[i]
                groups[root].append(vertex((p[0], p[1]+CEILING_RISE, p[2]), uv, (0,-1,0), tangent))
            ceiling_count += 1
    return groups, extensions, ceiling_count


def write_binary(path, model_path, source_hash, groups):
    # MENC v1: source path+SHA256, scene-local donor groups, native stride60.
    batches = [(root, vs[start:start+60000]) for root, vs in sorted(groups.items()) for start in range(0,len(vs),60000)]
    with path.open('wb') as f:
        encoded = model_path.replace('\\','/').encode('utf-8')
        f.write(b'MENC'+struct.pack('<iii',1,len(encoded),len(batches)))
        f.write(encoded); f.write(bytes.fromhex(source_hash))
        for root, vs in batches:
            f.write(struct.pack('<ii',root,len(vs)))
            for v in vs: f.write(struct.pack('<15f',*v))


def write_obj(path, groups):
    with path.open('w', encoding='utf-8') as f:
        f.write('# Generated FPS overlay, XNA XYZ. Native donor root IDs; no source edits.\n')
        offset = 1
        for root, vs in sorted(groups.items()):
            f.write('o generated_donor_root_%04d\nusemtl xnb_root_%04d\n'%(root,root))
            for v in vs: f.write('v %.8g %.8g %.8g\n'%v[:3])
            for v in vs: f.write('vt %.8g %.8g\n'%v[6:8])
            for i in range(0,len(vs),3):
                ids = [j+offset for j in range(i,i+3)]
                f.write('f '+' '.join('%d/%d'%(j,j) for j in ids)+'\n')
            offset += len(vs)


def main():
    out = HERE/'generated'; out.mkdir(parents=True,exist_ok=True)
    manifest = []
    cache = {}
    export_index = {}
    for directory in (BASE/'output/geometry_obj', BASE/'exports', BASE/'recovery'):
        for path in directory.rglob('*.export.json'):
            data = json.loads(path.read_text(encoding='utf-8-sig'))
            export_index.setdefault(data.get('source_sha256','').lower(), path)
    for entry in json.loads((BASE/'output/scene_manifest.json').read_text(encoding='utf-8-sig')):
        rec = dict(scene=entry['scene'], model=entry['model'], indoor=entry['indoor'], status='pending', wall_extensions=0, ceiling_triangles=0)
        manifest.append(rec)
        if not entry['indoor']:
            rec['status']='outdoor_excluded'; continue
        source = Path(entry['model_path']); source_hash = sha(source)
        rec['source_sha256']=source_hash
        if source_hash in cache:
            rec.update(cache[source_hash]); rec['status']='shared_model_generated' if rec.get('binary') else rec['status']; continue
        export = export_index.get(source_hash)
        if export is None:
            rec['status']='source_export_missing'; continue
        metadata = json.loads(export.read_text(encoding='utf-8-sig'))
        roots = {r['id']: donor_kind(r) for r in metadata['roots'] if donor_kind(r)}
        faces = read_obj(export.with_suffix('').with_suffix('.obj'), roots)
        groups, extensions, caps = generate(faces, roots)
        rec.update(wall_extensions=len(extensions),ceiling_triangles=caps,donor_roots=sorted(groups),source_export=str(export.relative_to(BASE)),generated_vertices=sum(map(len,groups.values())))
        if groups:
            name = entry['model']+'_'+source_hash[:12]
            relative = source.relative_to(BASE.parent.parent).as_posix()
            binary = out/(name+'.bin')
            write_binary(binary,relative,source_hash,groups)
            write_obj(out/(name+'.obj'),groups)
            (out/(name+'.provenance.json')).write_text(json.dumps({'generated_geometry':True,'method':'source wall upper-edge extrusion and source-floor-footprint ceiling','height_is_inferred':True,'collision_added':False,'source_sha256':source_hash,'source_model':relative,'wall_extensions':extensions,'ceiling_triangles':caps},indent=2),encoding='utf-8')
            rec.update(status='generated_requires_game_review',binary=str(binary.relative_to(HERE)),binary_sha256=sha(binary))
        else: rec['status']='no_supported_architectural_enclosure'
        cache[source_hash]={k:v for k,v in rec.items() if k not in ('scene','model','indoor')}
    (HERE/'coverage_manifest.json').write_text(json.dumps({'format':'MENC-v1','scenes':manifest,'counts':dict(collections.Counter(r['status'] for r in manifest))},indent=2),encoding='utf-8')
    names = {}
    for r in manifest:
        if r.get('binary'):
            for name in (Path(r['scene'].replace('\\','/')).stem,r['model']):
                names[name.lower()] = Path(r['binary']).name
    (out/'enclosures.index').write_text(''.join(name+'\t'+binary+'\n' for name,binary in sorted(names.items())),encoding='utf-8')
    print(json.dumps({'scenes':len(manifest),'counts':dict(collections.Counter(r['status'] for r in manifest)),'wall_extensions':sum(r['wall_extensions'] for r in manifest),'ceiling_triangles':sum(r['ceiling_triangles'] for r in manifest)}))


if __name__ == '__main__': main()
