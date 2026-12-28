"""Verify the rendered stairs, exit trigger and two recorded camera views."""
import json
import re
import sys
import math
sys.dont_write_bytecode = True
from check_bays import HERE, code, num, ranges, data, uv, physics, misses
from check_pixels import hit, bounds, box_test, args_before_end

vertices, triangles = [None], []
for line in physics.read_text().splitlines():
    if line.startswith("o "):
        slot = line.split()[-1]
    elif line.startswith("v "):
        vertices.append(uv(*map(float,line.split()[1:])))
    elif line.startswith("f ") and slot=="collision_slot_0":
        triangles.append([vertices[int(i)] for i in line.split()[1:]])

coeffs = [num(code.split(f"rise.M{i} = ")[1].split(";")[0]) for i in (11,31,13,33)]
du,dh,dv = args_before_end(code.split("rise.Translation = ")[1],"new Vector3")


def turn(p,n):
    a,b,c,d=coeffs
    u,v,h=p
    for _ in range(n):
        u,v,h=a*u+b*v+du,c*u+d*v+dv,h+dh
    return (u,v,h)


exit_bounds = bounds(code.split("BoundingBox exitBounds = ")[1])
stairs, errors = [], []
for root, starts in [(61,[84,85,90,91,92,93,50,51,52,53,58,59,60,61,42,43,44,45]),
                     (63,[88,89,94,95,96,97,54,55,56,57,62,63,64,65,46,47,48,49])]:
    modeled = []
    for n in (2,4,6):
        group = "LastTread" if n==6 else "TwoTreads"
        for i in sorted(ranges(group)):
            modeled.append([turn(p,n) for p in data[root][i]])
    assert len(modeled)==len(starts)
    box_test(modeled,exit_bounds)
    for t,index in zip(modeled,starts):
        # Allow either tessellation diagonal, as the collider and the mesh
        # can split a flat quad in different directions.
        full_quad = triangles[index&~1]+triangles[index|1]
        for point in t:
            errors.append(min(math.dist(point,q) for q in full_quad))
    stairs.extend(modeled)
assert max(errors)<.0001, max(errors)
print(f"PASS {len(stairs)} stair triangles. Largest corner discrepancy {max(errors):.7f}")

text = (HERE / "exit.txt").read_text(encoding="utf-8-sig")
pts = [tuple(map(float,p.split(","))) for p in re.findall(r"trigger_exit corner \d \(([^)]+)\)",text)]
assert len(pts)==8
for i in [70,71,102,103,413,414]:
    line = next(line for line in text.splitlines() if line.startswith(f"face {i} "))
    assert line.count("rgb(0.000,0.000,0.000)")==3
assert "ExitWalls,exitWallFit,exitBounds).WithoutVertexTint()" in code
sx,sy,sz=args_before_end(code.split("Matrix exitWallFit = ")[1],"Matrix.CreateScale")
walls=[[(sx*(u+22)-22,sz*(v+7)-7,sy*h) for u,v,h in data[43][i]] for i in ranges("ExitWalls")]
box_test(walls,exit_bounds)
misses(walls,-23.9,-20.1,min(p[1] for p in pts),4)
depth=min(p[1] for p in pts)-min(q[1] for t in walls for q in t)
assert depth>1.89
print(f"PASS original back wall has zero RGB, relit {depth:.3f} beyond the trigger's far edge")

for tag in ["carpet","alcove"]:
    path=HERE.parent/"r12_sword/live-23592"/(tag+"-state.json")
    camera=json.loads(path.read_text(encoding="utf-8-sig"))["camera"]
    origin=uv(*(camera["position"][k] for k in ("x","y","z")))
    direction=uv(*(camera["direction"][k] for k in ("x","y","z")))
    before,key=hit(origin,direction,{i:[data[43][i]] for i in ranges("ExitWalls")})
    after,front=hit(origin,direction,{"walls":walls,"stairs":stairs})
    assert key in (70,71,102,103,413,414) and front=="walls"
    assert 0<before-after<.03
    print(f"PASS {tag} reticle. Same wall as source face {key}, front offset {before-after:.4f}")
