"""Render actual saved Blender levels with the exact r16 binary overlays.

Read-only for source assets. Output: original / local additions / full r16
360-degree panoramas from two floor points, plus a review-only .blend copy.
All pictures use texture emission and black empty space to expose geometry.
This is a geometry/texture preview, not reproduction of the native lighting.
"""
import argparse
import array
import hashlib
import json
import math
import re
import struct
import sys
import time
from pathlib import Path, PureWindowsPath

import bpy
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

HERE=Path(__file__).resolve().parent
ROOT=HERE.parent


def read(path):
    return json.loads(Path(path).read_text(encoding='utf-8-sig'))


def sha(path):
    h=hashlib.sha256()
    with Path(path).open('rb') as stream:
        for block in iter(lambda:stream.read(1024*1024),b''):
            h.update(block)
    return h.hexdigest()


def overlay(path, expected):
    assert sha(path)==expected, 'Overlay differs from shipped r16'
    raw=path.read_bytes()
    magic,version,plen,groups=struct.unpack_from('<4siii',raw)
    assert magic==b'MENC' and version==1
    offset=48+plen
    result=[]
    for group in range(groups):
        donor,count=struct.unpack_from('<ii',raw,offset); offset+=8
        floats=struct.unpack_from('<%df'%(count*15),raw,offset); offset+=count*60
        positions=[floats[i:i+3] for i in range(0,len(floats),15)]
        indices=[(i,i+1,i+2) for i in range(0,count,3)]
        mesh=bpy.data.meshes.new('r16_donor_%04d_%03d'%(donor,group))
        mesh.from_pydata(positions,[],indices)
        uv=mesh.uv_layers.new(name='UVMap')
        data=array.array('f',(floats[i+k] for i in range(0,len(floats),15) for k in (6,7)))
        uv.data.foreach_set('uv',data)
        mat=bpy.data.materials.get('xnb_root_%04d'%donor)
        assert mat is not None, 'Missing native donor material '+str(donor)
        mesh.materials.append(mat)
        obj=bpy.data.objects.new(mesh.name,mesh)
        obj['native_donor_root']=donor
        obj['outer_background_shell']=group==groups-1
        bpy.context.scene.collection.objects.link(obj)
        result.append(obj)
    assert offset==len(raw)
    assert len(result[-1].data.polygons)==12, 'Last group must be outer shell'
    return result


def flatten(model=None):
    linked=unlinked=masked=complex_masks=0
    flags=read(HERE/'native_effect_flags.json')[model]['roots'] if model else {}
    for mat in bpy.data.materials:
        mat.use_nodes=True
        nodes=mat.node_tree.nodes
        image=next((n for n in nodes if n.type=='TEX_IMAGE' and n.image),None)
        output=next((n for n in nodes if n.type=='OUTPUT_MATERIAL'),None)
        if output is None:
            output=nodes.new('ShaderNodeOutputMaterial')
        emission=nodes.new('ShaderNodeEmission')
        emission.inputs['Strength'].default_value=1
        if image is not None:
            mat.node_tree.links.new(image.outputs['Color'],emission.inputs['Color'])
            linked+=1
        else:
            emission.inputs['Color'].default_value=(.35,.35,.35,1)
            unlinked+=1
        match=re.fullmatch(r'xnb_root_(\d+)',mat.name)
        native=flags.get(str(int(match[1])),{}) if match else {}
        # Decompiled ps_006: when b3 (AlphaMask0Enabled) is false, ordinary
        # diffuse alpha is clipped at 0.5 unless b2 disables it. When b3 is
        # true the shader runs a vertex-alpha/Sharpness mask curve instead.
        # The OBJ export omitted vertex colours: keep that complex mode opaque
        # for this geometry study rather than inventing a native dissolve mask.
        if native.get('alpha_mask'):
            complex_masks+=1
        if image is not None and native and not native.get('alpha_mask') and not native.get('alpha_disabled'):
            threshold=nodes.new('ShaderNodeMath')
            threshold.operation='GREATER_THAN'
            threshold.inputs[1].default_value=.5
            transparent=nodes.new('ShaderNodeBsdfTransparent')
            mix=nodes.new('ShaderNodeMixShader')
            mat.node_tree.links.new(image.outputs['Alpha'],threshold.inputs[0])
            mat.node_tree.links.new(threshold.outputs[0],mix.inputs[0])
            mat.node_tree.links.new(transparent.outputs[0],mix.inputs[1])
            mat.node_tree.links.new(emission.outputs[0],mix.inputs[2])
            mat.node_tree.links.new(mix.outputs[0],output.inputs['Surface'])
            masked+=1
        else:
            mat.node_tree.links.new(emission.outputs[0],output.inputs['Surface'])
        mat.use_backface_culling=False
    return {'materials_with_diffuse_images':linked,'materials_without_diffuse_images':unlinked,
            'simple_cutout_materials':masked,'complex_mask_materials_previewed_opaque':complex_masks,
            'mask_preview_threshold':.5,
            'mask_policy':'Shader-checked primary diffuse cutout when both alpha_disabled and alpha_mask are false; complex vertex-alpha/Sharpness mode kept opaque because exported OBJ lacks vertex colours; diffuse1/normal/native lighting not reproduced'}


