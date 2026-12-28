"""Independent binary/provenance audit of the extra outer background surfaces."""
import argparse
import hashlib
import json
import math
import struct
from pathlib import Path

HERE=Path(__file__).resolve().parent


def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--output',type=Path,required=True)
    args=parser.parse_args()
    manifest=json.loads((HERE/'coverage_manifest_v3.json').read_text(encoding='utf-8'))
    assert len(manifest['scenes'])==142
    rows=[]
    for entry in manifest['scenes']:
        if not entry.get('binary'):
            assert entry['indoor'] is not True
            continue
        original=(HERE/'generated_v2'/entry['v2_binary']).read_bytes()
        new=(HERE/'generated_v3'/entry['binary']).read_bytes()
        assert hashlib.sha256(original).hexdigest()==entry['v2_sha256']
        assert hashlib.sha256(new).hexdigest()==entry['binary_sha256']
        assert original[:12]==new[:12] and new[16:len(original)]==original[16:], 'Original room additions changed'
        assert struct.unpack_from('<i',new,12)[0]==struct.unpack_from('<i',original,12)[0]+1
        donor,count=struct.unpack_from('<ii',new,len(original))
        assert donor==entry['donor'] and count==36
        assert len(new)==len(original)+8+count*60
        vertices=[struct.unpack_from('<15f',new,len(original)+8+i*60) for i in range(count)]
        low,high=entry['outer_shell_bounds']
        center=[(low[k]+high[k])*.5 for k in range(3)]
        assert math.dist(low,high)<750, 'Shell outside FPS far plane'
        for i in range(0,count,3):
            p,q,r=vertices[i:i+3]
            assert all(math.isfinite(x) for v in (p,q,r) for x in v)
            assert sum((center[k]-p[k])*p[3+k] for k in range(3))>0, 'Normal not inward'
            a=[q[k]-p[k] for k in range(3)]; b=[r[k]-p[k] for k in range(3)]
            cross=(a[1]*b[2]-a[2]*b[1],a[2]*b[0]-a[0]*b[2],a[0]*b[1]-a[1]*b[0])
            assert sum(cross[k]*p[3+k] for k in range(3))>0, 'Winding not inward'
        rows.append({'scene':entry['scene'],'status':'verified','added_triangles':12,'original_v2_preserved':True})
    assert len(rows)==47
    result={'schema':'magicka-outer-shell-independent-audit-v1','scene_catalog_rows':142,
            'indoor_shells_verified':len(rows),'new_triangles':len(rows)*12,
            'fps_far_plane':750,'game_started':False,'scenes':rows}
    args.output.parent.mkdir(parents=True,exist_ok=True)
    with args.output.open('x',encoding='utf-8') as stream:
        json.dump(result,stream,indent=2)
    print('OUTER_SHELL_AUDIT verified=47/47 added_triangles=564 original_v2_unchanged=True game_started=False')


if __name__=='__main__':
    main()
