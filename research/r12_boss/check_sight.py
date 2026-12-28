"""Horizontal section tests for walls at the boss fight.

Run with uv run --no-project python check_sight.py. Only permanent
structural roots are used. Dynamic doors, props, lighting and actors are
not part of these tests. Verify those separately in the game.
"""
import sys
import re
from math import cos, sin, radians

sys.dont_write_bytecode = True
from check_bays import code, db, data, entry, num, place, posts


def section(source, height):
    segments = []
    for root, tris in source.items():
        for t in tris:
            if min(p[0] for p in t)>15 or max(p[0] for p in t)<-36:
                continue
            if min(p[1] for p in t)>27 or max(p[1] for p in t)<-16:
                continue
            ends = []
            for a,b in zip(t,t[1:]+t[:1]):
                if (a[2]-height)*(b[2]-height) < 0:
                    k = (height-a[2])/(b[2]-a[2])
                    ends.append((a[0]*(1-k)+b[0]*k,a[1]*(1-k)+b[1]*k))
            if len(ends) == 2:
                (x,y),(s,t) = ends
                segments.append((root,x,y,s-x,t-y))
    return segments


def sample(origin, segments, yaw):
    u,v = origin
    du,dv = cos(radians(45-yaw)),sin(radians(45-yaw))
    nearest = float("inf")
    visible = None
    for root,x,y,dx,dy in segments:
        cross = du*dy-dv*dx
        if abs(cross)<1e-8:
            continue
        k = ((x-u)*dv-(y-v)*du)/cross
        if not (0 <= k <= 1):
            continue
        t = ((x-u)*dy-(y-v)*dx)/cross
        if .001<t<nearest:
            nearest,visible = t,root
    return visible


dark = {r["id"] for r in db["roots"] if not any(t["xnb_ref"] and t["role"]=="diffuse0"
        for t in r["texture_refs"])}
source = {i:data[i] for i in (0,6,7,9,11,12,18,19,20,21,22,30,43,92)}
source["reflected"] = posts + entry
for name,args in re.findall(r"new Surface\(wall, (Wall|EndBay), Place\(([^)]+)\)",code):
    ox, oz, scale, turn, mirror = args.split(",")
    x,z,s = map(num,(ox,oz,scale))
    if z < -27:
        continue
    sign = -1 if mirror=="true" else 1
    if turn == "true":
        t = place(name,lambda a,b,h: (x-sign*(b+7),z+s*(a+20),h))
    else:
        t = place(name,lambda a,b,h: (x+s*(a+20),z+sign*(b+7),h))
    source["reflected"].extend(t)

origins = [(-23,6),(-16,11),(-20,12),(-22,14.55),(-22,10),(-27,4),(-16,-4),(-22,-7.3),(-22,-9)]
count = 0
for h in (.35,1.76,3.8):
    segments = section(source,h)
    for p in origins:
        for yaw in range(360):
            root = sample(p,segments,yaw)
            assert root is not None and root not in dark, (p,h,yaw,root)
            count += 1
print("PASS",count,"horizontal rays at 9 positions and 3 heights in Room 10 and doorways")
