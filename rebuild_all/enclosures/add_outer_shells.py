"""Add a non-colliding far enclosure OUTSIDE each indoor source model's bounds.

Existing v2 room additions are preserved byte-for-byte inside the new binary.
The extra twelve triangles use that level's native wall donor material. They
provide a last background surface, not a claim that every room is reconstructed.
"""
import hashlib
import json
import math
import struct
from pathlib import Path

HERE = Path(__file__).resolve().parent
ROOT = HERE.parent


def shell_vertices(low, high, density):
    a,b,c = low
    x,y,z = high
    faces = [
        [(a,b,c),(a,y,c),(a,y,z),(a,b,z)],
        [(x,b,z),(x,y,z),(x,y,c),(x,b,c)],
        [(a,b,c),(a,b,z),(x,b,z),(x,b,c)],
        [(a,y,c),(x,y,c),(x,y,z),(a,y,z)],
        [(a,b,c),(x,b,c),(x,y,c),(a,y,c)],
        [(a,b,z),(a,y,z),(x,y,z),(x,b,z)],
    ]
    result=[]
    for face in faces:
        p,q,r=face[:3]
        edge=[q[k]-p[k] for k in range(3)]
        other=[r[k]-p[k] for k in range(3)]
        cross=[edge[1]*other[2]-edge[2]*other[1],edge[2]*other[0]-edge[0]*other[2],edge[0]*other[1]-edge[1]*other[0]]
        length=math.sqrt(sum(v*v for v in cross))
        normal=tuple(v/length for v in cross)
        tangent=tuple(v/math.sqrt(sum(e*e for e in edge)) for v in edge)
        fixed=max(range(3),key=lambda k:abs(normal[k]))
        axes=[k for k in range(3) if k!=fixed]
        for i in (0,1,2,0,2,3):
            pos=face[i]
            result.append(tuple(pos)+normal+(pos[axes[0]]*density,pos[axes[1]]*density)+(1.,1.,1.,1.)+tangent)
    return result


def main():
    manifest=json.loads((HERE/'coverage_manifest_v2.json').read_text(encoding='utf-8'))
    out=HERE/'generated_v3'
    out.mkdir(exist_ok=True)
    exports={}
    for directory in (ROOT/'output/geometry_obj',ROOT/'exports',ROOT/'recovery'):
        for path in directory.rglob('*.export.json'):
            meta=json.loads(path.read_text(encoding='utf-8-sig'))
            exports.setdefault(meta.get('source_sha256','').lower(),meta)
    completed={}
    names={}
    for row in manifest['scenes']:
        if not row.get('binary'):
            row['status']='outdoor_excluded' if row['indoor'] is False else 'indoor_unspecified_native_default_outdoor'
            continue
        source_name=row['binary']
        if source_name not in completed:
            raw=(HERE/'generated_v2'/source_name).read_bytes()
            magic,version,path_length,count=struct.unpack_from('<4siii',raw)
            assert magic==b'MENC' and version==1
            sha=raw[16+path_length:48+path_length].hex()
            roots=exports[sha]['roots']
            boxes=[r['bounds'] for r in roots if r.get('exported') and r.get('visible_in_game') and r.get('bounds')]
            low=[min(box[0][k] for box in boxes)-3 for k in range(3)]
            high=[max(box[1][k] for box in boxes)+3 for k in range(3)]
            verts=shell_vertices(low,high,row['texel_density'])
            name=Path(source_name).stem+'_shell.bin'
            dest=out/name
            payload=raw[:12]+struct.pack('<i',count+1)+raw[16:]
            payload+=struct.pack('<ii',row['donor'],len(verts))
            payload+=b''.join(struct.pack('<15f',*v) for v in verts)
            with dest.open('xb') as stream:
                stream.write(payload)
            completed[source_name]={
                'binary':name,'v2_binary':source_name,'v2_sha256':hashlib.sha256(raw).hexdigest(),
                'binary_sha256':hashlib.sha256(payload).hexdigest(),
                'outer_shell_bounds':[low,high],'outer_shell_triangles':12,
                'maximum_shell_span':math.dist(low,high),
                'shell_has_collision':False,
                'status':'generated_v3_outer_background_requires_game_review',
            }
        row.update(completed[source_name])
        for key in (Path(row['scene'].replace('\\','/')).stem,row['model']):
            previous=names.setdefault(key.lower(),row['binary'])
            assert previous==row['binary'], 'Ambiguous scene index'
    with (out/'enclosures.index').open('x',encoding='utf-8') as stream:
        stream.write(''.join(k+'\t'+v+'\n' for k,v in sorted(names.items())))
    manifest['format']='MENC-v1/v3-outer-background'
    manifest['limits']='Outer walls are behind all original visible geometry. No collision added; gameplay portals and final appearance still require game QA.'
    with (HERE/'coverage_manifest_v3.json').open('x',encoding='utf-8') as stream:
        json.dump(manifest,stream,indent=2)
    print('OUTER_SHELLS',len(completed),'max_span',round(max(v['maximum_shell_span'] for v in completed.values()),2))


if __name__=='__main__':
    main()
