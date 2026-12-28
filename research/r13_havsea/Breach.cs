// Static depth test at recorded inn cameras. Ignore animated debris, avatar and billboards.
using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Globalization;
internal static partial class Breach {
    static CultureInfo ci=CultureInfo.InvariantCulture;
    static SVec Affine(SVec v,double[] m) {
        if(m==null)return v;
        return new SVec(m[3]*v.x+m[6]*v.y+m[9]*v.z+m[12],m[4]*v.x+m[7]*v.y+m[10]*v.z+m[13],
                         m[5]*v.x+m[8]*v.y+m[11]*v.z+m[14]);
    }
    class Tri {
        public SVec c,u,v,n;
        public int root;
        public Tri(NativeRoot r,int t,double[] m) {
            root=m==null?r.id:28;
            c=Affine(r.positions[r.Index(t,0)],m);
            u=Affine(r.positions[r.Index(t,1)],m)-c;
            v=Affine(r.positions[r.Index(t,2)],m)-c;
            n=u.Cross(v);
        }
    }
    static void Hit(Tri tri,SVec eye,List<SVec> rays,double[] dist,int[] root) {
        SVec d=eye-tri.c;
        double h=-d.Dot(tri.n);
        if(Math.Abs(h)<1e-8)return;
        SVec u=d.Cross(tri.v)*(1/h),v=tri.u.Cross(d)*(1/h),n=tri.n*(1/h);
        for(int i=0;i<rays.Count;i++){
            SVec ray=rays[i];
            double rc=n.Dot(ray);
            if(rc<=1/dist[i] || rc>500)continue;
            double a=ray.Dot(u),b=ray.Dot(v);
            if(a>=0&&b>=0&&a+b<=rc){dist[i]=1/rc;root[i]=tri.root;}
        }
    }
    static double[] Parse(string row) {
        return row.Split(new char[]{' ','\t'},StringSplitOptions.RemoveEmptyEntries).Select(x=>double.Parse(x,ci)).ToArray();
    }
    static SVec Position(double[] data,int pos){return new SVec(data[pos],data[pos+1],data[pos+2]);}
    static void Count(TextWriter log,string label,SVec origin,List<SVec> rays,List<Tri> tris,int n,int w,int h,string mode) {
        var result=Enumerable.Repeat(-1,rays.Count).ToArray();
        var dist=Enumerable.Repeat(1400.0,rays.Count).ToArray();
        for(int k=0;k<n;k++)Hit(tris[k],origin,rays,dist,result);
        int[] sample=new int[30];int openUp=0,openDown=0;
        for(int i=0;i<result.Length;i++){
            sample[result[i]+1]++;
            if(result[i]==-1){if(rays[i].y>=0)openUp++;else openDown++;}
        }
        int houses=sample[24]+sample[25]+sample[26]+sample[27];
        log.WriteLine("{0}\t{1}\t{2}\t{3}\t{4}\t{5}\t{6}\t{7}\t{8}\t{9}\t{10}",
            label,mode,w*h,sample[0],openUp,openDown,sample[14],sample[15],houses,sample[23],sample[29]);
        Console.WriteLine("{0} {1}: open {2}+{3}, blank roots {4}+{5}, houses {6}, new shell {7}",
            label,mode,openUp,openDown,sample[14],sample[15],houses,sample[29]);
    }
    public static void Check(OriginalLevel l,string folder) {
        string cam=Path.Combine(folder,"inn-camera.tsv");
        var tris=new List<Tri>();
        foreach(NativeRoot r in l.roots)if(r.visible&&!r.additive)
            for(int t=0;t<r.primitiveCount;t++)tris.Add(new Tri(r,t,null));
        int before=tris.Count;
        foreach(string row in File.ReadAllLines(Path.Combine(folder,@"..\r13_havwalls\matrix.txt"))) {
            if(row.Trim().Length==0)continue;
            double[] m=Parse(row);if(m.Length!=21)throw new InvalidDataException("matrix");
            NativeRoot r=l.roots[(int)m[0]];
            for(int t=(int)m[1];t<m[1]+m[2];t++)tris.Add(new Tri(r,t,m));
        }
        if(tris.Count!=before+306)throw new InvalidDataException("shell triangle count");
        using(var log=File.CreateText(Path.Combine(folder,"inn-depth.tsv"))) {
            log.WriteLine("frame\tshell\trays\topen\topen_up\topen_down\tblank13\tblank14\thouses23_26\tground22\tshell_triangles_hit");
            foreach(string row in File.ReadAllLines(cam).Skip(1)){
                if(row.Trim().Length==0)continue;
                int sep=row.IndexOf('\t');
                string label=row.Substring(0,sep);
                double[] pose=Parse(row.Substring(sep+1));
                SVec origin=Position(pose,0),dir=Position(pose,3).Normalized();
                SVec right=dir.Cross(new SVec(0,1,0)).Normalized(),up=right.Cross(dir);
                int w=128,h=72;
                double f=Math.Tan(pose[6]*.5);
                var rays=new List<SVec>();
                for(int y=0;y<h;y++)for(int x=0;x<w;x++){
                    rays.Add(dir+right*(f*(2*x+1-w)/h)+up*(f*(h-2*y-1)/h));
                }
                Count(log,label,origin,rays,tris,before,w,h,"base");
                Count(log,label,origin,rays,tris,tris.Count,w,h,"inn");
            }
        }
    }
}
