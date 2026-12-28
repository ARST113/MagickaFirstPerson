// Read-only survey of the stock level structure. Standalone x86 CLI, no game process.
using System;
using System.IO;
using System.Text;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

internal static partial class SequentialLevelModelDecoder
{
    static string V(BinaryReader r) {
        return string.Join("\t", new[]{r.ReadSingle().ToString("R",CI),r.ReadSingle().ToString("R",CI),r.ReadSingle().ToString("R",CI)});
    }
    static string Vec(double[] v) { return String.Join("\t",v.Select(a=>a.ToString("0.#####",CI)).ToArray()); }
    static double[] F3(double value){ return new[]{value,value,value}; }
    static void Bounds(double[] lo,double[] hi,double x,double y,double z){
        lo[0]=Math.Min(lo[0],x); lo[1]=Math.Min(lo[1],y); lo[2]=Math.Min(lo[2],z);
        hi[0]=Math.Max(hi[0],x); hi[1]=Math.Max(hi[1],y); hi[2]=Math.Max(hi[2],z);
    }
    static void ReadLights(string name, TextWriter table) {
        R.BaseStream.Position=Current.LightsStart;
        Require(R.ReadInt32()==Current.Lights,"lights count");
        for (int i=0;i<Current.Lights;i++) {
            string label=R.ReadString(),pos=V(R),dir=V(R);
            string kind=new[]{"Point","Directional","Spot"}[R.ReadInt32()];
            int variation=R.ReadInt32();
            float radius=R.ReadSingle();bool falloff=R.ReadBoolean();
            float cutoff=R.ReadSingle(),sharp=R.ReadSingle();
            string diff=V(R),amb=V(R);
            float spec=R.ReadSingle(),speed=R.ReadSingle(),amp=R.ReadSingle();
            int shadow=R.ReadInt32(); bool cast=R.ReadBoolean();
            table.WriteLine(string.Join("\t",new object[]{name,i,label,kind,pos,dir,diff,amb,radius,
                falloff,cutoff,sharp,spec,variation,speed,amp,shadow,cast}));
        }
        Require(Current.LightsEnd==R.BaseStream.Position,"lights end");
    }
    static double[][] ReadNav(bool centres) {
        R.BaseStream.Position=Current.NavStart;
        Require(R.ReadUInt16()==Current.NavVertices,"navigation count");
        var nav=new double[Current.NavVertices][];
        for(int i=0;i<nav.Length;i++)nav[i]=new double[]{R.ReadSingle(),R.ReadSingle(),R.ReadSingle()};
        if(!centres)return nav;
        Require(R.ReadUInt16()==Current.NavTriangles,"nav triangle count");
        var samples=new double[Current.NavTriangles][];
        for(int i=0;i<samples.Length;i++) {
            var a=nav[R.ReadUInt16()];var b=nav[R.ReadUInt16()];var c=nav[R.ReadUInt16()];
            samples[i]=new[]{(a[0]+b[0]+c[0])/3,(a[1]+b[1]+c[1])/3,(a[2]+b[2]+c[2])/3};
            R.BaseStream.Position+=19;
        }
        Require(Current.NavEnd==R.BaseStream.Position,"nav end");
        return samples;
    }
    static void WritePoints(string name,string output) {
        using(StreamWriter w=File.AppendText(Path.Combine(output,"points.tsv"))){
            R.BaseStream.Position=Current.LocatorsStart;
            Require(R.ReadInt32()==Current.Locators,"locator count");
            for(int j=0;j<Current.Locators;j++){
                string key=R.ReadString();
                R.BaseStream.Position+=48;
                string position=V(R);R.BaseStream.Position+=8;
                if(key.StartsWith("hl_s",StringComparison.OrdinalIgnoreCase))w.WriteLine(name+"\t"+key+"\t"+position);
            }
            Require(R.BaseStream.Position==Current.LocatorsEnd,"locator end");
            foreach(var centre in ReadNav(true))w.WriteLine(name+"\tnav\t"+Vec(centre));
        }
    }
    static void WaterEdges(string output, string name,NativeBuffer ib, NativeBuffer vb, int weight,int stride,int triangles,double[,] data) {
        var edges=new Dictionary<long,int>();
        for(int i=0;i<triangles;i++) {
            for(int j=0;j<3;j++) {
                int a=Index(ib,3*i+j,"edge"),b=Index(ib,3*i+(j+1)%3,"edge");
                long k=((long)Math.Min(a,b)<<32)|(uint)Math.Max(a,b);
                int hits;
                edges.TryGetValue(k,out hits);
                edges[k]=hits+1;
            }
        }
        var indices=new HashSet<int>();
        foreach(var p in edges)if(p.Value==1) {indices.Add((int)(p.Key>>32));indices.Add((int)p.Key);}
        var points=indices.Select(i=>new[]{data[i,0],data[i,1],(double)BitConverter.ToSingle(vb.Data,i*stride+weight)}).ToArray();
        using(StreamWriter w=File.CreateText(Path.Combine(output,name+"-rim.tsv"))) {
            w.WriteLine("z_bin\tn\tx_lo\tx_hi\tweight_lo\tweight_hi\tn_above028\tx_wet_lo\tx_wet_hi");
            foreach(var group in points.GroupBy(p=>(int)(Math.Floor(p[1]/5)*5)).OrderBy(g=>g.Key)){
                var visible=group.Where(p=>p[2]>.28).ToArray();
                string wet=visible.Length==0?"\t":Vec(new[]{visible.Min(p=>p[0]),visible.Max(p=>p[0])});
                w.WriteLine("{0}\t{1}\t{2}\t{3}\t{4}",group.Key,group.Count(),Vec(new[]{group.Min(p=>p[0]),group.Max(p=>p[0]),group.Min(p=>p[2]),group.Max(p=>p[2])}),visible.Length,wet);
            }
        }
        var opaque=new int[data.GetLength(0)];
        foreach(int i in indices)opaque[i]=BitConverter.ToSingle(vb.Data,i*stride+weight)>.10?1:0;
        RimColour.Check(output,name,BitConverter.ToSingle(vb.Data,4),edges,data,opaque);
        if(name!="hl_s5BF") return;
        long saved=R.BaseStream.Position;
        var nav=ReadNav(false).Select(v=>new[]{v[0],v[2]}).ToArray();
        R.BaseStream.Position=saved;
        var samples=new List<double[]>();
        foreach(var p in points) foreach(var n in nav) {
            double x=p[0]-n[0],z=p[1]-n[1],l=Math.Sqrt(x*x+z*z);
            if(l<1e-8)continue;
            double a=n[0]+275*x/l,b=n[1]+275*z/l;
            double mask=Math.Max(a-54,Math.Min(-b-166,a));
            samples.Add(new[]{a,b,p[2],p[0],p[1],n[0],n[1],mask});
        }
        using(StreamWriter w=File.CreateText(Path.Combine(output,name+"-tangents.tsv"))) {
            w.WriteLine("weight\tcases\tbearing_x\tbearing_z\tcolor\trim_x\trim_z\tnav_x\tnav_z\tmask_min\tmissed");
            foreach(double threshold in new[]{.0,.01,.05,.1,.15,.2,.24,.28,.32,.4,.5,.6}) {
                var h=samples.Where(p=>p[2]>threshold).ToArray();
                if(h.Length>0)w.WriteLine("{0}\t{1}\t{2}\t{3}",threshold,h.Length,Vec(h.OrderBy(p=>p[7]).First()),h.Count(p=>p[7]<4));
            }
        }
    }

