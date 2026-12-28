from verify import a, np, pts, trees, recorded, base, t, front, screen
from PIL import Image
grid=a.phys[6]
def project(p,tri):
    xx=tri[:,:,::2]
    vv=np.roll(xx,-1,axis=1)-xx
    f=np.clip(np.sum((p[::2]-xx)*vv,axis=2)/np.maximum(1e-8,np.sum(vv*vv,axis=2)),0,1)
    near=xx+vv*f[:,:,None];d=np.linalg.norm(near-p[::2],axis=2)
    i,j=np.unravel_index(d.argmin(),d.shape)
    return d[i,j],near[i,j],tri[i]
def compare():
    slot=grid[(grid[:,:,1].min(1)<1.)&(grid[:,:,1].max(1)>1.9)]
    centers=recorded()
    print('XYZ geometry read from sw_s4 export, XZ distances in metres')
    for nr,name in enumerate(['moorN7','moorN17','moorN33']):
        p=pts[nr];o=next(row[1] for row in centers if row[0]==name)
        d,wall,tri=project(p,slot);r,_,_=project(o,slot)
        delta=np.linalg.norm(o[::2]-p[::2])
        print('%s poi_locked%d locator %s wall %s dist to wall %.5f, eye clearance %.5f, eye to locator %.5f'%
                (name,nr,p,wall,d,r,delta))
        if nr==1:
            edge=np.unique(tri[:,::2],axis=0)
            assert len(edge)==2 and .766<d<.767 and r>.74
            print('locked1 exterior wall',edge[0],edge[1], 'minimum at 0.75 radius = %.5f'%(d+.75))
        if nr==0:
            height=t[10][28:30,:,1].max()
            print('Door top %.5f, eye %.5f, difference %.5f'%(height,o[1],o[1]-height))
            assert o[1]>height
    # Compare sampled sky colours inside the porch with geometric coverage.
    # This is read-only. Exclude the HUD, staff, particles and exterior trees.
    for title in ['moorN7','moorN8','moorN9p0','moorN9p2']:
        tag,o,yaw,pitch,i=next(item for item in centers if item[0]==title)
        fr=t[trees[i]]
        d=screen(yaw,pitch)
        org=o+.15*d
        f=front.segments(fr,org,d)[1].reshape(90,160)
        b=front.segments(fr[:,::-1],org,d)[1].reshape(90,160)
        filename=base.parent/'r13_run/live-27432'/(title+'.png')
        pic=np.asarray(Image.open(filename).convert('RGB'))[2::5,2::5,:].astype(float)
        assert pic.shape==(90,160,3)
        red,green,blue=pic.transpose(2,0,1)
        y,x=np.ogrid[:90,:160]
        bounds=(x>=16)&(x<83)&(y<27)
        if title=='moorN9p0':bounds=(x>=10)&(x<86)&(y>=15)&(y<53)
        if title=='moorN9p2':bounds=(x>=7)&(x<55)&(y>=20)&(y<56)
        sky=(blue>red+14)&(blue>green+4)&(blue>68)&(blue<248)&(green>45)&(red>32)&(red>blue*.45)
        sample=sky&bounds
        n=int(np.sum(sample));m=int(np.sum(sample&(f<0)&(b>=0)))
        print('%s RGB sky sample in aperture %d, matching covered rays %d (%.1f%%)'%(title,n,m,100*m/max(n,1)))
        assert n>800 and m>.99*n
if __name__=='__main__':compare()
