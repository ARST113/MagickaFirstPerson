"""Read existing local footage only. Output numeric statistics without any images."""
from pathlib import Path
import subprocess,csv,sys
import numpy as np
from PIL import Image
here=Path(__file__).resolve().parent
run=here.parent/'r13_run'
def metrics(im):
    h,w,_=im.shape
    # Sky upper right, clear of the sword, HUD and captions. Foreground stair trim below the reticle.
    sky=im[round(h*.055):round(h*.265),round(w*.82):round(w*.968)]
    floor=im[round(h*.585):round(h*.715),round(w*.475):round(w*.627)]
    rgb=sky.mean((0,1))
    return np.r_[rgb,sky.mean(2).std(),np.mean(sky.min(2)>=250)*100, floor.mean(),floor.mean(2).std(), np.mean(im.min(2)>=250)*100]
for name in ['ewBlizH','ewBlizH2','ewBlizH3','ewBlizH4']:
    with Image.open(run/'live-14684'/(name+'.png')) as im:
        print(name,metrics(np.array(im.convert('RGB'))).round(2))
movie=run/'Ew-Blizzard-H.mp4'
fps=24
w,h,n=1280,720,360
cmd=['ffmpeg','-nostdin','-v','error','-i',str(movie),'-an','-f','rawvideo','-pix_fmt','rgb24','-']
frames=[]
with subprocess.Popen(cmd,stdout=subprocess.PIPE) as p:
    for i in range(n):
        b=p.stdout.read(w*h*3)
        if len(b)!=w*h*3:raise IOError('Unexpected EOF')
        frames.append(metrics(np.frombuffer(b,dtype=np.uint8).reshape(h,w,3)))
    if p.stdout.read(1) or p.wait()!=0:raise ValueError('Decode failed')
a=np.array(frames)
def intervals(mask):
    idx=np.flatnonzero(mask)
    return [(g[0]/fps,(g[-1]+1)/fps) for g in np.split(idx,np.where(np.diff(idx)!=1)[0]+1) if len(g)]
for col in [4,7]:
    label='Sky' if col==4 else 'All'
    print(label+' >=90% white',[(round(float(x),3),round(float(y),3)) for x,y in intervals(a[:,col]>=90)])
    print(label+' peak white',a[:,col].max().round(3),'at',np.argmax(a[:,col])/fps)
with (here/'video.tsv').open('w',newline='',encoding='utf-8') as f:
    c=csv.writer(f,delimiter='\t',lineterminator='\n')
    c.writerow(['t','sky_r','sky_g','sky_b','sky_sd','sky_white_pct','floor_avg','floor_sd','full_white_pct'])
    c.writerows([[i/fps,*p.round(4)] for i,p in enumerate(a)])