    static double[] FitUv(double[,] p,int channel) {
        int n=p.GetLength(0);
        double x=0,z=0,u=0;
        for(int i=0;i<n;i++) { x+=p[i,0]/n; z+=p[i,1]/n; u+=p[i,channel]/n; }
        double xx=0,xz=0,zz=0,xu=0,zu=0;
        for(int i=0;i<n;i++) {
            double a=p[i,0]-x,b=p[i,1]-z,c=p[i,channel]-u;
            xx+=a*a; xz+=a*b; zz+=b*b; xu+=a*c; zu+=b*c;
        }
        double d=xx*zz-xz*xz;
        Require(Math.Abs(d)>1e-10,"water UV singular");
        double kx=(xu*zz-zu*xz)/d,kz=(zu*xx-xu*xz)/d,offset=u-kx*x-kz*z,err=0;
        for(int i=0;i<n;i++){
            double dev=p[i,channel]-(kx*p[i,0]+kz*p[i,1]+offset);err+=dev*dev/n;
        }
        return new[]{kx,kz,offset,Math.Sqrt(err)};
    }
    static string Precise(double[] v) { return String.Join("\t",v.Select(a=>a.ToString("0.########",CI)).ToArray()); }
    static void ReadLiquids(string name, TextWriter table, string output) {
        foreach(LiquidInfo liquid in Current.Liquids) {
            R.BaseStream.Position=liquid.Offset;
            Require(Seven()==WaterReader,"water reader"); R.ReadString();
            double[] settings=new double[15];
            for(int j=0;j<15;j++) settings[j]=R.ReadSingle();
            R.ReadString(); string normal=R.ReadString();
            R.BaseStream.Position=liquid.Offset;
            string type=ReadLiquidEffect("effect");
            NativeBuffer vb=ParseNativeBuffer(VbReader,"vertices"),ib=ParseNativeBuffer(IbReader,"indices");
            long pos=R.BaseStream.Position;
            Require(Seven()==DeclReader,"water declaration");
            int count=R.ReadInt32(),uv=-1,weight=-1;
            for(int j=0;j<count;j++){
                int stream=R.ReadInt16(),at=R.ReadInt16(),format=R.ReadByte(),method=R.ReadByte(),usage=R.ReadByte(),idx=R.ReadByte();
                if(stream==0 && format==1 && method==0 && usage==5 && idx==0)uv=at;
                if(stream==0 && format==0 && method==0 && usage==10 && idx==0)weight=at;
            }
            R.BaseStream.Position=pos;
            VertexDecl decl=ParseVertexDecl("declaration");
            int stride=R.ReadInt32(),n=R.ReadInt32(),tris=R.ReadInt32();
            bool collision=R.ReadBoolean(),freezable=R.ReadBoolean(),auto=R.ReadBoolean();
            double[] lo=F3(double.MaxValue),hi=F3(-double.MaxValue);
            Require(uv>=0 && uv+8<=stride && weight>=0 && weight+4<=stride,"UV0 or Single Color0 missing");
            var data=new double[n,4];
            for(int i=0;i<n;i++) {
                int p=i*stride+decl.Position;
                data[i,0]=BitConverter.ToSingle(vb.Data,p);
                data[i,1]=BitConverter.ToSingle(vb.Data,p+8);
                data[i,2]=BitConverter.ToSingle(vb.Data,i*stride+uv);
                data[i,3]=BitConverter.ToSingle(vb.Data,i*stride+uv+4);
                Bounds(lo,hi,BitConverter.ToSingle(vb.Data,p),BitConverter.ToSingle(vb.Data,p+4),BitConverter.ToSingle(vb.Data,p+8));
            }
            using(BinaryWriter writer=new BinaryWriter(File.Create(Path.Combine(output,name+"-water-"+liquid.Offset+".bin")))){
              for(int i=0;i<3*tris;i++){
                  int v=Index(ib,i,"liquid");
                  int p=v*stride+decl.Position;
                  writer.Write(vb.Data,p,12);
              }
            }
            table.WriteLine(string.Join("\t",new object[]{name,liquid.Offset,type,n,tris,Vec(lo),Vec(hi),collision,freezable,auto,(liquid.Offset>=Current.WatersStart && liquid.Offset<Current.WatersEnd)?"level":"animated",
                Precise(FitUv(data,2)),Precise(FitUv(data,3)),Path.GetFileName(normal),Precise(settings)}));
        }
    }

