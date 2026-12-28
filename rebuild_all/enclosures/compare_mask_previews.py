"""Compare PNG pixel-stream hashes, ignoring timing and metadata chunks."""
import hashlib
import argparse
import json
import struct
import zlib
from pathlib import Path

HERE=Path(__file__).resolve().parent
before=HERE/'blender_visual_r16_gamepoints'

def pixels(path):
    raw=path.read_bytes()
    assert raw[:8]==b'\x89PNG\r\n\x1a\n'
    chunks=[]
    layout=None
    at=8
    while at<len(raw):
        size=struct.unpack_from('>I',raw,at)[0]
        kind=raw[at+4:at+8]
        value=raw[at+8:at+8+size]
        if kind==b'IHDR': layout=value
        if kind==b'IDAT': chunks.append(value)
        at+=size+12
    return layout,hashlib.sha256(zlib.decompress(b''.join(chunks))).hexdigest()

def main():
    parser=argparse.ArgumentParser()
    parser.add_argument('--after',default='blender_visual_r16_masked')
    args=parser.parse_args()
    after=HERE/args.after
    rows=json.loads((after/'batch_render_report.json').read_text(encoding='utf8'))
    assert len(rows)==47 and all(r['status']!='failed' for r in rows)
    changes=[]
    for row in rows:
        tag=row['scene'].replace('\\','__').replace('.xml','')
        files=[]
        for eye in range(2):
            for variant in ('original','rooms_v2','r16_full'):
                name='panorama_p%d_%s.png'%(eye,variant)
                if pixels(before/tag/name)!=pixels(after/tag/name): files.append(name)
        changes.append(dict(scene=row['scene'],model=row['model'],changed_pngs=files,
            changed_count=len(files),material_preview=row['material_counts']))
    result=dict(compared_scenes=47,compared_pngs=282,
        changed_scenes=sum(bool(r['changed_count']) for r in changes),
        changed_pngs=sum(r['changed_count'] for r in changes),
        meaning='Equal decoded PNG IDAT streams prove identical pixels; changed scenes require visual follow-up.',scenes=changes)
    (after/'mask_comparison.json').write_text(json.dumps(result,indent=2),encoding='utf8')
    print(json.dumps({k:v for k,v in result.items() if k!='scenes'}))
    print('\n'.join(r['scene']+' '+str(r['changed_count']) for r in changes if r['changed_count']))

if __name__=='__main__': main()
