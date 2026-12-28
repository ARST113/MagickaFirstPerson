using System;
using System.IO;
using System.Reflection;
using System.Text;
class Clips {
    // Reuse the read-only XNB4 decoder from r13_chill/BladeData.cs
    // INSERT_XNB
    static void CheckExcalibur(string content) {
        byte[] raw=Payload(Path.Combine(content,@"Data\items\Wizard\weapon_excalibur.xnb"));
        using(BinaryReader r=new BinaryReader(new MemoryStream(raw))){
            int readers=r.ReadByte();
            if(readers>=128)throw new InvalidDataException("reader count");
            for(int i=0;i<readers;i++){r.ReadString();r.ReadInt32();}
            r.ReadByte();r.ReadByte();
            string name=r.ReadString();
            r.ReadString();r.ReadString();
            int sounds=r.ReadInt32();
            for(int i=0;i<sounds;i++){r.ReadString();r.ReadInt32();}
            r.ReadBoolean();r.ReadBoolean();r.ReadInt32();
            int code=r.ReadByte();
            float cooldown=r.ReadSingle();
            Console.WriteLine("XNB {0}: category={1} cooldown={2}",name,code,cooldown);
            if(code!=6 || cooldown!=0f)throw new InvalidDataException(name);
        }
        int count=0;
        foreach(string path in Directory.GetFiles(Path.Combine(content,@"Data\Characters"),"Wizard_*.xnb")){
            byte[] data=Payload(path);
            string metadata=Encoding.ASCII.GetString(data);
            if(metadata.IndexOf("crush_slow_attack0",StringComparison.Ordinal)<0)continue;
            int k=metadata.LastIndexOf("attack_recoil",StringComparison.Ordinal)+13;
            if(k<13 || BitConverter.ToSingle(data,k+4)!=.05f || BitConverter.ToInt32(data,k+9)!=1 ||
                metadata.Substring(k+14,9)!="PlaySound")
                Console.WriteLine("Different animation set: {0}",Path.GetFileName(path));
            else ++count;
        }
        Console.WriteLine("Matching Wizard_* templates with crush_slow and 50 ms audio-only recoil: {0}",count);
    }
    static void Main(string[] args) {
        CheckExcalibur(args[0]);
        byte[] raw=Payload(Path.Combine(args[0],@"Models\Characters\Wizard\wizard_animation_0.xnb"));
        byte[] wizard=Payload(Path.Combine(args[0],@"Data\Characters\Wizard_Hat.xnb"));
        string atlas=Encoding.ASCII.GetString(raw), config=Encoding.ASCII.GetString(wizard);
        foreach(string key in new string[]{"crush_slow_attack0","crush_slow_attack1","attack_recoil"}){
            int start=atlas.IndexOf(key,StringComparison.Ordinal);
            int header=start+key.Length;
            bool deflect=key=="attack_recoil";
            string action=deflect?"PlaySound":"DealDamage";
            int j=config.LastIndexOf(key,StringComparison.Ordinal)+key.Length;
            if(start<1 || raw[start-1]!=key.Length || BitConverter.ToInt32(raw,header+4)!=27 ||
                raw[header+8]!=4 || atlas.Substring(header+9,4)!="root" ||
                j<key.Length || wizard[j-1-key.Length]!=key.Length ||
                config.Substring(j+14,action.Length)!=action ||
                (deflect&&BitConverter.ToInt32(wizard,j+9)!=1))
                throw new InvalidDataException(key);
            float duration=BitConverter.ToSingle(raw,header);
            float speed=BitConverter.ToSingle(wizard,j);
            float blend=BitConverter.ToSingle(wizard,j+4);
            Console.WriteLine("XNB {0}: duration={1} speed={2} blend={3} first action={4}",key,duration,speed,blend,action);
            if(Math.Abs(duration-(deflect?.167f:.833f))>.00001f || speed!=1f || (deflect&&blend!=.05f))
                throw new InvalidDataException(key+" timing changed");
        }
    }
}