    static void Summarize(string path,TextWriter levels, TextWriter lights, TextWriter waters, TextWriter materials, string output) {
        string name=Path.GetFileNameWithoutExtension(path);
        string sha=SourceXnb.FileSHA(path);
        OriginalLevel level=SourceXnb.Load(path,sha);
        Current=new Result(); Current.Path=path;Current.ExpectedSha=sha;Current.SourceSha=sha;
        Contexts.Clear(); PartSerial=0; Readers=null; R=null;
        using(Trace = new StreamWriter(Stream.Null)) {
            ReadHeader(level.expanded);
            LevelModel();
            Require(Current.Status=="EXACT_SEQUENTIAL_LEVELMODEL_TO_EOF" &&
                R.BaseStream.Position==R.BaseStream.Length && Current.BiTreeRoots==level.roots.Count,
                "incomplete sequential parse");
            double[] lo=F3(double.MaxValue),hi=F3(-double.MaxValue);
            foreach(NativeRoot m in level.roots) {
                double[] a=F3(double.MaxValue),b=F3(-double.MaxValue);
                foreach(SVec p in m.positions) {
                    if(m.visible) Bounds(lo,hi,p.x,p.y,p.z);
                    Bounds(a,b,p.x,p.y,p.z);
                }
                materials.WriteLine(string.Join("\t",new object[]{name,m.id,m.visible,m.primitiveCount,
                    Path.GetFileName(m.diffuse0),Path.GetFileName(m.diffuse1),Vec(a),Vec(b)}));
            }
            levels.WriteLine(string.Join("\t",new object[]{name,sha,level.expanded.Length,Current.BiTreeRoots,
                Current.TotalAnimatedParts,Current.Lights,WaterReader,Current.WaterMeshes,Current.LavaMeshes,Current.NavTriangles,
                lo[0]==double.MaxValue?"\t\t":Vec(lo),lo[0]==double.MaxValue?"\t\t":Vec(hi),Current.Status}));
            using(BinaryWriter writer=new BinaryWriter(File.Create(Path.Combine(output,name+".bin")))){
                 writer.Write(level.roots.Count);
                 foreach(NativeRoot m in level.roots) {
                    m.ReadUV(writer);
                    if (name=="sw_s2" && (m.id==6 || m.id==9 || m.id==12)) {
                        Require(m.index16 && m.indexStart==0 && m.indexBytes.Length==m.primitiveCount*6,"unexpected mask");
                        File.WriteAllBytes(Path.Combine(output,"index"+m.id+".bin"),m.indexBytes);
                        File.WriteAllBytes(Path.Combine(output,"vertex"+m.id+".bin"),m.rawVertices);
                    }
                 }
                 foreach(Mesh m in Current.Meshes){
                    if(!m.Present)continue;
                    R.BaseStream.Position=m.Offset+1;
                    Require(SevenReader(R)==ListReader,"collision type");
                    writer.Write(m.Slot);
                    int n=R.ReadInt32();
                    Require(n==m.VertexCount,"collision vertices");writer.Write(n);
                    writer.Write(R.ReadBytes(n*12));
                    n=R.ReadInt32();Require(n==m.TriangleCount,"collision triangles");writer.Write(n);
                    writer.Write(R.ReadBytes(n*12));
                 }
                 writer.Write(-1);
            }
            ReadLights(name,lights);ReadLiquids(name,waters,output);WritePoints(name,output);
            if(name=="hl_s3" || name=="hl_s4" || name=="hl_s5BF") SurveyTerrain(name,level,output);
        }
        Console.WriteLine("{0} OK, water={1} lights={2}",name,Current.WaterMeshes,Current.Lights);
    }

