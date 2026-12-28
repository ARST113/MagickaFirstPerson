from pathlib import Path
import difflib,subprocess
D=Path(__file__).parent.resolve()
R=D.parent
S=R/'r13_run/R15z-sources'
patch=''
def replace(s,a,b):
 assert s.count(a)==1,a
 return s.replace(a,b)
def apply(name,s):
 global patch
 path='src/'+name
 p=D/path;p.parent.mkdir(exist_ok=True)
 p.write_bytes((S/name).read_bytes())
 patch+=''.join(difflib.unified_diff((S/name).read_text('utf-8-sig').splitlines(True),s.splitlines(True),'a/'+path,'b/'+path))
m=(S/'CastleMarsh.cs').read_text('utf-8-sig')
m=replace(m,'            private MarshPaint paint;', '''            private MarshPaint paint;
            // Ruins only. Mirror UVs across tile joins without also
            // flipping the lighting normal on every other planar patch.
            internal int Facing;''')
m=replace(m,'                paint = layer;', '''                Facing = 0;
                paint = layer;''')
m=replace(m,'                Vector3 u = along / nx, v = up / ny;', '''                Vector3 u = along / nx, v = up / ny;
                Vector3 normal = Facing == 0 ? Vector3.Zero : Vector3.Normalize(Vector3.Cross(u,v)) * Facing;''')
m=replace(m,'                        Vector3 center = Vector3.Transform(corner + (i+.5f)*u + (j+.5f)*v,world);','''                        if (Facing != 0) fit.Backward = normal;
                        Vector3 center = Vector3.Transform(corner + (i+.5f)*u + (j+.5f)*v,world);''')
apply('CastleMarsh.cs',m)
c=(S/'CastleRuins.cs').read_text('utf-8-sig')
c=replace(c,'''            band.Pieces.Add(new Surface(donor,spans,axis * fit * Matrix.Transpose(axis),
                box).WithoutVertexTint());''','''            Surface lining = new Surface(donor,spans,axis * fit * Matrix.Transpose(axis),box);
            // ru_s2 tree 16 has stone on layer 0 and snow on layer 1.
            band.Pieces.Add(tree == 16 ? lining.OpaqueLayer(false) : lining.WithoutVertexTint());''')
c=replace(c,'band.Source(19,12,new','band.Source(19,12,MarshPaint.Second,new')
c=replace(c,'''            band.Source(16,399,new Vector3(27.61676f,6.01043f,-89.11856f),
                new Vector3(0,0,11.6192f),new Vector3(0.00092f,11.7709f,0));''','''            // Keep the side wall's wall_cracked01 and matching normal map
            // overhead. The old 16:399 pair selected the exterior snow.
            band.Facing = 1;''')
for key,face in [
 ('Wall(0.78f,22.17f',-1),('Wall(27.54f,-47.78f,27.54f,-15.46f',1),('Wall(3.69f,-56.88f',1),
 ('Deck(-15.64f,-18.04f',-1),('Wall(-79.76f,13.89f',-1),('Deck(-72.98f,-13.69f',-1),
 ('Wall(-6.77f,4.58f',1),('Deck(-9.57f,-18.15f',-1),('Wall(-22.29f,11.46f',-1),('Deck(-22.36f,-44.97f',1)]:
 marker='            band.'+key
 c=replace(c,marker,f'            band.Facing = {face};\n'+marker)
apply('CastleRuins.cs',c)
(D/'Ceiling.diff').write_text(patch,encoding='utf-8',newline='\n')
subprocess.run(['git','apply','--no-index','--whitespace=error-all','Ceiling.diff'],check=True,cwd=D)
assert (D/'src/CastleMarsh.cs').read_text('utf-8-sig')==m
assert (D/'src/CastleRuins.cs').read_text('utf-8-sig')==c
h=(R/'r15_late/harness.py').read_text('utf-8-sig')
h=h.replace("from extract import *","from pathlib import Path\nimport subprocess,os\nhere=Path(__file__).parent.resolve()")
h=h.replace("code=(here/('Proposed.cs' if candidate else 'Kernel.cs')).read_text(encoding=\"utf-8-sig\")","code=(here.parent/'r13_run/R15z-sources/CastleDungeon.cs').read_text('utf-8-sig')\n source=here/'src' if candidate else here.parent/'r13_run/R15z-sources'")
h=h.replace("'Marsh.cs','March.cs' if candidate else 'Original.cs'","source/'CastleMarsh.cs',source/'CastleRuins.cs'")
h=h.replace('   public void Dump(){','   public Surface ArchLight(VertexBuffer copy,float scale){throw new Exception();} public void Dump(){')
h=h.replace("source/'CastleMarsh.cs',source/'CastleRuins.cs'", "here/'Band.cs',source/'CastleRuins.cs'").replace(" cc=Path(", " (here/'Band.cs').write_text((source/'CastleMarsh.cs').read_text('utf-8-sig').split('        private static Surface[] CryptRoom')[0]+'    } }')\n cc=Path(")
(D/'Harness.py').write_text(h,encoding='utf-8')

