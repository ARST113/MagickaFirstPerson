"""Pair archived attack timings with the isolated half-second pose trace.
The live MP4 does not carry DealDamage time stamps. Use the resting frames
either side as an observational anchor, not proof of damage timing.
"""
from pathlib import Path
import csv, re, json, math
root=Path(__file__).resolve().parent
arch=root.parent/'r12_sword'
data=json.loads((root.parent/'r13_run/live-11468/Hammer-Havindr-M-state.json').read_text(encoding='utf-8-sig'))
assert data['player']['weapon']=='weapon_warhammer'
s=(root/'SwordStroke.cs').read_text(encoding='utf-8-sig')
before=(root.parents[1]/'src/SwordStroke.cs').read_text(encoding='utf-8-sig')
native=(root/'NativeHandsCandidate.cs').read_text(encoding='utf-8-sig')
before2=(root.parents[1]/'src/NativeHandsCandidate.cs').read_text(encoding='utf-8-sig')
def drop_extra(text):
 return re.sub(r'        // weapon_warhammer only.*?(?=        internal static SwordStroke Sample\()', '', text,flags=re.S)
assert drop_extra(s)==drop_extra(before)
assert native.count('weapon_warhammer')==1
assert native.split('private static SwordStroke Swing(')[0]==before2.split('private static SwordStroke Swing(')[0]
assert native.split('if (!sReady || ProbeOnly || sViewmodelHidden')[1]==before2.split('if (!sReady || ProbeOnly || sViewmodelHidden')[1]
assert (root/'SwordStroke.Tests.cs').read_bytes()==(arch/'SwordStroke.Tests.cs').read_bytes()
timings=set()
for line in (arch/'attacks-g.log').read_text(encoding='utf-8-sig').splitlines():
 m=re.search(r'duration=(\S+) damage=(\S+)\.\.(\S+) contact=(\S+)',line.replace(',','.'))
 if m:
    d,lo,hi,t=map(float,m.groups())
    assert lo<=t<=hi and abs(t-(lo+min((hi-lo)*.33,.065)))<1e-5
    timings.add((d,lo,hi,t))
assert sorted(timings)==[(.5,.3,.6,.365),(.5,.33,.66,.395)]
rows=list(csv.DictReader((root/'track.csv').open()))
for d,lo,hi,t in sorted(timings):
 path=[{k:float(v) for k,v in row.items()} for row in rows if float(row['contact'])==t]
 hit=next(r for r in path if r['t']==t)
 assert math.hypot(hit['x1280']-640,hit['y720']-360)<.01
 assert abs(hit['ms']-d*t*1000)<.01
 print(f'Damage {lo*d*1000:g}..{hi*d*1000:g}ms: contact {hit["ms"]}ms; high hold {d*t*.21*1000:.2f}ms; single strike')
print('Original fields, sword sampler, weapon matrices and r12 test intact.')