    static void SeaAccess(OriginalLevel level,string output) {
        R.BaseStream.Position=Current.Liquids[0].Offset;
        ReadLiquidEffect("effect");
        NativeBuffer vb=ParseNativeBuffer(VbReader,"vertices"),ib=ParseNativeBuffer(IbReader,"indices");
        VertexDecl decl=ParseVertexDecl("declaration");
        int stride=R.ReadInt32(),n=R.ReadInt32(),tris=R.ReadInt32();
        var water=new SVec[n];
        for(int i=0;i<n;i++) {
            int p=i*stride+decl.Position;
            water[i]=new SVec(BitConverter.ToSingle(vb.Data,p),BitConverter.ToSingle(vb.Data,p+4),BitConverter.ToSingle(vb.Data,p+8));
        }
        var high=new List<SVec[]>();
        for(int id=0;id<=3;id++){
            var m=level.roots[id];
            for(int i=0;i<m.primitiveCount;i++){
                var a=m.positions[m.Index(i,0)];var b=m.positions[m.Index(i,1)];var c=m.positions[m.Index(i,2)];
                high.Add(new[]{a,b});high.Add(new[]{b,c});high.Add(new[]{c,a});
            }
        }
        using(StreamWriter w=File.CreateText(Path.Combine(output,"hl_s5BF-access.tsv"))){
            w.WriteLine("x\teye_y\tz\trim_x\tpitch\tclearance\tlimiting_x\tlimiting_y");
            foreach(var nav in ReadNav(false)){
                if (nav[0]<38)continue;
                double x=nav[0],y=nav[1]+.8633,z=nav[2];
                double end=x;
                for(int i=0;i<tris;i++)for(int j=0;j<3;j++){
                    var a=water[Index(ib,i*3+j,"edge")];var b=water[Index(ib,i*3+(j+1)%3,"edge")];
                    if((a.z>z)==(b.z>z))continue;
                    end=Math.Max(end,a.x+(b.x-a.x)*(z-a.z)/(b.z-a.z));
                }
                if(end<=x)continue;
                double slope=(water[0].y-y)/(end-x),clearance=999,sx=0,sy=0;
                foreach(var line in high) {
                    var a=line[0];var b=line[1];
                    if((a.z>z)==(b.z>z))continue;
                    double f=(z-a.z)/(b.z-a.z);
                    double xx=a.x+(b.x-a.x)*f,yy=a.y+(b.y-a.y)*f;
                    if(xx<=x||xx>end)continue;
                    double h=y+(xx-x)*slope-yy;
                    if(h<clearance){clearance=h;sx=xx;sy=yy;}
                }
                w.WriteLine(Vec(new[]{x,y,z,end,Math.Atan(slope)*180/Math.PI,clearance,sx,sy}));
            }
        }
    }

