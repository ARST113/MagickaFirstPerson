using System; using System.Collections.Generic; using System.IO; class Ray {
    struct Vec {
        public double X,Y,Z;
        public Vec(double x,double y,double z){X=x;Y=y;Z=z;}
        public static Vec operator +(Vec a,Vec b){return new Vec(a.X+b.X,a.Y+b.Y,a.Z+b.Z);}
        public static Vec operator -(Vec a,Vec b){return new Vec(a.X-b.X,a.Y-b.Y,a.Z-b.Z);}
        public static Vec operator *(Vec a,double k){return new Vec(a.X*k,a.Y*k,a.Z*k);}
        public static Vec Cross(Vec a,Vec b){return new Vec(a.Y*b.Z-a.Z*b.Y,a.Z*b.X-a.X*b.Z,a.X*b.Y-a.Y*b.X);}
        public static double Dot(Vec a,Vec b){return a.X*b.X+a.Y*b.Y+a.Z*b.Z;}
        public static Vec Min(Vec a,Vec b){return new Vec(Math.Min(a.X,b.X),Math.Min(a.Y,b.Y),Math.Min(a.Z,b.Z));}
        public static Vec Max(Vec a,Vec b){return new Vec(Math.Max(a.X,b.X),Math.Max(a.Y,b.Y),Math.Max(a.Z,b.Z));}
        public double At(int dim){return dim==0?X:dim==1?Y:Z;}
        public double[] XYZ(){return new double[]{X,Y,Z};}
    }
    struct Tri {
        public Vec A,B,C,Min,Max,Center;
        public int Group,Index;
        public Tri(Vec a,Vec b,Vec c,int group,int index){
            A=a;B=b;C=c;Group=group;Index=index;
            Min=Vec.Min(a,Vec.Min(b,c));Max=Vec.Max(a,Vec.Max(b,c));
            Center=(a+b+c)*(1.0/3.0);
        }
        public double Hit(Vec o,Vec d,double limit){
            Vec e1=B-A,e2=C-A,p=Vec.Cross(d,e2);
            double det=Vec.Dot(e1,p);
            if(det>=-1e-12)return double.PositiveInfinity;
            double inv=1.0/det,u=Vec.Dot(o-A,p)*inv;
            if(u< -1e-8||u>1+1e-8)return double.PositiveInfinity;
            Vec q=Vec.Cross(o-A,e1);
            double v=Vec.Dot(d,q)*inv;
            if(v< -1e-8||u+v>1+1e-8)return double.PositiveInfinity;
            double t=Vec.Dot(e2,q)*inv;
            return t>1e-5&&t<limit?t:double.PositiveInfinity;
        }
    }
    struct Node {
        public Vec Min,Max;
        public int Start,Count,Left,Right;
        public bool Leaf {get{return Left<0;}}
    }
    class BVH {
        public Tri[] Triangles;
        public List<Node> Nodes=new List<Node>();
        public int Root;
        public BVH(List<Tri> triangles){
            Triangles=triangles.ToArray();Root=Build(0,Triangles.Length);
        }
        int Build(int start,int count) {
            Vec lo=new Vec(1e30,1e30,1e30),hi=new Vec(-1e30,-1e30,-1e30);
            Vec centerLo=lo,centerHi=hi;
            for(int i=start;i<start+count;i++){
                Tri t=Triangles[i];
                lo=Vec.Min(lo,t.Min);hi=Vec.Max(hi,t.Max);
                centerLo=Vec.Min(centerLo,t.Center);centerHi=Vec.Max(centerHi,t.Center);
            }
            int idx=Nodes.Count;
            Nodes.Add(new Node{Min=lo,Max=hi,Start=start,Count=count,Left=-1,Right=-1});
            if(count<=8)return idx;
            Vec span=centerHi-centerLo;
            int axis=span.X>=span.Y&&span.X>=span.Z?0:(span.Y>=span.Z?1:2);
            Array.Sort(Triangles,start,count,Comparer<Tri>.Create((a,b)=>a.Center.At(axis).CompareTo(b.Center.At(axis))));
            int m=count/2,l=Build(start,m),r=Build(start+m,count-m);
            Nodes[idx]=new Node{Min=lo,Max=hi,Start=start,Count=count,Left=l,Right=r};
            return idx;
        }
        static bool BoundsHit(Vec lo,Vec hi,Vec o,Vec d,double limit){
            double near=0,far=limit;
            for(int k=0;k<3;k++){
                double v=d.At(k),coord=o.At(k),mn=lo.At(k),mx=hi.At(k);
                if(Math.Abs(v)<1e-12){if(coord<mn-1e-6||coord>mx+1e-6)return false;continue;}
                double a=(mn-coord)/v,b=(mx-coord)/v;
                if(a>b){double tmp=a;a=b;b=tmp;}
                near=Math.Max(near,a);far=Math.Min(far,b);
                if(near>far)return false;
            }
            return far>=0&&near<=limit;
        }
        public Hit First(Vec o,Vec d,double maxDist){
            Hit hit=new Hit{T=maxDist,Found=false,Owner=-1,Index=-1};
            int[] stack=new int[48];int cursor=0;stack[cursor++]=Root;
            while(cursor>0){
                Node n=Nodes[stack[--cursor]];
                if(!BoundsHit(n.Min,n.Max,o,d,hit.T))continue;
                if(n.Leaf){
                    for(int k=n.Start;k<n.Start+n.Count;k++){
                        Tri t=Triangles[k];
                        if(!BoundsHit(t.Min,t.Max,o,d,hit.T))continue;
                        double dist=t.Hit(o,d,hit.T);
                        if(dist<hit.T){hit=new Hit{Found=true,T=dist,Owner=t.Group,Index=t.Index};}
                    }
                }else{stack[cursor++]=n.Left;stack[cursor++]=n.Right;}
            }
            return hit;
        }
    }
    struct Hit {public bool Found;public double T;public int Owner,Index;}

 static Vec V(BinaryReader r){return new Vec(r.ReadDouble(),r.ReadDouble(),r.ReadDouble());}
 static void Main(){
  BinaryReader r=new BinaryReader(new BufferedStream(Console.OpenStandardInput(),65536));
  BinaryWriter w=new BinaryWriter(new BufferedStream(Console.OpenStandardOutput(),65536));
  int n=r.ReadInt32(),m=r.ReadInt32(),k=r.ReadInt32();
  List<Tri> ts=new List<Tri>(n);
  for(int i=0;i<n;i++)ts.Add(new Tri(V(r),V(r),V(r),0,i));
  BVH b=new BVH(ts);
  if(k<0){
   Vec[] p=new Vec[m]; for(int i=0;i<m;i++)p[i]=V(r);
   for(int i=0;i<m;i++){
    Vec d=V(r);
    Hit h=b.First(p[i],d,375);
    w.Write((float)h.T);w.Write(h.Index);
   }
   w.Flush();return;
  }
  Vec[] eyes=new Vec[m],ds=new Vec[k];
  for(int i=0;i<m;i++)eyes[i]=V(r);
  for(int i=0;i<k;i++)ds[i]=V(r);
  foreach(Vec eye in eyes)foreach(Vec d in ds){
   Hit h=b.First(eye,d,375);
   w.Write((float)h.T);w.Write(h.Index);
  }
  w.Flush();
 }
}
