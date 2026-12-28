from diag import *
import re
def build():
 code=(here.parent/'r14_final/Probe.cs').read_text(encoding="utf-8-sig")
 code=code.replace("float[] a=Peek(10);","float[] a=Peek(10); active.Times.Add(time); active.Poses.Add(a);")
 code=code.replace('public List<XMat> Timeline', 'public List<float> Times=new List<float>(); public List<float[]> Poses=new List<float[]>(); public List<XMat> Timeline')
 code=code.replace('        if(active.Depth!=0 && !active.Name.StartsWith("door") && frame!=0 && frame!=count-1)return;', '')
 code=code[:code.index('    static void FinishPart()')] + '''
    static XMat Pose(LevelPiece part,float time) {
        int i=0;
        while(i+1<part.Times.Count&&part.Times[i+1]<time)i++;
        if(i+1==part.Times.Count||time<=part.Times[i])return part.Timeline[i];
        float f=(time-part.Times[i])/(part.Times[i+1]-part.Times[i]);
        float[] a=part.Poses[i],b=part.Poses[i+1];
        return XMat.CreateScale(Vector3.Lerp(new Vector3(a[7],a[8],a[9]),new Vector3(b[7],b[8],b[9]),f))*
              XMat.CreateFromQuaternion(Quaternion.Slerp(new Quaternion(a[3],a[4],a[5],a[6]),new Quaternion(b[3],b[4],b[5],b[6]),f))*
              XMat.CreateTranslation(Vector3.Lerp(new Vector3(a[0],a[1],a[2]),new Vector3(b[0],b[1],b[2]),f));
    }
    static void FinishPart() {
        SortedDictionary<float,bool> times=new SortedDictionary<float,bool>();
        foreach(var part in chain){
            for(int i=0;i<part.Times.Count;i++){
               times[part.Times[i]]=true;
               if(i==0)continue;
               for(int j=1;j<12;j++)times[MathHelper.Lerp(part.Times[i-1],part.Times[i],j/12f)]=true;
            }
        }
        int end=0;
        foreach(float time in times.Keys){
            XMat world=XMat.Identity;
            for(int j=chain.Count-1;j>=0;j--)world*=Pose(chain[j],time);
            Vector3 lo=new Vector3(float.MaxValue),hi=new Vector3(float.MinValue);
            float minZ=float.MaxValue;
            int count=0;
            foreach(var pair in active.Points) {
                if(active.Hidden.Contains(pair.Key))continue;
                foreach(var local in pair.Value) {
                    var v=Vector3.Transform(local,world);
                    lo=Vector3.Min(lo,v);hi=Vector3.Max(hi,v);
                    minZ=Math.Min(minZ,-.2588190451f*v.X+.9659258263f*v.Z);
                    count++;
                }
            }
            if(count>0)summary.WriteLine(String.Join("\\t",new object[]{SceneName,active.Name+"@"+end,active.Depth,active.Frames,time,count/3,lo.X,lo.Y,lo.Z,hi.X,hi.Y,hi.Z,minZ}));
            end++;
        }
    }
''' +code[code.index('    public static void Probe('):]
 code=re.sub(r'foreach\(string scene in new\[\]\{.*?\}\)', 'foreach(string scene in new[]{"sw_s2"})',code)
 code=code.replace('scene.StartsWith("ru_") ? "Ruins":"EndofWorld"','"Swamp"')
 for v in ['lights','parts','support']:code=code.replace('"'+v+'.tsv"','"pose_'+v+'.tsv"')
 code=code.replace('x1\\ty1\\tz1"', 'x1\\ty1\\tz1\\tminZ"')
 (here/'spots-sw_s2.tsv').write_text('')
 (here/'Probe.cs').write_text(code,encoding="utf-8")
 cc=Path(os.environ['WINDIR'])/'Microsoft.NET/Framework/v4.0.30319/csc.exe'
 xna=Path(os.environ['WINDIR'])/'assembly/GAC_32/Microsoft.Xna.Framework/3.1.0.0__6d5c3888ef60e27d/Microsoft.Xna.Framework.dll'
 subprocess.run([cc,'/nologo','/platform:x86','/optimize','/main:WorldSurvey','/reference:'+str(xna),'/out:Doors.exe','Reader.cs',here.parent/'r14_final/Decoder.cs','Probe.cs'],check=True,cwd=here)
 (here/'Doors.exe.config').write_text('<configuration><startup useLegacyV2RuntimeActivationPolicy="true"><supportedRuntime version="v4.0"/></startup></configuration>',encoding='ascii')
 subprocess.run([here/'Doors.exe',levels,here],check=True,cwd=here)
if __name__=="__main__":
 build()
 rows=list(csv.DictReader(open(here/'pose_parts.tsv'),delimiter='\t'))
 for k in sorted(set(row['part'].split('@')[0] for row in rows)):
  if not k.startswith(('door','chain','lock','monas')):continue
  p=[r for r in rows if r['part'].startswith(k+'@')]
  print(k,len(p),'min local Z',min(float(r['minZ'])for r in p))

