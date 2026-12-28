"""Small manually bounded wc_s1 ceiling study, separate from rejected r16.

Reuses the previously researched source axes, woodboards root44 and corridor
limits. No box, automatic wall extensions, new collision or installation.
"""
import json
import math
import sys
from pathlib import Path

import bpy
from mathutils import Vector

HERE=Path(__file__).resolve().parent
sys.path.insert(0,str(HERE))
import blender_visual_audit as audit
import generate_enclosures as binary

def main():
    dest=HERE/'manual_review_wc_s1'
    dest.mkdir(exist_ok=False)
    row=next(r for r in audit.read(HERE/'coverage_manifest_v3.json')['scenes'] if r['model']=='wc_s1')
    source=audit.ROOT/'materialized/scenes/WizardCastle/wc_s1.blend'
    source_report=audit.read(audit.ROOT/'materialized/reports/WizardCastle/wc_s1.materials.json')
    source_hash=audit.sha(source)
    assert source_hash==source_report['output_blend']['sha256']
    bpy.ops.wm.open_mainfile(filepath=str(source),load_ui=False,use_scripts=False)
    original=[o for o in bpy.data.objects if o.type=='MESH' and not o.hide_render]
    eyes,diagnostics=audit.locator_points(original,'wc_s1')
    assert eyes is not None
    # For the first local room, use start0/move0 rather than distant level exit.
    accepted={r['locator']:Vector(r['eye']) for r in diagnostics if 'eye' in r}
    eyes=[accepted['start0'],accepted['move0']]
    old=audit.overlay(HERE/'generated_v3'/row['binary'],row['binary_sha256'])
    corners=[((u-v)*.5,2.42,(u+v)*.5) for u,v in ((17.5,35.4),(32,35.4),(32,53.9),(17.5,53.9))]
    vertices=[binary.vertex(corners[i],(corners[i][0]*.18,corners[i][2]*.18),(0,-1,0),(1,0,0)) for i in (0,1,2,0,2,3)]
    mesh=bpy.data.meshes.new('Manual starter corridor ceiling')
    mesh.from_pydata([v[:3] for v in vertices],[],[(0,1,2),(3,4,5)])
    uv=mesh.uv_layers.new(name='UVMap')
    for loop,vertex in zip(uv.data,vertices):
        loop.uv=vertex[6:8]
    mesh.materials.append(bpy.data.materials['xnb_root_0044'])
    patch=bpy.data.objects.new(mesh.name,mesh)
    patch['source_material_root']=44
    patch['design_reference']='FirstPersonMod/research/map/ceilings/WizardCastleCeiling.cs'
    patch['scope']='Starter corridor only; not the complete level'
    bpy.context.scene.collection.objects.link(patch)
    mats=audit.flatten()
    scene,camera=audit.scene_setup(960)
    files=[]
    for eye_num,eye in enumerate(eyes):
        for view,yaw,pitch in (('panorama',0,0),('forward',90,10),('roof',0,75)):
            camera.data.type='PANO' if view=='panorama' else 'PERSP'
            camera.data.sensor_fit='VERTICAL'
            camera.data.sensor_height=32
            camera.data.lens=16/math.tan(math.radians(78)/2)
            scene.render.resolution_x=960
            scene.render.resolution_y=480 if view=='panorama' else 540
            audit.set_camera(camera,eye,yaw,pitch)
            for variant in ('original','r16_rejected','manual_ceiling'):
                patch.hide_render=variant!='manual_ceiling'
                for obj in old:
                    obj.hide_render=variant!='r16_rejected'
                path=dest/('eye%d_%s_%s.png'%(eye_num,view,variant))
                scene.render.filepath=str(path)
                bpy.ops.render.render(write_still=True)
                files.append(str(path))
    for obj in old:
        obj.hide_render=True
        obj.hide_set(True)
    patch.hide_render=False
    patch.select_set(True)
    bpy.context.view_layer.objects.active=patch
    camera.data.type='PERSP'
    audit.set_camera(camera,eyes[0],90,10)
    bpy.ops.wm.save_as_mainfile(filepath=str(dest/'wc_s1_local_ceiling_review.blend'),check_existing=False,relative_remap=False)
    raw=(HERE/'generated_v3'/row['binary']).read_bytes()
    import struct
    plen=struct.unpack_from('<i',raw,8)[0]
    native_path=raw[16:16+plen].decode('utf8')
    native_hash=raw[16+plen:48+plen].hex()
    binary.write_binary(dest/'wc_s1_local_ceiling_review.bin',native_path,native_hash,{44:vertices})
    assert audit.sha(source)==source_hash
    (dest/'review_report.json').write_text(json.dumps(dict(status='prototype_requires_visual_review',
        source_blend=str(source),source_sha256=source_hash,source_xnb=native_path,
        source_xnb_sha256=native_hash,eye_positions_y_up=[list(p) for p in eyes],
        triangles=2,native_donor_root=44,ceiling_y=2.42,
        limits_uv=[17.5,32,35.4,53.9],scope='Starter corridor only; not complete wc_s1',
        collision_added=False,installed=False,material_counts=mats,files=files),indent=2),encoding='utf8')
    print('MANUAL_CEILING_REVIEW_DONE',dest,flush=True)

if __name__=='__main__': main()
