"""Check the supplied original capture only. Uses Python 3 and local ffmpeg."""
import re
import statistics
import subprocess
from pathlib import Path

here = Path(__file__).resolve().parent
video = here.parent / "r13_run" / "Death-Dance-Q4.mp4"
start, last, w, h = 106, 120, 1280, 720
fps = 24
raw = subprocess.check_output([
    "ffmpeg", "-v", "error", "-i", str(video), "-vf",
    "select='between(n,%d,%d)'" % (start, last),
    "-fps_mode", "passthrough", "-pix_fmt", "yuv420p", "-f", "rawvideo", "-"
])
stride = w*h*3//2
assert len(raw) == stride*(last-start+1)
sidecar = video.with_suffix(".lum").read_text(encoding="utf-8-sig")
reference = [float(x) for x in re.findall(r"YAVG=([\d.]+)", sidecar)]
assert len(reference)==192 and abs(reference[109]-184.901)<.01

def crop(frame,x1,y1,x2,y2):
    return sum(sum(frame[y*w+x1:y*w+x2]) for y in range(y1,y2))/((x2-x1)*(y2-y1))

print("frame    time     .lum   raw Y    sky L    sky R   HP bar")
left,right,hud=[],[],[]
for n in range(start,last+1):
    offset=(n-start)*stride
    data=memoryview(raw)[offset:offset+w*h]
    y=sum(data)/(w*h)
    assert abs(y-reference[n])<.3
    left.append(crop(data,250,50,380,140))
    right.append(crop(data,1110,50,1250,140))
    hud.append(crop(data,164,19,430,24))
    print("%5d %7.4f %7.3f %7.3f %8.3f %8.3f %8.3f"%(n,n/fps,reference[n],y,left[-1],right[-1],hud[-1]))
onset = next(i for i,x in enumerate(left) if x>230)
baseline = statistics.mean(left[:onset])
end = next(i for i in range(onset+1,len(left)) if left[i]<baseline+5)
assert onset+start==109 and end+start==118
assert min(left[onset],right[onset])>234 and max(hud)-min(hud)<1
assert all(x>=y-0.1 for x,y in zip(left[onset:end],left[onset+1:end+1]))
stock_time=.2/.5
assert abs((end-onset)/fps-stock_time)<1/fps
print("PASS sky onset at %d, within 5 of baseline at %d, %.3f s within 1 frame of native %.3f s" %
      (onset+start,end+start,(end-onset)/fps,stock_time))
print("PASS HP bar patch variation %.3f, companion .lum peak %.3f" % (max(hud)-min(hud),reference[109]))
