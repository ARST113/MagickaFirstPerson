using System;
using System.IO;
using System.Reflection;
using System.Text;
class Scanner {
    // PAYLOAD
    static BinaryReader Clip(string file) {
        byte[] bytes=Payload(file);
        int start=Encoding.ASCII.GetString(bytes).IndexOf("cast_magick_global",StringComparison.Ordinal);
        BinaryReader r=new BinaryReader(new MemoryStream(bytes));
        r.BaseStream.Position=start-1;
        Check(r.ReadString()=="cast_magick_global");
        return r;
    }
    static void Check(bool ok){if(!ok)throw new InvalidDataException("clip");}
    static void Main(string[] args){
        System.Threading.Thread.CurrentThread.CurrentCulture=System.Globalization.CultureInfo.InvariantCulture;
        using(BinaryReader source=Clip(args[0]))
        using(BinaryReader anim=Clip(args[1])){
            Check(source.ReadString()=="cast_magick_global");
            float speed=source.ReadSingle(),duration=anim.ReadSingle();
            source.ReadBytes(5);
            Check(source.ReadInt32()==2&&source.ReadString()=="CastSpell");
            float fire=source.ReadSingle();
            source.ReadBytes(5);
            Check(source.ReadString()=="PlayEffect");
            float start=source.ReadSingle(),end=source.ReadSingle();
            string bone=source.ReadString();
            bool follow=source.ReadBoolean();
            string template=source.ReadString();
            Console.WriteLine("cast_magick_global: speed {0} duration {1}s, {2} at {3}s on {4}, follow={5}, spell execute at {6}s",speed,duration,template,start,bone,follow,duration*fire/speed);
            Check(start==0 && end==0 && fire==.5f && bone=="head" && !follow && template=="magick_generic");
        }
    }
}