def floor_points(original, report):
    # Prefer actual architectural floor/carpet materials; avoid tables/props.
    floors=set()
    for mat in report['materials']:
        ref=str(mat.get('diffuse0',{}).get('source_xnb','')).lower().replace('\\','/')
        if any(word in ref for word in ('/floor/','/ground/','floor','carpet','stairs')):
            floors.add(mat['material'])
    candidates=[]
    fallback=[]
    for obj in original:
        for face in obj.data.polygons:
            normal=obj.matrix_world.to_3x3()@face.normal
            if abs(normal.y)<.65 or face.area<.5:
                continue
            if face.material_index>=len(obj.data.materials):
                continue
            mat=obj.data.materials[face.material_index]
            p=obj.matrix_world@face.center
            point=(face.area,Vector((p.x,p.y+1.6,p.z)))
            fallback.append(point)
            if mat is not None and mat.name in floors and abs(normal.y)>.98:
                candidates.append(point)
    if not candidates:
        print('VISUAL_AUDIT_VIEWPOINT_FALLBACK original sloped/horizontal surface; manual camera review required',flush=True)
        candidates=fallback
    assert candidates, 'No original surface available for viewpoint'
    candidates.sort(key=lambda p:p[0],reverse=True)
    first=candidates[0][1]
    distant=[p for area,p in candidates[:1000] if (p-first).length>8]
    second=max(distant,key=lambda p:(p-first).length) if distant else candidates[min(1,len(candidates)-1)][1]
    return [first,second]


def locator_points(original, model):
    """Validate XNB signature candidates geometrically, before adding overlays.

    Locators name gameplay positions; source collision is not reconstructed here.
    The ray checks exclude roof centroids and cameras against source triangles.
    """
    vertices=[]
    polygons=[]
    for obj in original:
        offset=len(vertices)
        vertices.extend(obj.matrix_world@v.co for v in obj.data.vertices)
        polygons.extend(tuple(offset+i for i in p.vertices) for p in obj.data.polygons)
    tree=BVHTree.FromPolygons(vertices,polygons,all_triangles=True)
    valid=[]
    diagnostics=[]
    for line in (HERE/'source_locator_candidates.tsv').read_text(encoding='utf-8-sig').splitlines():
        fields=line.split('\t')
        if fields[0]!=model:
            continue
        name=fields[1]
        anchor=Vector(tuple(map(float,fields[2:5])))
        hit=tree.ray_cast(anchor+Vector((0,1.6,0)),Vector((0,-1,0)),8)
        entry={'locator':name,'signature_offset':int(fields[5]),'anchor':list(anchor)}
        if hit[0] is None:
            entry['rejected']='no source floor within 8 units'
            diagnostics.append(entry)
            continue
        eye=Vector((anchor.x,hit[0].y+1.6,anchor.z))
        distances=[]
        for direction in ((1,0,0),(-1,0,0),(0,0,1),(0,0,-1),(0,1,0),(0,-1,0)):
            cast=tree.ray_cast(eye,Vector(direction),.45)
            if cast[0] is not None:
                distances.append(cast[3])
        if distances:
            entry['rejected']='source triangle within 0.45 units of eye'
        else:
            entry['eye']=list(eye)
            valid.append((name,eye))
        diagnostics.append(entry)
    order={'start0':0,'move0':1,'exit':2,'start1':3,'move1':4}
    valid.sort(key=lambda item:order[item[0]])
    if not valid:
        return None,diagnostics
    first=valid[0][1]
    others=[item for item in valid[1:] if (item[1]-first).length>.5]
    if not others:
        return [first,first.copy()],diagnostics
    second=max(others,key=lambda item:(item[1]-first).length)[1]
    return [first,second],diagnostics


