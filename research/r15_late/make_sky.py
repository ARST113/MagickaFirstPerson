from pathlib import Path
import difflib
here=Path(__file__).parent.resolve()
def one(s,a,b):
 assert s.count(a)==1,a
 return s.replace(a,b)
def build(base):
 key='''        private static TextureCube NightSky(GameScene scene)
        {
            if (!(scene.Indoors ? IsInn(scene) || IsPalace(scene) : NightStreet(scene))) return null;'''
 v=one(base,key,'''        // The three campaign maps use torchlight or very dim directional
        // lighting. Check their model files once, when the sky resource opens.
        private static bool Niflheim(GameScene scene, GameType mode)
        {
            if (mode != GameType.Campaign || scene.Indoors) return false;
            string asset, digest;
            if (String.Equals(scene.Name, "nh_s1", StringComparison.OrdinalIgnoreCase))
            {
                asset = "Content/Levels/Niflheim/nh_s1.xnb";
                digest = "9960656D527467ED9CCEFAD2056D03300AD81E6C0EB4594E746D9FF89BD27CC2";
            }
            else if (String.Equals(scene.Name, "nh_s2", StringComparison.OrdinalIgnoreCase))
            {
                asset = "Content/Levels/Niflheim/nh_s2.xnb";
                digest = "B97614D4C957FC30B1B0F6257DBFA636A46D1F22E169D8EBA93F79DACE0E87A6";
            }
            else if (String.Equals(scene.Name, "nh_s3BF", StringComparison.OrdinalIgnoreCase))
            {
                asset = "Content/Levels/Niflheim/nh_s3BF.xnb";
                digest = "580C51D00D362E12D57AFA5CF84E71DDD7B0F92A14E6FDE701F27612022F4647";
            }
            else return false;
            try
            {
                string root = AppDomain.CurrentDomain.BaseDirectory;
                FieldInfo model = typeof(GameScene).GetField("mModelName", BindingFlags.Instance | BindingFlags.NonPublic);
                return model != null && SceneEnclosureSource.Matches(root, scene.Content.RootDirectory,
                    model.GetValue(scene) as string, asset) && StockFile(Path.Combine(root, asset), digest);
            }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }

        private static TextureCube NightSky(GameScene scene, bool underworld)
        {
            if (!underworld && !(scene.Indoors ? IsInn(scene) || IsPalace(scene) : NightStreet(scene))) return null;''')
 key='''#ifdef RUINS_CAVERN
    // Intersect a world-fixed ellipsoid'''
 v=one(v,key,'''#ifdef NIFLHEIM_NIGHT
    // The paths sit near Y=0. Centre the mist on that plane at the midpoint
    // of the shared 200..280 m fog interval. Leave the drop below the islands open.
    float h = direction.y + clamp(CameraPosition.y,-1,6)/240;
    float below = min(h,0);
    float3 mist = lerp(float3(.012,.014,.026),float3(.076,.087,.123),1.0/(1+16*below*below));
    float3 stars = texCUBE(SkySampler,direction).rgb*.48 + float3(.013,.015,.022);
    return float4(lerp(mist,stars,smoothstep(.02,.33,h)),1);
#elif defined(RUINS_CAVERN)
    // Intersect a world-fixed ellipsoid''')
 v=one(v,'GraphicsDevice graphics, TextureCube nightCube, Texture2D rock)','GraphicsDevice graphics, TextureCube nightCube, Texture2D rock, bool underworld)')
 v=one(v,'if (night) source = "#define HAVINDR_NIGHT 1\\n" + source;', '''if (night) source = (underworld ? "#define NIFLHEIM_NIGHT 1\\n" : "#define HAVINDR_NIGHT 1\\n") + source;''')
 v=one(v,'TextureCube nightCube = NightSky(scene);','''bool underworld = Niflheim(scene, state.GameType);
                        TextureCube nightCube = NightSky(scene, underworld);''')
 v=one(v,'new SkyBackground(scene, graphics, nightCube, rock);','new SkyBackground(scene, graphics, nightCube, rock, underworld);')
 return v
if __name__=="__main__":
 base=(here/'SkyBase.cs').read_text(encoding="utf-8-sig")
 v=build(base)
 path='FirstPersonMod/src/SkyBackground.cs'
 diff='diff --git a/'+path+' b/'+path+'\n'+''.join(difflib.unified_diff(base.splitlines(1),v.splitlines(1),'a/'+path,'b/'+path))
 (here/'Niflheim.diff').write_bytes(diff.encode('utf-8'))
 (here/'NightSky.cs').write_bytes(v.encode('utf-8'))

