using System;
using System.IO;
using System.Reflection;
using System.Text;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

internal static class WaterProbe
{
    static byte[] Inflate(string path)
    {
        using(FileStream f=File.OpenRead(path))
        using(BinaryReader br=new BinaryReader(f,Encoding.UTF8))
        {
            if(new string(br.ReadChars(3))!="XNB" || br.ReadByte()!=(byte)'w' || br.ReadByte()!=4) throw new InvalidDataException(path);
            int flags=br.ReadByte(), stored=br.ReadInt32();
            if(stored!=f.Length) throw new InvalidDataException(path);
            if((flags & 128)==0) return br.ReadBytes(stored-10);
            int length=br.ReadInt32();
            if(length<64 || length>64*1024*1024) throw new InvalidDataException(path);
            Type t=typeof(Effect).Assembly.GetType("Microsoft.Xna.Framework.Content.DecompressStream",true);
            using(Stream src=(Stream)Activator.CreateInstance(t,BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public,null,new object[]{f,stored-14,length},null))
            using(BinaryReader payload=new BinaryReader(src))
            {
                byte[] result=payload.ReadBytes(length);
                if(result.Length!=length) throw new InvalidDataException(path);
                return result;
            }
        }
    }

    static void Main(string[] args)
    {
        if(args.Length<3)throw new Exception("Specify the level, payload offset and normal map");
        using(BinaryReader b=new BinaryReader(new MemoryStream(Inflate(args[0]))))
        {
            b.BaseStream.Position=Int32.Parse(args[1]);
            Console.Write("material "+b.ReadByte()+" "+b.ReadString());
            for(int i=0;i<15;i++)Console.Write(" "+b.ReadSingle());
            Console.WriteLine("\n"+b.ReadString()+" "+b.ReadString());
            for(int i=0;i<7;i++)Console.Write(" "+b.ReadSingle());
            Console.WriteLine("\n"+b.ReadString()+" "+b.ReadString());
            Console.WriteLine("vertexReader "+b.ReadByte());
            byte[] data=b.ReadBytes(b.ReadInt32());
            Console.WriteLine("indexReader "+b.ReadByte()+" short "+b.ReadBoolean());
            byte[] ix=b.ReadBytes(b.ReadInt32());
            Console.WriteLine("declarationReader "+b.ReadByte());
            int n=b.ReadInt32();
            for(int i=0;i<n;i++)Console.WriteLine("stream {0} field {1} {2} {3} {4} {5}",b.ReadInt16(),b.ReadInt16(),(VertexElementFormat)b.ReadByte(),b.ReadByte(),(VertexElementUsage)b.ReadByte(),b.ReadByte());
            int stride=b.ReadInt32(),vertices=b.ReadInt32(),triangles=b.ReadInt32();
            Console.WriteLine("stride {0} vertices {1} triangles {2} physical {3} freeze {4} auto {5}",stride,vertices,triangles,b.ReadBoolean(),b.ReadBoolean(),b.ReadBoolean());
            if(vertices*stride!=data.Length||triangles*6!=ix.Length)throw new InvalidDataException();
            for(int t=0;t<3;t++)
            {
                for(int j=0;j<stride;j+=4)Console.Write("{0} ",BitConverter.ToSingle(data,t*stride+j));
                Console.WriteLine();
            }
            if(args.Length>3)using(BinaryWriter output=new BinaryWriter(File.Create(args[3]))){output.Write(data);output.Write(ix);}
        }
        byte[] normal=Inflate(args[2]);
        using(BinaryReader r=new BinaryReader(new MemoryStream(normal)))
        {
            int n=r.ReadByte();
            for(int i=0;i<n;i++)Console.WriteLine(r.ReadString()+" "+r.ReadInt32());
            Console.WriteLine("shared {0}, object {1}, format {2}, size {3} x {4}, levels {5}",r.ReadByte(),r.ReadByte(),(SurfaceFormat)r.ReadInt32(),r.ReadInt32(),r.ReadInt32(),r.ReadInt32());
            int bytes=r.ReadInt32();
            Console.WriteLine("bytes {0} sample {1}",bytes,BitConverter.ToString(r.ReadBytes(32)));
        }
    }
}

