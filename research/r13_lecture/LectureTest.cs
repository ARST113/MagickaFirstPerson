using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using PolygonHead;
using PolygonHead.Models;
#if FAKE
namespace PolygonHead.Models { class BiTreeRootNode { public int id; } }
namespace Magicka.Levels {
    class GameScene {
        public class ModelStub { public BiTreeRootNode[] Trees=new BiTreeRootNode[100]; }
        public ModelStub Model = new ModelStub();
        public GameScene(){for (int i=0;i<100;i++) Model.Trees[i]=new BiTreeRootNode(){id=i};}
    }
}
#endif
namespace MagickaFirstPerson {
    internal sealed partial class CastleDungeon {
        private static readonly Matrix Local = Matrix.CreateRotationY(MathHelper.PiOver4);
        private static readonly Matrix World = Matrix.Transpose(Local);
        private class Surface {
            public Surface(BiTreeRootNode root,int[] ranges,Matrix source,BoundingBox box) {
                #if FAKE
                for(int i=0;i<ranges.Length;i+=2){
                    Console.Write("{0} {1} {2}",root.id,ranges[i],ranges[i+1]);
                    foreach(float val in new float[] {source.M11,source.M12,source.M13,source.M21,source.M22,source.M23,source.M31,source.M32,source.M33,source.M41,source.M42,source.M43,box.Min.X,box.Min.Y,box.Min.Z,box.Max.X,box.Max.Y,box.Max.Z})
                        Console.Write(" {0:R}",val);
                    Console.WriteLine();
                }
                #endif
            }
        }
        #if FAKE
        public static void Main(){
            System.Threading.Thread.CurrentThread.CurrentCulture=System.Globalization.CultureInfo.InvariantCulture;
            Magicka.Levels.GameScene scene = new Magicka.Levels.GameScene();
            AddLectureAnnex(scene,scene.Model.Trees[81],new int[]{25,3,131,5},new List<Surface>());
        }
        #endif
    }
}
