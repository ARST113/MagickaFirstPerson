"""Write a dry diff against the integrated first Highlands coast."""
from pathlib import Path
import difflib
here=Path(__file__).parent.resolve()
path='FirstPersonMod/src/SkyBackground.cs'
old=(here.parents[2]/path).read_text(encoding="utf-8-sig")
assert 'HIGHLANDS_COAST' in old and 'HIGHLANDS_AIRSHIP' not in old
new=old
def sub(a,b):
 global new
 assert new.count(a)==1,a
 new=new.replace(a,b)
sub("""        // Only the static coast in hl_s1 has been fitted. Other water can
        // move with a level part or be a ford, a pond, or an indoor pool.""",
"""        // Only the original Highlands coast and the two moving airship
        // water panels have been fitted. Leave ponds and fords untouched.""")
a=new.index('        private static Water Coast(')
b=new.index('            FieldInfo model = ',a)
sub(new[a:b],"""        private const string FlightModel = "Content/Levels/Highlands/hl_s2.xnb";
        private const string FlightHash = "891E2E42AF3EEB85D1083CC7936ABCEDFDE7D48DFE1CE60552DDB1BE5454F7FC";
        private static readonly FieldInfo WaterFrames = typeof(Water).GetField("mRenderData",
            BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly Type FrameType = WaterFrames == null ? null : WaterFrames.FieldType.GetElementType();
        private static readonly FieldInfo FrameMaterial = FrameType == null ? null : FrameType.GetField("mMaterial");
        private static readonly FieldInfo FrameTime = FrameType == null ? null : FrameType.GetField("mTime");
        private readonly Water secondPanel;

        // The two animated land strips leapfrog each other. Use the one
        // nearest the airship, in the same queued channel as the native draw.
        private static void FlightPanel(Water panel, DataChannel channel, Vector3 eye,
            ref float nearest, ref Matrix inverse, ref float waveTime)
        {
            Array frames = WaterFrames.GetValue(panel) as Array;
            int index = (int)channel;
            if (frames == null || index < 0 || index >= frames.Length) return;
            object frame = frames.GetValue(index);
            if (frame == null) return;
            Matrix world = ((RenderDeferredLiquidMaterial)FrameMaterial.GetValue(frame)).WorldTransform;
            if (Math.Abs(world.Determinant()) < .01f) return;
            Matrix local = Matrix.Invert(world);
            Vector3 offset = Vector3.Transform(eye,local) - new Vector3(25,-70,500);
            float distance = offset.LengthSquared();
            if (distance < nearest)
            {
                nearest = distance;
                inverse = local;
                waveTime = (float)FrameTime.GetValue(frame);
            }
        }

        private static Water Coast(GameScene scene, out Texture2D normal, out Water second)
        {
            normal = null;
            second = null;
            bool flight = String.Equals(scene.Name, "hl_s2", StringComparison.OrdinalIgnoreCase);
            if ((!flight && !String.Equals(scene.Name, "hl_s1", StringComparison.OrdinalIgnoreCase)) ||
                WaterTime == null || WaterTime.FieldType != typeof(float) || scene.LevelModel == null)
                return null;
            string asset = flight ? FlightModel : CoastModel;
            Liquid[] waters = flight ? scene.Liquids : scene.LevelModel.Waters;
            if (waters == null || waters.Length != (flight ? 2 : 1)) return null;
            Water water = waters[0] as Water;
            if (water == null || (water.Parent != null) != flight) return null;
            if (flight && (!(waters[1] is Water) || waters[1].Parent == null ||
                FrameMaterial == null || FrameMaterial.FieldType != typeof(RenderDeferredLiquidMaterial) ||
                FrameTime == null || FrameTime.FieldType != typeof(float))) return null;
""")
sub('as string, CoastModel)) return null;', 'as string, asset)) return null;')
sub('Path.Combine(root, CoastModel);','Path.Combine(root, asset);')
sub('!= CoastHash) return null;', '!= (flight ? FlightHash : CoastHash)) return null;')
sub('            return normal != null && !normal.IsDisposed ? water : null;',
'''            if (normal == null || normal.IsDisposed) return null;
            if (flight) second = (Water)waters[1];
            return water;''')
