using System;
using System.IO;
using System.Text;
using System.Globalization;
class ExitProbe {
    static double[] UV(float x,float y,float z) {
        return new double[]{(x+z)/Math.Sqrt(2),(z-x)/Math.Sqrt(2),y};
    }
    static string At(double[] p) {
        return string.Format("({0:F3},{1:F3},{2:F3})",p[0],p[1],p[2]);
    }
    static void Main() {
        System.Threading.Thread.CurrentThread.CurrentCulture = CultureInfo.InvariantCulture;
        OriginalLevel level=SourceXnb.Load("Content/Levels/WizardCastle/wc_s3.xnb",
            "16C51CDAFC242F130899C353A8835CC13585528B5868C5DEA1DDD7122AF97FC8");
        byte[] d=level.expanded;
        foreach(int id in new int[]{43,61,63}){
            NativeRoot root=level.roots[id];
            int vb=-1;
            for (int i=0;i<d.Length-20;i++){
                if(BitConverter.ToInt32(d,i)!=root.vertexCount*root.stride)continue;
                if(BitConverter.ToSingle(d,i+4)!=root.positions[0].x || BitConverter.ToSingle(d,i+8)!=root.positions[0].y)continue;
                vb=i+4;break;
            }
            if(vb<0)throw new InvalidDataException("VB");
            Console.WriteLine("root {0} stride {1} vertex color {2} second {3} visible {4}",id,root.stride,root.vertexColor,root.secondLayer,root.visible);
            // XNA Color[0] is a float4 at byte 32 in the wall.
            if(id==43){
                int at=vb-5-8*4;
                if(BitConverter.ToInt16(d,at+2)!=32 || d[at+4]!=3 || d[at+6]!=10)
                    throw new InvalidDataException("Color declaration");
            }
            foreach(int i in id==43?new int[]{14,28,98,100,70,71,102,103,413,414,401,403,646,649,651}:new int[]{2,6}){
                Console.Write("face {0} ",i);
                for(int j=0;j<3;j++){
                    int p=vb+root.Index(i,j)*root.stride;
                    Console.Write("rgb({0:F3},{1:F3},{2:F3}) ",BitConverter.ToSingle(d,p+32),
                        BitConverter.ToSingle(d,p+36),BitConverter.ToSingle(d,p+40));
                }
                Console.WriteLine();
            }
        }
        using(BinaryReader r=new BinaryReader(new MemoryStream(d,false))) {
            // Verified wc_s3 payload end and NavMesh counts in final_verified_meshes.tsv.
            const int end=4346643, n=134, m=122;
            r.BaseStream.Position=end-25*m-12*n-4;
            if(r.ReadUInt16()!=n) throw new InvalidDataException("navmesh");
            double[][] vs=new double[n][];
            for(int i=0;i<n;++i) vs[i]=UV(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
            if(r.ReadUInt16()!=m) throw new InvalidDataException("triangles");
            for(int i=0;i<m;++i) {
                double[] a=vs[r.ReadUInt16()],b=vs[r.ReadUInt16()],c=vs[r.ReadUInt16()];
                r.ReadBytes(19);
                bool relevant=false;
                foreach(double[] p in new double[][]{a,b,c})
                    if (p[0]>-26 && p[0]<-16 && p[1]>-17 && p[1]<-6) relevant=true;
                if (relevant) Console.WriteLine("nav {0} {1} {2} {3}",i,At(a),At(b),At(c));
            }
            if(r.BaseStream.Position!=end) throw new InvalidDataException("navmesh end");
            byte[] needle=Encoding.ASCII.GetBytes("trigger_exit");
            for(int i=4284975;i<end-needle.Length-40;++i) {
                if(d[i]!=needle.Length) continue;
                if(Encoding.ASCII.GetString(d,i+1,needle.Length)!="trigger_exit") continue;
                r.BaseStream.Position=i+1+needle.Length;
                double[] p=UV(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
                float sx=r.ReadSingle(),sy=r.ReadSingle(),sz=r.ReadSingle();
                float x=r.ReadSingle(),y=r.ReadSingle(),z=r.ReadSingle(),w=r.ReadSingle();
                Console.WriteLine("trigger_exit origin {0} size {1} {2} {3} quaternion {4} {5} {6} {7}",At(p),sx,sy,sz,x,y,z,w);
                double[] a=UV((1-2*(y*y+z*z))*sx,2*(x*y+w*z)*sx,2*(x*z-w*y)*sx);
                double[] b=UV(2*(x*y-w*z)*sy,(1-2*(x*x+z*z))*sy,2*(y*z+w*x)*sy);
                double[] c=UV(2*(x*z+w*y)*sz,2*(y*z-w*x)*sz,(1-2*(x*x+y*y))*sz);
                for(int v=0;v<8;v++){
                    double[] q=new double[3];
                    for(int j=0;j<3;j++)q[j]=p[j]+a[j]*(v&1)+b[j]*((v>>1)&1)+c[j]*((v>>2)&1);
                    Console.WriteLine("trigger_exit corner {0} {1}",v,At(q));
                }
            }
        }
    }
}
