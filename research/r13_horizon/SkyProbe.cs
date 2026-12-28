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

    static int Channel(int color, int channel)
    {
        if(channel==1) return ((color>>5)&63)*255/63;
        return ((color>>(channel==0?11:0))&31)*255/31;
    }
    static int Sample(byte[] tex, int w, int x, int y, int c)
    {
        int p=8*((y>>2)*(w>>2)+(x>>2));
        int a=BitConverter.ToUInt16(tex,p),b=BitConverter.ToUInt16(tex,p+2);
        int index=(tex[p+4+(y&3)]>>(2*(x&3)))&3;
        int ca=Channel(a,c),cb=Channel(b,c);
        if(index==0)return ca;
        if(index==1)return cb;
        if(a<=b) return index==2?(ca+cb)/2:0;
        return index==2?(2*ca+cb)/3:(ca+2*cb)/3;
    }
    static string Mean(byte[] tex,int w,int row)
    {
        int[] sum=new int[3];
        for(int x=0;x<w;++x)for(int c=0;c<3;c++)sum[c]+=Sample(tex,w,x,row,c);
        return String.Format("{0:d3}={1:x2}{2:x2}{3:x2}",row,sum[0]/w,sum[1]/w,sum[2]/w);
    }
    static readonly byte[][] faces=new byte[6][];
    static int Native(double x, double y, double z, int c)
    {
        double ax=Math.Abs(x), ay=Math.Abs(y), az=Math.Abs(z), u,v,m;
        int face;
        if(ax>=ay && ax>=az){ face=x>0?0:1; m=ax; u=x>0?-z:z; v=-y; }
        else if(ay>=az){ face=y>0?2:3; m=ay; u=x; v=y>0?z:-z; }
        else { face=z>0?4:5; m=az; u=z>0?x:-x; v=-y; }
        int col=Math.Max(0,Math.Min(511,(int)((u/m+1)*256)));
        int row=Math.Max(0,Math.Min(511,(int)((v/m+1)*256)));
        return Sample(faces[face],512,col,row,c);
    }
    static void Pixel(string file,double yaw,double pitch,int x,int y)
    {
        const double f=78*Math.PI/180;
        pitch*=Math.PI/180; yaw*=Math.PI/180;
        using(System.Drawing.Bitmap bmp=new System.Drawing.Bitmap(file))
        {
            double px=((x+.5)-bmp.Width*.5)*2*Math.Tan(f*.5)/bmp.Height;
            double py=(bmp.Height*.5-(y+.5))*2*Math.Tan(f*.5)/bmp.Height;
            double forward=Math.Cos(pitch)-py*Math.Sin(pitch);
            double dx=forward*Math.Sin(yaw)-px*Math.Cos(yaw);
            double dy=Math.Sin(pitch)+py*Math.Cos(pitch);
            double dz=forward*Math.Cos(yaw)+px*Math.Sin(yaw);
            double d=Math.Sqrt(dx*dx+dy*dy+dz*dz);
            int r=Native(dx,dy,dz,0),g=Native(dx,dy,dz,1),b=Native(dx,dy,dz,2);
            System.Drawing.Color p=bmp.GetPixel(x,y);
            Console.WriteLine("{0} x={1} y={2} direction.y={3:f4} raw={4:x2}{5:x2}{6:x2} frame={7:x2}{8:x2}{9:x2}",Path.GetFileName(file),x,y,dy/d,r,g,b,p.R,p.G,p.B);
        }
    }
    static void Inspect(string path)
    {
        using(BinaryReader r=new BinaryReader(new MemoryStream(Inflate(path),false)))
        {
            int n=r.ReadByte(); bool cube=false;
            for(int i=0;i<n;++i){string reader=r.ReadString();cube|=reader.Contains("TextureCubeReader");r.ReadInt32();}
            if(r.ReadByte()!=0 || r.ReadByte()!=1) throw new InvalidDataException(path);
            SurfaceFormat format=(SurfaceFormat)r.ReadInt32();
            int w=r.ReadInt32(),h=cube?w:r.ReadInt32(),mips=r.ReadInt32();
            Console.WriteLine("{0} cube={1} {2} {3}x{4} Mips={5}",Path.GetFileName(path),cube,format,w,h,mips);
            for(int face=0;face<(cube?6:1);++face)for(int mip=0;mip<mips;++mip)
            {
                int count=r.ReadInt32();
                byte[] tex=r.ReadBytes(count);
                if(mip==0 && format==SurfaceFormat.Dxt1)
                {
                    faces[face]=tex; if(face==2 || face==3) continue;
                    if(Sample(tex,w,w/2,258,1)<=Sample(tex,w,w/2,258,2)) throw new Exception("Missing expected green transition");
                    Console.Write("face {0} ",(CubeMapFace)face);
                    foreach(int y in new int[]{250,257,258,265,280,320,400}) Console.Write(Mean(tex,w,w*y/512)+" ");
                    Console.WriteLine();
                }
            }
        }
    }
    public static void Main(string[] args)
    {
        SkyBackgroundTests.Main();
        CompiledEffect compiled=Effect.CompileEffectFromSource(MagickaFirstPerson.SkyBackground.Shader,null,null,CompilerOptions.None,TargetPlatform.Windows);
        if(!compiled.Success) throw new Exception(compiled.ErrorsAndWarnings);
        Console.WriteLine("PASS XNA 3.1 HLSL ps_3_0, compiled bytes={0}",compiled.GetEffectCode().Length);
        Inspect(args[0]);
        foreach(int y in new int[]{130,196,198,199,200,204,205}) Pixel(args[1]+"/villageCenter.png",112,-6,712,y);
        foreach(int y in new int[]{175,191,194,203,205,209}) Pixel(args[1]+"/villageBack.png",78,-7,676,y);
        foreach(int y in new int[]{8,55,149}) Pixel(args[1]+"/villageRoad.png",151,-6,390,y);
        Pixel(args[1]+"/banditResume.png",139,-6,335,48);
        Pixel(args[1]+"/banditClearing3.png",139,-6,378,54);
        double minRidge=1,maxRidge=-1,minBank=1,maxBank=-1;
        for(int i=0;i<3600;++i)
        {
            double q=i*Math.PI/1800, x=Math.Sin(q), z=Math.Cos(q);
            double broad=Math.Sin(8*x+5*z)+.46*Math.Sin(-13*x+19*z);
            double ridge=.105+.032*broad-Math.Abs(.023*Math.Sin(34*x-22*z)
                +.012*Math.Sin(52*x+71*z))+.005*Math.Sin(93*x-136*z);
            double bank=.028+.013*Math.Sin(-7*x+16*z)+.006*Math.Sin(27*x+44*z)+.003*Math.Sin(126*x-94*z);
            minRidge=Math.Min(minRidge,ridge);maxRidge=Math.Max(maxRidge,ridge);
            minBank=Math.Min(minBank,bank);maxBank=Math.Max(maxBank,bank);
        }
        // A geometry check of the angular profiles, independent of GPU output.
        if(minRidge<.01 || minBank<.001 || maxRidge>.18 || maxBank>.07)
            throw new Exception("Unexpected angular extent");
        Console.WriteLine("PASS 3600 azimuths. Profile limits direction.y for far {0:F4}..{1:F4}, bank {2:F4}..{3:F4}",minRidge,maxRidge,minBank,maxBank);
    }
}
