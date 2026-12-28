"""Compare scene-only clipping on the saved ew_s2 staircase, at 24 samples/s."""
from pathlib import Path
import numpy as np,sys,subprocess
root=Path(__file__).resolve().parent
clips=[Path(a).resolve() for a in sys.argv[1:]] or [root.parent/'r13_run/Ew-Blizzard-H.mp4']
for clip in clips:
    with subprocess.Popen(['ffmpeg','-nostdin','-v','error','-i',str(clip),'-an','-vf','fps=24,scale=1280:720','-f','rawvideo','-pix_fmt','rgb24','-'],stdout=subprocess.PIPE) as p:
        vals=[]
        while True:
            b=p.stdout.read(1280*720*3)
            if not b:break
            im=np.frombuffer(b,dtype=np.uint8).reshape((720,1280,3))
            floor=im[421:515,608:803]
            below=im[578:678,478:817]
            white=lambda section:100*np.mean(np.min(section,axis=2)>=250)
            vals.append([floor.mean(),white(floor),below.mean(),white(below),white(im)])
        if p.wait()!=0 or not vals:raise ValueError('input')
    v=np.array(vals);peak=v[:,0].argmax()
    print(clip.name,'peak at',peak,round(peak/24,3),'s')
    print('frame time stair_mean stair_white% dirt_mean dirt_white% whole_white%')
    for j in range(max(0,peak-3),min(len(v),peak+8)):
        print(j,round(j/24,3),*np.round(v[j],2))
    hits=np.where((v[:,0]>230)&(v[:,2]>230))[0]
    print('simultaneous stair + ground mean >230 (frames)',hits.tolist())
    if clip.name=='Ew-Blizzard-H.mp4':
        assert set(range(72,76)).issubset(hits)
        assert v[70,0]<70 and v[77,0]<70 and v[74,4]>82
