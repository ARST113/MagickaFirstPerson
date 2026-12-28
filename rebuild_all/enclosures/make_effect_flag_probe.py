"""Make a read-only diagnostic from the already verified native mesh reader.

No OBJ or scene export; this copy reports native alpha controls omitted by the
older Blender material preview. The original exporter is never changed.
"""
from pathlib import Path
here=Path(__file__).resolve().parent
source=(here.parent/'XnbExport.cs').read_text(encoding='utf-8-sig')
replacements={
    'internal bool Visible, CastShadows, Index16, Additive;':
    'internal bool Visible, CastShadows, Index16, Additive, AlphaDisabled, AlphaMask; internal float Alpha;',
    'r.ReadSingle(); // alpha':'mesh.Alpha = r.ReadSingle(); // alpha',
    'r.ReadBoolean(); // diffuse 0 alpha':'mesh.AlphaDisabled = r.ReadBoolean(); // diffuse 0 alpha',
    'r.ReadBoolean(); // alpha mask 0':'mesh.AlphaMask = r.ReadBoolean(); // alpha mask 0',
    'WriteOutputs(args[0], args[1], meshes, visibleOnly, animatedParts);':
    'foreach (Mesh m in meshes) Console.WriteLine("MATERIAL_FLAG\\t" + m.Id + "\\t" + m.AlphaDisabled + "\\t" + m.AlphaMask + "\\t" + m.Alpha.ToString("R", CultureInfo.InvariantCulture) + "\\t" + m.Additive);',
}
for old,new in replacements.items():
    assert source.count(old)==1,old
    source=source.replace(old,new)
(here/'EffectFlagProbe.cs').write_text(source,encoding='utf-8')
