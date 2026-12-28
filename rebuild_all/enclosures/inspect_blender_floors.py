import json
import sys
from pathlib import Path,PureWindowsPath
import bpy

root=Path(__file__).resolve().parent.parent
models=set(sys.argv[sys.argv.index('--')+1:])
manifest=json.loads((root/'enclosures/coverage_manifest_v3.json').read_text())
for row in manifest['scenes']:
    if row['model'] not in models:
        continue
    rel=Path(*PureWindowsPath(row['scene']).parts).with_suffix('')
    report=json.loads((root/'materialized/reports'/rel.with_suffix('.materials.json')).read_text(encoding='utf-8-sig'))
    refs={m['material']:str(m.get('diffuse0',{}).get('source_xnb','')) for m in report['materials']}
    bpy.ops.wm.open_mainfile(filepath=str(root/'materialized/scenes'/rel.with_suffix('.blend')),load_ui=False,use_scripts=False)
    candidates=[]
    for obj in bpy.data.objects:
        if obj.type!='MESH' or obj.hide_render:
            continue
        for face in obj.data.polygons:
            normal=obj.matrix_world.to_3x3()@face.normal
            if abs(normal.y)<.98 or face.area<.5:
                continue
            mat=obj.data.materials[face.material_index]
            p=obj.matrix_world@face.center
            candidates.append({'area':face.area,'normal_y':normal.y,'position':list(p),'material':mat.name if mat else None,'source':refs.get(mat.name,'') if mat else ''})
    candidates.sort(key=lambda x:x['area'],reverse=True)
    print('FLOOR_DIAGNOSTIC',row['model'],json.dumps(candidates[:12]),flush=True)
