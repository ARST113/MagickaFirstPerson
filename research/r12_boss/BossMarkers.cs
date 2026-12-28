using System;
using System.IO;
using System.Text;
using System.Globalization;
class BossMarkers {
    // Read only the original castle XNB, already pinned by CastleDungeon.
    static void Main() {
        System.Threading.Thread.CurrentThread.CurrentCulture = CultureInfo.InvariantCulture;
        OriginalLevel level = SourceXnb.Load("Content/Levels/WizardCastle/wc_s3.xnb",
            "16C51CDAFC242F130899C353A8835CC13585528B5868C5DEA1DDD7122AF97FC8");
        byte[] d = level.expanded;
        for (int i=1;i<d.Length-68;i++) {
            int n=d[i-1];
            if (n<4 || n>30 || i+n+68>d.Length) continue;
            bool label=true;
            for (int j=0;j<n;j++)
                if (d[i+j]<48 || d[i+j]>122) { label=false; break; }
            if (!label) continue;
            string name=Encoding.ASCII.GetString(d,i,n);
            int start=i+n;
            float[] m = new float[17];
            bool finite=true;
            for (int j=0;j<17;j++) {
                m[j]=BitConverter.ToSingle(d,start+j*4);
                if (float.IsNaN(m[j]) || Math.Abs(m[j])>1000f) finite=false;
            }
            if (!finite || m[16] < 0 || m[16] > 10 || Math.Abs(m[15]-1)>.0001f || Math.Abs(m[3])+Math.Abs(m[7])+Math.Abs(m[11])>.0001f) continue;
            double u=(m[12]+m[14])/Math.Sqrt(2), v=(m[14]-m[12])/Math.Sqrt(2);
            if (u<-36 || u>-14 || v<-18 || v>27) continue;
            Console.WriteLine("{0,-25} U={1,7:F2} V={2,7:F2} y={3,6:F2} radius={4,6:F2}",name,u,v,m[13],m[16]);
        }
    }
}
