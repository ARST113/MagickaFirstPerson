using System;
using System.IO;
using System.Reflection;
using System.Runtime.Serialization;
using PolygonHead;
class DepthTest {
    const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    static void Check(bool ok,string msg){if(!ok) throw new Exception(msg);}
    static void Main(string[] args) {
        Assembly image=Assembly.Load(File.ReadAllBytes(args[0]));
        Type shell=image.GetType("Magicka.GameLogic.Entities.Character+BarrierSkinRenderData", true);
        FieldInfo hide=shell.GetField("HideFpsShell",Flags);
        FieldInfo depth=shell.BaseType.GetField("mDepthTechnique",Flags);
        FieldInfo shadow=shell.BaseType.GetField("mShadowTechnique",Flags);
        int checks=0;
        for(int channel=0;channel<3;channel++){
            IRenderableObject local=(IRenderableObject)FormatterServices.GetUninitializedObject(shell);
            IRenderableObject other=(IRenderableObject)FormatterServices.GetUninitializedObject(shell);
            GC.SuppressFinalize(local); GC.SuppressFinalize(other);
            foreach(int original in new int[]{3,7,-1}){
                foreach(IRenderableObject o in new IRenderableObject[]{local,other}) {
                    depth.SetValue(o,original); shadow.SetValue(o,4);
                }
                foreach(bool hidden in new bool[]{false,true,true,false}) {
                    hide.SetValue(local,hidden);
                    Check(local.DepthTechnique==(hidden && args.Length==1 ? -1 : original),"wrong local depth via IRenderableObject");
                    Check(other.DepthTechnique==original,"other armor changed");
                    Check(local.ShadowTechnique==4 && other.ShadowTechnique==4,"world shadow changed");
                    Check((int)depth.GetValue(local)==original,"base field changed");
                    checks++;
                }
            }
        }
        Console.WriteLine("PASS {0}: {1} dispatch cases, inherited depth, local FPS, second actor, real shadow pass",args.Length==1?"new":"R14f",checks);
    }
}
