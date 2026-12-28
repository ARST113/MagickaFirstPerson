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
(here/'Decoder.cs').write_text(source,encoding='utf-8-sig')

