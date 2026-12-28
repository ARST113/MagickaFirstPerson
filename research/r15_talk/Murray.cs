using System;
using System.IO;
using System.Reflection;
using System.Text;
using System.Globalization;
class Murray {
    // INSERT_XNB
    static BinaryReader Header(byte[] raw) {
        BinaryReader b=new BinaryReader(new MemoryStream(raw));
        int k=b.ReadByte();for(int i=0;i<k;i++){Console.WriteLine("{0} v{1}",b.ReadString(),b.ReadInt32());}
        Console.WriteLine("Shared {0} root {1}", b.ReadByte(), b.ReadByte());
        return b;
    }
    static void Main(string[] args) {
        System.Threading.Thread.CurrentThread.CurrentCulture=CultureInfo.InvariantCulture;
        byte[] raw=Payload(Path.Combine(args[0],@"Data\Characters\Murray.xnb"));
        using(BinaryReader b=Header(raw)) {
            Console.WriteLine("ID={0} display={1} faction={2} blood={3} ethereal={4}", b.ReadString(), b.ReadString(),b.ReadInt32(),b.ReadInt32(),b.ReadBoolean());
            b.BaseStream.Position+=6;
            for(int j=0;j<3;j++){
                int num=b.ReadInt32();
                for(int i=0;i<num;i++){Console.WriteLine("Part {0} {1}",j,b.ReadString());b.BaseStream.Position+=new int[]{4,8,41}[j];}
            }
            Console.WriteLine("HP={0} bars={1}",b.ReadSingle(),b.ReadInt32());
            b.BaseStream.Position+=39;
            Console.WriteLine("length={0} radius={1} mass={2} speed={3} turn={4}",b.ReadSingle(),b.ReadSingle(),b.ReadSingle(),b.ReadSingle(),b.ReadSingle());
            b.BaseStream.Position+=12;b.ReadString();
            int count=b.ReadInt32(); b.BaseStream.Position+=count*13;
            int k=b.ReadInt32();if (k<0||k>10) throw new Exception("Bad model count");
            for (int i=0;i<k;i++) Console.WriteLine("model={0} scale={1} tint={2},{3},{4}",b.ReadString(),b.ReadSingle(),b.ReadSingle(),b.ReadSingle(),b.ReadSingle());
            Console.WriteLine("skeleton={0}",b.ReadString());
        }
        raw=Payload(Path.Combine(args[0],@"Models\Characters\murray\murray_0.xnb"));
        using(BinaryReader b=Header(raw)){
            if(b.ReadByte()!=2)throw new InvalidDataException("Model");
            int bones=b.ReadInt32();
            for(int i=0;i<bones;i++){
                if(b.ReadByte()!=3)throw new InvalidDataException("Bone name");
                string name=b.ReadString();
                b.BaseStream.Position+=48;
                Console.WriteLine("bone={0} xyz={1},{2},{3}",name,b.ReadSingle(),b.ReadSingle(),b.ReadSingle());
                b.BaseStream.Position+=4;
            }
            for(int i=0;i<bones;i++){
                b.ReadByte();
                int kids=b.ReadInt32();if (kids<0||kids>bones)throw new InvalidDataException("Bone children");
                b.BaseStream.Position+=kids;
            }
            if(b.ReadInt32()!=1||b.ReadByte()!=4)throw new InvalidDataException("Declaration");
            int fields=b.ReadInt32();
            if(fields!=6)throw new InvalidDataException("Murray declaration changed");
            b.BaseStream.Position+=fields*8;
            if (b.ReadInt32()!=1||b.ReadByte()!=3)throw new InvalidDataException("Mesh count");
            Console.WriteLine("mesh={0} parent={1}",b.ReadString(),b.ReadByte());
            Console.WriteLine("sphere={0},{1},{2} r={3}",b.ReadSingle(),b.ReadSingle(),b.ReadSingle(),b.ReadSingle());
            if(b.ReadByte()!=5)throw new InvalidDataException("Vertex buffer");
            int size=b.ReadInt32();
            if(size!=137*60)throw new InvalidDataException("Murray vertices changed");
            float[] lo={999,999,999},hi={-999,-999,-999};
            for(int i=0;i<size/60;i++) {
              for(int j=0;j<3;j++){float x=b.ReadSingle();lo[j]=Math.Min(lo[j],x);hi[j]=Math.Max(hi[j],x);}
              b.BaseStream.Position+=48;
            }
            Console.WriteLine("vertices={0}, bounds=({1},{2},{3})..({4},{5},{6})",size/60,lo[0],lo[1],lo[2],hi[0],hi[1],hi[2]);
        }
    }
}
