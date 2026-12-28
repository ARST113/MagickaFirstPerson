#!/usr/bin/env python3
"""Independently validate a roof scan catalog and every generated OBJ.

Run using Blender 4.5 embedded Python: blender.exe -b -t 1 --python verify_catalog.py -- OUTPUT_DIR
"""
import collections
import hashlib
import json
import math
import sys
from pathlib import Path


def test(condition, message):
    if not condition:
        raise AssertionError(message)


def hash_file(path):
    h = hashlib.sha256()
    with path.open('rb') as inp:
        for block in iter(lambda:inp.read(1024*1024),b''):
            h.update(block)
    return h.hexdigest()


def verify_obj(path, candidate_info, expected_material):
    vertices=[];uv=[];normals=[];faces=[];mtl=None
    for line in path.read_text(encoding='utf-8').splitlines():
        parts=line.strip().split()
        if not parts or parts[0].startswith('#'):
            continue
        if parts[0]=='v':
            test(len(parts)==4,'non-XYZ vertex')
            vertices.append(tuple(map(float,parts[1:])))
        elif parts[0]=='vt':
            test(len(parts)==3,'bad texcoord')
            uv.append(tuple(map(float,parts[1:])))
        elif parts[0]=='vn':
            test(len(parts)==4,'bad normal')
            normals.append(tuple(map(float,parts[1:])))
        elif parts[0]=='f':
            test(len(parts)==4,'nontriangular face')
            tri=[]
            for spec in parts[1:]:
                fields=spec.split('/')
                test(len(fields)==3,'incomplete OBJ face')
                ids=[int(x)-1 for x in fields]
                test(all(i>=0 for i in ids),'zero or negative OBJ indices')
                tri.append(ids)
            faces.append(tri)
        elif parts[0]=='mtllib':
            mtl=parts[1]
    test(mtl==expected_material.name,'MTL reference mismatch')
    test(len(vertices)==sum(c['vertex_count'] for c in candidate_info),'candidate vertex count mismatch')
    test(len(uv)==len(vertices),'candidate vertex UV count mismatch')
    test(len(faces)==sum(c['triangle_count'] for c in candidate_info),'candidate triangle count mismatch')
    test(len(normals)==len(candidate_info),'one native down normal per candidate')
    test(all(len(v)==3 and all(math.isfinite(x) for x in v) for v in vertices),'nonfinite vertex')
    area=0.0
    for v_index,v in enumerate(vertices):
        test(math.isclose(uv[v_index][0],v[0]*.18,abs_tol=2e-5) and
             math.isclose(uv[v_index][1],v[2]*.18,abs_tol=2e-5),
             'UV does not match source-proven XNA XYZ tiling')
    for tri in faces:
        a,b,c=(vertices[t[0]] for t in tri)
        for vi,uv_idx,n_idx in tri:
            test(vi<len(vertices) and uv_idx<len(uv) and n_idx<len(normals),
                 'index outside OBJ arrays')
            test(vi==uv_idx,'world UV discontinuity')
            test(normals[n_idx]==(0.0,-1.0,0.0),'candidate normal not downward')
        cross_y=(b[2]-a[2])*(c[0]-a[0])-(b[0]-a[0])*(c[2]-a[2])
        test(cross_y < -1e-7,'inverted or degenerate roof triangle')
        test(max(abs(a[1]-b[1]),abs(b[1]-c[1])) < .08,'nonplanar roof candidate')
        area+=abs(cross_y)*.5
    expected=sum(c['area_world_units2'] for c in candidate_info)
    test(math.isclose(area,expected,rel_tol=.001,abs_tol=.01),
         'generated OBJ projected area mismatch')
    test('original_xnb_diffuse0' in expected_material.read_text(encoding='utf-8'),
         'missing native texture provenance in material')
    return len(faces),area


def main(output):
    manifest=json.loads((output/'roof_candidate_manifest.json').read_text(encoding='utf-8'))
    models=manifest['models']
    test(manifest['schema']==1,'unsupported schema')
    test(manifest['selected_model_count']==len(models),'wrong unique model count')
    test(manifest['selected_scene_rows']==sum(len(r['scenes']) for r in models),'scene row count mismatch')
    test(hash_file(Path(manifest['source_scene_manifest']))==manifest['source_scene_manifest_sha256'],
         'scene manifest source hash changed')
    totals=collections.Counter(m['status'] for m in models)
    test(dict(totals)==manifest['status_counts'],'status counts mismatch')
    expected_obj_names=[]
    real_candidates=0
    area=0.0
    for model in models:
        accepted=model['status']=='REVIEW_REQUIRED'
        test((model['review_state']=='REVIEW_REQUIRED')==accepted,'review status mismatch')
        test(bool(model['candidates'])==accepted,'object emitted without review or absent for reviewed model')
        if accepted:
            test(all(x['indoor'] is True for x in model['scenes']),
                 'proposed roof for outdoor/unknown scene')
            test(model.get('source_obj_sha256')==hash_file(Path(model['source_obj'])),
                 'source exported OBJ changed')
            test('source_xnb_sha256' in model,'source XNB provenance missing')
            obj=output/model['candidate_obj']
            mtl=output/model['candidate_mtl']
            test(obj.is_file() and mtl.is_file(),'review candidate files missing')
            tris,projected=verify_obj(obj,model['candidates'],mtl)
            test(tris>0,'empty review mesh')
            expected_obj_names.append(obj.name)
            real_candidates+=len(model['candidates'])
            area+=projected
        else:
            test('candidate_obj' not in model and 'candidate_mtl' not in model,
                 'unsafe material created for blocked scene')
    test(set(expected_obj_names)==set(p.name for p in output.glob('*.roof_candidates.obj')),
         'unexpected candidate roof files')
    print('CATALOG_VALID: scene_rows=%d unique_models=%d candidates=%d candidate_triangles_area=%.4f statuses=%s' %
          (manifest['selected_scene_rows'],len(models),real_candidates,area,dict(totals)))


if __name__=='__main__':
    try:
        args=sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else sys.argv[1:]
        test(len(args)==1,'Usage: verify_catalog.py -- <output_dir>')
        main(Path(args[0]).resolve(strict=True))
    except Exception:
        import traceback
        traceback.print_exc()
        sys.exit(1)
