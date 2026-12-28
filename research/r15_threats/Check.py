"""Static campaign checks and geometry estimates. No application, UI, or save access."""
from pathlib import Path
import math
import re
import struct
import xml.etree.ElementTree as ET

HERE = Path(__file__).resolve().parent
R = HERE.parent
MOD = R.parent
ROOT = MOD.parent
LEVELS = ROOT / "Content" / "Levels"
SOURCE = R / "r13_run" / "R15p-sources"


def read(path):
    return path.read_text(encoding="utf-8-sig")


def xml(path):
    root = ET.parse(path).getroot()
    for e in root.iter():
        e.tag = e.tag.split('}')[-1].lower()
        e.attrib = {k.lower(): v for k,v in e.attrib.items()}
    return root


def find(root, tag, **attrs):
    return [n for n in root.iter(tag)
            if all(n.get(k, "").lower()==str(v).lower() for k,v in attrs.items())]


def one(root, tag, **attrs):
    items = find(root, tag, **attrs)
    assert len(items) == 1, (tag, attrs, len(items))
    return items[0]


def xy(name):
    folder = 'r14_late' if name.startswith('nh') else 'r14_final'
    rows = read(R / folder / ('spots-' + name + '.tsv')).splitlines()
    return {key: (float(x), float(z)) for key,x,_,z in (line.split('\t') for line in rows)}


def yaw(a,b):
    return math.degrees(math.atan2(b[0]-a[0], b[1]-a[1]))


def arc(a,b):
    return abs((a-b+180)%360-180)


maps = {}
for path, actors in {
    'Niflheim/nh_s3BF': {'death'}, 'Ruins/ru_s6BF': {'fafnir'},
    'EndofWorld/ew2_s1': {'vlad', 'grimnir2'}, 'EndofWorld/ew2_s2': {'assatur'}
}.items():
    level = xml(LEVELS / (path+'.xml'))
    name = path.split('/')[-1]
    maps[name] = level
    bosses = find(level,'spawnboss')
    assert all(float(x.get("healthbarwidth"))==.8 and x.get('delayed')=='true' for x in bosses)
    assert {x.get('boss') for x in bosses} == actors
    assert not any(n.tag in ('flash','warning','marker','threat','indicator') for n in level.iter())
    print(name, 'bosses', sorted(actors), '0.8 width, explicit activation',
          [n.get('delay') for n in find(level,'activateboss')])

nh,ru,first,last = maps.values()
one(nh,'triggercheckpoint',spawnpoint='death',delay='1')
one(nh,'enableinput',delay='1.1')
one(nh,'unlockmagick',magicktype='SDeath')
one(ru,'bossmessage',message='fafnirfight',delay='1')
one(ru,'unlockmagick',magicktype='corporealize',delay='0.5')
one(first,'present',area='checkbox_vlad',type='boss_vlad_swamp')
one(first,'present',area='trigger_finish',type='wizard')
assert len(find(first,'bossmessage',message='VladMortal'))==2
ev = one(first,'trigger',id='assatur_appears',repeat='true')
one(ev,'executetrigger',trigger='Vlad_Signal',delay='4')
one(ev,'bossmessage',message='FutureVladDone',delay='11')
signal = one(first,'trigger',id='Vlad_Signal',repeat='false')
one(signal,'triggered',trigger='Assatur_talks',invert='true')
one(signal,'startdialog',dialog='vlad_corporealize')
d = one(xml(LEVELS/'Dialog_EndofWorld.xml'),'dialog',id='vlad_corporealize')
line = d.find('interact')
assert line.get('focusowner')=='false' and line.get('lock')=='false'
speaker = one(line,'message',character='#Her_Fvlad')
assert speaker.get('forceonscreen','true')=='true'
key = one(speaker,'text',ttl='3').text
table = xml(ROOT/'Content/Languages/rus/Camp_EndOfWorld.loctable.xml')
local = [[s.text for s in row.iter('data')] for row in table.iter('row')]
assert [row[1] for row in local if row and row[0]==key] == ['Это сигнал!']
print('Signal',key,'one trigger, 3 s text only, not a recipe. Nominal timings from threshold',
      'alpha at',1/.25,'signal at',1/.25+4,'reset at',1/.25+11)
