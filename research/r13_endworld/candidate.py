"""Write a proposal to the research directory only. Never edit src."""
from pathlib import Path
import difflib
here=Path(__file__).parent.resolve()
relative='FirstPersonMod/src/CastleDungeon.cs'
src=(here.parents[2]/relative).read_text(encoding='utf-8-sig')
def checked(source,before,after):
 assert source.count(before)==1, before
 return source.replace(before,after)
def put(name,text): (here/name).write_bytes(text.encode('utf-8'))
def patch(name,before,after):
 put(name,''.join(difflib.unified_diff(before.splitlines(1),after.splitlines(1),'a/'+relative,'b/'+relative)))
def project(src):
 layout=(here/'Layout.cs').read_text(encoding='utf-8-sig').rstrip()+'\n\n'
 plank=(here/'Deck.cs').read_text(encoding='utf-8-sig').rstrip()+'\n'
 unmodified=checked(layout,',\n            new SceneLayout("ew_s4",false,Scaffold,ScaffoldDigest)','')
 if 'private sealed class SceneLayout' in src:
  assert unmodified in src
  reg=src
 else:
  a=src.index('        internal static bool Matches(GameScene scene)')
  b=src.index('        // Only the hash-checked havindr_s1',a)
  reg=src[:a]+unmodified+src[b:]
  sig='        private CastleDungeon(GameScene scene, bool classroom, bool hall, bool cave, bool inn, bool house, bool palace, bool square, bool block, bool warlord, bool siege)'
  reg=checked(reg,sig,'        private CastleDungeon(GameScene scene, string model)')
  for key in ('Block','Square','Palace','House','Inn','Hideout','Siege','Warlord','Hall','Classroom'):
   original=key.lower() if key!='Hideout' else 'cave'
   reg=checked(reg,'            if ('+original+')\n','            if (model == '+key+')\n')
  wall='            BiTreeRootNode wall = (BiTreeRootNode)scene.Model.Trees[43];'
  reg=checked(reg,wall,'            if (model != Source) throw new InvalidDataException("Unknown surface layout");\n'+wall)
  patch('Registry.diff',src,reg)
 deck=checked(reg,unmodified,layout)
 wall='        private static readonly int[] Wall = '
 deck=checked(deck,wall,'        private const string Scaffold = "Content/Levels/EndOfWorld/ew_s4.xnb";\n        private const string ScaffoldDigest = "3C9FB45883BEA313C930BC84098E444B02F721578D8FF8040EB8F1F080999174";\n'+wall)
 branch='            if (model == Block)\n'
 deck=checked(deck,branch,plank+branch)
 patch('Deck.diff',reg,deck)
 patch('EndWorld.diff',src,deck)
 return deck
if 'ScaffoldDigest' in src and 'private sealed class SceneLayout' in src:
 print('Already integrated. Testing the current source as-is.')
 candidate=src
else:
 candidate=project(src)
put('Candidate.cs',candidate)

