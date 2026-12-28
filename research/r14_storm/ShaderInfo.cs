// Read-only inspection of local XNA 3.1 effect metadata and shader constants.
// No graphics device, game startup, image writes or extracted meshes.
using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Collections.Generic;

internal static class ShaderInfo {
    static byte[] Payload(string file) {
        using(FileStream f = File.OpenRead(file))
        using(BinaryReader h = new BinaryReader(f,Encoding.UTF8))
        {
            if(new string(h.ReadChars(3))!="XNB" || h.ReadByte()!='w' || h.ReadByte()!=4) throw new InvalidDataException();
            byte flags = h.ReadByte();
            int declared = h.ReadInt32();
            if(declared!=f.Length) throw new InvalidDataException("file length");
            Stream s=f;
            if((flags&128)!=0)
            {
                int expandedLength = h.ReadInt32();
                Assembly assembly=Assembly.Load("Microsoft.Xna.Framework, Version=3.1.0.0, Culture=neutral, PublicKeyToken=6d5c3888ef60e27d");
                Type t=assembly.GetType("Microsoft.Xna.Framework.Content.DecompressStream",true);
                s=(Stream)Activator.CreateInstance(t,BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic,
                    null,new object[]{f,declared-14,expandedLength},null);
            }
            using (MemoryStream output = new MemoryStream()) {
                s.CopyTo(output);
                return output.ToArray();
            }
        }
    }



    [DllImport("d3dx9_43.dll",CallingConvention=CallingConvention.StdCall)]
    static extern int D3DXDisassembleShader(IntPtr token,bool colors,IntPtr comments,out IntPtr text);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate IntPtr GetPtr(IntPtr obj);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int Release(IntPtr obj);
    static string Read(byte[] data,int at) {
        GCHandle handle=GCHandle.Alloc(data,GCHandleType.Pinned);
        try {
            IntPtr obj;
            int result=D3DXDisassembleShader(IntPtr.Add(handle.AddrOfPinnedObject(),at),false,IntPtr.Zero,out obj);
            if(result!=0)return "error "+result;
            IntPtr tab=Marshal.ReadIntPtr(obj);
            try {
                var get=(GetPtr)Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(tab,3*IntPtr.Size),typeof(GetPtr));
                return Marshal.PtrToStringAnsi(get(obj));
            }
            finally {
                var release=(Release)Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(tab,2*IntPtr.Size),typeof(Release));
                release(obj);
            }
        }
        finally {handle.Free();}
    }
    static void Inspect(string file) {
        byte[] data=Payload(file);
        string name=Path.GetFileName(file); bool vertex=false, pixel=false;
        HashSet<string> seen=new HashSet<string>();
        for(int i=0;i<data.Length-4;i++) {
            uint word=BitConverter.ToUInt32(data,i);
            if(word!=0xffff0300 && word!=0xfffe0300)continue;
            if(i+12>=data.Length || BitConverter.ToUInt16(data,i+4)!=0xfffe || BitConverter.ToUInt32(data,i+8)!=0x42415443)continue;
            // Accept only well-formed XNA shader tokens ending inside this asset.
            int end=i+4;
            while(end<data.Length-4) {
                uint op=BitConverter.ToUInt32(data,end);
                if(op==0xffff)break;
                if((op&0xffff)==0xfffe)end+=4+4*(int)(op>>16);
                else end+=4+4*(int)((op>>24)&15);
            }
            if(end>=data.Length-4)continue;
            string code=Read(data,i);
            if(code.Contains("???") || !seen.Add(code))continue;
            if(word==0xfffe0300) {
                if(name=="FogEffect.xnb"&&code.Contains("mad o0, v0.xyzx")&&code.Contains("1, 0, 0, 0"))vertex=true;
                if(name=="SkyMapEffect.xnb"&&code.Contains("o0, r0.xyzz"))vertex=true;
                if(name=="ClearEffect.xnb"||name=="RestoreDepthEffect.xnb")vertex=true;
                if(name=="BasicPostProcessingEffect.xnb"&&code.Contains("mad o0, v0.xyzx"))vertex=true;
            }
            if(word==0xffff0300) {
                if(name=="FogEffect.xnb"&&code.Contains("dcl_2d s2")&&code.Contains("mul_sat")&&code.Contains("mul oC0.w")&& !code.Contains("oDepth"))pixel=true;
                if(name=="SkyMapEffect.xnb"&&code.Contains("texld")&&!code.Contains("oDepth"))pixel=true;
                if(name=="ClearEffect.xnb"&&code.Contains("1000000, 1, 0, 0")&&code.Contains("mov oDepth, c0.y")&&code.Contains("mov oC0, c0.x"))pixel=true;
                if(name=="RestoreDepthEffect.xnb"&&code.Contains("min oDepth"))pixel=true;
                if(name=="BasicPostProcessingEffect.xnb"&&!code.Contains("oDepth"))pixel=true;
            }
        }
        Console.WriteLine("{0} - expanded length={1}, vertex and pixel signatures: {2} {3}",name,data.Length,vertex,pixel);
        if(!vertex||!pixel)Environment.ExitCode=1;
    }
    static void Main(string[] args) {foreach(string path in args)Inspect(path);}
}
