import math,json,csv,runpy,io,contextlib,sys
from pathlib import Path
import numpy as np
here=Path(__file__).resolve().parent
root=here.parent
work=Path(sys.argv[1]).resolve() if len(sys.argv)>1 else here
assert work==here or (work.parent==here and work.name.startswith('check-'))
ctrl=root/'r13_ewcontrol'
run=root/'r13_run/live-30144'
with contextlib.redirect_stdout(io.StringIO()):
    D=runpy.run_path(str(ctrl/'Route.py'))
F,T,mat,at=map(D.get,('F','T','mat','at'))
approx,sample,grid,normal,interior=map(D.get,('approx','sample','grid','normal','interior'))
def vec(v): return np.array([v[k] for k in ('x','y','z')])
def read(name):return json.loads((run/(name+'-state.json')).read_text(encoding='utf-8-sig'))
def player(name):return vec(read(name)['player']['position'])
def names():return ['ewRideD'+str(i) for i in range(1,18)]+['ewBodyD'+str(i) for i in range(1,4)]
def local(p,t,n='island2'):
 f=at(n,t);return (np.array(p)-f[1:4])@np.linalg.inv(mat(f))
def global_pos(q,t,n='island2'):
 f=at(n,t);return q@mat(f)+f[1:4]
def transport(p,t,final,n='island2'):return global_pos(local(p,t,n),final,n)
def pitch(n):return np.rad2deg(read(n)['camera']['pitch'])
def yaw(n):return np.rad2deg(read(n)['camera']['yaw'])

def trace(n):
    rows=[]
    for line in (run/(f'ewBodyD{n}-test.txt')).read_text(encoding="utf-8-sig").splitlines():
        p=line.replace(',','.').split()
        rows.append((int(p[0]),p[1],np.asarray(p[2:5],float),np.asarray(p[5:8],float),p[8],float(p[9])))
    return rows
def write(name,rows):
    with (work/name if name=='fixtures.tsv' else here/name).open('w',newline='',encoding='utf-8') as f:
        csv.writer(f,delimiter='\t',lineterminator='\n').writerows(rows)
def values(p):return [f'{x:.7f}' for x in p]
def match(target,p,t0,t1):
    q=local(target,0)
    ts=np.arange(t0,t1+.0005,.001)
    R=np.array([global_pos(q,t) for t in ts]);err=np.linalg.norm(R-p,axis=1);i=np.argmin(err)
    return ts[i],err[i],R[i]
def direction(angle):return np.array([math.sin(math.radians(angle)),math.cos(math.radians(angle))])
def fixtures():
    rows=[];obs=[('label','x','y','z','yaw','pitch','ground','movement_x','movement_z','max_speed','state')]
    def add(key,p,t=0,j=2): rows.append([key,j,*values(local(p,t,'island'+str(j)))])
    for n in names():
        if not (run/(n+'-state.json')).is_file(): continue
        p=read(n)['player'];b=p['body'];v=vec(p['position'])
        obs.append([n,*values(v),round(yaw(n),3),round(pitch(n),3),b['is_touching_ground'],b['movement']['x'],b['movement']['z'],b['max_velocity'],p['current_state'].rsplit('.',1)[-1]])
        if n.startswith('ewBody') or int(n[7:])>=14:add(n,v)
    write('observed.tsv',obs)
    for i in [1,2,3]:
        tr=trace(i);delta=tr[-1][2]-tr[0][2]
        print('D'+str(i),'samples',len(tr),'delta',delta.round(3),'travel XZ',round(np.linalg.norm(delta[[0,2]]),4),'vy',min(r[3][1] for r in tr),max(r[3][1] for r in tr))
        for t,state,p,v,g,d in tr:add('test%d_%04d'%(i,t),p)
    q=player('ewRideD14');u=player('ewRideD13')
    t,e,p=match(q,u,32.,41.666)
    print('D13 matched from D14 at phase %.3fs, residual %.5f m'%(t,e))
    assert e<.02
    add('D13_phase',u,t)
    for d,t0,t1 in ((8,14,18.8),(9,17,21),(10,19,25),(11,20,29),(12,27,34),(13,33,40)):
        position=player('ewRideD'+str(d))
        for ti in range(int(t0*1000),int(t1*1000)+1,5):
            for j in ([1] if d<=9 else [1,2] if d<=11 else [2]):
                add('D%02d_t%05d'%(d,ti),position,ti*.001,j)
    for y in (21.45,21.65,21.85,22.05,22.24):
        for z in np.arange(-204.55,-206.4,-.05):add('edge%.2f_%.2f'%(y,z),[-43.20,y,z])
    for i,n in [(1,'ewBodyD1'),(2,'ewBodyD2')]:
        u=direction(yaw(n))
        for t,state,p,v,g,d in trace(i):
            # At the final berth the island rotation is exactly pi.
            rows.append(['W%d_%04d'%(i,t),2,*values(local(p,0)),*values(-u)])
    for key in ['ewRideD14','ewRideD15','ewRideD16','ewRideD17','ewBodyD1','ewBodyD2']:
        rows.append(['W_'+key,2,*values(local(player(key),0)),*values(-direction(yaw(key)))])
    print("Flat-deck reach from the overhang:")
    for key in ['ewRideD14','ewRideD17','ewBodyD1']:
        p=player(key); distances=np.arange(0.,2.501,.001)
        h=sample(approx(0,2), p[[0,2]]+distances[:,None]*direction(yaw(key)))
        i=np.where(np.isfinite(h))[0][0]
        print("  %s distance=%.3f rise=%.3f"%(key,distances[i],h[i]-p[1]+1))
    u=direction(yaw('ewBodyD1'))
    maxin=max(v[[0,2]]@u for t,state,p,v,g,d in trace(1))
    print("Maximum observed D1 speed toward the top %.3f m/s; ideal jump at 6.25 and g=19.62 covers %.3f m by touchdown at launch height"%(maxin,maxin*2*6.25/19.62))
    assert maxin*2*6.25/19.62<.17
    check_route(rows)
    write('fixtures.tsv',rows)


