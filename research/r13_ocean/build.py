"""Write only research files. The staged sky source is for compilation here."""
from pathlib import Path
import difflib
here=Path(__file__).parent.resolve()
path='FirstPersonMod/src/SkyBackground.cs'
old=(here.parents[2]/path).read_text(encoding="utf-8-sig")
assert 'HIGHLANDS_COAST' not in old
new=old
def sub(a,b):
 global new
 assert new.count(a)==1,a
 new=new.replace(a,b)
sub('using System.IO;','using System.IO;\nusing System.Reflection;')
sub('using PolygonHead;','using PolygonHead;\nusing PolygonHead.Effects;')
sub('        internal const string Shader',"""        // Only the static coast in hl_s1 has been fitted. Other water can
        // move with a level part or be a ford, a pond, or an indoor pool.
        private const string CoastModel = "Content/Levels/Highlands/hl_s1.xnb";
        private const string CoastHash = "61F1416490655361698E12375F47775C936F8FC9352310D5B725233E4AF73147";
        private static readonly FieldInfo WaterTime = typeof(Water).GetField("mTime",
            BindingFlags.Instance | BindingFlags.NonPublic);
        private readonly Water ocean;

        private static Water Coast(GameScene scene, out Texture2D normal)
        {
            normal = null;
            if (!String.Equals(scene.Name, "hl_s1", StringComparison.OrdinalIgnoreCase) ||
                WaterTime == null || WaterTime.FieldType != typeof(float) || scene.LevelModel == null)
                return null;
            Liquid[] waters = scene.LevelModel.Waters;
            if (waters == null || waters.Length != 1) return null;
            Water water = waters[0] as Water;
            if (water == null || water.Parent != null) return null;
            FieldInfo model = typeof(GameScene).GetField("mModelName", BindingFlags.Instance | BindingFlags.NonPublic);
            FieldInfo source = typeof(Liquid).GetField("effect", BindingFlags.Instance | BindingFlags.NonPublic);
            string root = AppDomain.CurrentDomain.BaseDirectory;
            if (source == null || model == null || !SceneEnclosureSource.Matches(root,
                scene.Content.RootDirectory, model.GetValue(scene) as string, CoastModel)) return null;
            string path = Path.Combine(root, CoastModel);
            if (!File.Exists(path)) return null;
            using (SHA256 hash = SHA256.Create())
            using (Stream stream = File.OpenRead(path))
                if (BitConverter.ToString(hash.ComputeHash(stream)).Replace("-", "") != CoastHash) return null;
            RenderDeferredLiquidEffect liquid = source.GetValue(water) as RenderDeferredLiquidEffect;
            if (liquid == null || liquid.IsDisposed) return null;
            normal = liquid.WaterNormalMap;
            return normal != null && !normal.IsDisposed ? water : null;
        }

        internal const string Shader""")
sub('struct VOut {',"""#ifdef HIGHLANDS_COAST
float WaveTime;
texture WaterNormals;
sampler2D WaveSampler : register(s1) = sampler_state {
    Texture = <WaterNormals>; MinFilter = Linear; MagFilter = Linear; MipFilter = Linear;
    AddressU = Wrap; AddressV = Wrap;
};
float3 Offshore(float3 ray) {
    // Intersect the actual XNB water level. Clamp only within the haze.
    float distance = max(.01,CameraPosition.y + 20.16378) / max(.012,-ray.y);
    float2 q = CameraPosition.xz + distance*ray.xz;
    // Least-squares fit to the original 23,303 UVs. Keep both wave
    // velocities from the liquid material and borrow its animation clock.
    float2 uv = float2(dot(q,float2(.063988,.035128)) + 1.524169,
                       dot(q,float2(-.035296,.064243)) + 12.302573);
    float2 ripple = tex2D(WaveSampler,uv + float2(0,.12396)*WaveTime).rg - .5;
    float2 swell = tex2D(WaveSampler,uv*.29 + float2(0,.00034)*WaveTime).rg - .5;
    float glint = dot(ripple + .8*swell,float2(.036,.024));
    float3 sea = lerp(float3(.272,.372,.433),float3(.233,.331,.386),
                      smoothstep(.205,.585,-ray.y));
    sea += glint*float3(.83,1,1.14)*smoothstep(.028,.16,-ray.y);
    return lerp(float3(.333,.397,.443),sea,smoothstep(.0,.175,-ray.y));
}
#endif
struct VOut {""")
sub('    float edge = max',"""#ifdef HIGHLANDS_COAST
    // The sea runs along the east cliff and around the northern headland.
    // Fade the silhouettes down to sea level along the two coast tangents.
    float2 bearing = CameraPosition.xz + a*275;
    float seaward = max(bearing.x + .5*bearing.y,-bearing.y-180);
    float coast = smoothstep(-30,4,seaward);
    ridge = lerp(ridge,-.012,coast);
    bank = lerp(bank,-.012,coast);
#endif
    float edge = max""")
sub('    return float4(sky,1);',"""#ifdef HIGHLANDS_COAST
    sky = lerp(sky,Offshore(direction),coast*smoothstep(-edge,edge,-h));
#endif
    return float4(sky,1);""")
sub('                CompiledEffect compiled = Effect.CompileEffectFromSource(Shader, null, null,',
r'''                Texture2D normal;
                ocean = Coast(scene, out normal);
                string source = ocean == null ? Shader : "#define HIGHLANDS_COAST 1\n" + Shader;
                CompiledEffect compiled = Effect.CompileEffectFromSource(source, null, null,''')
needle='                effect.Parameters["SkyCube"].SetValue(cube);'
sub(needle,needle+'\n                if (ocean != null) effect.Parameters["WaterNormals"].SetValue(normal);')
needle='            VertexDeclaration previous = graphics.VertexDeclaration;'
sub(needle,'''            if (ocean != null) effect.Parameters["WaveTime"].SetValue((float)WaterTime.GetValue(ocean));
'''+needle)
needle='            Texture previousTexture = graphics.Textures[0];'
sub(needle,needle+'\n            Texture previousWave = ocean == null ? null : graphics.Textures[1];')
sub('                    finally { graphics.Textures[0] = previousTexture; }',
'''                    finally
                    {
                        try { graphics.Textures[0] = previousTexture; }
                        finally { if (ocean != null) graphics.Textures[1] = previousWave; }
                    }''')
diff=''.join(difflib.unified_diff(old.splitlines(True),new.splitlines(True),'a/'+path,'b/'+path))
(here/'Ocean.diff').write_bytes(diff.encode('utf-8'))
(here/'SkyBackground.cs').write_bytes(new.encode('utf-8'))

