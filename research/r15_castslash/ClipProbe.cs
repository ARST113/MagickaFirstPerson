using System;
using System.IO;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
class ClipProbe {
      static byte[] Payload(string file) {
        using(FileStream f = File.OpenRead(file))
        using(BinaryReader h = new BinaryReader(f,Encoding.UTF8))
        {
            if(new string(h.ReadChars(3))!="XNB" || h.ReadByte()!='w' || h.ReadByte()!=4) throw new InvalidDataException();
            byte flags = h.ReadByte();
            int declared = h.ReadInt32();
            if(declared!=f.Length) throw new InvalidDataException("file length");
            Stream s=f;
            if((flags&128)!=0)
            {
                int expandedLength = h.ReadInt32();
                Assembly assembly=Assembly.Load("Microsoft.Xna.Framework, Version=3.1.0.0, Culture=neutral, PublicKeyToken=6d5c3888ef60e27d");
                Type t=assembly.GetType("Microsoft.Xna.Framework.Content.DecompressStream",true);
                s=(Stream)Activator.CreateInstance(t,BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic,
                    null,new object[]{f,declared-14,expandedLength},null);
            }
            using (MemoryStream output = new MemoryStream()) {
                s.CopyTo(output);
                return output.ToArray();
            }
        }
    }
  public static void Main(string[] args){
    var clips=Payload(Path.Combine(args[0],@"Models\Characters\Wizard\wizard_animation_0.xnb"));
    string names=Encoding.GetEncoding(28591).GetString(clips);
    foreach(string file in Directory.GetFiles(Path.Combine(args[0],@"Data\Characters"),"Wizard*.xnb")){
      var data=Payload(file);
      string txt=Encoding.GetEncoding(28591).GetString(data);
      foreach(Match m in Regex.Matches(txt,@"cast_sword(?:_projectile|_shield|_spray|_lightning|_railgun)?",RegexOptions.IgnoreCase)){
        if(data[m.Index-1]!=m.Length)continue;
        using(var r=new BinaryReader(new MemoryStream(data),Encoding.UTF8)){
          r.BaseStream.Position=m.Index+m.Length;
          string clip=r.ReadString();
          if(clip.Length==0 || !Regex.IsMatch(clip,@"^[A-Za-z0-9_\- .]+$"))continue;
          float speed=r.ReadSingle(), blend=r.ReadSingle();bool loop=r.ReadBoolean();int count=r.ReadInt32();
          int off=names.IndexOf((char)clip.Length+clip,StringComparison.Ordinal)+1; 
          string dur=off>0?BitConverter.ToString(clips,off+clip.Length,14):"missing";
          string acts="";
          int begin=(int)r.BaseStream.Position;
          int end=Math.Min(data.Length,begin+256);
          int at=txt.IndexOf("\tCastSpell",begin,end-begin,StringComparison.OrdinalIgnoreCase);
          if(count>0 && at>=0){
            acts="CastSpell "+BitConverter.ToSingle(data,at+10)+".."+BitConverter.ToSingle(data,at+14)+" staff="+data[at+18];
          }
          Console.WriteLine("{0} {1} {2} {3} {4} {5} {6} {7} {8}",Path.GetFileName(file),m.Value,clip,speed,blend,loop,count,acts,dur);
        }
      }
    }
  }
}
