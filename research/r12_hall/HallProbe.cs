using System;
using System.IO;
using System.Text;
using System.Globalization;
class HallProbe {
    static double[] UV(float x,float y,float z) {
        return new double[]{x*Math.Cos(Math.PI/18)+z*Math.Sin(Math.PI/18),z*Math.Cos(Math.PI/18)-x*Math.Sin(Math.PI/18),y};
    }
    static string At(double[] p) {
        return string.Format("({0:F3},{1:F3},{2:F3})",p[0],p[1],p[2]);
    }
    static void Main() {
        System.Threading.Thread.CurrentThread.CurrentCulture = CultureInfo.InvariantCulture;
        OriginalLevel level=SourceXnb.Load("Content/Levels/WizardCastle/wc_s2.xnb",
            "729FC76991481D14234DBFED4984E39C4FB85C35380BB741EF443233BDE41CC8");
        byte[] d=level.expanded;
        foreach(int id in new int[]{43,9,14,8,10,5,6,27,11}){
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
            foreach(int i in id==43?new int[]{0,1,10,11,20,21,22,23}:id==9?new int[]{10,11,36,37,6,7,28,29}:id==27?new int[]{10,11}:id==11?new int[]{0,6,14,17}:new int[]{2,6}){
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
            // Verified wc_s2 payload end and NavMesh counts in final_verified_meshes.tsv.
            const int end=1089061, n=62, m=60;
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
                    relevant=true;
                if (relevant) Console.WriteLine("nav {0} {1} {2} {3}",i,At(a),At(b),At(c));
            }
            if(r.BaseStream.Position!=end) throw new InvalidDataException("navmesh end");
            byte[] needle=Encoding.ASCII.GetBytes("trigger_");
            for(int i=1069477;i<end-needle.Length-40;++i) {
                if(d[i]<needle.Length || d[i]>40) continue;
                if(Encoding.ASCII.GetString(d,i+1,needle.Length)!="trigger_" && Encoding.ASCII.GetString(d,i+1,needle.Length)!="checkbox") continue;
                r.BaseStream.Position=i; string name=r.ReadString();Console.WriteLine(name);
                double[] p=UV(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
                float sx=r.ReadSingle(),sy=r.ReadSingle(),sz=r.ReadSingle();
                float x=r.ReadSingle(),y=r.ReadSingle(),z=r.ReadSingle(),w=r.ReadSingle();
                Console.WriteLine("origin {0} size {1} {2} {3} quaternion {4} {5} {6} {7}",At(p),sx,sy,sz,x,y,z,w);
                
                if(name=="checkbox_back"){
                    int count=r.ReadInt32();
                    Console.WriteLine("locators {0}",count);
                    if (count==52) for(int j=0;j<count;j++){
                        string label=r.ReadString();
                        float[] mat=new float[16];for(int k=0;k<16;k++)mat[k]=r.ReadSingle();
                        float radius=r.ReadSingle();
                        Console.WriteLine("locator {0} {1}",label,At(UV(mat[12],mat[13],mat[14])));
                    }
                }
                double[] a=UV((1-2*(y*y+z*z))*sx,2*(x*y+w*z)*sx,2*(x*z-w*y)*sx);
                double[] b=UV(2*(x*y-w*z)*sy,(1-2*(x*x+z*z))*sy,2*(y*z+w*x)*sy);
                double[] c=UV(2*(x*z+w*y)*sz,2*(y*z-w*x)*sz,(1-2*(x*x+y*y))*sz);
                for(int v=0;v<8;v++){
                    double[] q=new double[3];
                    for(int j=0;j<3;j++)q[j]=p[j]+a[j]*(v&1)+b[j]*((v>>1)&1)+c[j]*((v>>2)&1);
                    Console.WriteLine("corner {0} {1}",v,At(q));
                }
            }
        }
    }
}





