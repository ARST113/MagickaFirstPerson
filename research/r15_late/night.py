from scan import *
from PIL import Image
def faces():
 return np.array([np.asarray(Image.frombytes("RGBA",(512,512),(here/('face'+str(i)+'.bin')).read_bytes(),"bcn",(1,"DXT1")))[:,:,:3] for i in range(6)])
def cube(img,d):
 x,y,z=d.T;ax=np.argmax(abs(d),axis=1);m=np.max(abs(d),axis=1)
 face=ax*2+(d[np.arange(len(ax)),ax]<0)
 u=np.choose(face,[-z,z,x,x,x,-x]);v=np.choose(face,[-y,-y,z,-z,-y,-y])
 px=np.clip(((np.array([v,u])/m+1)*256).astype(int),0,511)
 return img[face,px[0],px[1]]
if __name__=="__main__":
 img=faces()
 for height in [-80,-30,-12,-5,-1,0,1,3,7,10,15,20,30,45,60,80,89]:
  d=front.fan(np.arange(0,359.95,.1),[height])
  c=cube(img,d)
  print(height,np.round(np.mean(c,axis=0),1),np.round(np.percentile(c.mean(1),[1,50,95,100]),1))
