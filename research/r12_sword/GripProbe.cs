using System;
using System.IO;
using System.Reflection;
using System.Text;
using System.Globalization;
class GripProbe {
 static int Index(byte[] a,byte[] b){
  for(int i=0;i<=a.Length-b.Length;i++){int j=0;while(j<b.Length && a[i+j]==b[j])j++;if(j==b.Length)return i;}return -1;
 }
 static void Main(string[] args){
  System.Threading.Thread.CurrentThread.CurrentCulture=CultureInfo.InvariantCulture;
  Assembly x=Assembly.Load("Microsoft.Xna.Framework, Version=3.1.0.0, Culture=neutral, PublicKeyToken=6d5c3888ef60e27d");
  Type ds=x.GetType("Microsoft.Xna.Framework.Content.DecompressStream",true);
  foreach(string path in args) using(FileStream f=File.OpenRead(path)){
   BinaryReader reader=new BinaryReader(f);f.Position=10;int len=reader.ReadInt32();
   using(Stream s=(Stream)Activator.CreateInstance(ds,BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic,null,new object[]{f,(int)f.Length-14,len},null)){
    byte[] b=new BinaryReader(s).ReadBytes(len);
    int vb=Index(b,BitConverter.GetBytes(1595*68));
    int sword=Index(b,BitConverter.GetBytes(3328));
    int hand=Index(b,Encoding.ASCII.GetBytes("RightHand"));
    if(vb<0&&sword<0)continue;
    Console.WriteLine("{0} vb={1} item={2} hand={3}",Path.GetFileName(path),vb,sword,hand);
    if(vb>=0&&hand>0){
     foreach(string bone in new string[]{"RightAttach","RightHand","RightForeArm","RightArm","Spine_1","Spine","Hips","root"}){
      int p=Index(b,Encoding.ASCII.GetBytes(bone))+bone.Length;
      Console.Write(bone);
      for(int i=0;i<16;i++)Console.Write(" {0:g7}",BitConverter.ToSingle(b,p+i*4));Console.WriteLine();
     }
     int n=0;
     for(int i=vb+4;i<vb+4+1595*68;i+=68){
      if(b[i+12]!=16&&b[i+12]!=17)continue;
      if(n++%1==0)Console.WriteLine("h {0:f3} {1:f3} {2:f3}",BitConverter.ToSingle(b,i),BitConverter.ToSingle(b,i+4),BitConverter.ToSingle(b,i+8));
     }
    }
    if(sword>0){
     for(int i=sword+4;i<sword+4+3328;i+=32)Console.WriteLine("w {0:f3} {1:f3} {2:f3}",BitConverter.ToSingle(b,i),BitConverter.ToSingle(b,i+4),BitConverter.ToSingle(b,i+8));
    }
   }
  }
 }
}
