from pathlib import Path
import difflib,hashlib
here=Path(__file__).parent.resolve()
model="Content/Levels/Swamp/sw_s5.xnb"
digest="F524403D600C0CF01FDD11BD245F12D79F98C8CF7D94920305FF6E2A4736EDB6"
def before(v,anchor,block):
    assert v.count(anchor)==1
    return v.replace(anchor,block+anchor)
def dungeon(v):
    assert "SwampVillage" not in v
    v=before(v,"        private const string SwampGallery =",f'''        private const string SwampVillage = "{model}";
        private const string SwampVillageDigest = "{digest}";
''')
    v=before(v,'            new SceneLayout("sw_s6",','''            new SceneLayout("sw_s5",false,SwampVillage,SwampVillageDigest),
''')
    v=before(v,'                    else if (tree == 2 || tree == 5)','''                    else if (tree == 114)
                    {
                        // sw_s5. The marble path, ramp and landing have their
                        // own mesh. Preserve its bright threshold and let the
                        // floor darken over the full length of the passage.
                        floor = .85f + .036f * (z + 90.796f);
                    }
''')
    v=before(v,'            if (model == SwampGallery)','''            if (model == SwampVillage)
            {
                surfaces = CastlePassage(scene);
                return;
            }
''')
    return v
def marsh(v):
    return before(v,'        private static Surface[] CastleStairs(GameScene scene)','''        private Surface[] CastlePassage(GameScene scene)
        {
            // The one moving leaf swings past the original arch at Z=-91.438.
            // Start the wider inner vault just inside the rim. Its profile
            // clears the top of the leaf and follows the original marble ramp.
            BoundingBox bounds = new BoundingBox(new Vector3(20,-1,-103),new Vector3(27,10,-91));
            MarshBand hall = new MarshBand(scene,0,bounds);
            BiTreeRootNode posts = (BiTreeRootNode)scene.Model.Trees[71];
            BiTreeRootNode arch = (BiTreeRootNode)scene.Model.Trees[79];
            int[] sides = {16,8,30,2,38,2}, crown = {16,12};
            float light = .92f;
            for (int i=0; i<6; ++i)
            {
                // Reflected pairs keep both ends of the stone UVs continuous.
                bool flip = (i&1)==0;
                Matrix fit = Matrix.CreateScale(1.14f,1.08f,(flip ? -1.8f : 1.8f)/1.35197f);
                fit.M41 = 23.77f * (1f-fit.M11);
                fit.M42 = 2.4f * (1f-fit.M22);
                fit.M43 = -91.42f - 1.8f*i + fit.M33*(flip ? 91.43835f : 90.08638f);
                hall.Pieces.Add(new Surface(posts,sides,fit,bounds).OpaqueLayer(false).ArchLight(null,light));
                hall.Pieces.Add(new Surface(arch,crown,fit,bounds).OpaqueLayer(true).ArchLight(null,light));
                light *= .89f;
            }
            // The tower has a flat masonry panel. Mirror it across the far
            // landing, 8.66 m beyond trigger_hard and ahead of the floor edge.
            hall.Source(42,6,MarshPaint.First,new Vector3(34.49063f,10.57367f,-93.91451f),
                new Vector3(2.75883f,-.25292f,0),new Vector3(.70234f,7.66113f,0));
            int first = hall.Pieces.Count;
            hall.Wall(21.22f,-102.19f,26.06f,-102.19f,2f,9.12f,2,1);
            for (int i=first; i<hall.Pieces.Count; ++i) hall.Pieces[i].ArchLight(null,light);
            Surface[] result = hall.Pieces.ToArray();

            // Use the existing per-channel tint adapter. Unsupported readback
            // keeps the original floor and still draws the passage.
            TunnelPart floor = new TunnelPart();
            try
            {
                if (floor.PrepareTint(scene,114,15))
                {
                    alcoveOwner = scene;
                    mineTint = new TunnelPart[]{floor};
                }
            }
            catch (System.InvalidOperationException) { }
            catch (System.NotSupportedException) { }
            finally { if (mineTint == null) floor.Release(); }
            return result;
        }

''')
if __name__=="__main__":
    assert hashlib.sha256((here.parents[2]/model).read_bytes()).hexdigest().upper()==digest
    patch=''
    for name,output,edit in [('CastleDungeon','Proposed',dungeon),('CastleMarsh','Marsh',marsh)]:
        path='FirstPersonMod/src/'+name+'.cs'
        orig=(here.parents[2]/path).read_text(encoding="utf-8-sig")
        v=edit(orig)
        patch+='diff --git a/'+path+' b/'+path+'\n'+''.join(difflib.unified_diff(orig.splitlines(1),v.splitlines(1),'a/'+path,'b/'+path))
        (here/(output+'.cs')).write_bytes(v.encode('utf-8'))
    (here/'Castle.diff').write_bytes(patch.encode('utf-8'))