def set_camera(camera,eye,yaw=0,pitch=0):
    yaw,pitch=math.radians(yaw),math.radians(pitch)
    forward=Vector((math.sin(yaw)*math.cos(pitch),math.sin(pitch),math.cos(yaw)*math.cos(pitch)))
    up_hint=Vector((0,1,0)) if abs(forward.y)<.99 else Vector((0,0,1))
    right=forward.cross(up_hint).normalized()
    up=right.cross(forward).normalized()
    camera.matrix_world=Matrix.Translation(eye)@Matrix((right,up,-forward)).transposed().to_4x4()


def scene_setup(width):
    scene=bpy.context.scene
    scene.render.engine='CYCLES'
    scene.cycles.device='CPU'
    scene.cycles.samples=1
    scene.cycles.use_denoising=False
    scene.cycles.max_bounces=0
    scene.cycles.transparent_max_bounces=32
    scene.render.threads_mode='FIXED'
    scene.render.threads=4
    scene.render.resolution_x=width
    scene.render.resolution_y=width//2
    scene.render.resolution_percentage=100
    scene.render.image_settings.file_format='PNG'
    scene.render.film_transparent=False
    scene.view_settings.view_transform='Standard'
    scene.world=scene.world or bpy.data.worlds.new('Audit black void')
    scene.world.use_nodes=True
    scene.world.node_tree.nodes['Background'].inputs['Strength'].default_value=0
    for obj in bpy.data.objects:
        if obj.type=='LIGHT':
            obj.hide_render=True
    camera_data=bpy.data.cameras.new('Audit eye')
    camera_data.type='PANO'
    camera_data.panorama_type='EQUIRECTANGULAR'
    camera_data.clip_start=.15
    camera_data.clip_end=750
    camera=bpy.data.objects.new('Audit eye',camera_data)
    scene.collection.objects.link(camera)
    scene.camera=camera
    return scene,camera


