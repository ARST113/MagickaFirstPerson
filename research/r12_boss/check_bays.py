"""Verify the FPS additions against the exported WizardCastle/wc_s3 mesh and collision."""
import json
import re
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
MOD = HERE.parents[1]
sys.dont_write_bytecode = True
sys.path.insert(0, str(HERE.parent / "r11_controls"))
from survey import mesh, uv

code = (MOD / "src/CastleDungeon.cs").read_text(encoding="utf-8-sig")
obj = MOD / "rebuild_all/output/geometry_obj/WizardCastle/wc_s3.export.json"
db = json.loads(obj.read_text(encoding="utf-8-sig"))
digest = db["source_sha256"]
assert 'string Digest = "' + digest + '"' in code
assert any(root["id"] == 43 and root["index_start"] == 0 for root in db["roots"])
data = mesh("../output/geometry_obj/WizardCastle/wc_s3")

# The native collision slot contains perimeter planes (in world coordinates).
physics = HERE.parent / "r8_native_collision_all/collider_obj_y_up" / (digest[:16] + "_wc_s3.obj")
verts, collision = [None], []
assert "# source_xnb_sha256=" + digest in physics.read_text()
for line in physics.read_text().splitlines():
    if line.startswith("o "):
        slot = line.split()[-1]
    elif line.startswith("v "):
        verts.append(uv(*map(float, line.split()[1:])))
    elif line.startswith("f ") and slot == "collision_slot_5":
        collision.append([verts[int(s)] for s in line.split()[1:]])


def ranges(name):
    numbers = re.search(r"\b" + name + r" = \{([0-9 ,]+)\}", code).group(1)
    pairs = list(map(int, numbers.split(",")))
    assert len(pairs) % 2 == 0
    return {i for start, n in zip(pairs[::2], pairs[1::2]) for i in range(start, start + n)}


def place(name, transform):
    return [[transform(*p) for p in data[43][i]] for i in ranges(name)]


def num(s):
    v = [float(t.strip().rstrip('f')) for t in s.split("/")]
    return v[0] if len(v) == 1 else v[0] / v[1]


def plane(triangles, axis, at):
    return [t for t in triangles if all(abs(p[axis]-at) < 0.008 for p in t)]


def hit(t, axis, x, h):
    # Closed triangle in tangent-height space.
    side = []
    for a, b in zip(t, t[1:] + t[:1]):
        side.append((b[axis]-a[axis])*(h-a[2]) - (b[2]-a[2])*(x-a[axis]))
    return min(side) >= -1e-6 or max(side) <= 1e-6


def cover(triangles, axis, at, lo, hi, top=4.98):
    panels = plane(triangles, axis, at)
    assert panels, (axis, at)
    for i in range(81):
        x = lo + (hi-lo)*i/80
        for h in (.02, .78, .803, .812, 1.76, 3.2, 4.23, 4.26, 4.30, top):
            assert any(hit(t, 1-axis, x, h) for t in panels), (at, x, h)


def span(t, k):
    return min(p[k] for p in t), max(p[k] for p in t)


def misses(triangles, u0, u1, v0, v1):
    for t in triangles:
        (a, b), (c, d) = span(t, 0), span(t, 1)
        assert b <= u0 or a >= u1 or d <= v0 or c >= v1, (a, b, c, d)


assert ranges("EntryWall") == ranges("Wall") - ranges("EndBay")
assert "new Surface(wall, EntryWall, Local * reflect * World)" in code
entry = place("EntryWall", lambda u,v,y: (u,2-v,y))
cover(entry, 1, 9.0, -14.455, 4.99)
misses(entry, -28, -14.47, -7, 14)
assert not plane(collision, 1, 9.0)

posts = []
for name, args in re.findall(r"BackFace\(wall, (StorePost|BossJamb), ([^)]+)\)", code):
    old_u,old_v,u,v,length = map(num,args.split(","))
    posts.extend(place(name, lambda a,b,h: (u+old_u-a,v-.03+(b-old_v)*(1+.06/length),h)))
assert len(posts) == 18

room = code.split("// Room 10.")[1].split("});")[0]
arena = []
for args in re.findall(r"Place\(([^)]+)\)",room):
    ox, oz, scale, turn, mirror = args.split(",")
    x,z,s = map(num,(ox,oz,scale))
    assert turn != mirror
    if turn == "true":
        arena.extend(place("EndBay",lambda a,b,h: (x-b-7,z+s*(a+20),h)))
    else:
        arena.extend(place("EndBay",lambda a,b,h: (x+s*(a+20),z-b-7,h)))
assert len(arena) == 12

# Match the black cutaway and physical boundaries, including the absent post.
for group, axis, edge, physical, lo, hi in [
        (posts,0,-29.03,-29,16.01,18.99),
        (posts,0,-29.03,-29,23.01,25.99),
        (posts,0,-20.11,-20,14.01,14.99),
        (arena,1,13.97,14,-19.99,-14.47),
        (arena,0,-14.49,-14.32,9.01,13.99)]:
    cover(group,axis,edge,lo,hi)
    # Collision stops at Y=4.95 and the post's foot slopes to V=23.12.
    # Test the shared part, then check the full render cutaways below.
    inset = .13 if edge == -29.03 and lo > 23 else 0
    cover(collision,axis,physical,lo+inset,hi,4.90)
    print("ok", "UV"[axis],edge,"on",lo,"to",hi)
cover(data[20],0,-29,23.01,25.99)
cover(data[20],0,-20.08,14.01,14.99)
cover(data[20],1,14,-20.07,-14.47)
cover(data[22],0,-14.45,9.04,13.99)
all_new = entry + posts + arena
# Door openings, path to the exit, and four cells looking into the first room.
misses(all_new,-34.5,-18,19.1,22.9)
misses(all_new,-23.9,-20.2,-11.9,17)
misses(all_new,-25,-14.50,5,13.95)
misses(all_new,-17,-13.6,-7,8.96)
print("PASS: entry, approach, gate, cells and boss route")
