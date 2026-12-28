from pathlib import Path
import subprocess
import numpy as np
movie=Path(__file__).resolve().parents[1]/'r13_run'/'Ice-Cut-R.mp4'
raw=subprocess.check_output(['ffmpeg','-v','error','-i',str(movie),'-vf',"select='between(n,19,80)'",'-fps_mode','passthrough','-pix_fmt','rgb24','-f','rawvideo','-'])
rgb=np.frombuffer(raw,dtype=np.uint8).reshape(-1,720,1280,3)
assert len(rgb)==62
onset=hp_loss=burst=None
print("frame    time     pink   red   HP pixels")
for i,im in enumerate(rgb,19):
 r,g,b=im[325:582,430:850].astype(int).transpose(2,0,1)
 pink=np.sum((r>185)&(r>g+57)&(b>135))
 red=np.sum((r>185)&(r>g+100)&(r>b+110))
 r,g,b=im[27:36,158:218].astype(int).transpose(2,0,1)
 hp=np.sum((r>g+80)&(r>b+80))
 if onset is None and pink>5000: onset=i
 if hp_loss is None and hp<50: hp_loss=i
 if burst is None and red>5000: burst=i
 if i in range(20,25) or i in range(68,75):
  print("%5d %7.4f %8d %6d %6d"%(i,i/24,pink,red,hp))
assert (onset,hp_loss,burst)==(22,71,72)
print("PASS runes at %.4f, HP loss at %.4f, red burst at %.4f, delta %.4f s" %
      (onset/24,hp_loss/24,burst/24,(hp_loss-onset)/24))
