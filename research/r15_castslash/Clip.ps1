$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot\..\..\..").Path
$reader=Get-Content "$PSScriptRoot\..\r13_chill\BladeData.cs" -Raw
$payload=[regex]::Match($reader,'(?ms)^    static byte\[\] Payload\(.*?^    }').Value
if (-not $payload){throw 'XNB payload reader missing'}
$probe=@'
using System;
using System.IO;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
class ClipProbe {
  // READER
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
'@
$probe.Replace('// READER',$payload)|Set-Content "$PSScriptRoot\ClipProbe.cs" -Encoding UTF8
& "$env:WINDIR\Microsoft.NET\Framework\v4.0.30319\csc.exe" /nologo /target:exe /platform:x86 /optimize "/out:$PSScriptRoot\ClipProbe.exe" "$PSScriptRoot\ClipProbe.cs"
if ($LASTEXITCODE){throw 'compile failed'}
Copy-Item "$PSScriptRoot\..\r15_late\Dump.exe.config" -Destination "$PSScriptRoot\ClipProbe.exe.config" -Force
& "$PSScriptRoot\ClipProbe.exe" "$root\Content"
if($LASTEXITCODE){throw 'probe failed'}
