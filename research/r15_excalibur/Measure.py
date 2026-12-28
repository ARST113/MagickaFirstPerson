"""Measure only an edge colour in the original capture. No modified media."""
from pathlib import Path
import subprocess as sp
import itertools
import json
import numpy as np

work=Path(__file__).resolve().parent
movie=work.parent/'r13_run'/'Alder-Excalibur-A.mp4'
metadata=json.loads(sp.check_output(['ffprobe','-v','error','-select_streams','v:0',
  '-show_entries','stream=width,height,r_frame_rate,nb_frames','-of','json',str(movie)]))['streams'][0]
print(metadata)
W,H=metadata['width'],metadata['height']
frame_bytes=W*H*3
fps_num,fps_den=map(int,metadata['r_frame_rate'].split('/'))
def longest(x):
    return max([0]+[sum(1 for _ in group) for key,group in itertools.groupby(x) if key])

hits=[]
lengths=[]
with sp.Popen(['ffmpeg','-v','error','-i',str(movie),'-an','-f','rawvideo','-pix_fmt','rgb24','-'], stdout=sp.PIPE) as video, (work/'video.tsv').open('w',encoding='utf-8') as report:
    report.write('frame\tseconds\ttopRun\taboveThreshold\n')
    while True:
        frame=video.stdout.read(frame_bytes)
        if not frame: break
        assert len(frame)==frame_bytes
        i=len(hits)
        # 12 rows, columns from the sight to 90% of the width, top edge only.
        rgb=np.frombuffer(frame,dtype=np.uint8).reshape((H,W,3))
        r,g,b=rgb[:12,W//2:W*9//10,:].astype(np.int16).transpose(2,0,1)
        stone=(r>130)&(g>95)&(b>55)&(b<175)&(r>g+5)&(g>b+15)
        run=longest((stone.sum(axis=0)>=9))
        hit=run>=W//10
        hits.append(hit);lengths.append(run)
        report.write(f'{i}\t{i*fps_den/fps_num:.3f}\t{run}\t{int(hit)}\n')
    assert video.wait()==0
assert len(hits)==int(metadata['nb_frames'])
print('Top edge continuous warm strip >=10% of frame width on',sum(hits),'of',len(hits),'frames')
print('Median longest strip:',np.median(lengths),'pixels. Max:',max(lengths))
i=0
for on,group in itertools.groupby(hits):
    j=i+sum(1 for _ in group)
    print(f'{i:3}..{j-1:3} {int(on)}')
    i=j