one(last,'triggercheckpoint',spawnpoint='start',delay='6')
one(last,'enableinput',delay='6')
one(last,'enableinput',delay='15')
one(last,'endcutscene',delay='15')
one(last,'disableui',delay='14')
one(last,'rollcredits',delay='15')
one(last,'enablepoi',id='poi_moose',delay='27')
one(last,'unlockmagick',magicktype='Vortex')
print('PASS campaign script, signal localization and ending timings')
hooks=read(SOURCE/'RuntimeHooks.cs')
hud=read(SOURCE/'CombatHud.cs')
card=read(SOURCE/'ControlCard.cs')
for expr in ('!(source is Magicka.GameLogic.Entities.Character)', 'age >= 950u',
             'victim.Dead || !(victim.HitPoints > 0f)', 'DamageResult.Damaged', 'clip.W > 0f',
             'ApplyCurrentProfile(controller, active)', 'KeepSpeechClear(', 'if (screen || !named'):
    assert expr in hooks,expr
for expr in ('boss.IsRunning && !boss.Dead','houses ? 100f : 40f','device.Viewport.Height*.135f'):
    assert expr in hud,expr
assert 'if (boss != null && boss.IsRunning && !boss.Dead) t = null;' in card
bind = dict(re.findall(r'case Elements\.(\w+): keys \+= "(.)"',hooks))
combo = ['Arcane','Steam','Lightning','Shield','Arcane']
keys = ''.join(bind[e] for e in combo)
assert keys=='ETQ3E' and 'keys.IndexOf(\'F\') >= 0 ? "F1" : "1F"' in hooks
print('PASS FPS source checks, canonical recipe',keys.replace('T','1F'),'+ G')
for level, origin, target in [
    ('nh_s3BF','death0','death_spawn'), ('ru_s6BF','move2_0','fafnir_spawn'),
    ('ew2_s1','endspawn0','grimnir'), ('ew2_s1','endspawn0','spawn_vlad1'),
    ('ew2_s2','start0','assatur_spawn')]:
    p=xy(level)
    print('%s %s -> %s horizontal yaw %.1f, distance %.2f m' %
          (level,origin,target,yaw(p[origin],p[target]),math.dist(p[origin],p[target])))
p=xy('ew2_s1')
angle = arc(yaw(p['endspawn0'],p['grimnir']),yaw(p['endspawn0'],p['spawn_vlad1']))
print('Angle between Grimnir and Vlad from endspawn0, horizontal %.2f deg'%angle)
for w,h in [(640,480),(800,450),(1024,768),(1280,720),(1920,1080),(2560,1080)]:
    s=min(w/1120,h/720)
    y=round(max(18,math.ceil(40/s))*s)
    assert y>=40
    print('%dx%d  playerY %d  boss gap %d  possible top clamp intrusion %d' %
          (w,h,y,y-32,max(0,32-math.floor(.05*h))))
for v in [55,78,110]:
    for w,h in [(4,3),(16,9),(21,9)]:
        hfov = math.degrees(2*math.atan(math.tan(math.radians(v)/2)*w/h))
        assert hfov<180
        counts=[]
        for n in (8,12,16):
            samples=[sum(arc(k*360/n,j/10)<=hfov/2 for k in range(n)) for j in range(451)]
            assert max(samples)<n
            counts.append('%d:%d-%d'%(n,min(samples),max(samples)))
        print('FOV %d %d:%d horizontal %.1f  centers %s   Vlad center %s'%(
            v,w,h,hfov,' '.join(counts), 'inside' if angle<=hfov/2 else 'outside'))
# Local XNB extraction from r15_endgame. Only point emitters, not full hole contours.
data=(R/'r15_endgame/dragon.bin').read_bytes()
zones={}
for match in re.finditer(rb'(?i)effect_lava\d',data):
    a=match.start()
    b=a+data[a-1]
    x,_,z=struct.unpack_from('<3f',data,b)
    zones[int(data[a+11:b])] = (x,z)
src=read(R/'r13_controls_late/Fafnir.cs')
ids=[int(k) for k in re.findall(r'"effect_lava(\d+)"',src)]
groups=[[ids[int(j)] for j in g.split(',')] for g in
        re.findall(r'new int\[\d+\] \{ ([0-9, ]+) \}',src)][:4]
assert len(zones)==25 and sorted(sum(groups,[]))==sorted(zones)
room=xy('ru_s6BF')
seat=room['move2_0']
view=yaw(seat,room['fafnir_spawn'])
half=math.degrees(math.atan(math.tan(math.radians(78)/2)*16/9))
for k,group in enumerate(groups):
    near=min(group,key=lambda n:math.dist(zones[n],seat))
    outside=sum(arc(yaw(seat,zones[n]),view)>half for n in group)
    print('Fafnir <= %5d HP. %d/%d emitters outside 16:9 horizontal view, nearest point #%d %.2f m'%
          (35000*(4-k)*.2+2,outside,len(group),near,math.dist(zones[near],seat)))
print('PASS locator and geometry estimates, no game run')
