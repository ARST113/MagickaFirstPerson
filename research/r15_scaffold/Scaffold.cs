using System;
using System.IO;
using System.Reflection;
using System.Text;
class Scaffold {
    // INSERT_XNB
    static void Main(string[] args) {
        byte[] raw=Payload(Path.Combine(args[0],@"Data\PhysicsEntities\invisible_mechanism.xnb"));
        using(BinaryReader b=new BinaryReader(new MemoryStream(raw))) {
            int k=b.ReadByte();for(int i=0;i<k;i++){Console.WriteLine("{0} v{1}",b.ReadString(),b.ReadInt32());}
            Console.WriteLine("Shared {0} root {1}", b.ReadByte(),b.ReadByte());
            Console.WriteLine("movable={0} pushable={1} solid={2} mass={3} HP={4} status={5}",b.ReadBoolean(),b.ReadBoolean(),b.ReadBoolean(),b.ReadSingle(),b.ReadInt32(),b.ReadBoolean());
            int count=b.ReadInt32();
            for(int i=0;i<count;i++)Console.WriteLine("element {0} multiplier {1} modifier {2}",b.ReadInt32(),b.ReadSingle(),b.ReadSingle());
            Console.WriteLine("resistances={0} gibs={1} hit={2} sound={3} trail={4}",count,b.ReadInt32(),b.ReadString(),b.ReadString(),b.ReadString());
            Console.WriteLine("Model reader={0} bones={1} root reader={2} name={3}",b.ReadByte(),b.ReadInt32(),b.ReadByte(),b.ReadString());
            b.ReadBytes(64);
            // Fixed one-bone model without render parts. Reject a changed asset
            // instead of scanning the file for a plausible vertex count.
            for(int i=0;i<13;i++)if(b.ReadByte()!=0) throw new InvalidDataException("Model layout");
            if(b.ReadByte()!=1 || b.ReadByte()!=0 || !b.ReadBoolean() || b.ReadByte()!=4) throw new InvalidDataException("Mesh header");
            int vertices=b.ReadInt32();float[] lo={999f,999f,999f},hi={-999f,-999f,-999f};
            for(int i=0;i<vertices;i++)for(int t=0;t<3;t++){float v=b.ReadSingle();lo[t]=Math.Min(lo[t],v);hi[t]=Math.Max(hi[t],v);}
            int tri=b.ReadInt32();
            for(int i=0;i<tri*3;i++){int index=b.ReadInt32();if(index<0||index>=vertices)throw new InvalidDataException("Mesh indices");}
            Console.WriteLine("Vertices {0} triangles {1} mesh [{2}..{3},{4}..{5},{6}..{7}]",vertices,tri,lo[0],hi[0],lo[1],hi[1],lo[2],hi[2]);
            int boxes=b.ReadInt32();Console.WriteLine("boxes {0}",boxes);
            for(int i=0;i<boxes;i++){
                string name=b.ReadString();
                Console.WriteLine("box {0} local ({1},{2},{3}) size ({4},{5},{6}) quaternion ({7},{8},{9},{10})",name,b.ReadSingle(),b.ReadSingle(),b.ReadSingle(),b.ReadSingle(),b.ReadSingle(),b.ReadSingle(),b.ReadSingle(),b.ReadSingle(),b.ReadSingle(),b.ReadSingle());
            }
            if(boxes!=0 || vertices!=24 || tri!=12 || count!=0) throw new InvalidDataException("Template changed");
            Console.WriteLine("effect count={0}, light count={1}. End of shape section {2}/{3}",b.ReadInt32(),b.ReadInt32(),b.BaseStream.Position,raw.Length);
        }
    }
}
