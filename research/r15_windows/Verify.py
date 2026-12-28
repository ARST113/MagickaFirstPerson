from pathlib import Path
import os,json,xml.etree.ElementTree as ET,subprocess
import tempfile,shutil
root=Path(__file__).resolve().parent
mod=root.parents[1];game=mod.parent
here=None
def pick(text,start,end):
 return text[text.index(start):text.index(end,text.index(start))]
def checks():
 src=(here/'NightSky.cs').read_text(encoding="utf-8-sig")
 original=(here/'SkyBase.cs').read_text(encoding="utf-8-sig")
 lava=(root.parent/'r14_lava/Check.cs').read_text(encoding="utf-8-sig")
 fixture='''using System;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using MagickaFirstPerson;
class Checks {
    enum GameType { Campaign, Challenge, Versus, Mythos, StoryChallange, Any }
    class TextureCube { public bool IsDisposed; }
    class ContentStub {
        public TextureCube stock=new TextureCube();
        public string RootDirectory="Content";
        public T Load<T>(string name) {
            if (name!=NightAsset) throw new Exception("Wrong cubemap");
            return (T)(object)stock;
        }
    }
    class GameScene {
        public class LightSettings { public Vector3 AmbientColor,DiffuseColor; }
        public string Name; public bool Indoors; public object SkyMap;
        public LightSettings[] DirectionalLightSettings;
        public ContentStub Content=new ContentStub();
        private string mModelName;
        public void Set(string name,string asset,bool indoor){ Name=name; mModelName=asset; Indoors=indoor; }
    }
    enum DataChannel {None,A,B}
    static class LevelGeometryOverlay {
        internal static GameScene Room;
        internal static DataChannel Frame;
        internal static bool HasRoom(GameScene scene,DataChannel channel){return Object.ReferenceEquals(Room,scene)&&channel==Frame;}
    }
    static void Check(bool ok,string detail){if(!ok)throw new Exception(detail);}
'''
 fixture+=pick(src,'        private const string NightAsset','        private const string CubeHash')
 fixture+=pick(src,'        private static bool StockFile','        private static Texture2D CliffWaves')
 fixture+=pick(src,'        private static bool IsInn','        // Ruins.lvl')
 fixture+=pick(src,'        private static bool IsCavern','        // Borrow the crust')
 fixture+=pick(src,'        private static bool CanDrawScene','        // Only the outdoor')
 fixture+=pick(src,'        private static bool NightStreet','        internal const string Shader')
 fixture+=pick(src,'        internal static bool ShouldDraw','        // Injected')
 fixture=fixture.replace('AppDomain.CurrentDomain.BaseDirectory','Environment.CurrentDirectory')
 fixture=fixture.replace('if (!File.Exists(path))','if (path.EndsWith(rejectFile)) return false;\\n            if (!File.Exists(path))'.replace('\\n','\n'))
 fixture+='''
    static string rejectFile="not-a-file";
    class Owned : IDisposable {
        public static int made,disposed;
        public string label;public Owned(string label){made++;this.label=label;}
        public void Dispose(){disposed++;}
    }
    static void Profile(){
        GameScene scene=new GameScene();int positive=0, total=0;
        foreach(string row in File.ReadAllLines(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"profiles.tsv"))) {
            string[] items=row.Split('\\t');
            scene.Set(items[0],items[1],items[2]=="1");bool match=items[3]=="1";
            foreach(GameType mode in Enum.GetValues(typeof(GameType))) {
                bool answer=Niflheim(scene,mode);
                Check(answer==(mode==GameType.Campaign&&match),"scope: "+items[0]+" "+mode);
                if(answer)positive++;++total;
            }
        }
        scene.Set("SW_S3","Levels/Swamp/sw_s3",true);
        Check(IsAbbey(scene)&&!CanDrawScene(true,scene,DataChannel.A),"room required");
        LevelGeometryOverlay.Room=scene;LevelGeometryOverlay.Frame=DataChannel.A;
        Check(CanDrawScene(true,scene,DataChannel.A),"verified church");
        Check(!CanDrawScene(true,scene,DataChannel.B)&&!CanDrawScene(false,scene,DataChannel.A),"channel or disabled");
        Check(NightSky(scene,false)==null&&!IsCavern(scene),"day sky");
        scene.SkyMap=new object();
        Check(!CanDrawScene(true,scene,DataChannel.A),"original sky");
        scene.SkyMap=null;
        foreach(string other in new string[]{"sw_s2S","sw_s6","sw_s7BF","sw_s3_extra","havindr_s5","mi_s4"}) {
            scene.Set(other,"",true);
            Check(!IsAbbey(scene)&&!CanDrawScene(true,scene,DataChannel.A),"other indoor "+other);
        }
        scene.Set("sw_s3","",false);Check(!IsAbbey(scene),"wrong indoor flag");
        Console.WriteLine("PASS abbey room, channel, daylight, F8, authored sky and indoor scope");
        Check(positive==3,"expected only nh_s1,nh_s2,nh_s3BF");
        foreach(string name in new string[]{"nh_s1","nh_s2","nh_s3BF"}) {
            string asset="Levels/Niflheim/"+name;
            scene.Set(name.ToUpperInvariant(),asset,false);
            Check(Niflheim(scene,GameType.Campaign),"case "+name);
            Check(NightSky(scene,true)==scene.Content.stock,"stock "+name);
            scene.Content.stock.IsDisposed=true;Check(NightSky(scene,true)==null,"disposed cube");scene.Content.stock.IsDisposed=false;
            rejectFile="SkyCubeNight_0.xnb";Check(NightSky(scene,true)==null,"missing cube");
            rejectFile=name+".xnb";Check(!Niflheim(scene,GameType.Campaign),"unknown model hash");rejectFile="not-a-file";
            scene.Indoors=true;Check(!Niflheim(scene,GameType.Campaign),"indoor");
            scene.Set(name,"Levels/Versus/vs_niflheim",false);Check(!Niflheim(scene,GameType.Campaign),"modified path");
            scene.Set(name+"_extra",asset,false);Check(!Niflheim(scene,GameType.Campaign),"subname");
        }
        scene.Set("havindr_s4","",false);
        varL(scene,new Vector3(.135f,.135f,.315f),new Vector3(.14f,.14f,.2f));
        Check(NightSky(scene,false)!=null,"Havindr night");
        scene.Set("havindr_s7BF","",true);
        varL(scene,new Vector3(.2f),new Vector3(.3f,.3f,.3f));
        Check(NightSky(scene,false)!=null,"Palace");
        scene.Set("havindr_s2","",true);
        scene.DirectionalLightSettings=new GameScene.LightSettings[0];
        Check(NightSky(scene,false)!=null,"Inn");
        scene.Set("havindr_s5","",true); Check(NightSky(scene,false)==null,"House");
        scene.Set("ru_s5","",true); Check(NightSky(scene,false)==null,"Cavern");
        Check(ShouldDraw(true,false,false)&&!ShouldDraw(false,false,false)&&!ShouldDraw(true,true,false)&&!ShouldDraw(true,false,true),"fallback gating");
        object gpu=new object();RenderResourceSlot<Owned> slot=new RenderResourceSlot<Owned>();
        foreach(string id in new string[]{"sw_s7BF","nh_s1","nh_s2","nh_s3BF","ru_s1","vs_niflheim"}) {
            GameScene s=new GameScene(); s.Set(id,"Levels/Niflheim/"+id,id=="sw_s7BF");
            for(int i=0;i<30;++i) {
                Owned item=slot.Get(s,gpu,true,delegate{return new Owned(Niflheim(s,GameType.Campaign)?"night":"old");});
                Check(item.label==(id.StartsWith("nh_")?"night":"old"),"slot "+id);
            }
            slot.Clear();
        }
        Check(Owned.made==6&&Owned.disposed==6,"transition resource ownership");
        Console.WriteLine("Passed {0} scene/mode checks. Scoped matches {1}. Tested fit, hash failure, original sky, 180 transition frames and 6 resource releases.",total,positive);
    }
    static void varL(GameScene s,Vector3 ambient,Vector3 diffuse){
        GameScene.LightSettings t=new GameScene.LightSettings();t.AmbientColor=ambient;t.DiffuseColor=diffuse;
        s.DirectionalLightSettings=new GameScene.LightSettings[]{t};
    }
'''
 shader=pick(lava,'    static byte[] Compile(string path,int variant)', '\n#endif')
 shader=shader.replace('CompiledEffect fx=','if(variant==8)code="#define NIFLHEIM_NIGHT 1\\n"+code;\n        CompiledEffect fx=').replace('variant<8;','variant<9;').replace('variant<7','variant<8')
 shader=shader.replace('{"RockMap","InverseViewProjection"','{"SkyCube","InverseViewProjection"').replace('!fx.Contains("SkyCube")','!fx.Contains("RockMap")').replace('new Magma Caverns','new Niflheim')
 shader=shader.replace('"ViewForward","CliffProfile"','"ViewForward","CliffProfile","RockMap","RockSampler"')
 shader=shader.replace('CompiledEffect fx=','if(variant==9)code="#define SWAMP_ABBEY 1\\n"+code;\n        CompiledEffect fx=').replace('variant<8','variant<9').replace('variant<9;','variant<10;').replace("new Niflheim","new Abbey")
 fixture+=shader+'\n}\n'
 (here/'Checks.cs').write_text(fixture,encoding="utf-8-sig")
 pos=[];records=[]
 for p in (game/'Content/Levels').rglob('*.xml'):
  try:x=ET.parse(p).getroot()
  except ET.ParseError: continue
  model=x.findtext("model")
  if not model:continue
  name=p.stem;yes=p.parent.name.lower()=="niflheim" and name.lower()in("nh_s1","nh_s2","nh_s3bf")
  if yes:
   pos.append(name); fog=x.find("fog")
   assert fog.get("start")=="200"and fog.get("end")=="280"and x.find('SkyMap')is None
  records.append('\t'.join([name,(p.parent/model).relative_to(game/'Content').as_posix(),str(int(x.findtext('Indoor','false').lower()=='true')),str(int(yes))]))
 (here/'profiles.tsv').write_text('\n'.join(records),encoding="utf-8-sig")
 print('XMLs',len(records),'including',pos,'VS files',sum(s.lower().startswith('vs_')for s in records),flush=True)
 assert len(pos)==3
 for part in ('if (!active) { slot.Clear(); return; }','effect.Parameters["SkyCube"].SetValue(cube);','ZEnable=true; ZWriteEnable=false; ZFunc=LessEqual;', 'graphics.Textures[0] = previousTexture;', 'float3 direction=normalize(farPoint.xyz/farPoint.w-CameraPosition);'):
  assert part in src and part in original
 assert src[src.index('        private void Render('):]==original[original.index('        private void Render('):]
 (here/'Stub.cs').write_text('''namespace MagickaFirstPerson {
    internal static class RuntimeHooks { public static bool RenderActive {get{return true;}} }
    internal static class LevelGeometryOverlay { internal static bool HasRoom(Magicka.Levels.GameScene level, PolygonHead.DataChannel channel){return true;} }
}''',encoding='utf-8-sig')
 cc=Path(os.environ['WINDIR'])/'Microsoft.NET/Framework/v2.0.50727/csc.exe'
 xna=Path(os.environ['WINDIR'])/'assembly/GAC_32/Microsoft.Xna.Framework/3.1.0.0__6d5c3888ef60e27d/Microsoft.Xna.Framework.dll'
 xg=Path(os.environ['WINDIR'])/'assembly/GAC_32/Microsoft.Xna.Framework.Game/3.1.0.0__6d5c3888ef60e27d/Microsoft.Xna.Framework.Game.dll'
 args=[cc,'/nologo','/platform:x86','/optimize','/nowarn:0414','/reference:'+str(xna)]
 shared=[mod/'src/SceneEnclosureSource.cs',mod/'src/RenderResourceSlot.cs']
 refs=['/reference:'+str(game/p)for p in ['Magicka.exe.before_firstperson_v11042','PolygonHead.dll.before_firstperson_v11042','JigLibX.dll','XNAnimation.dll']]
 subprocess.run(args+['/target:library','/reference:'+str(xg),'/out:SkyFixture.dll','NightSky.cs','Stub.cs']+shared+refs,check=True,cwd=here)
 subprocess.run(args+['/out:Checks.exe','Checks.cs']+shared,check=True,cwd=here)
 subprocess.run([here/'Checks.exe',here/'SkyBase.cs',here/'NightSky.cs'],check=True,cwd=game)
