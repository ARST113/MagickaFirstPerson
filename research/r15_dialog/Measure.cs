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
          int readers=r.ReadByte();
          for(int i=0;i<readers;i++) {Console.WriteLine(r.ReadString());r.ReadInt32();}
          r.ReadByte();r.ReadByte();
          int line=r.ReadInt32(), baseline=r.ReadInt32();
          char fallback=r.ReadChar();
          Console.WriteLine("h {0} baseline {1} fallback {2}",line,baseline,fallback);
          r.ReadByte();
          int format=r.ReadInt32(), width=r.ReadInt32(), height=r.ReadInt32(), levels=r.ReadInt32();
          Console.WriteLine("texture {0} {1} {2} {3}",format,width,height,levels);
          if(levels<=0 || levels>20)return 2;
          for(int i=0;i<levels;i++)r.ReadBytes(r.ReadInt32());
          int glyphs=r.ReadInt32();
          Console.WriteLine("glyphs {0}",glyphs);
          for(int i=0;i<glyphs;i++) {
            int c=r.ReadChar(); r.ReadBytes(16); int advance=r.ReadInt32();r.ReadBytes(5);
            Console.WriteLine("g {0} {1}",c,advance);
          }
          int kern=r.ReadInt32();
          for(int i=0;i<kern;i++) Console.WriteLine("k {0} {1} {2}",(int)r.ReadChar(),(int)r.ReadChar(),r.ReadInt32());
        }
      }
    } catch(Exception e) {Console.WriteLine(e);return 1;} return 0;
  }
}
