// Read Wizard.xnb metadata only. Mirrors Magicka.CharacterTemplate.Read up to Speed.
using System;
using System.IO;
using System.Reflection;
using System.Text;
class WizardCapsule
{
    static int Seven(BinaryReader r)
    {
        int value = 0;
        for(int i=0; i<35; i+=7)
        {
            byte b=r.ReadByte();
            value|=(b&127)<<i;
            if((b&128)==0) return value;
        }
        throw new InvalidDataException();
    }

    public static void Main(string[] args)
    {
        using(FileStream f = File.OpenRead(args[0]))
        using(BinaryReader h = new BinaryReader(f,Encoding.UTF8))
        {
            if(new string(h.ReadChars(3))!="XNB" || h.ReadByte()!='w' || h.ReadByte()!=4) throw new InvalidDataException();
            byte flags = h.ReadByte();
            int declared = h.ReadInt32();
            Stream s=f;
            if((flags&128)!=0)
            {
                int expandedLength = h.ReadInt32();
                Assembly assembly=Assembly.Load("Microsoft.Xna.Framework, Version=3.1.0.0, Culture=neutral, PublicKeyToken=6d5c3888ef60e27d");
                Type t=assembly.GetType("Microsoft.Xna.Framework.Content.DecompressStream",true);
                s=(Stream)Activator.CreateInstance(t,BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic,
                    null,new object[]{f,declared-14,expandedLength},null);
            }
            using(BinaryReader r=new BinaryReader(s,Encoding.UTF8))
            {
                int n=Seven(r);
                for (int i=0;i<n;i++) {r.ReadString();r.ReadInt32();}
                Seven(r); Seven(r);
                string name=r.ReadString();
                r.ReadString();
                r.ReadBytes(8+7);
                n=r.ReadInt32(); 
                for (int i=0;i<n;i++) {r.ReadString();r.ReadInt32();}
                n=r.ReadInt32();
                for (int i=0;i<n;i++) {r.ReadString();r.ReadBytes(8);}
                n=r.ReadInt32();
                for (int i=0;i<n;i++) {r.ReadString();r.ReadBytes(41);}
                float hp=r.ReadSingle();
                r.ReadBytes(4+1+8+4+4+8+2+4+8);
                float length=r.ReadSingle(), radius=r.ReadSingle(), mass=r.ReadSingle(), speed=r.ReadSingle();
                Console.WriteLine(String.Format(System.Globalization.CultureInfo.InvariantCulture,
                    "{0} HP={1}, capsule length={2}, radius={3}, mass={4}, speed={5}",name,hp,length,radius,mass,speed));
                if(name.ToLowerInvariant()!="wizard" || hp!=1000 || speed!=5 || radius!=.75f || length!=.5f)
                    throw new Exception("Check XNB schema or unexpected character variant");
            }
        }
    }
}
