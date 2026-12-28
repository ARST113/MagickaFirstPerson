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
    static void ReadLiquids(string name, TextWriter table, SampleGrid grid) {
        foreach(LiquidInfo liquid in Current.Liquids) {
            R.BaseStream.Position=liquid.Offset;
            Require(Seven()==LavaReader,"unexpected liquid type");
            double[] a=new double[10],b=new double[7];
            for(int j=0;j<a.Length;j++)a[j]=R.ReadSingle();
            string tone=R.ReadString(),temperature=R.ReadString(),mask=R.ReadString();
            for(int j=0;j<b.Length;j++)b[j]=R.ReadSingle();
            string diffuse=R.ReadString(),normal=R.ReadString();
            NativeBuffer vb=ParseNativeBuffer(VbReader,"vertices"),ib=ParseNativeBuffer(IbReader,"indices");
            VertexDecl decl=ParseVertexDecl("declaration");
            int stride=R.ReadInt32(),n=R.ReadInt32(),tris=R.ReadInt32();
            bool collision=R.ReadBoolean(),freezable=R.ReadBoolean(),auto=R.ReadBoolean();
            double[] lo=F3(double.MaxValue),hi=F3(-double.MaxValue);
            var vertices=new SVec[n];
            double farLava=0;
            for(int i=0;i<n;i++) {
                int p=i*stride+decl.Position;
                SVec v=vertices[i]=new SVec(BitConverter.ToSingle(vb.Data,p),BitConverter.ToSingle(vb.Data,p+4),BitConverter.ToSingle(vb.Data,p+8));
                Bounds(lo,hi,v.x,v.y,v.z);
                farLava=Math.Max(farLava,Norm(v.x,v.y,v.z));
            }
            if(name=="ru_s5") {
                Require(farLava<1,"lava vertices inside");
                Console.WriteLine("Max norm^2 in cave ellipse: lava={0:F6}",farLava);
            }
            for(int i=0;i<tris;i++)grid.Add(vertices[Index(ib,i*3,"i")],vertices[Index(ib,i*3+1,"j")],vertices[Index(ib,i*3+2,"k")],true);
            table.WriteLine(string.Join("\t",new object[]{name,liquid.Offset,"Lava",n,tris,Vec(lo),Vec(hi),collision,freezable,auto,(liquid.Offset>=Current.WatersStart&&liquid.Offset<Current.WatersEnd)?"level":"animated",tone,temperature,mask,diffuse,normal,Vec(a),Vec(b)}));
        }
    }

    // Vertical-ray audit of the actual textured static roots plus the separate lava mesh.
    // The grid indexes eyes, not geometry. Nothing leaves memory except aggregate counts.
    sealed class SampleGrid {
        readonly Dictionary<int,List<int>> grid=new Dictionary<int,List<int>>();
        readonly double[][] nav;
        readonly double[] upper,lower,magma;
        int Key(int x,int z) { return x*10000+z; }
        int Cell(double t) { return (int)Math.Floor(t/4); }
        public SampleGrid(double[][] centres) {
            nav=centres;
            upper=Enumerable.Repeat(double.PositiveInfinity,nav.Length).ToArray();
            lower=Enumerable.Repeat(double.NegativeInfinity,nav.Length).ToArray();
            magma=Enumerable.Repeat(double.NegativeInfinity,nav.Length).ToArray();
            for(int i=0;i<nav.Length;i++) {
                int k=Key(Cell(nav[i][0]),Cell(nav[i][2]));
                List<int> indices;
                if(!grid.TryGetValue(k,out indices))grid.Add(k,indices=new List<int>());
                indices.Add(i);
            }
        }
        public void Add(SVec a,SVec b,SVec c,bool lava) {
            var u=b-a;var v=c-a;
            double det=u.x*v.z-u.z*v.x;
            if(Math.Abs(det)<1E-9)return;
            int x0=Cell(Math.Min(a.x,Math.Min(b.x,c.x))),x1=Cell(Math.Max(a.x,Math.Max(b.x,c.x)));
            int z0=Cell(Math.Min(a.z,Math.Min(b.z,c.z))),z1=Cell(Math.Max(a.z,Math.Max(b.z,c.z)));
            for(int x=x0;x<=x1;x++)for(int z=z0;z<=z1;z++) {
                List<int> candidates;
                if(!grid.TryGetValue(Key(x,z),out candidates))continue;
                foreach(int i in candidates) {
                    var eye=nav[i];double dx=eye[0]-a.x,dz=eye[2]-a.z;
                    double f=(dx*v.z-dz*v.x)/det,g=(dz*u.x-dx*u.z)/det;
                    if(f< -1E-8||g< -1E-8||f+g>1.00000001)continue;
                    double y=a.y+f*u.y+g*v.y;
                    if(lava)magma[i]=Math.Max(magma[i],y);
                    else if(y>=eye[1]+.6)upper[i]=Math.Min(upper[i],y);
                    else lower[i]=Math.Max(lower[i],y);
                }
            }
        }
        public void Report(string name) {
            int open=0,noFloor=0,under=0,topmost=0;
            int noFloorAndNoLava=0,dry=0,dryOpen=0,similar=0,similarOpen=0,moltenOpen=0,aboveEye=0;
            double maxEye=0;
            for(int i=0;i<nav.Length;i++) {
                if(double.IsInfinity(upper[i]))open++;
                if(double.IsInfinity(lower[i]))noFloor++;
                if(magma[i]>lower[i]) {topmost++; if(double.IsInfinity(upper[i]))moltenOpen++;}
                else if(!double.IsInfinity(lower[i])) {dry++;if(double.IsInfinity(upper[i]))dryOpen++;}
                if(double.IsInfinity(lower[i])&&double.IsInfinity(magma[i]))noFloorAndNoLava++;
                if(magma[i]>nav[i][1]+.6)aboveEye++;
                if(Math.Abs(magma[i]-nav[i][1])<.15){similar++;if(double.IsInfinity(upper[i]))similarOpen++;}
                if(!double.IsInfinity(magma[i]))under++;
                if(name=="ru_s5")maxEye=Math.Max(maxEye,Norm(nav[i][0],nav[i][1]+.6,nav[i][2]));
            }
            Console.WriteLine("{0}: +Y static misses {1}/{2} = {3:F2}%, -Y static misses {4}, lava beneath {5} centres, lava above terrain or filling gap {6}",name,open,nav.Length,100.0*open/nav.Length,noFloor,under,topmost);
            Console.WriteLine("  No floor incl lava {0}, lava above assumed eye {1}, lava near nav Y (<.15 m): {2} (open above {3}), static above lava or dry {4} (open above {5}), molten open above {6}",noFloorAndNoLava,aboveEye,similar,similarOpen,dry,dryOpen,moltenOpen);
            var offsets=Enumerable.Range(0,nav.Length).Where(i=>!double.IsInfinity(magma[i])).Select(i=>nav[i][1]-magma[i]).OrderBy(x=>x).ToArray();
            Console.WriteLine("  Vertical nav centre minus liquid Y (p10,50,90): {0:F3}, {1:F3}, {2:F3} m",offsets[offsets.Length/10],offsets[offsets.Length/2],offsets[9*offsets.Length/10]);
            Require(noFloorAndNoLava==0,"floor cover with liquid");
            if(name!="ru_s5")return;
            Require(maxEye<1,"camera inside");
            Console.WriteLine("Max norm^2 in cave ellipse: nav + .60={0:F6}",maxEye);
            int total=0;double worst=0,near=999,far=0;
            foreach(double pitch in new double[]{-90,-70,-45,-15,0,15,30,45,65,88,90}) {
                int count=0;double min=999,max=0,red=0,green=0,blue=0;
                for(int yaw=0;yaw<(Math.Abs(pitch)==90?1:360);yaw+=30) {
                    double cp=Math.Cos(pitch*Math.PI/180),sy=Math.Sin(pitch*Math.PI/180);
                    double ux=cp*Math.Sin(yaw*Math.PI/180),uz=cp*Math.Cos(yaw*Math.PI/180);
                    float dx=(float)ux/182,dy=(float)sy/66,dz=(float)uz/156;
                    foreach(double[] eye in nav) {
                        float x=(float)(eye[0]+8)/182,y=(float)(eye[1]+.60+8)/66,z=(float)(eye[2]+65)/156;
                        float a=dx*dx+dy*dy+dz*dz,b=x*dx+y*dy+z*dz;
                        float travel=((float)Math.Sqrt(b*b+a*(1-(x*x+y*y+z*z)))-b)/a;
                        Require(travel>0&&travel<500,"finite forward intersection");
                        double height=eye[1]+.60+travel*sy;
                        double error=Math.Abs(1-Norm(eye[0]+travel*ux,height,eye[2]+travel*uz));
                        worst=Math.Max(worst,error);
                        min=Math.Min(min,travel);max=Math.Max(max,travel);
                        double heat=1-Smooth(-7,55,height),haze=heat*(.045+.075*Smooth(220,260,travel)),light=.44+.56*heat;
                        red+=51.7*(.12+.5*light)+255*haze;
                        green+=51.82*(.12+.1*light)+255*.3*haze;
                        blue+=52.09*.12+255*.1*haze;
                        count++;
                    }
                }
                Console.WriteLine("  pitch {0,3} deg: rays={1,6}, range=[{2,6:F1}, {3,6:F1}] m, pre-post RGB255 using mean texture=({4,4:F1}, {5,4:F1}, {6,4:F1})",pitch,count,min,max,red/count,green/count,blue/count);
                near=Math.Min(near,min);far=Math.Max(far,max);total+=count;
            }
            Require(worst<.00001,"finite ray precision");
            Console.WriteLine("PASS {0} float hit tests, range=[{1:F2},{2:F2}] max normalised residual={3:G5}",total,near,far,worst);
        }
        static double Smooth(double a,double b,double value) {
            double t=Math.Max(0,Math.Min(1,(value-a)/(b-a)));
            return t*t*(3-2*t);
        }
    }
    static double Norm(double x,double y,double z) {
        double a=(x+8)/182,b=(y+8)/66,c=(z+65)/156;
        return a*a+b*b+c*c;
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
            var centres=ReadNav(true);
            var grid=new SampleGrid(centres);
            double farSolid=0,farAll=0;
            foreach(NativeRoot m in level.roots) {
                double[] a=F3(double.MaxValue),b=F3(-double.MaxValue);
                foreach(SVec p in m.positions) {
                    if(m.visible) Bounds(lo,hi,p.x,p.y,p.z);
                    double d=Norm(p.x,p.y,p.z);
                    farAll=Math.Max(farAll,d);
                    if(m.visible && !string.IsNullOrEmpty(m.diffuse0))farSolid=Math.Max(farSolid,d);
                    Bounds(a,b,p.x,p.y,p.z);
                }
                if(m.visible&&!string.IsNullOrEmpty(m.diffuse0))
                    for(int i=0;i<m.primitiveCount;i++)
                        grid.Add(m.positions[m.Index(i,0)],m.positions[m.Index(i,1)],m.positions[m.Index(i,2)],false);
                materials.WriteLine(string.Join("\t",new object[]{name,m.id,m.visible,m.primitiveCount,
                    Path.GetFileName(m.diffuse0),Path.GetFileName(m.diffuse1),Vec(a),Vec(b)}));
            }
            levels.WriteLine(string.Join("\t",new object[]{name,sha,level.expanded.Length,Current.BiTreeRoots,
                Current.TotalAnimatedParts,Current.Lights,WaterReader,Current.WaterMeshes,Current.LavaMeshes,Current.NavTriangles,
                lo[0]==double.MaxValue?"\t\t":Vec(lo),lo[0]==double.MaxValue?"\t\t":Vec(hi),Current.Status}));
            ReadLights(name,lights);ReadLiquids(name,waters,grid);
            grid.Report(name);
            if(name=="ru_s5")Require(farSolid<1,"static textured inside");
            if(name=="ru_s5")Console.WriteLine("Max norm^2 in cave ellipse: visible textured={0:F6}, all={1:F6}",farSolid,farAll);
            double[] minNav=F3(double.MaxValue),maxNav=F3(-double.MaxValue);
            foreach(var c in centres)Bounds(minNav,maxNav,c[0],c[1],c[2]);
            Console.WriteLine("{0} Nav centres [{1}]..[{2}]",name,Vec(minNav),Vec(maxNav));
        }
        Console.WriteLine("{0} OK, lava={1} lights={2}",name,Current.LavaMeshes,Current.Lights);
    }

    internal static void Survey(string[] args) {
        System.Threading.Thread.CurrentThread.CurrentCulture=CI;
        string o=args[0];
        using (StreamWriter levels=File.CreateText(Path.Combine(o,"levels.tsv")))
        using (StreamWriter materials=File.CreateText(Path.Combine(o,"materials.tsv")))
        using (StreamWriter lights=File.CreateText(Path.Combine(o,"lights.tsv")))
        using (StreamWriter waters=File.CreateText(Path.Combine(o,"lava.tsv"))) {
            
            string bbox="\tmin_x\tmin_y\tmin_z\tmax_x\tmax_y\tmax_z";
            levels.WriteLine("scene\tsha256\tbytes\troots\tparts\tlights\twater_reader\twater_meshes\tlava_meshes\tnav_triangles"+bbox+"\tstatus");
            materials.WriteLine("scene\troot\tvisible\ttriangles\tdiffuse0\tdiffuse1"+bbox);
            lights.WriteLine("scene\tindex\tname\ttype\tx\ty\tz\tdx\tdy\tdz\tdiffuse_r\tdiffuse_g\tdiffuse_b\tambient_r\tambient_g\tambient_b\tradius\tattenuation\tcutoff\tsharpness\tspecular\tvariation\tspeed\tamplitude\tshadow_size\tshadow");
            waters.WriteLine("scene\toffset\ttype\tvertices\ttriangles"+bbox+"\tcollision\tfreezable\tautofreeze\tparent\ttone\ttemperature\tmask\tdiffuse\tnormal\tmask_distortion\tspeed0x\tspeed0y\tspeed1x\tspeed1y\temissive_hot\temissive_cold\tspecular_amount\tspecular_power\ttemp_frequency\trock_r\trock_g\trock_b\trock_emissive\trock_specular_amount\trock_specular_power\trock_normal_power");
            for(int i=1;i<args.Length;i++) {
                try { Summarize(args[i],levels,lights,waters,materials,o); }
                catch(ParseFailure error) { Console.Error.WriteLine("{0} at {1} {2}: {3}",args[i],error.Offset,error.Context,error.Message); Environment.ExitCode=1; }
            }
        }
    }
}
internal static class LavaProgram {
    static void Main(string[] args) { SequentialLevelModelDecoder.Survey(args); }
}
