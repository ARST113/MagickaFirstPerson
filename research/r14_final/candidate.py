from place import *
import difflib, hashlib
cases=[(tiers,'RuinsEntrance','RuinsTiers'),(bridge,'RuinsGallery','RuinsBridge'),
       (hexagon,'RuneVault','RuinsHexagon'),(hall,'MarchingHall','RuinsArmy'),
       (smith,'ForgeRoom','RuinsSmith'),(dragon,'TreasureRoom','RuinsDragon')]
def render(a,method):
 points=a.world(a.mesh()).reshape(-1,3)
 lo=np.floor(points.min(0)-.12)
 hi=np.ceil(points.max(0)+.12)
 pre=f'''        private static Surface[] {method}(GameScene scene)
        {{
            MarshBand band = new MarshBand(scene,{num(a.angle)},
                new BoundingBox({vector(lo)},{vector(hi)}));
'''
 return pre+''.join('            '+item+'\n'for item in a.code)+'            return band.Pieces.ToArray();\n        }\n'
def once(src,key,text):
 assert src.count(key)==1,key
 return src.replace(key,text)
def diff(rel,old,new):
 path='FirstPersonMod/'+rel
 s='diff --git a/'+path+' b/'+path+'\n'
 if not old:s+='new file mode 100644\n'
 return s+''.join(difflib.unified_diff(old.splitlines(1),new.splitlines(1),'a/'+path if old else '/dev/null','b/'+path))
def produce():
 baseline=here/'Base.cs'
 if not baseline.exists():baseline.write_bytes((here.parents[1]/'src/CastleDungeon.cs').read_bytes())
 source=baseline.read_text(encoding='utf-8-sig')
 assert 'StrongholdDigest' in source and 'SwampThroneDigest' in source and 'RuinsTiersDigest' not in source
 build=here/'BaseBuild.ps1'
 if not build.exists():build.write_bytes((here.parents[1]/'build.ps1').read_bytes())
 build=build.read_text(encoding='utf-8')
 constants=checks=body=''
 methods='''using Magicka.Levels;
using Microsoft.Xna.Framework;

namespace MagickaFirstPerson
{
    internal sealed partial class CastleDungeon
    {
        // MarshBand handles placement only. Every donor below is part of the current Ruins model.
'''
 for fn,method,key in cases:
  a=fn();name=a.name
  constants+=f'        private const string {key} = "Content/Levels/Ruins/{name}.xnb";\n'
  constants+=f'        private const string {key}Digest = "{a.hash}";\n'
  checks+=f',\n            new SceneLayout("{name}",true,{key},{key}Digest)'
  methods+='\n'+render(a,method)
  body+=f'            if (model == {key})\n            {{\n                surfaces = {method}(scene);\n                return;\n            }}\n'
 methods+='    }\n}\n'
 anchor='        private static readonly int[] Wall = '
 cand=once(source,anchor,constants+anchor)
 anchor='            new SceneLayout("sw_s7BF",true,SwampThrone,SwampThroneDigest)'
 cand=once(cand,anchor,anchor+checks)
 anchor='        private CastleDungeon(GameScene scene, string model)\n        {\n'
 cand=once(cand,anchor,anchor+body)
 anchor=r"        (Join-Path $root 'src\CastleMarsh.cs'),"+'\n'
 newbuild=once(build,anchor,anchor+anchor.replace('CastleMarsh','CastleRuins'))
 (here/'Candidate.cs').write_bytes(cand.encode('utf-8'))
 (here/'BuildCandidate.ps1').write_bytes(newbuild.encode('utf-8'))
 (here/'CastleRuins.cs').write_bytes(methods.encode('utf-8'))
 patch=diff('src/CastleDungeon.cs',source,cand)+diff('src/CastleRuins.cs','',methods)+diff('build.ps1',build,newbuild)
 (here/'Ruins.diff').write_bytes(patch.encode('utf-8'))
 print('Candidate',hashlib.sha256(cand.encode()).hexdigest().upper())
if __name__=='__main__':produce()

