from pathlib import Path
import subprocess,os
here=Path(__file__).parent.resolve()
levels=here.parents[2]/'Content/Levels'
def build():
    code=(here.parent/'r15_gate/Probe.cs').read_text(encoding="utf-8-sig")
    code=code.replace('OriginalLevel level=SourceXnb.Load(path,sha);','''OriginalLevel level=SourceXnb.Load(path,sha);
                File.WriteAllBytes(Path.Combine(research,"vertex114.bin"),level.roots[114].rawVertices);
                File.WriteAllBytes(Path.Combine(research,"index114.bin"),level.roots[114].indexBytes);''')
    code=code.replace('sw_s2','sw_s5').replace('dragon-lava.xyz','door.xyz')
    code=code.replace('minZ=Math.Min(minZ,-.2588190451f*v.X+.9659258263f*v.Z);', '''minZ=Math.Min(minZ,v.Z);
                    if(active.Name=="door_l"){lava.Write(v.X);lava.Write(v.Y);lava.Write(v.Z);}''')
    (here/'spots-sw_s5.tsv').write_text('')
    (here/'Probe.cs').write_text(code,encoding="utf-8")
    cc=Path(os.environ['WINDIR'])/'Microsoft.NET/Framework/v4.0.30319/csc.exe'
    xna=Path(os.environ['WINDIR'])/'assembly/GAC_32/Microsoft.Xna.Framework/3.1.0.0__6d5c3888ef60e27d/Microsoft.Xna.Framework.dll'
    subprocess.run([cc,'/nologo','/platform:x86','/optimize','/main:WorldSurvey','/reference:'+str(xna),'/out:Doors.exe',here.parent/'r15_gate/Reader.cs',here.parent/'r14_final/Decoder.cs','Probe.cs'],check=True,cwd=here)
    (here/'Doors.exe.config').write_text('<configuration><startup useLegacyV2RuntimeActivationPolicy="true"><supportedRuntime version="v4.0"/></startup></configuration>',encoding='ascii')
    subprocess.run([here/'Doors.exe',levels,here],check=True,cwd=here)
if __name__=="__main__":build()
