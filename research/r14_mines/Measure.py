import subprocess, sys
from pathlib import Path
import numpy as np
D=Path(__file__).resolve().parent
R=D.parent
clips=[Path(a).resolve() for a in sys.argv[1:]] or [R/'r13_run/Ew-Mines-D.mp4',R/'r13_run/Ew-Mines-AB-D.mp4']
for clip in clips:
 p=subprocess.Popen(["ffmpeg","-v","error","-i",str(clip),"-vf","scale=1280:720","-f","rawvideo","-pix_fmt","gray","pipe:1"],stdout=subprocess.PIPE)
 i=0
 rows=[]
 while True:
  data=p.stdout.read(1280*720)
  if not data:break
  im=np.frombuffer(data,dtype=np.uint8).reshape((720,1280))
  rows.append(int(np.count_nonzero(im[80:415,:175]<4)))
  i+=1
 assert p.wait()==0 and i>0
 masks=np.flatnonzero(np.array(rows)>1500)
 print(clip.name,"frame count",i,"left ROI dark pixels >1500")
 for r in np.split(masks,np.flatnonzero(np.diff(masks)!=1)+1):
  if not len(r):continue
  print("frames %d-%d (%d frames), max=%d"%(r[0],r[-1],len(r),max(rows[k] for k in r)))
 if len(masks)==0:print("none")

