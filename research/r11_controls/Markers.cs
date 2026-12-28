using System;
using System.Text;
using System.IO;
class Markers {
 static void Main(string[] args){
  var src=SourceXnb.Load(args[0],SourceXnb.FileSHA(args[0]));
  byte[] data=src.expanded;
  string s=Encoding.ASCII.GetString(data);
  foreach(string k in new string[]{"poi_weaponrack","poi_wood","poi_lever","poi_sign","rope","start0","exit","weaponrack"}){
    int i=-1;
    while ((i=s.IndexOf(k,i+1,StringComparison.OrdinalIgnoreCase))>=0){
     if(data[i-1]!=k.Length) continue;int pos=i+k.Length;
     Console.Write("{0}  ",k);
     for(int j=12;j<=16;j++)Console.Write(" {0:F3}",BitConverter.ToSingle(data,pos+4*j));Console.WriteLine();
    }
  }
 }
}
