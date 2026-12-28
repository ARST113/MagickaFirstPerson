from pathlib import Path
here=Path(__file__).parent.resolve()
source=(here.parent/'r8_native_collision_all/r8_fail3_decode_20261124/SequentialLevelModelDecoder.cs').read_text(encoding='utf-8-sig')
def inject(expr,replacement):
 global source
 assert source.count(expr)==1,expr
 source=source.replace(expr,replacement)
inject('internal static class SequentialLevelModelDecoder','internal static partial class SequentialLevelModelDecoder')
inject('Model(field + " model");','BeginPart(name,depth); Model(field + " model");')
inject('int index = Index(ib, startIndex + i, pf);','int index = Index(ib, startIndex + i, pf); RecordPoint(name,vb.Data,streamOffset+(baseVertex+index)*d.Stride+d.Position);')
inject('Str(field + " mesh setting[" + i + "] name");','var label=Str(field + " mesh setting[" + i + "] name");')
inject('Bool(field + " mesh setting[" + i + "] visible");','if(!Bool(field + " mesh setting[" + i + "] visible"))RecordHidden(label);')
inject('Vector(field + " keyframe[" + i + "] translation");','CaptureFrame(i,frames,time); Vector(field + " keyframe[" + i + "] translation");')
inject('int children = Count(100000, field + " child count");','FinishPart(); int children = Count(100000, field + " child count");')
# A non-zero timestamp is legitimate for sampling the first authored pose.
# Report it rather than implying it is the pose at t=0.
inject('if (i == 0) Require(time == 0.0f, field + " first authored keyframe is not time zero");','if (i == 0 && time != 0f) Console.WriteLine(SceneName+" "+name+" first authored keyframe at "+time);')
inject('Current.Liquids.Add(liquid);','Current.Liquids.Add(liquid);CheckWater(type,offset,vb,ib,decl.Position,stride,triangles);')
inject('private static void LevelLight(string field)\n    {','private static void LevelLight(string field)\n    {\n        ReadLight();')
(here/'Decoder.cs').write_text(source,encoding='utf-8-sig')



