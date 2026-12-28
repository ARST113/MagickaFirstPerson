from pathlib import Path
import difflib
here=Path(__file__).parent.resolve()
def edit(v,old,new):
 assert v.count(old)==1,old
 return v.replace(old,new)
def kernel(v):
 v=edit(v,'        private IndexBuffer alcoveOpening;','''        private BiTreeRootNode openingRoot;
        private IndexBuffer alcoveOpening;''')
 v=edit(v,'                alcoveOpening = opening;','''                openingRoot = cliff;
                alcoveOpening = opening;''')
 v=edit(v,'bay == null ? (BiTreeRootNode)room.alcoveOwner.Model.Trees[5] : bay.Root;', 'bay == null ? room.openingRoot : bay.Root;')
 v=edit(v,'                surfaces = MarchingHall(scene);','''                surfaces = MarchingHall(scene);
                // The old black floor and two diagonal cutaways obscure the
                // stone lining behind the party. Only mask them on this FPS draw.
                openingRoot = (BiTreeRootNode)scene.Model.Trees[6];
                alcoveOpening = AlcoveDraw.Open(openingRoot.IndexBuffer,92,
                    new int[]{48,8,84,2,88,4});
                if (alcoveOpening != null)
                {
                    alcoveOwner = scene;
                    alcoveDraws = new AlcoveDraw[3];
                }''')
 v=edit(v,'''            if (alcoveOpening != null && AlcoveDraw.Attach(this,scene,channel,null))
                scene.AddRenderableObject(channel,alcoveCollar);''','''            if (alcoveOpening != null && AlcoveDraw.Attach(this,scene,channel,null))
            {
                if (alcoveCollar != null) scene.AddRenderableObject(channel,alcoveCollar);
            }''')
 return v
def ruins(v):
 v=edit(v,'band.Source(0,310,new Vector3(-26.148f','band.Source(0,310,MarshPaint.Native,new Vector3(-26.148f')
 v=edit(v,'band.Source(0,266,new Vector3(-9.47823f','band.Source(0,266,MarshPaint.Native,new Vector3(-9.47823f')
 return v
def build():
 text=''
 for src,target,name,mutate in [('Kernel.cs','Proposed.cs','CastleDungeon.cs',kernel),('Original.cs','March.cs','CastleRuins.cs',ruins)]:
  a=(here/src).read_text(encoding="utf-8-sig")
  b=mutate(a)
  (here/target).write_bytes(b.encode("utf-8"))
  path='FirstPersonMod/src/'+name
  text+='diff --git a/'+path+' b/'+path+'\n'+''.join(difflib.unified_diff(a.splitlines(1),b.splitlines(1),'a/'+path,'b/'+path))
 (here/'March.diff').write_bytes(text.encode('utf-8'))
if __name__=='__main__':build()
