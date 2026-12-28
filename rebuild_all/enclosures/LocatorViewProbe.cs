// Read-only XNB diagnostic. Signature candidates are independently checked
// against the original Blender mesh before they become review cameras.
using System;
using System.IO;
using System.Reflection;
using System.Text;
using System.Globalization;
class LocatorViewProbe {
  static int Main(string[] args) {
    try { foreach(string path in args) Scan(path); return 0; }
    catch(Exception error) { Console.Error.WriteLine(error); return 1; }
  }
  static void Scan(string path) {
    using(FileStream file=File.OpenRead(path))
    using(BinaryReader r=new BinaryReader(file)) {
      if(new string(r.ReadChars(3))!="XNB" || r.ReadByte()!=119 || r.ReadByte()!=4) throw new InvalidDataException(path);
      int flags=r.ReadByte(),stored=r.ReadInt32();
      if(stored!=file.Length) throw new InvalidDataException("size");
      int expanded=(flags&128)!=0?r.ReadInt32():stored-10;
      Stream decoded=file;
      if((flags&128)!=0) {
        Assembly asm=Assembly.Load("Microsoft.Xna.Framework, Version=3.1.0.0, Culture=neutral, PublicKeyToken=6d5c3888ef60e27d");
        decoded=(Stream)Activator.CreateInstance(asm.GetType("Microsoft.Xna.Framework.Content.DecompressStream",true),BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public,null,new object[]{file,stored-14,expanded},null);
      }
      byte[] data=new byte[expanded]; int done=0,n;
      while(done<data.Length && (n=decoded.Read(data,done,data.Length-done))>0) done+=n;
      if(done!=expanded) throw new InvalidDataException("expanded size");
      foreach(string name in new string[]{"start0","start1","move0","move1","exit"}) {
        byte[] needle=Encoding.ASCII.GetBytes(name);
        for(int i=1;i+needle.Length+68<data.Length;i++) {
          if(data[i-1]!=needle.Length) continue;
          bool match=true;for(int j=0;j<needle.Length;j++) if(data[i+j]!=needle[j]) {match=false;break;}
          if(!match) continue;
          int p=i+needle.Length;
          float[] m=new float[16];for(int j=0;j<16;j++) m[j]=BitConverter.ToSingle(data,p+4*j);
          if(Math.Abs(m[15]-1)>.001 || Math.Abs(m[3])+Math.Abs(m[7])+Math.Abs(m[11])>.001) continue;
          bool valid=true;
          for(int j=0;j<16;j++) if(float.IsNaN(m[j]) || float.IsInfinity(m[j]) || Math.Abs(m[j])>10000) valid=false;
          for(int row=0;row<3;row++) {double len=0;for(int col=0;col<3;col++) len+=m[row*4+col]*m[row*4+col];if(Math.Abs(len-1)>.03) valid=false;}
          if(!valid) continue;
          Console.WriteLine(Path.GetFileNameWithoutExtension(path)+"\t"+name+"\t"+m[12].ToString("R",CultureInfo.InvariantCulture)+"\t"+m[13].ToString("R",CultureInfo.InvariantCulture)+"\t"+m[14].ToString("R",CultureInfo.InvariantCulture)+"\t"+i);
        }
      }
    }
  }
}
