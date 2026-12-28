using System;
using System.IO;
using System.Collections.Generic;
internal static class CheckMask
{
    static object QueueField=new object(), NativeDraw=new object();
    enum IndexElementSize { SixteenBits, ThirtyTwoBits }
    enum BufferUsage { None }
    class IndexBuffer : IDisposable {
        internal readonly byte[] data;
        public int SizeInBytes {get{return data.Length;}}
        public BufferUsage BufferUsage=BufferUsage.None;
        public IndexElementSize IndexElementSize;
        public object GraphicsDevice=null;
        public IndexBuffer(object g,int size,BufferUsage mode,IndexElementSize type){
            data=new byte[size];IndexElementSize=type;
        }
        public void GetData<T>(T[] into) {Buffer.BlockCopy(data,0,into,0,data.Length);}
        public void SetData<T>(T[] from) {Buffer.BlockCopy(from,0,data,0,data.Length);}
        public void Dispose(){}
    }
    // OPEN
    static void Check(bool ok,string detail) {if(!ok)throw new Exception(detail);}
    static void Main(string[] args) {
        var scene=SourceXnb.Load(args[0],"A4BA6360F3B843DD71B8441CD17304B793B5D4502BE188A5A497E6473743C044");
        var root=scene.roots[7];
        Console.WriteLine("Root 7, index16={0}, bytes={1}, vertexColor={2}, layer={3} diffuse='{4}'",root.index16,root.indexBytes.Length,root.vertexColor,string.Join(",",root.d0),root.diffuse0);
        Check(root.index16 && root.indexStart==0 && root.primitiveCount==158 && root.indexBytes.Length==158*6,"index layout");
        Check(!root.secondLayer && !root.additive && root.diffuse0.Length==0,"matte changed");
        var original=new IndexBuffer(null,root.indexBytes.Length,BufferUsage.None,IndexElementSize.SixteenBits);
        Buffer.BlockCopy(root.indexBytes,0,original.data,0,root.indexBytes.Length);
        int[] spans=/*SPANS*/;
        var copy=Open(original,158,spans);
        Check(copy!=null,"missing render mask");
        bool[] hidden=new bool[158];
        for(int s=0;s<spans.Length;s+=2)for(int j=0;j<spans[s+1];j++)hidden[spans[s]+j]=true;
        int n=0;
        for(int i=0;i<158;i++){
            for(int j=0;j<6;j++){
                Check(root.indexBytes[6*i+j]==original.data[6*i+j],"source modified");
                Check(copy.data[6*i+j]==root.indexBytes[6*i+(hidden[i]?j%2:j)],"mask mismatch");
            }
            if(hidden[i])n++;
        }
        Check(Open(original,159,spans)==null,"size guard");
        original.IndexElementSize=IndexElementSize.ThirtyTwoBits;
        Check(Open(original,158,spans)==null,"format guard");
        Console.WriteLine("PASS {0} foreground-mask triangles, {1} retained. Stock buffer untouched. Tested size and format guards.",n,158-n);
    }
}
