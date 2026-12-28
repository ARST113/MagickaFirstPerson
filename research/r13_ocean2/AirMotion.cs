using System;
using System.IO;
using System.Reflection;
using System.Text;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

internal static class AirMotion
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
        System.Threading.Thread.CurrentThread.CurrentCulture=System.Globalization.CultureInfo.InvariantCulture;
        int[][] jobs={new int[]{839710,186},new int[]{843360,80},new int[]{1231779,9},new int[]{5494411,8}};
        using(BinaryReader b=new BinaryReader(new MemoryStream(Inflate(args[0]))))
        {
            foreach(int[] p in jobs)
            {
                b.BaseStream.Position=p[0]-44*p[1]-8;
                if(Math.Abs(b.ReadSingle()-41.833f)>.001f || b.ReadInt32()!=p[1]) throw new InvalidDataException();
                for(int t=0;t<p[1];t++)
                {
                    Console.Write(p[0]);
                    for(int i=0;i<11;i++)Console.Write(" {0:R}",b.ReadSingle());
                    Console.WriteLine();
                }
            }
        }
    }
}