def trunks(t,lift):
  # Intersect collision trunk triangles with horizontal slice above island 2.
  v=approx(t,2);height=at('island2',t)[2]-.03+lift
  cloud=[]
  for tri in v[(v[:,:,1].min(1)<=height)&(v[:,:,1].max(1)>height)]:
    for a,b in zip(tri,np.roll(tri,1,axis=0)):
      if (a[1]<=height)==(b[1]<=height):continue
      cloud.append(a+(b-a)*((height-a[1])/(b[1]-a[1])))
  cloud=np.array(cloud)
  k=cloud[:,0]<np.mean(cloud[:,0])
  return [cloud[k],cloud[~k]]

def lane(t,start,end1,end2,angles,offsets,end_distance,step=.02):
    # Parallel tracks displaced across the forward axis, sampled in world-space metres.
    rays=np.array([(np.sin(a),np.cos(a)) for a in np.deg2rad(angles)])
    side=rays[:,[1,0]]*[1,-1]
    starts=start+side[:,None,:]*np.array(offsets)[None,:,None]
    length=np.arange(0,end_distance+step/2,step)
    points=starts[:,:,None,:]+length[None,None,:,None]*rays[:,None,None,:]
    rows=np.column_stack([v.ravel() for v in np.meshgrid(angles,offsets,indexing='ij')])
    x=points.reshape(-1,len(length),2)
    a=approx(t,end1);b=approx(t,end2)
    def heights(mesh):return np.array([sample(mesh,q) for q in x])
    A=heights(a);B=heights(b)
    i=len(length)-1-np.isfinite(A[:,::-1]).argmax(1);j=np.isfinite(B).argmax(1)
    g=length[j]-length[i];h=B[np.arange(len(i)),j]-A[np.arange(len(i)),i]
    assert np.isfinite(A[:,0]).all() and np.isfinite(B[:,-1]).all()
    r=np.column_stack([rows,length[i],length[j],g,h])
    return r,x,A,B


def make_pose(n,times):
    frames=np.array([at(n,t) for t in times])
    matrices=np.array([mat(f) for f in frames])[:,[0,2]][:,:,[0,2]]
    return frames[:,[1,3]],frames[:,2],matrices,np.linalg.inv(matrices)

