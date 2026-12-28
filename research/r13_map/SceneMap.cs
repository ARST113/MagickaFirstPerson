using System;
using System.IO;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
class SceneMap {
    static readonly CultureInfo CI=CultureInfo.InvariantCulture;
    static double[] Vec(BinaryReader r) {
        return new double[]{r.ReadSingle(),r.ReadSingle(),r.ReadSingle()};
    }
    static string XYZ(double[] a) {
        return String.Format(CI,"{0:F4}\t{1:F4}\t{2:F4}",a[0],a[1],a[2]);
    }
    static string Key(BinaryReader r) {
        string key=r.ReadString();
        if (key.Length==0 || key.Length>400 || key.IndexOfAny(new char[]{'\t','\n','\r','\0'})>=0) throw new InvalidDataException("key");
        return key;
    }
    static List<string> TryRead(BinaryReader r,int t,int l,int nav) {
        List<string> ret=new List<string>();
        for(int i=0;i<t;i++){
            string key=Key(r);
            double[] p=Vec(r),s=Vec(r);
            double x=r.ReadSingle(),y=r.ReadSingle(),z=r.ReadSingle(),w=r.ReadSingle();
            double[] a={(1-2*(y*y+z*z))*s[0],2*(x*y+w*z)*s[0],2*(x*z-w*y)*s[0]};
            double[] b={2*(x*y-w*z)*s[1],(1-2*(x*x+z*z))*s[1],2*(y*z+w*x)*s[1]};
            double[] c={2*(x*z+w*y)*s[2],2*(y*z-w*x)*s[2],(1-2*(x*x+y*y))*s[2]};
            double[] center=new double[3],lo=new double[3],hi=new double[3];
            for(int j=0;j<3;j++){
                center[j]=p[j]+.5*(a[j]+b[j]+c[j]);
                double pad=.5*(Math.Abs(a[j])+Math.Abs(b[j])+Math.Abs(c[j]));
                lo[j]=center[j]-pad;hi[j]=center[j]+pad;
            }
            ret.Add("area\t"+key+"\t"+XYZ(center)+"\t"+XYZ(lo)+"\t"+XYZ(hi)+"\t\t"+XYZ(p)+"\t"+XYZ(a)+"\t"+XYZ(b)+"\t"+XYZ(c));
        }
        if(r.ReadInt32()!=l)return null;
        for(int i=0;i<l;i++){
            string key=Key(r);
            r.BaseStream.Position+=48;
            double[] xyz=Vec(r);
            r.ReadSingle();
            ret.Add("point\t"+key+"\t"+XYZ(xyz)+"\t\t\t\t\t\t\t"+r.ReadSingle().ToString("F4",CI)+new string('\t',12));
        }
        return r.BaseStream.Position==nav ? ret : null;
    }
    static int Main(string[] args) {
        System.Threading.Thread.CurrentThread.CurrentCulture=CI;
        if(args.Length<1) { Console.Error.WriteLine("SceneMap <name> [--nav] | --list");return 2; }
        string dir=AppDomain.CurrentDomain.BaseDirectory;
        string meta=Path.Combine(dir,@"..\r8_native_collision_all\final_verified_meshes.tsv");
        Dictionary<string,string[]> models=new Dictionary<string,string[]>(StringComparer.OrdinalIgnoreCase);
        foreach(string row in File.ReadAllLines(meta)) {
            string[] parts=row.Split('\t');
            if(parts.Length<24 || parts[0]=="xnb_path") continue;
            string key=Path.GetFileNameWithoutExtension(parts[0]);
            if(models.ContainsKey(key) && models[key][1]!=parts[1])throw new InvalidDataException("ambiguous scene");
            models[key]=parts;
        }
        if(args[0]=="--list"){foreach(string key in models.Keys)Console.WriteLine(key);return 0;}
        string levels=Path.GetFullPath(Path.Combine(dir,@"..\..\..\Content\Levels"));
        string name=Path.GetFileNameWithoutExtension(args[0]);
        if(!Regex.IsMatch(name,"^[A-Za-z0-9_]+$"))return 2;
        if(!models.ContainsKey(name)){
            // Some scene XMLs (notably chs_*) share the same underlying XNB.
            string[] files=Directory.GetFiles(levels,name+".xml",SearchOption.AllDirectories);
            if(files.Length==1){
                string xml=Regex.Replace(File.ReadAllText(files[0]),"<!--.*?-->","",RegexOptions.Singleline);
                Match match=Regex.Match(xml,@"<model>\s*([^<>\s]+)\s*</model>",RegexOptions.IgnoreCase);
                if(match.Success)name=Path.GetFileNameWithoutExtension(match.Groups[1].Value);
            }
        }
        string[] fields;
        if(!models.TryGetValue(name,out fields)){Console.Error.WriteLine("No XNB for "+args[0]);return 2;}
        // The three Tsar campaigns are one folder deeper than the base game.
        const string prefix=@"\Content\Levels\";
        int at=fields[0].IndexOf(prefix,StringComparison.OrdinalIgnoreCase);
        if(at<0)throw new InvalidDataException("missing Content/Levels prefix");
        string path=Path.GetFullPath(Path.Combine(levels,fields[0].Substring(at+prefix.Length)));
        if(!path.StartsWith(levels+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("unexpected model path");
        OriginalLevel level=SourceXnb.Load(path,fields[1]);
        byte[] d=level.expanded;
        int start=int.Parse(fields[18]),end=int.Parse(fields[19]),n=int.Parse(fields[20]),m=int.Parse(fields[21]),t=int.Parse(fields[22]),l=int.Parse(fields[23]);
        int nav=end-25*m-12*n-4;
        using(BinaryReader r=new BinaryReader(new MemoryStream(d,false))){
            r.BaseStream.Position=nav;
            if(r.ReadUInt16()!=n)throw new InvalidDataException("vertex count");
            r.BaseStream.Position+=12*n;
            if(r.ReadUInt16()!=m)throw new InvalidDataException("triangle count");
            if(args.Length>1 && args[1]=="--nav") {
                r.BaseStream.Position=nav+2;
                double[][] vs=new double[n][];
                for(int i=0;i<n;++i)vs[i]=Vec(r);
                r.ReadUInt16();
                Console.WriteLine("triangle\tax\tay\taz\tbx\tby\tbz\tcx\tcy\tcz");
                for(int i=0;i<m;++i){
                    double[] a=vs[r.ReadUInt16()],b=vs[r.ReadUInt16()],c=vs[r.ReadUInt16()];
                    Console.WriteLine("{0}\t{1}\t{2}\t{3}",i,XYZ(a),XYZ(b),XYZ(c));
                    r.BaseStream.Position+=19;
                }
                if(r.BaseStream.Position!=end)throw new InvalidDataException("payload end");
                return 0;
            }
            for(int i=nav-8-t*42-l*70;i>=start;--i) {
                if(BitConverter.ToInt32(d,i)!=t)continue;
                r.BaseStream.Position=i+4;
                List<string> rows=null;
                try {rows=TryRead(r,t,l,nav);}catch(IOException){continue;}catch(InvalidDataException){continue;}catch(FormatException){continue;}catch(ArgumentException){continue;}
                if(rows==null)continue;
                Console.WriteLine("type\tname\tx\ty\tz\tmin_x\tmin_y\tmin_z\tmax_x\tmax_y\tmax_z\tradius\tbase_x\tbase_y\tbase_z\tu_x\tu_y\tu_z\tv_x\tv_y\tv_z\tw_x\tw_y\tw_z");
                foreach(string row in rows)Console.WriteLine(row);
                return 0;
            }
        }
        throw new InvalidDataException("No trigger/locator block found");
    }
}

