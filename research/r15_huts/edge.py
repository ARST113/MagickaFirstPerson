# Static sampling grid centred on each locked locator. Clearance is an
# approximation of reachable eye positions, not a physics simulation.
from verify import a,t,n,pts,trees,np,front
def nearest(x, at):
 u=x[:,:,::2]
 v=np.roll(u,-1,axis=1)-u
 offs=at[::2]-u
 vv=(v*v).sum(axis=-1);f=np.clip((offs*v).sum(axis=-1)/np.maximum(vv,1e-10),0,1)
 pt = x + f[:,:,None]*(np.roll(x,-1,axis=1)-x)
 dd=np.linalg.norm(pt[:,:,::2]-at[::2],axis=2)
 i,j=np.unravel_index(dd.argmin(),dd.shape)
 return pt[i,j],dd[i,j],i

def investigate():
    heights=[1.759]
    directions=front.fan(np.arange(-180,180,4),[-16,-12,-6,-2,0,3,7,10,14,21,29,39,52,66,79,89])
    terrain=a.phys[6]
    for i,k in enumerate(trees):
        ext=terrain[(terrain[:,:,1].min(1)<=1.)&(terrain[:,:,1].max(1)>=1.9)]
        p0=pts[i]
        center=nearest(n,p0)[0][::2]
        x,z=np.meshgrid(np.arange(-2,2.04,.08),np.arange(-2,2.04,.08))
        xx=np.column_stack((x.flatten(),z.flatten()))+p0[::2]
        q=ext[:,:,::2]
        q=q[np.min(np.linalg.norm(q-p0[::2],axis=2),axis=1)<5.]
        aa=q.reshape(-1,2);v=(np.roll(q,-1,axis=1)-q).reshape(-1,2);l=(v*v).sum(1)
        f=np.maximum(1e-10,l)
        def clearance(pt):
            dd=pt[:,None]-aa
            frac=np.clip((dd*v).sum(2)/f,0,1)
            return np.linalg.norm(dd-frac[:,:,None]*v,axis=2).min(1)
        xx=xx[(clearance(xx)>.742)&(clearance(xx)<.84)]
        xx=xx[np.min([clearance(center+(xx-center)*u)for u in np.linspace(.05,1,16)],axis=0)>.70]
        if len(xx)==0:print(k,'no available points');continue
        print('tree',k,'samples',len(xx),'minxz',np.min(np.linalg.norm(xx-p0[::2],axis=1)))
        eyes=np.concatenate([np.column_stack((xx[:,0],np.full(len(xx),y),xx[:,1]))for y in heights])
        fr=t[k]
        both=fr[:,::-1]
        O=eyes[:,None]+directions*.15; D=np.broadcast_to(directions,O.shape)
        h,j=front.segments(fr,O.reshape(-1,3),D.reshape(-1,3))
        b,m=front.segments(both,O.reshape(-1,3),D.reshape(-1,3))
        count=np.sum(((j<0)&(m>=0)).reshape(len(eyes),len(directions)),axis=1).reshape(len(heights),-1)
        for jj,hgt in enumerate(heights):
            worst=np.argmax(count[jj])
            good=((j<0)&(m>=0)).reshape(len(eyes),len(directions))[worst]
            best=np.argmax(np.sum(good.reshape(-1,90),axis=0))*4-180
            print('representative heading',best)
            print(hgt, int(np.max(count[jj])),'/',len(directions),'worst at',xx[worst], 'any',int(np.sum(count[jj]>0)))
investigate()
