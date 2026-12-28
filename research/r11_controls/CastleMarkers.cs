using System;
using System.Text;
using System.IO;
class Markers {
 static void Main(string[] args){
  var src=SourceXnb.Load(args[0],SourceXnb.FileSHA(args[0]));
  byte[] data=src.expanded;
  string s=Encoding.ASCII.GetString(data);
  foreach(string k in new string[]{"spawn_teacher0","start0","move0","torch_1","torch_2","exit","start1","start2","start3"}){
    int i=-1;
    while ((i=s.IndexOf(k,i+1,StringComparison.OrdinalIgnoreCase))>=0){
     if(data[i-1]!=k.Length) continue;int pos=i+k.Length;
     Console.Write("{0}  ",k);
     for(int j=12;j<=16;j++)Console.Write(" {0:F3}",BitConverter.ToSingle(data,pos+4*j));Console.WriteLine();
    }
  }
 }
}

