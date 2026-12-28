#!/usr/bin/env python3
"""Pure geometry tests runnable with Blender's Python, no game, no GPU."""
import json
import math
from pathlib import Path
import sys

sys.path.insert(0,str(Path(__file__).resolve().parent))
import roof_candidates as r


WALL = {"visible":True,"effect":"RenderDeferredEffect",
        "diffuse_xnb":"../textures/surface/structure/stone/wall_stone02_0",
        "material":"xnb_root_0000","wall_surface":True,"floor_surface":False}
FLOOR = {"visible":True,"effect":"RenderDeferredEffect",
         "diffuse_xnb":"../textures/surface/structure/floor/marblefloor00_0",
         "material":"xnb_root_0001","wall_surface":False,"floor_surface":True}
ROOTS = {0:WALL,1:FLOOR}


def p(x,y,z):
    return r.qpoint((x,y,z))


def room(x0=0,z0=0,x1=6,z1=5,y0=0,y1=3,open_wall=None):
    """A fully source-like room: 8 wall triangles and 2 floor triangles."""
    a=(x0,z0);b=(x1,z0);c=(x1,z1);d=(x0,z1)
    points=(a,b,c,d)
    faces=[]
    for i in range(4):
        if i==open_wall:
            continue
        x,z=points[i]
        q,w=points[(i+1)%4]
        p0=p(x,y0,z);p1=p(q,y0,w)
        t0=p(x,y1,z);t1=p(q,y1,w)
        faces.append(((p0,p1,t1),0))
        faces.append(((p0,t1,t0),0))
    a=p(x0,y0,z0);b=p(x1,y0,z0);c=p(x1,y0,z1);d=p(x0,y0,z1)
    faces.extend([((a,b,c),1),((a,c,d),1)])
    return faces


def check(cond,what):
    if not cond:
        raise AssertionError(what)


def test_simple_room():
    candidates,stats=r.identify(room(),ROOTS)
    check(len(candidates)==1, "closed wall rim must yield one review-only candidate: "+str(stats))
    item=candidates[0]
    check(math.isclose(item["area"],30.0), "area 30")
    check(len(item["faces"])==2, "two ears on rectangle")
    check(item["witness"]["floor_hits"]==item["witness"]["sample_count"],"floor evidence")
    for a,b,c in item["faces"]:
        check(r.cross2(item["poly"][a],item["poly"][b],item["poly"][c])>0,"downward winding")
    text,mtl=r.obj_artifact(candidates,ROOTS,"synthetic_closed_room","f"*64)
    check(text.count("\nf ")==2 and "REVIEW_REQUIRED" in text and "original_diffuse_xnb" in text,"OBJ/material provenance")
    check("wall_stone02_0" in mtl,"native wall texture is labeled")
    print("PASS synthetic closed structural walls: 1 REVIEW_REQUIRED candidate, area=30, 2 triangles, true floor")


def test_open_doorway():
    candidates,stats=r.identify(room(open_wall=0),ROOTS)
    check(candidates==[], "missing top rim side must never be auto-closed")
    check(stats["open_or_branch_components"]>0,"open edge graph counted")
    print("PASS open rim / door boundary: fail closed")


def test_hole_preserved():
    faces=room()
    faces.extend(room(2,2,4,4)[:8]) # 2x2 inner wall rim/shaft; area=4 (< MIN_AREA)
    candidates,stats=r.identify(faces,ROOTS)
    check(not candidates, "nested SMALL skylight/portal hole must block outer roof")
    check(stats["rejected_reasons"].get("nested_upper_rim_or_portal_hole",0)>0,
          "hole must be explicitly diagnosed")
    print("PASS nested 2x2 portal/shaft (below area threshold): parent roof blocked")


def test_existing_roof():
    faces=room()
    a=p(0,3,0);b=p(6,3,0);c=p(6,3,5);d=p(0,3,5)
    faces.extend([((a,b,c),1),((a,c,d),1)])
    candidates,stats=r.identify(faces,ROOTS)
    check(not candidates,"preexisting ceiling must prevent duplicate cap")
    print("PASS existing native ceiling: duplicate candidate rejected")


def test_nonmanifold():
    faces=room()
    faces.append(faces[1]) # exact top edge seen by multiple vertical faces
    candidates,stats=r.identify(faces,ROOTS)
    check(not candidates,"duplicated upper wall face must fail closed")
    check(stats["ambiguous_incidence_edges"]>0,"incidence ambiguity recorded")
    print("PASS duplicate nonmanifold upper face: fail closed")


def test_outdoor_gating():
    sample={"scene":"BattleField\\bf_s1.xml", "model":"bf_s1",
            "model_path":r"D:\SteamLibrary\steamapps\common\Magicka\Content\Levels\BattleField\bf_s1.xnb",
            "indoor":False,"status":"ready"}
    result,candidates=r.process_model([sample],Path(__file__).resolve().parent)
    check(result["status"]=="SKIPPED_OUTDOOR" and candidates is None,"outdoor cannot be capped")
    sample["indoor"]=None
    result,candidates=r.process_model([sample],Path(__file__).resolve().parent)
    check(result["status"]=="SKIPPED_INDOOR_UNCONFIRMED" and candidates is None,"unknown cannot be capped")
    sample["indoor"]=True
    result,candidates=r.process_model([sample],Path(__file__).resolve().parent)
    check(result["status"]=="AWAITING_ORIGINAL_OBJ_EXPORT" and candidates is None,"no source OBJ cannot invent roof")
    print("PASS outdoor, unknown, and missing OBJ: no roof emission")


def test_unsafe_geometry():
    check(not r.simple([(0,0),(5,5),(0,5),(5,0)]),"self crossing")
    check(r.triangulate([(0,0),(5,5),(0,5),(5,0)]) is None,"no self-crossing triangulation")
    try:
        r.safe_path(Path(__file__).parent,"../../game/roof")
    except r.InvalidSource:
        pass
    else:
        raise AssertionError("traversal accepted")
    print("PASS self-intersection and output-path traversal: rejected")


def main():
    for test in (test_simple_room,test_open_doorway,test_hole_preserved,
                 test_existing_roof,test_nonmanifold,test_outdoor_gating,test_unsafe_geometry):
        test()
    print("ALL TESTS PASS")


if __name__=="__main__":
    try:
        main()
    except Exception:
        import traceback
        traceback.print_exc()
        sys.exit(1)
