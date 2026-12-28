from pathlib import Path
import subprocess,os,hashlib
D=Path(__file__).parent
os.environ['TEMP']=os.environ['TMP']=str(D)
text=(D.parent/'r15_windows/Verify.py').read_text('utf-8-sig').split('def run():')[0]
text=text.replace('here=None','here=root').replace('private static bool CanDrawScene','private static bool IsTower')
text=text.replace('        scene.Set("SW_S3"', '''        int openings=0, tests=0;
        foreach(string row in File.ReadAllLines(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"profiles.tsv"))) {
            string[] parts=row.Split('\\\\t');
            scene.Set(parts[0],parts[1],parts[2]=="1");
            bool tower=parts[0]=="sw_s6" || parts[0]=="sw_s7BF";
            Check(IsTower(scene)==tower,"XML selection "+parts[0]);
            if(!tower)continue;
            LevelGeometryOverlay.Room=scene;LevelGeometryOverlay.Frame=DataChannel.A;
            foreach(GameType mode in Enum.GetValues(typeof(GameType))) {
                foreach(bool fps in new bool[]{false,true}) foreach(bool sky in new bool[]{false,true})
                foreach(DataChannel ch in Enum.GetValues(typeof(DataChannel))) {
                    scene.SkyMap=sky ? new object() : null;
                    bool actual=CanDrawScene(fps,scene,ch,mode);
                    Check(actual==(mode==GameType.Campaign && fps && ch==DataChannel.A && !sky),parts[0]+" "+mode+" channel or F8");
                    if(actual)openings++;tests++;
                }
            }
            scene.SkyMap=null;
            scene.Set(parts[0].ToUpperInvariant(),"",true);
            LevelGeometryOverlay.Room=null;
            Check(IsTower(scene)&&!CanDrawScene(true,scene,DataChannel.A,GameType.Campaign),"unverified");
            scene.Indoors=false;Check(!IsTower(scene),"outdoors");
        }
        Check(openings==2,"tower count");
        Console.WriteLine("Tower profiles {0} combinations, {1} selected",tests,openings);
        scene.Set("SW_S3"''')
text=text.replace('"sw_s2S","sw_s6","sw_s7BF","sw_s3_extra"','"sw_s2S","sw_s6X","sw_s7BFx","sw_s3_extra"')
for ch in ['A','B']:
 for fps in ['true','false']:
  prefix='CanDrawScene('+fps+',scene,DataChannel.'+ch
  text=text.replace(prefix+')',prefix+',GameType.Campaign)')
text=text.replace(" fixture+=shader+",r''' shader=shader.replace('CompiledEffect fx=','if(variant==10)code="#define SWAMP_STAIR 1\\n"+code;\n        if(variant==11)code="#define SWAMP_THRONE 1\\n"+code;\n        CompiledEffect fx=').replace('variant<10;','variant<12;').replace("variant<9","variant<10").replace("new Abbey","new Tower")
 fixture+=shader+''')
text=text.replace("cwd=game)","cwd=here)")
text=text.replace("fixture=fixture.replace('AppDomain.CurrentDomain.BaseDirectory','Environment.CurrentDirectory')","fixture=fixture.replace('AppDomain.CurrentDomain.BaseDirectory','@\"'+str(game)+'\"')")
(D/'Fixture.py').write_text(text+'\nchecks()\n',encoding='utf-8-sig')
castle=(D.parents[1]/'src/CastleDungeon.cs').read_text('utf-8-sig')
for scene in ['sw_s6','sw_s7BF']:
 file=D.parents[2]/'Content/Levels/Swamp'/(scene+'.xnb')
 assert hashlib.sha256(file.read_bytes()).hexdigest().upper() in castle
assert 'SceneEnclosureSource.Matches(root,' in castle and '!= layout.Sha256' in castle
assert hashlib.sha256((D.parents[2]/'Content/Levels/Textures/Sky/SkyCubeClouds_0.xnb').read_bytes()).hexdigest() in (D/'SkyBase.cs').read_text('utf-8-sig')
import sys
subprocess.run([sys.executable,'-B',D/'Fixture.py'],cwd=D,check=True)