def run_one(row,dest,width,perspective):
    started=time.time()
    rel=Path(*PureWindowsPath(row['scene']).parts).with_suffix('')
    base=ROOT/'materialized'/'scenes'/rel.with_suffix('.blend')
    report=ROOT/'materialized'/'reports'/rel.with_suffix('.materials.json')
    model_overlay=ROOT/'materialized'/'models_overlay'
    selected=model_overlay/'scenes'/rel.with_suffix('.blend')
    if selected.exists():
        selected_report=read(model_overlay/'reports'/rel.with_suffix('.models.json'))
    else:
        selected=base
        selected_report=read(report)
    original_hash=sha(selected)
    assert original_hash==selected_report['output_blend']['sha256']
    bpy.ops.wm.open_mainfile(filepath=str(selected),load_ui=False,use_scripts=False)
    original=[o for o in bpy.data.objects if o.type=='MESH' and not o.hide_render]
    points,viewpoint_diagnostics=locator_points(original,row['model'])
    viewpoint_policy='source XNB locator candidates, source floor ray + 1.6, eye clearance 0.45'
    if points is None:
        points=floor_points(original,read(report))
        viewpoint_policy='UNRELIABLE automatic face fallback; manual camera validation required'
    generated=overlay(HERE/'generated_v3'/row['binary'],row['binary_sha256'])
    mats=flatten(row['model'])
    scene,camera=scene_setup(width)
    files=[]
    tag=row['scene'].replace('\\','__').replace('/','__').replace('.xml','')
    folder=dest/tag
    folder.mkdir()

    def render(eye,stem):
        for variant in ('original','rooms_v2','r16_full'):
            for obj in generated:
                obj.hide_render=variant=='original' or (variant=='rooms_v2' and obj['outer_background_shell'])
            scene.render.filepath=str(folder/(stem+'_'+variant+'.png'))
            bpy.ops.render.render(write_still=True)
            files.append({'view':stem,'variant':variant,'path':scene.render.filepath})

    for number,eye in enumerate(points):
        set_camera(camera,eye)
        render(eye,'panorama_p%d'%number)
    if perspective and row['model']=='wc_s1':
        camera.data.type='PERSP'
        camera.data.sensor_fit='VERTICAL'
        camera.data.sensor_height=32
        camera.data.lens=16/math.tan(math.radians(78)/2)
        scene.render.resolution_x=960
        scene.render.resolution_y=540
        for number,eye in enumerate(points):
            for yaw,pitch in ((0,10),(90,10),(180,10),(270,10),(0,75)):
                set_camera(camera,eye,yaw,pitch)
                render(eye,'eye%d_y%03d_p%02d'%(number,yaw,pitch))
    # Save derived preview only: source scene is never saved or overwritten.
    for obj in generated:
        obj.hide_render=False
    camera.data.type='PANO'
    set_camera(camera,points[0])
    preview=folder/'review_only.blend'
    bpy.ops.wm.save_as_mainfile(filepath=str(preview),check_existing=False,relative_remap=False)
    assert sha(selected)==original_hash, 'Original Blender file changed'
    result={'scene':row['scene'],'model':row['model'],'status':'rendered_requires_visual_review',
            'source_blend':str(selected),'source_sha256':original_hash,
            'binary':row['binary'],'binary_sha256':row['binary_sha256'],
            'eye_positions_y_up':[list(p) for p in points],'camera_far':750,
            'viewpoint_policy':viewpoint_policy,'locator_diagnostics':viewpoint_diagnostics,
            'render_policy':'Cycles CPU 1 sample, diffuse0 emission, shader-checked simple cutout, complex mask mode opaque, black void; not full native shaders or lighting',
            'material_counts':mats,'files':files,'derived_blend':str(preview),
            'seconds':round(time.time()-started,1)}
    (folder/'render_report.json').write_text(json.dumps(result,indent=2),encoding='utf-8')
    print('VISUAL_AUDIT_SCENE_DONE',json.dumps({'scene':row['scene'],'renders':len(files),'seconds':result['seconds']}),flush=True)
    return result


def main():
    parser=argparse.ArgumentParser()
    parser.add_argument('--output',type=Path,required=True)
    parser.add_argument('--models',nargs='*')
    parser.add_argument('--width',type=int,default=768)
    parser.add_argument('--wizard-perspectives',action='store_true')
    args=parser.parse_args(sys.argv[sys.argv.index('--')+1:])
    if not args.output.is_absolute():
        args.output=ROOT.parent.parent/args.output
    args.output=args.output.resolve()
    args.output.relative_to(HERE)
    args.output.mkdir(parents=True,exist_ok=True)
    rows=[r for r in read(HERE/'coverage_manifest_v3.json')['scenes'] if r.get('binary')]
    if args.models:
        rows=[r for r in rows if r['model'] in args.models]
    assert rows
    results=[]
    for row in rows:
        print('VISUAL_AUDIT_START',row['scene'],flush=True)
        try:
            results.append(run_one(row,args.output,args.width,args.wizard_perspectives))
        except Exception as error:
            import traceback
            traceback.print_exc()
            results.append({'scene':row['scene'],'status':'failed','error':str(error)})
        (args.output/'batch_render_report.json').write_text(json.dumps(results,indent=2),encoding='utf-8')
    assert all(r['status']!='failed' for r in results), 'A Blender scene failed'


if __name__=='__main__':
    main()
