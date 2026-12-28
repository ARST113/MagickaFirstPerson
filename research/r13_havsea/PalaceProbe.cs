// Orthographic visibility at the palace window in the room's authored axes.
using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Collections.Generic;
internal static partial class Breach {
    static SVec FromRoom(double x, double y, double z){
        double rad=-20*Math.PI/180;
        return new SVec(Math.Cos(rad)*x-Math.Sin(rad)*z,y,Math.Sin(rad)*x+Math.Cos(rad)*z);
    }
    public static void Palace(OriginalLevel l,string folder) {
        string payload=Encoding.ASCII.GetString(l.expanded);
        string[] words=Regex.Matches(payload,@"[a-zA-Z0-9_\-\\/.]{4,}").Cast<Match>().Select(m=>m.Value)
            .Where(s=>Regex.IsMatch(s,@"[a-zA-Z]{3}")).Distinct().ToArray();
        Console.WriteLine("Window labels: "+String.Join(", ",words.Where(w=>Regex.IsMatch(w,"window|glass|break|door|crash|shatter|shard|portal",RegexOptions.IgnoreCase))));
        var tris=new List<Tri>();
        foreach(NativeRoot r in l.roots)if(r.visible&&!r.additive)
            for(int t=0;t<r.primitiveCount;t++)tris.Add(new Tri(r,t,null));
        int before=tris.Count;
        string matrices=Path.Combine(folder,@"..\r13_havwalls\matrix7.txt");
        if(File.Exists(matrices)){
            foreach(string row in File.ReadAllLines(matrices)) {
                if(row.Trim().Length==0)continue;
                double[] m=Parse(row);if(m.Length!=21)throw new InvalidDataException("matrix");
                NativeRoot r=l.roots[(int)m[0]];
                for(int t=(int)m[1];t<m[1]+m[2];t++)tris.Add(new Tri(r,t,m));
            }
        }
        using(var log=File.CreateText(Path.Combine(folder,"palace-window.tsv"))){
            log.WriteLine("scenario\tx_origin\trays\topen\topen_inner\ttotal_inner\tfirst_hits");
            foreach(int n in new[]{before,tris.Count}.Distinct())foreach(double x in new[]{18.0,20.80,22.605}){
                Dictionary<int,int> counts=new Dictionary<int,int>();
                int free=0,inner=0,clearInner=0;
                var rays=new List<SVec>{FromRoom(1,0,0)};
                for(int j=0;j<54;j++)for(int k=0;k<40;k++){
                    double y=.63+(j+.5)*5.44/54,z=-55.80+(k+.5)*4.01/40;
                    SVec eye=FromRoom(x,y,z);
                    double[] dist={1000.0};int[] root={-1};
                    for(int t=0;t<n;t++)Hit(tris[t],eye,rays,dist,root);
                    bool central=y>1.5&&y<4.55&&z>-55.1&&z<-52.49;
                    if(central)inner++;
                    if(root[0]==-1){free++;if(central)clearInner++;}
                    else {
                        if(!counts.ContainsKey(root[0]))counts[root[0]]=0;
                        counts[root[0]]++;
                    }
                }
                string histogram=String.Join(",",counts.Select(k=>k.Key+"="+k.Value));
                Console.WriteLine("Palace window {0} x={1}: open {2}/2160, inner {3}/{4}, hits {5}",n==before?"base":"shell",x,free,clearInner,inner,histogram);
                log.WriteLine("{0}\t{1}\t2160\t{2}\t{3}\t{4}\t{5}",n==before?"base":"shell",x,free,clearInner,inner,histogram);
            }
        }
    }
}
