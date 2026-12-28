using System;
using System.IO;
using System.Reflection;
using System.Text;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

internal static class SkyProbe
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


    public static void Main(string[] args) {
        using(BinaryReader r=new BinaryReader(new MemoryStream(Inflate(args[0]),false))) {
            int n=r.ReadByte();bool isCube=false;
            for(int i=0;i<n;++i){string reader=r.ReadString();isCube|=reader.Contains("TextureCubeReader");r.ReadInt32();}
            if(!isCube || r.ReadByte()!=0 ||r.ReadByte()!=1)throw new InvalidDataException();
            SurfaceFormat format=(SurfaceFormat)r.ReadInt32();
            int w=r.ReadInt32(),mips=r.ReadInt32();
            Console.WriteLine("{0} {1} {2}",w,mips,format);
            for(int face=0;face<6;face++)for(int mip=0;mip<mips;mip++){
                byte[] bytes=r.ReadBytes(r.ReadInt32());
                if(mip==0)File.WriteAllBytes("face"+face+".bin",bytes);
            }
        }
    }
}

