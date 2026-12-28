"""Trace selected pixels of the R12b recordings through original and updated surfaces.

Run after check_sight.py. The ray test predicts geometry occlusion only,
not image brightness in the final game.
"""
from math import cos, sin, radians, sqrt, tan
import json
import re
import sys

sys.dont_write_bytecode = True
from check_bays import HERE, code, data, uv, num, posts, ranges

base = HERE.parent / "r12_sword/live-28756"


def rays(name):
    camera = json.loads((base/(name+"-state.json")).read_text(encoding="utf-8-sig"))["camera"]
    origin = uv(*(camera["position"][k] for k in ("x","y","z")))
    pitch, yaw = camera["pitch"], radians(45)-camera["yaw"]
    cu,su,cp,sp = cos(yaw),sin(yaw),cos(pitch),sin(pitch)
    focal = 225/tan(camera["fov"]*.5)
    def ray(x,y):
        dx,dy = (x-400)/focal,(225-y)/focal
        return origin,(cu*(cp-dy*sp)-su*dx,su*(cp-dy*sp)+cu*dx,sp+dy*cp)
    return ray


def cross(a,b):
    return (a[1]*b[2]-a[2]*b[1],a[2]*b[0]-a[0]*b[2],a[0]*b[1]-a[1]*b[0])


def sub(a,b):
    return (a[0]-b[0],a[1]-b[1],a[2]-b[2])


def dot(a,b):
    return a[0]*b[0]+a[1]*b[1]+a[2]*b[2]


def hit(origin, direction, surfaces):
    nearest = float("inf")
    name = None
    for key, tris in surfaces.items():
        for a,b,c in tris:
            v,e,g = sub(origin,a),sub(b,a),sub(c,a)
            normal = cross(e,g)
            denom = dot(normal,direction)
            if abs(denom) < 1e-8:
                continue
            t = -dot(normal,v)/denom
            if t < .01 or t >= nearest:
                continue
            u = dot(cross(v,g),direction)/denom
            if not -.00001 <= u <= 1.00001:
                continue
            w = dot(cross(e,v),direction)/denom
            if w >= -.00001 and u+w <= 1.00001:
                nearest,name = t,key
    return nearest,name


def box_test(triangles,bounds):
    for t in triangles:
        for u,v,h in t:
            world = ((u-v)/sqrt(2),h,(u+v)/sqrt(2))
            assert all(lo<a<hi for lo,a,hi in zip(bounds[:3],world,bounds[3:])), world


def args_before_end(fragment, call):
    return list(map(num,re.search(call+r"\(([^)]+)\)",fragment).group(1).split(",")))


def bounds(fragment):
    return sum([list(map(num,t.split(","))) for t in re.findall(r"new Vector3\(([^)]+)\)",fragment)[:2]],[])


store_text = code.split("new int[] {646,6},")[1]
du,dh,dv = args_before_end(store_text, "Matrix.CreateTranslation")
store = [[(u+du,v+dv,h+dh) for u,v,h in t] for t in data[43][646:652]]
box_test(store,bounds(store_text))
new = {"posts":posts,"lit":store}
old = {i:s for i,s in data.items() if any(
    min(p[0] for p in t)<-14 and max(p[0] for p in t)>-44.5 and
    min(p[1] for p in t)<31 and max(p[1] for p in t)>14 for t in s)}
cases = [
    ("imps4", 20, "posts", [(582,100),(586,139),(598,115),(600,159),(610,190)]),
    ("bDoor", 20, "posts", [(550,61),(590,127),(624,142),(643,218)]),
    ("bDoor", 43, "posts", [(251,124),(302,215),(327,196)]),
    ("bShelves", 20, "posts", [(164,115),(168,131),(171,257)]),
    ("bShelves", 43, "lit", [(176,103),(189,115),(192,124),(179,241),(192,247)])]
for name, original, expected, points in cases:
    ray = rays(name)
    for pixel in points:
        o,d = ray(*pixel)
        t0,r0 = hit(o,d,old)
        t1,r1 = hit(o,d,new)
        assert r0==original and r1==expected and t1<t0, (name,pixel,r0,r1,t0,t1)
    print("ok",name,len(points),"points on",original,"now behind",expected)

niche = code.split("Matrix exitFit = ")[1]
sx,sy,sz = args_before_end(niche,"Matrix.CreateScale")
slope = num(niche.split("exitFit.M32 = ")[1].split(";")[0])
ox,oh,oz = args_before_end(niche,"Matrix.CreateTranslation")
tx,th,tz = args_before_end(niche.split("exitFit * ")[1],"Matrix.CreateTranslation")
roof = [[((u+ox)*sx+tx,(v+oz)*sz+tz,(h+oh)*sy+(v+oz)*slope+th)
         for u,v,h in data[32][i]] for i in ranges("Tiles")]
box_test(roof,bounds(code.split("BoundingBox exitBounds = ")[1]))
for i in range(21):
    u=-24+i*.20
    for j in range(21):
        v=-12+j*.25
        t,r = hit((u,v,0),(0,0,1),{"roof":roof,21:data[21]})
        assert r=="roof" and 4.84<t<4.87537+(v+12)*.02492, (u,v,t,r)
print("PASS",sum(len(c[-1]) for c in cases),"camera rays, both bounds and 441 ceiling probes")
