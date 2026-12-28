using System;
using System.IO;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Collections.Generic;
internal static class SpellScanner {
    // PAYLOAD
    static void Check(bool ok,string label) {if(!ok) throw new InvalidDataException(label);}
    static BinaryReader AtClip(string file) {
        byte[] bytes=Payload(file);
        int start=Encoding.ASCII.GetString(bytes).IndexOf("cast_magick_direct",StringComparison.Ordinal);
        Check(start>1,"clip name");
        BinaryReader reader=new BinaryReader(new MemoryStream(bytes));
        reader.BaseStream.Position=start-1;
        Check(reader.ReadString()=="cast_magick_direct","string format");
        return reader;
    }
    static int Main(string[] args) {
        try {
            System.Threading.Thread.CurrentThread.CurrentCulture=System.Globalization.CultureInfo.InvariantCulture;
            using(BinaryReader source=AtClip(args[0]))
            using(BinaryReader animations=AtClip(args[1])){
                Check(source.ReadString()=="cast_magick_direct","animation link");
                float speed=source.ReadSingle();
                float duration=animations.ReadSingle();
                Check(speed==1f && duration==1f && animations.ReadInt32()==27,"clip metadata");
                source.ReadBytes(5);
                Check(source.ReadInt32()==2 && source.ReadString()=="PlayEffect","action order");
                float from=source.ReadSingle(),to=source.ReadSingle();
                string joint=source.ReadString();
                bool follow=source.ReadBoolean();
                string effect=source.ReadString();
                Check(joint=="hips" && !follow && effect=="magick_generic_2" && from==0 && to==0,"effect metadata");
                source.ReadSingle();
                Check(source.ReadString()=="CastSpell","spell order");
                float fire=source.ReadSingle();
                Check(fire==.5f,"cast time");
                Console.WriteLine("PASS cast_magick_direct, speed {0} duration {1}s, {2} at {3}s on {4}, follow={5}, strike {6}s",speed,duration,effect,from,joint,follow,fire*duration/speed);
            }
            return 0;
        }catch(Exception e){Console.WriteLine(e);return 1;}
    }
}