    static void SurveyTerrain(string name,OriginalLevel level,string output) {
        if(name=="hl_s5BF")SeaAccess(level,output);
        int root=name=="hl_s3"?12:0;
        var land=level.roots[root];
        var grid=new double[123,132];
        int x0=-68,z0=-168;
        for(int i=0;i<123;i++)for(int j=0;j<132;j++)grid[i,j]=-999;
        using (StreamWriter cut=File.CreateText(Path.Combine(output,name+"-cliff.tsv"))) {
            cut.WriteLine("slice_y\tz\tx_first\tx_last\tintersections");
            var cuts=new List<double>[7,130];
            for(int i=0;i<7;i++)for(int j=0;j<130;j++)cuts[i,j]=new List<double>();
            for(int face=0;face<land.primitiveCount;face++) {
                var a=land.positions[land.Index(face,0)];
                var u=land.positions[land.Index(face,1)]-a;
                var v=land.positions[land.Index(face,2)]-a;
                var normal=u.Cross(v);
                // Topography uses the highest point reached down a vertical ray.
                if (Math.Abs(normal.y)>1e-8) for(int iz=0;iz<123;iz++) {
                    double dz=z0+iz*2-a.z;
                    if(dz<Math.Min(0,Math.Min(u.z,v.z)) || dz>Math.Max(0,Math.Max(u.z,v.z))) continue;
                    for(int ix=0;ix<132;ix++) {
                        double dx=x0+ix*2-a.x;
                        double s=(v.x*dz-v.z*dx)/normal.y, q=(u.z*dx-u.x*dz)/normal.y;
                        if(s>=0 && q>=0 && s+q<=1) grid[iz,ix]=Math.Max(grid[iz,ix],a.y+s*u.y+q*v.y);
                    }
                }
                if (Math.Abs(normal.x)<1e-8) continue;
                for(int iy=0;iy<7;iy++) {
                    double dy=-(iy*5+2)-a.y;
                    for(int iz=0;iz<130;iz++) {
                        double dz=z0+iz*2-a.z;
                        double s=(v.z*dy-v.y*dz)/normal.x, q=(u.y*dz-u.z*dy)/normal.x;
                        if(s>=0 && q>=0 && s+q<=1) cuts[iy,iz].Add(a.x+s*u.x+q*v.x);
                    }
                }
            }
            for(int iy=0;iy<7;iy++) for(int iz=0;iz<130;iz++) {
                var c=cuts[iy,iz]; if(c.Count==0) continue;
                cut.WriteLine("{0}\t{1}\t{2:F3}\t{3:F3}\t{4}",-(iy*5+2),z0+iz*2,c.Min(),c.Max(),c.Count);
            }
        }
        using(StreamWriter w=File.CreateText(Path.Combine(output,name+"-cliff.txt"))) {
            w.WriteLine("x starts at -68, step 2 m. z increases downwards, step 2 m. . absent, ^ >= 2 m, # >= -1 m, 0..6: depth/5.");
            for(int i=0;i<123;i++){
                string row="";
                for(int j=0;j<132;j++){
                    double h=grid[i,j];
                    row+=h< -100?".":h>=2?"^":h>=-1?"#":((int)(-h/5)).ToString();
                }
                if(row.Trim('.').Length>0)w.WriteLine("{0,4} {1}",z0+2*i,row.TrimEnd('.'));
            }
        }
    }
    internal static void Survey(string[] args) {
        System.Threading.Thread.CurrentThread.CurrentCulture=CI;
        string o=args[0];
        using (StreamWriter levels=File.CreateText(Path.Combine(o,"levels.tsv")))
        using (StreamWriter materials=File.CreateText(Path.Combine(o,"materials.tsv")))
        using (StreamWriter lights=File.CreateText(Path.Combine(o,"lights.tsv")))
        using (StreamWriter waters=File.CreateText(Path.Combine(o,"waters.tsv"))) {
            File.WriteAllText(Path.Combine(o,"points.tsv"),"scene\tname\tx\ty\tz\n");
            string bbox="\tmin_x\tmin_y\tmin_z\tmax_x\tmax_y\tmax_z";
            levels.WriteLine("scene\tsha256\tbytes\troots\tparts\tlights\twater_reader\twater_meshes\tlava_meshes\tnav_triangles"+bbox+"\tstatus");
            materials.WriteLine("scene\troot\tvisible\ttriangles\tdiffuse0\tdiffuse1"+bbox);
            lights.WriteLine("scene\tindex\tname\ttype\tx\ty\tz\tdx\tdy\tdz\tdiffuse_r\tdiffuse_g\tdiffuse_b\tambient_r\tambient_g\tambient_b\tradius\tattenuation\tcutoff\tsharpness\tspecular\tvariation\tspeed\tamplitude\tshadow_size\tshadow");
            waters.WriteLine("scene\toffset\ttype\tvertices\ttriangles"+bbox+"\tcollision\tfreezable\tautofreeze\tparent\tux\tuz\tu0\tu_rms\tvx\tvz\tv0\tv_rms\tnormal\talpha\tflow1x\tflow1y\tflow2x\tflow2y\tparam05\tparam06\tparam07\tparam08\tparam09\tparam10\tparam11\tparam12\tparam13\tparam14");
            for(int i=1;i<args.Length;i++) {
                try { Summarize(args[i],levels,lights,waters,materials,o); }
                catch(ParseFailure error) { Console.Error.WriteLine("{0} at {1} {2}: {3}",args[i],error.Offset,error.Context,error.Message); Environment.ExitCode=1; }
            }
        }
    }
}
internal static class HillsProgram {
    static void Main(string[] args) { SequentialLevelModelDecoder.Survey(args); }
}
