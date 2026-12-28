from pathlib import Path
import math,csv,json
here=Path(__file__).resolve().parent
r=here.parent
live=r/'r13_run'/'live-30436'
def mesh(scene):
    with (r/'r13_map'/f'{scene}-nav.tsv').open(encoding='utf-8-sig') as f:
        return [(int(row['triangle']),tuple(tuple(float(row[v+t]) for t in 'xyz') for v in 'abc')) for row in csv.DictReader(f,delimiter='\t')]
def at(ts,x,z):
    for i,((ax,ay,az),(bx,by,bz),(cx,cy,cz)) in ts:
        ex,ez=bx-ax,bz-az
        fx,fz=cx-ax,cz-az
        den=ex*fz-ez*fx
        if abs(den)<1e-6:continue
        u=((x-ax)*fz-(z-az)*fx)/den
        v=(ex*(z-az)-ez*(x-ax))/den
        if u>-.0002 and v>-.0002 and u+v<=1.0002:return (i,ay+u*(by-ay)+v*(cy-ay))
    return (-1,0.)
def pos(file):
    s=json.loads((live/(file+'-state.json')).read_text(encoding='utf-8-sig'))
    return tuple(s["player"]["position"][k] for k in 'xyz')
def span(ts,p,yaw,limit=35):
    s=math.sin(math.radians(yaw));c=math.cos(math.radians(yaw))
    for j in range(int(limit*20)+1):
        t=j/20
        if at(ts,p[0]+s*t,p[2]+c*t)[0]<0:return t
    return limit
s2=mesh('ew_s2');s3=mesh('ew_s3')
for name in 'ewStair15a ewStair15b ewStair15c ewSpire15a ewSpire15b ewVlad15f ewSouth15a'.split():
    x,y,z=pos(name)
    print(name,round(x,3),round(y,3),round(z,3),at(s2 if name.startswith('ewStair') and name[-1]!='c' else s3,x,z))
for name,base,limit in [('ewSpire15a',116,14),('ewVlad15f',-178,30)]:
    p=pos(name)
    print(name,[(a,span(s3,p,a,limit)) for a in range(base-7,base+8)])
def clearance(ts,p,yaw,limit):
    s=math.sin(math.radians(yaw));c=math.cos(math.radians(yaw));m=3.
    for j in range(1,int(limit*5)+1):
        t=j/5
        for sign in (-1,1):
            while m>0 and at(ts,p[0]+s*t+sign*m*c,p[2]+c*t-sign*m*s)[0]<0:m-=.05
    return round(max(0,m),2)
for p,angles,limit in [(pos('ewSpire15a'),range(109,117),10.2),((-73.5143,-10.664,-40.6257),range(109,117),10.2),
        (pos('ewVlad15f'),[177,177.5,178,178.5,179,179.5],29.2),((-42.8267,.5025,-109.5476),[177,177.5,178,178.5,179,179.5],29.2)]:
    print('Margin from',p[0],[(a,clearance(s3,p,a,limit)) for a in angles])
print('Correction checks')
for name,p,target,required in [('entry',pos('ewSpire15a'),(-65.94,-43.78),13.),('vlad',pos('ewVlad15f'),(-42.28,-120.75),29.5),('skip',(-42.8267,.5025,-109.5476),(-42.28,-120.75),29.5)]:
    yaw=math.degrees(math.atan2(target[0]-p[0],target[1]-p[2]))
    meters=span(s3,p,yaw,35)
    print(name,'heading',round(yaw,3),'nav span',meters)
    assert meters>=required
gaps=[]
for i in range(101):
    t=i/100
    tid,y=at(s2,-91.230+3.523*t,-523.781-8.659*t)
    assert 289<=tid<=294,(i,tid)
    gaps.append(34.718+3.723*t-y)
print('101 exit-fade samples with nav floor clearance',round(min(gaps),3),'..',round(max(gaps),3))
assert min(gaps)>1.1