def run():
 global here
 with tempfile.TemporaryDirectory(prefix="checks-",dir=root) as work:
    here=Path(work)
    os.environ['TMP']=os.environ['TEMP']=work
    staging=here/'FirstPersonMod/src'
    staging.mkdir(parents=True)
    source=root.parent/'r15_late/NightSky.cs'
    shutil.copyfile(source,staging/'SkyBackground.cs')
    castle=mod/'src/CastleDungeon.cs'
    assert 'private BiTreeRootNode openingRoot;' in castle.read_text(encoding="utf-8-sig"),"Needs existing general openingRoot support"
    shutil.copyfile(castle,staging/'CastleDungeon.cs')
    if 'Open(openingRoot.IndexBuffer,158,' in castle.read_text(encoding='utf-8-sig'):
        subprocess.run(['git','-C',work,'apply','-R','--include=FirstPersonMod/src/CastleDungeon.cs',str(root/'Abbey.diff')],check=True)
    subprocess.run(['git','-C',work,'apply','--whitespace=error-all',str(root/'Abbey.diff')],check=True)
    shutil.copyfile(source,here/'SkyBase.cs')
    shutil.copyfile(staging/'SkyBackground.cs',here/'NightSky.cs')
    text=(here/'NightSky.cs').read_text(encoding="utf-8-sig")
    for marker in ('if (IsAbbey(scene)) source = "#define SWAMP_ABBEY 1','clip(max(max(west,north),min(direction.y,leave-enter)));','if (scene.Indoors && nightCube == null && rock == null && !IsAbbey(scene)) return null;'):
        assert marker in text
    checks()

    import re
    # Compile a complete source copy, and exercise the real mask helper with copied XNB indices.
    base=mod/'src'
    for f in base.glob('*.cs'):
        if f.name not in ('SkyBackground.cs','CastleDungeon.cs','PatchMagicka.cs'):
            shutil.copyfile(f,staging/f.name)
    cc=Path(os.environ['WINDIR'])/'Microsoft.NET/Framework/v2.0.50727/csc.exe'
    cc4=Path(os.environ['WINDIR'])/'Microsoft.NET/Framework/v4.0.30319/csc.exe'
    xna=Path(os.environ['WINDIR'])/'assembly/GAC_32/Microsoft.Xna.Framework/3.1.0.0__6d5c3888ef60e27d/Microsoft.Xna.Framework.dll'
    xg=Path(os.environ['WINDIR'])/'assembly/GAC_32/Microsoft.Xna.Framework.Game/3.1.0.0__6d5c3888ef60e27d/Microsoft.Xna.Framework.Game.dll'
    core=Path(os.environ['ProgramFiles(x86)'])/'Reference Assemblies/Microsoft/Framework/v3.5/System.Core.dll'
    refs=['/reference:'+str(game/p)for p in ['Magicka.exe.before_firstperson_v11042','PolygonHead.dll','JigLibX.dll','XNAnimation.dll']]
    args=[cc,'/nologo','/platform:x86','/optimize','/target:library','/define:R7_NATIVE_RENDER_PROBE','/nowarn:0649','/reference:'+str(xna),'/reference:'+str(xg),'/reference:'+str(core),'/reference:System.Drawing.dll','/out:Checked.dll']
    subprocess.run(args+refs+list(staging.glob('*.cs')),check=True,cwd=here)
    print('PASS isolated complete library, current sources, Niflheim plus Abbey.diff',flush=True)
    castle=(staging/'CastleDungeon.cs').read_text(encoding="utf-8-sig")
    method=pick(castle,'internal static IndexBuffer Open(IndexBuffer source,','internal static bool Attach(').strip().replace('internal static IndexBuffer Open','private static IndexBuffer Open')
    spans=re.search(r'Open\(openingRoot.IndexBuffer,158,\s*(new int\[\]\{[\d,]+\})',castle).group(1)
    probe=(root/'CheckMask.cs').read_text(encoding="utf-8-sig").replace('// OPEN',method).replace('/*SPANS*/',spans)
    (here/'Mask.cs').write_text(probe,encoding='utf-8-sig')
    subprocess.run([cc4,'/nologo','/platform:x86','/optimize','/main:CheckMask','/out:Mask.exe','Mask.cs',root.parent/'r15_ch9/Reader.cs'],check=True,cwd=here)
    shutil.copyfile(root.parent/'r15_ch9/Dump.exe.config',here/'Mask.exe.config')
    subprocess.run([here/'Mask.exe',game/'Content/Levels/Swamp/sw_s3.xnb'],check=True,cwd=here)

if __name__=="__main__":run()
