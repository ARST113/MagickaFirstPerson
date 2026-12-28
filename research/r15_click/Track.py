from pathlib import Path
import subprocess as sp
import numpy as np
root=Path(__file__).resolve().parent
def frames(name):
    command=['ffmpeg','-v','error','-i',str(root.parent/'r13_run'/(name+'.mp4')),'-vf','scale=480:270','-pix_fmt','rgb24','-an','-f','rawvideo','-']
    with sp.Popen(command,stdout=sp.PIPE) as p:
        while True:
            buf=p.stdout.read(480*270*3)
            if not buf:break
            yield np.frombuffer(buf,np.uint8).reshape((270,480,3)).astype(np.int16)
        assert not p.wait()
def rock(a):
    r,g,b=a[0:240,155:410].transpose(2,0,1)
    cand=(r>=116)&(r<=220)&(b>=60)&(b<=175)&(r-g>=10)&(r-g<=36)&(g-b>=19)&(g-b<=51)
    mask=cand.reshape(48,5,51,5).sum(axis=(1,3))>=18
    visited=set(zip(*np.nonzero(mask)))
    best=[]
    while visited:
        start=visited.pop();points=[start]
        for y,x in points:
            for n in [(y+1,x),(y-1,x),(y,x+1),(y,x-1)]:
                if n in visited:
                    points.append(n)
                    visited.remove(n)
        if len(points)>len(best):best=points
    if len(best)<24:return (0,0,0)
    y,x=np.mean(np.array(best),axis=0)
    return (len(best),155+5*x+2.5,y*5+2.5)

def sleeve(a):
    r,g,b=a[164:270,215:450].transpose(2,0,1)
    mask=(g-r>54)&(g-b>56)&(r<92)&(b<96)
    y,x=np.nonzero(mask)
    return (215+x.mean(),164+y.mean(),215+np.percentile(x,5)) if len(x)>40 else (0,0,0)

def groups(arr,gap=2):
    if not arr:return []
    spans=[[arr[0]]]
    for i in arr[1:]:
        if i-spans[-1][-1]>gap:spans.append([])
        spans[-1].append(i)
    return spans
def trace(name):
    rows=[]
    with (root/(name+'.tsv')).open('w',encoding='utf-8') as out:
        print('frame\tseconds\tareaBlocks\trockX\trockY\tsleeveX\tsleeveY\tsleeveLeft\treticleFraction',file=out)
        for i,a in enumerate(frames(name)):
            size,x,y=rock(a)
            sx,sy,sl=sleeve(a)
            r,g,b=a[121:150,226:255].transpose(2,0,1)
            mask=(r>=116)&(r<=220)&(b>=60)&(b<=175)&(r-g>=10)&(r-g<=36)&(g-b>=19)&(g-b<=51)
            hit=mask.mean()
            print('%d\t%.4f\t%d\t%.2f\t%.2f\t%.2f\t%.2f\t%.2f\t%.3f'%(i,i/60,size,x,y,sx,sy,sl,hit),file=out)
            rows.append((size,x,y,sx,sy,sl,hit))
    print(name,len(rows),'frames')
    for label,valid in [('lift', lambda z:z[0]>35 and z[1]>280 and z[2]<78),('rock through center',lambda z:z[0]>39 and z[1]<285 and z[6]>.45),('sleeve sweep',lambda z:0<z[5]<312),('after impact',lambda z:z[0]>36 and z[1]<275 and z[2]>143)]:
        print(label, ' '.join('%d-%d [%.3f..%.3f]'%(g[0],g[-1],g[0]/60,g[-1]/60) for g in groups([i for i,z in enumerate(rows) if valid(z)]) if len(g)>=1))
for movie in ['Mines-Excalibur-F','Mines-Excalibur-F2','Mines-Excalibur-F3','Alder-Excalibur-F']:trace(movie)
