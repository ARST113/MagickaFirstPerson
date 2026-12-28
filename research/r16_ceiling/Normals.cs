using System;
using System.IO;
class NormalRead {
 static void Main(string[] args){
  foreach(string path in Directory.GetFiles(args[0],"ru_s*.xnb")){
   var level=SourceXnb.Load(path,SourceXnb.FileSHA(path));
   using(BinaryWriter writer=new BinaryWriter(File.Create(Path.GetFileNameWithoutExtension(path)+".norm"))){
    foreach(var r in level.roots){
     writer.Write(r.id);writer.Write(r.primitiveCount);
     for(int i=0;i<r.primitiveCount;i++){
      for(int k=0;k<3;k++){
       int offset=r.Index(i,k)*r.stride+r.normal;
       if(r.normal<0){writer.Write(0f);writer.Write(0f);writer.Write(0f);}
       else writer.Write(r.rawVertices,offset,12);
      }
     }
    }
   }
   Console.WriteLine("{0} {1}",Path.GetFileName(path),level.sha256);
  }
 }
}
