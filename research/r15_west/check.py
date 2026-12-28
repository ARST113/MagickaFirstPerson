from survey import *
def verify():
 a=Room("mi_s3")
 cells={}
 for k in (18,1,2,4,5,72):
  pre=verts('vertex'if k in [2,5]else 'lit',k);v=verts('west',k)
  assert np.array_equal(pre[:,:8].view(np.int32),v[:,:8].view(np.int32))
  assert np.array_equal(pre[:,11:].view(np.int32),v[:,11:].view(np.int32))
  assert np.all(v[:,8:11]>=pre[:,8:11]) and np.all(v[:,8:11]<=1.00001)
  if k in (1,18,72):assert np.array_equal(v,pre)
  if k==18:continue
  assert np.max(np.abs(v[faces(k),:3]-a.t[k]))<.00006
  m=(v!=pre).any(1)
  if k==4:
   x,y,z=pre[m,:3].T
   assert (((x<-92)&(z>-69)&(z<-65)&(y>18))|((x>-11)&(x<10)&(z<-91)&(y>-4))).all()
  if k in (2,5):assert (pre[m,1]>-11).all()
  print(k,'RGB vertices',int(m.sum()),'of',len(v),'faces',int(m[faces(k)].any(1).sum()),'box',box(v[m,:3].astype(float))if m.any()else '-')
  cells[k]=pre,v
 print('Verified R15h vs West. All positions, UVs, tangents, normals and alpha unchanged. No modified entrances or previous exit edits.')
 total=0;ok=0;cnt=0
 for n in group():
  if not (here/(n+"front.npz")).exists():continue
  s=json.loads((shots/(n+'-state.json')).read_text(encoding="utf-8-sig"))
  if not s['camera']['render_active']:print(n,'skipped non-FPS');continue
  o,d,h,r,j,rgb=samples(n)
  black=rgb.max(2)<7
  vals=[];vals2=[]
  for k,(pre,v) in cells.items():
   result=balance(o,d,h,r,j,k,pre,v)
   if not result:continue
   p,old,new=result
   q=black[r==k]&(p[:,1]>-3)&(old<.2)
   vals.extend(old[q]);vals2.extend(new[q])
  vals2=np.asarray(vals2)
  good=int((vals2>=.2).sum())
  cnt+=1;total+=len(vals);ok+=good
  print(n,len(vals),'dark samples,',good,'raised',np.percentile(vals2,[0,50,100]).round(3)if len(vals2)else '')
  if good!=len(vals):print('  remaining',len(vals)-good)
 print(cnt,'active frames. Low vertex tint and black pixel',total,'raised',ok)
 print('--- angular survey ---')
 analyze("west")
if __name__=="__main__":verify()