sub('float3 Offshore(float3 ray) {',"""#ifdef HIGHLANDS_AIRSHIP
float4x4 WorldToWater;
float3 ViewForward;
float3 FlightSea(float3 direction, float3 localRay) {
    // Each XNB panel is 1000 m long. Its own -70 plane tilts and moves
    // with crash/land. Wrap local Z where the next panel takes over.
    float3 eye = mul(float4(CameraPosition,1),WorldToWater).xyz;
    float distance = max(.01,eye.y+70) / max(.012,-localRay.y);
    float2 q = eye.xz + distance*localRay.xz;
    q.y = frac(q.y*.001)*1000;
    float2 uv = float2(2.404675,43.11741)-q*.08523482;
    float2 ripple = tex2D(WaveSampler,uv + float2(-.77931,.29752)*WaveTime).rg - .5;
    float2 swell = tex2D(WaveSampler,uv*.22 + float2(.462069,-.364)*WaveTime).rg - .5;
    float glint = dot(ripple + .65*swell,float2(.017,.012));
    float3 sea = float3(.104,.211,.268) + glint*float3(.74,1,1.08);
    // hl_s2.xml uses camera-depth fog from 230 to 480 m.
    float depth = distance*dot(direction,ViewForward);
    float fog = saturate((depth-230)/250);
    sea = lerp(sea,float3(.305,.315,.462),fog);
    return lerp(sea,float3(.333,.397,.443),smoothstep(455,830,depth));
}
#else
float3 Offshore(float3 ray) {""")
sub('    return lerp(float3(.333,.397,.443),sea,smoothstep(.0,.175,-ray.y));',"""    // Along the long eastern rim the original water's Color0 weight
    // drops northwards. Match it locally, keeping the open sea unchanged.
    float shelf = smoothstep(0,179,-q.y)*(1-smoothstep(170,205,-q.y));
    shelf *= 1-smoothstep(0,60,abs(q.x+.3421*q.y-98.78));
    sea = lerp(float3(.333,.397,.443),sea,smoothstep(.0,.175,-ray.y));
    return sea*(1-shelf*float3(.112,.110,.113));""")
sub('#endif\nstruct VOut {','#endif\n#endif\nstruct VOut {')
sub('    // World-space silhouettes stay fixed',"""#ifdef HIGHLANDS_AIRSHIP
    float3 localRay = mul(float4(direction,0),WorldToWater).xyz;
    float edge = max(.0015,.65*fwidth(localRay.y));
    sky = lerp(sky,FlightSea(direction,localRay),smoothstep(-edge,edge,-localRay.y));
#else
    // World-space silhouettes stay fixed""")
sub('#endif\n    return float4(sky,1);','#endif\n#endif\n    return float4(sky,1);')
sub('ocean = Coast(scene, out normal);','ocean = Coast(scene, out normal, out secondPanel);')
sub('                CompiledEffect compiled =',r'''                if (secondPanel != null) source = "#define HIGHLANDS_AIRSHIP 1\n" + source;
                CompiledEffect compiled =''')
sub('            if (ocean != null) effect.Parameters["WaveTime"].SetValue((float)WaterTime.GetValue(ocean));',"""            if (ocean != null)
            {
                float waveTime = (float)WaterTime.GetValue(ocean);
                if (secondPanel != null)
                {
                    Matrix world = Matrix.Invert(view);
                    Matrix local = Matrix.Identity;
                    float nearest = float.MaxValue;
                    FlightPanel(ocean,channel,world.Translation,ref nearest,ref local,ref waveTime);
                    FlightPanel(secondPanel,channel,world.Translation,ref nearest,ref local,ref waveTime);
                    effect.Parameters["WorldToWater"].SetValue(local);
                    effect.Parameters["ViewForward"].SetValue(world.Forward);
                }
                effect.Parameters["WaveTime"].SetValue(waveTime);
            }""")
diff=''.join(difflib.unified_diff(old.splitlines(True),new.splitlines(True),'a/'+path,'b/'+path))
(here/'FlightSea.diff').write_bytes(diff.encode('utf-8'))
(here/'SkyBackground.cs').write_bytes(new.encode('utf-8'))

