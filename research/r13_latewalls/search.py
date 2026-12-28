from shape import *
from PIL import Image,ImageDraw
from itertools import product
def rectangle(a):
 heights=np.zeros(a.shape[1],int);best=0;dims=None
 for i,row in enumerate(a):
  heights[:]=(heights+1)*row
  stack=[]
  for j,h in enumerate(heights):
   k=j
   while stack and stack[-1][1]>h:
    x,y=stack.pop();w=j-x;k=x
    score=(w*y)*(min(w,y)/max(w,y))**.35
    if score>best:
     best=score;dims=(x,i-y+1,j,i+1)
   if h>0 and (not stack or h>stack[-1][1]):stack.append((k,h))
 return best,dims
def search(name,root):
 t=load(name)[0][root];out=[]
 for count in (90,162,304):
  for i in range(0,len(t),max(10,count//7)):
   k=i+count
   p=t[i:k].reshape(-1,3)
   if len(p)<180:continue
   mu=p.mean(0)
   v=(p-mu);e,b=np.linalg.eigh(v.T@v)
   w=v@b
   if np.ptp(w[:,0])>9 or np.ptp(w[:,1])<4:continue
   for a in range(0,90,30):
    m=b@np.roll(np.roll(basis(a),1,axis=0),1,axis=1)
    w=v@m
    u=w[:,1:];lo=u.min(0);hi=u.max(0);scale=2
    pts=np.round((u-lo)*scale+1).astype(int).reshape(-1,3,2)
    im=Image.new('L',tuple(np.ceil((hi-lo)*scale+4).astype(int)))
    d=ImageDraw.Draw(im)
    for tri in pts:d.polygon(tuple(tri.reshape(-1)),1)
    score,rect=rectangle(np.array(im))
    if rect is None:continue
    dims=(np.array(rect).reshape(2,2)-1)/scale+lo
    out.append((round(score/4,2),i,k,a,dims,mu,m,np.ptp(w[:,0])))
 return sorted(out,reverse=True,key=lambda x:x[0])
if __name__=='__main__':
 for rid in (31,62,63):
  e=search('mi_s5BF',rid)
  print(rid,len(e))
  for score,i,k,a,dims,mu,m,dep in e[:5]:
   print(score,i,k,'angle',a,'depth',round(dep,1),'bbox',(dims[1]-dims[0]).round(1),'pos',mu.round(1))