def moving_carry(center,start_t,distances,angle,offset,speed):
    # Constant ground speed and world-space heading while carried by the
    # native animated transforms. The solver, enemies and combat are omitted.
    ds=distances[1]-distances[0]
    times=start_t+distances/speed
    x1,y1,m1,r1=make_pose('island1',times)
    x2,y2,m2,r2=make_pose('island2',times)
    dirs=np.array([direction(a) for a in angle])
    side=dirs[:,[1,0]]*[1,-1]
    shift=side*offset[:,None]
    def mv(a,m):return np.einsum('tni,tij->tnj',a,m)
    def advance(r):
        dp=np.einsum('ni,tij->tnj',dirs*ds,r)
        dp[0]=0
        return np.cumsum(dp,axis=0)
    q1=center+shift@r1[0]+advance(r1)
    p1=x1[:,None,:]+mv(q1,m1)
    q2=mv(p1-x2[:,None,:],r2)
    def measure(n,q):
        return np.stack([sample(T[n],q[:,i]) for i in range(len(dirs))],axis=1)
    h1=measure('island1',q1)+y1[:,None]
    h2=measure('island2',q2)+y2[:,None]
    last=len(times)-1-np.isfinite(h1[::-1]).argmax(0)
    first=np.isfinite(h2).argmax(0)
    assert np.isfinite(h1[0]).all() and np.isfinite(h2[-1]).all()
    ids=np.arange(len(dirs))
    # Carry B starts at the end of A. Apply B's transform to the
    # remaining commanded distances in B's own frame.
    dq2=advance(r2)
    q= q2[last,ids] + dq2-dq2[last,ids]
    h=measure('island2',q)
    p_end=q[-1]@mat(F['island2'][-1])[[0,2]][:,[0,2]]+F['island2'][-1,[1,3]]
    stop=np.stack([interior([x,h[-1,i]+1+F['island2'][-1,2],z],'trigger_island2') for i,(x,z) in enumerate(p_end)])
    good=np.arange(len(times))[:,None]>=last
    assert np.all(np.isfinite(h[good]))
    # Conservative horizontal clearance from both upright tree colliders.
    clouds=[]
    for lift in [.12,.75,1,1.9]:
        trees=trunks(21.3,lift)
        clouds.append([local(k,21.3)[:,[0,2]] for k in trees])
    clearance=[]
    for i in [0,1]:
        pts=np.concatenate([c[i] for c in clouds])
        d=np.linalg.norm(np.maximum(0,np.maximum(q-pts.max(0),pts.min(0)-q)),axis=2)
        clearance.append(np.min(np.where(good,d,np.inf),axis=0)-.75)
    return np.column_stack([angle,offset,np.full(len(angle),start_t),np.full(len(angle),speed),
                  distances[last],distances[first],distances[first]-distances[last],
                  h2[first,ids]-h1[last,ids],times[first],times[last],
                  np.minimum(clearance[0],clearance[1]),p_end,stop]),q[-1],h[-1]

def moving(rows):
    samples=[]
    p=player('ewRideD9')
    q=local(p,19.225,'island1')[[0,2]]
    a,b=np.meshgrid([-142,-139,-136],[-.4,0,.4],indexing='ij')
    for delay in [.5,.7,.9]:
        for v in [3.,3.375,3.75,4.125,5.]:
            p0,g,h=moving_carry(q,19.225+delay,np.arange(501)*.025,a.ravel(),b.ravel(),v)
            for i,(p,floor) in enumerate(zip(g,h)):
                rows.append(['center%03d'%(len(samples)+i),2,*values([p[0],floor+.999,p[1]])])
            samples.extend(p0)
    return np.array(samples)

def check_route(rows):
    start=player('ewRideD10')[[0,2]]
    static=[]
    for t in (20.,20.5,20.9,21.5,22.9,23.5,24.5):
        row=lane(t,start,1,2,[-139],[0],11.,.01)[0][0]
        print('D10 @ %.2fs: A=%5.2f, B=%5.2f, gap=%+.2f, step=%+.2f'%((t,)+tuple(row[2:])))
        static.append((t,*row))
    for t in [21.35,22.4,23.05]:
        r=lane(t,start,1,2,np.arange(-142,-135),[-.4,0,.4],12,.02)[0]
        assert r[:,4].max()<=-.06 and r[:,5].max()<0
        static.extend((t,*row) for row in r)
    write("seams.tsv",[('phase','yaw','lateral','first_end','second_begin','gap','vertical_step')]+[values(v) for v in static])
    a=moving(rows)
    assert a.shape==(135,16)
    assert a[:,6].max()<=-.09 and a[:,7].max()<=-.14
    assert a[:,10].min()>1.19
    assert a[:,13:].min()>.3 and a[:,13:].max()<.7
    write("routes.tsv",[("yaw","lateral","phase0","speed","first_end","second_begin","gap","step","touch_time","leave_time","free_after_radius","end_x","end_z","stop_u","stop_v","stop_w")]+[values(v) for v in a])
    print("PASS 135 geometric transfers from D9, 12.5 m hold, speed 3 to 5, heading -139 +/- 3, lateral +/-0.4, delay .5 to .9 s.")
    for col,name in [(6,'gap m'),(7,'step m'),(8,'touch s'),(9,'leave s'),(10,'tree clearance m'),(11,'end X'),(12,'end Z')]:
        print("  %s  %.3f ... %.3f"%(name,a[:,col].min(),a[:,col].max()))
    e=[]
    for p in a[:,11:13]:
        q=np.array([-52.,-221.]);az=math.degrees(math.atan2(*(q-p)))
        r=lane(41.66667,p,2,'s',[az],[0],np.linalg.norm(q-p),.04)[0][0]
        e.append([*p,*r])
    e=np.array(e)
    print("Arrival lanes to shore: yaw %.2f..%.2f, max gap %.2f, highest step %.2f"%(e[:,2].min(),e[:,2].max(),e[:,6].max(),e[:,7].max()))
    assert np.max(e[:,6])<=0 and np.max(e[:,7])<0
    write('arrival.tsv',[('x','z','yaw','lateral','first_end','second_begin','gap','step')]+[values(v) for v in e])

if __name__=='__main__':fixtures()
