from design import *
import difflib
cases=[
 (drift,'RailDrift','MineDrift'),
 (scaffold,'PlatformShaft','MineShaft'),
 (bridge,'BridgeCavern','MineBridge'),
 (cult,'CultChamber','MineCult')]
def num(value):
 return str(int(value)) if int(value)==value else ('%.5f'%value).rstrip('0')+'f'
def nums(values):return ','.join(map(num,values))
def vector(v):return 'new Vector3('+nums(v)+')'
def render(a,method):
 ext=np.ceil(a.ext*100)/100
 spans=','.join(f'{i},{k-i}'for i,k in a.ranges)
 out='        private static Surface[] '+method+'(GameScene scene)\n        {\n'
 out+=f'            MineBand rock = new MineBand(scene,{a.root},new int[]{{{spans}}},\n'
 out+=f'                {vector(ext)},{nums(a.fit)});\n'
 for m,source,across,drift,along,comment in a.pieces:
  if comment:out+='            // '+comment+'\n'
  out+='            rock.Place('+vector(source)+','+vector(across)+',\n                '+vector(drift)+','+vector(along)+');\n'
 if hasattr(a,'floor'):
  t=a.floor
  out+='''            // The floor stops just beyond start2 and start3. Fold it back
            // below its final edge to meet the recessed rock behind the party.
            rock.Pieces.Add(new Surface((BiTreeRootNode)scene.Model.Trees[17],new int[]{0,72},
                Matrix.CreateScale(1.73f,.06f,-.73f) * Matrix.CreateTranslation(0,-.416f,1.42f),
                new BoundingBox('''+vector(np.floor(t.min((0,1))*10)/10)+','+vector(np.ceil(t.max((0,1))*10)/10)+'''),true));
'''
 out+='            return rock.Pieces.ToArray();\n        }\n'
 return out
def once(src,key,text):
 assert src.count(key)==1,key
 return src.replace(key,text)
def produce():
 source=(here.parent/'r13_endworld/Candidate.cs').read_text(encoding='utf-8-sig')
 if 'private sealed class MineBand' in source: source=(here/'Base.cs').read_text(encoding='utf-8-sig')
 if not (here/'Base.cs').exists(): (here/'Base.cs').write_bytes(source.encode('utf-8'))
 assert source==(here/'Base.cs').read_text(encoding='utf-8-sig')
 rel='FirstPersonMod/src/CastleDungeon.cs'
 constants=checks=body=''
 methods=(here/'MineBand.cs').read_text(encoding='utf-8-sig').strip('\n')+'\n'
 for fn,method,key in cases:
  a=fn();name=a.name
  h=load(name)[5]
  constants+=f'        private const string {key} = "Content/Levels/Mines/{name}.xnb";\n'
  constants+=f'        private const string {key}Digest = "{h}";\n'
  checks+=f',\n            new SceneLayout("{name}",true,{key},{key}Digest)'
  methods+='\n'+render(a,method)
  body+=f'            if (model == {key})\n            {{\n                surfaces = {method}(scene);\n                return;\n            }}\n'
 anchor='        private static readonly int[] Wall = '
 cand=once(source,anchor,constants+anchor)
 anchor='            new SceneLayout("ew_s4",false,Scaffold,ScaffoldDigest)'
 cand=once(cand,anchor,anchor+checks)
 anchor='        private CastleDungeon(GameScene scene, string model)\n        {\n'
 cand=once(cand,anchor,methods+'\n'+anchor+body)
 (here/'Candidate.cs').write_bytes(cand.encode('utf-8'))
 (here/'MineVaults.diff').write_bytes(''.join(difflib.unified_diff(source.splitlines(1),cand.splitlines(1),'a/'+rel,'b/'+rel)).encode('utf-8'))
 print('Candidate',hashlib.sha256(cand.encode()).hexdigest().upper())
if __name__=='__main__':produce()

