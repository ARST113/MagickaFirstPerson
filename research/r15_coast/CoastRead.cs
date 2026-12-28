using System;
using System.IO;
class CoastRead {
 public static void Main(string[] args) {
    var level=SourceXnb.Load(args[0],"B97614D4C957FC30B1B0F6257DBFA636A46D1F22E169D8EBA93F79DACE0E87A6");
    foreach(NativeRoot m in level.roots) {
        if(m.id>1)continue;
        Console.WriteLine("{0} {1}/{2} vertex stride {3} index start {4} index16 {5} UV(tint) {6} {7} {8}",m.id,m.vertexCount,m.primitiveCount,m.stride,m.indexStart,m.index16,m.uv0,m.uv1,m.tint);
        File.WriteAllBytes("coast"+m.id+".vertices",m.rawVertices);
        File.WriteAllBytes("coast"+m.id+".indices",m.indexBytes);
    }
 }
}
