using System;
using System.IO;
using System.Reflection;
using Microsoft.Xna.Framework.Content;
class Measure {
  public static int Main(string[] args) {
    try {
      using(BinaryReader f=new BinaryReader(File.OpenRead(args[0]))) {
        f.BaseStream.Position=6;
        int n=f.ReadInt32()-14, size=f.ReadInt32();
        Type type=typeof(ContentReader).Assembly.GetType("Microsoft.Xna.Framework.Content.DecompressStream");
        Stream s=(Stream)Activator.CreateInstance(type,BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.Instance,null,new object[]{f.BaseStream,n,size},null);
        using(BinaryReader r=new BinaryReader(s)) {
          File.WriteAllBytes(args[1],r.ReadBytes(size));
        }
      }
    } catch(Exception e) {Console.WriteLine(e);return 1;} return 0;
  }
}
